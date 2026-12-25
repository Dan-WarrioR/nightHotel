import json
import os
import sys

import bpy
import numpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(SCRIPTS)
sys.path.insert(0, SCRIPTS)

from arm_solver import PARAMETER_COUNT, ArmSolver
from character_geometry import CharacterGeometry, confirmed_distance, load_rig, surface_tree
from clip_writer import activate, export_fbx, write_action
from crossed_arms import CrossedArms
from cuff_binding import bind_cuffs_to_forearms, cuff_shift
from humanoid_rig import BONE_PREFIX
from reference_idle import build_reference_idle
from locomotion import Clip
from reference_performance import ReferencePerformance
from resting_hand import LONG_FINGERS, RestingHand
from tucked_hand import TuckedHand

FPS = 60
CROSSED_ARMS_SEED = 2
RESTING_HAND_SEED = 3
TUCKED_HAND_SEED = 5
CLIP_NAME = "Idle_ArmsCrossed"
OUTPUT = os.path.join(ROOT, "animations")
ARMS_CACHE = os.path.join(OUTPUT, "data", "arms_crossed_pose.json")
CHECKED_FRAMES = 12
MAXIMUM_HAND_DEPTH = 0.004
MINIMUM_BADGE_CLEARANCE = 0.001
MAXIMUM_CUFF_SHIFT = 0.002
FINGER_CONTACT_RANGE = (-0.004, 0.004)
MAXIMUM_PENETRATION = 0.015
MAXIMUM_FOOT_DRIFT = 0.0005
MAXIMUM_SEAM_RATIO = 1.5
MAXIMUM_KNEE_DEGREES = 26.0


class ArmsPreview:
    """Temporarily poses the armature with the resting torso and the given arms."""

    def __init__(self, armature, rig, arms):
        pose = {name: matrix[None] for name, matrix in arms.items()}
        pose["C_Hips"] = numpy.eye(3)[None]
        self.armature = armature
        self.action, _ = write_action(armature, rig, Clip("ArmsPreview", pose, rig.heads["C_Hips"][None], False))

    def __enter__(self):
        bpy.context.scene.frame_set(0)
        return bpy.context.evaluated_depsgraph_get()

    def __exit__(self, *_):
        self.armature.animation_data.action = None
        bpy.data.actions.remove(self.action)


def clear_tucked_hand(armature, rig, geometry, solution, arms):
    with ArmsPreview(armature, rig, arms) as depsgraph:
        obstacles = geometry.hand_obstacle_grid(depsgraph, "R")
    tucked = TuckedHand(ArmSolver(rig, geometry, None, TUCKED_HAND_SEED), solution[PARAMETER_COUNT:], obstacles, geometry)
    found, cost = tucked.solve()
    print(f"HAND tucked with cost {cost:.2f}, changes {found.round(1).tolist()}")
    print("HAND clearances", {part: round(value * 1000, 1) for part, value in tucked.clearances(found).items()})
    return {**arms, **tucked.solved_pose(found)}


def solve_arms(armature, rig, geometry, solution):
    """Chest-relative arm rotations: the tucked right arm first, then the left hand laid on the posed right sleeve."""
    torso = geometry.torso_distance_grid()
    crossed = CrossedArms(ArmSolver(rig, geometry, torso, CROSSED_ARMS_SEED))
    if solution is None:
        solution, cost = crossed.solve()
        print(f"ARMS crossed with cost {cost:.2f}")
    arms = crossed.chest_pose(solution)
    with ArmsPreview(armature, rig, arms) as depsgraph:
        sleeve = geometry.arm_distance_grid(depsgraph, "R", lambda points: points)
    hand = RestingHand(ArmSolver(rig, geometry, torso, RESTING_HAND_SEED), solution[:PARAMETER_COUNT], sleeve, geometry)
    hand_solution, hand_cost = hand.solve()
    print(f"HAND rested with cost {hand_cost:.2f}")
    arms.update(hand.solved_pose(hand_solution))
    return solution, clear_tucked_hand(armature, rig, geometry, solution, arms)


def load_or_solve_arms(armature, rig, geometry):
    cached = {}
    if os.path.exists(ARMS_CACHE):
        with open(ARMS_CACHE, "r", encoding="utf-8") as handle:
            cached = json.load(handle)
    if "arms" in cached:
        return {name: numpy.array(matrix) for name, matrix in cached["arms"].items()}
    known = numpy.array(cached["crossed_parameters"]) if "crossed_parameters" in cached else None
    solution, arms = solve_arms(armature, rig, geometry, known)
    with open(ARMS_CACHE, "w", encoding="utf-8") as handle:
        content = {"crossed_parameters": solution.tolist(), "arms": {name: matrix.tolist() for name, matrix in arms.items()}}
        json.dump(content, handle, indent=1)
    return arms


def finger_contacts(geometry, depsgraph):
    """Closest distance from each left fingertip segment to the right arm surface, in meters."""
    posed = geometry.posed_points(depsgraph)[0]
    right_arm = [role for role in set(geometry.roles[0]) if role.startswith("R_")]
    tree = surface_tree(posed, geometry.faces[0], geometry.roles[0], right_arm)
    return {
        finger: min(confirmed_distance(tree, point) for point in posed[geometry.body_roles == f"L_{finger}3"])
        for finger in LONG_FINGERS
    }


def check_clip(armature, rig, geometry, cuffs, last_frame):
    scene = bpy.context.scene
    tracked = [BONE_PREFIX + name for name in ("L_Foot", "R_Foot", "L_ToeBase", "R_ToeBase", "C_Head", "L_Hand", "R_Hand", "C_Hips", "L_LowerLeg", "R_LowerLeg")]
    positions, knees = [], []
    skinning = [modifier for item in scene.objects for modifier in item.modifiers if modifier.show_viewport]
    for modifier in skinning:
        modifier.show_viewport = False
    for frame in range(last_frame + 1):
        scene.frame_set(frame)
        positions.append([armature.pose.bones[name].head[:] for name in tracked])
        for side in ("L", "R"):
            upper, lower = (armature.pose.bones[f"{BONE_PREFIX}{side}_{part}"] for part in ("UpperLeg", "LowerLeg"))
            knees.append(numpy.degrees((upper.tail - upper.head).angle(lower.tail - lower.head)))
    for modifier in skinning:
        modifier.show_viewport = True
    assert max(knees) < MAXIMUM_KNEE_DEGREES, f"Standing knee bends to {max(knees):.0f} degrees"
    print(f"CHECK knees {min(knees):.0f}-{max(knees):.0f} degrees")
    positions = numpy.array(positions)
    drift = numpy.ptp(positions[:, :4], axis=0).max()
    assert drift < MAXIMUM_FOOT_DRIFT, f"Feet drift by {drift:.4f} m"
    assert numpy.allclose(positions[0], positions[-1], atol=1e-5), "Loop does not close"
    looped = numpy.concatenate([positions, positions[1:3]])
    acceleration = numpy.linalg.norm(numpy.diff(looped, n=2, axis=0), axis=2).max(axis=1)
    seam, elsewhere = acceleration[last_frame - 2:].max(), acceleration[:last_frame - 2].max()
    assert seam <= elsewhere * MAXIMUM_SEAM_RATIO, f"Loop seam jerks: {seam:.5f} against {elsewhere:.5f}"
    print(f"CHECK foot drift {drift * 1000:.3f} mm, seam acceleration {seam * 1000:.3f}, peak {elsewhere * 1000:.3f} mm per frame squared")
    worst = 0.0
    for frame in numpy.linspace(0, last_frame, CHECKED_FRAMES, endpoint=False).astype(int):
        scene.frame_set(int(frame))
        depsgraph = bpy.context.evaluated_depsgraph_get()
        depths = [geometry.arm_penetration(depsgraph, side) for side in ("L", "R")]
        worst = max(worst, *depths)
        posed = geometry.posed_points(depsgraph)[0]
        shifts = [cuff_shift(rig, geometry.body_points, posed, armature, side, vertices) for side, vertices in cuffs.items()]
        assert max(shifts) < MAXIMUM_CUFF_SHIFT, f"Cuffs leave the forearms by {max(shifts):.4f} m"
        for side in ("L", "R"):
            clear = geometry.hand_clearances(depsgraph, side)
            print(f"CHECK frame {frame}: {side} hand clearance", {name: round(value * 1000, 1) for name, value in clear.items()})
            assert min(clear.values()) > -MAXIMUM_HAND_DEPTH, f"{side} hand sinks into {min(clear, key=clear.get)}"
            assert clear["badge"] > MINIMUM_BADGE_CLEARANCE, f"{side} hand touches the badge"
        contacts = finger_contacts(geometry, depsgraph)
        readable = ", ".join(f"{finger} {distance * 1000:.1f}" for finger, distance in contacts.items())
        print(f"CHECK frame {frame}: arm inside body L {depths[0] * 1000:.1f} R {depths[1] * 1000:.1f} mm; cuff shift {max(shifts) * 1000:.1f} mm; fingertip gaps {readable} mm")
        low, high = FINGER_CONTACT_RANGE
        assert all(low <= distance <= high for distance in contacts.values()), f"Left fingers do not rest on the arm: {readable}"
    assert worst < MAXIMUM_PENETRATION, f"Arms sink {worst:.4f} m into the body"


def main():
    armature = bpy.data.objects["Armature"]
    armature.animation_data_clear()
    scene = bpy.context.scene
    scene.render.fps = FPS
    rig = load_rig(armature)
    cuffs = bind_cuffs_to_forearms(bpy.data.objects["Body"], rig)
    print("CUFF vertices rebound", {side: len(vertices) for side, vertices in cuffs.items()})
    geometry = CharacterGeometry(bpy.data.objects)
    arms = load_or_solve_arms(armature, rig, geometry)
    performance = ReferencePerformance(os.path.join(OUTPUT, "data", "reference_motion.json"))
    clip = build_reference_idle(rig, performance, arms, CLIP_NAME, FPS)
    action, last_frame = write_action(armature, rig, clip)
    check_clip(armature, rig, geometry, cuffs, last_frame)
    folder = os.path.join(OUTPUT, "fbx")
    os.makedirs(folder, exist_ok=True)
    print("EXPORTED", export_fbx(armature, action, last_frame, folder))
    activate(armature, action)
    scene.frame_start, scene.frame_end = 0, last_frame - 1
    scene.frame_set(0)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUTPUT, f"{CLIP_NAME}.blend"))
    print("SAVED", CLIP_NAME, last_frame, "frames at", FPS, "fps")


main()
