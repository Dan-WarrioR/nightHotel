import json
import os
import sys

import bpy
import numpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(SCRIPTS)
sys.path.insert(0, SCRIPTS)

from arm_motion import ArmTransition, transition_samples
from arm_solver import ArmSolver, mirror_pose
from character_geometry import CharacterGeometry, RefinedTorsoGrid, load_rig
from clip_checks import motion_problems, surface_problems
from clip_writer import activate, export_fbx, write_action
from cuff_binding import bind_cuffs_to_forearms
from gait_library import build_all_gaits
from gesture_idles import build_gesture_idles
from hand_on_hip import HandOnHip
from locomotion import FootPlanter
from reference_idle import build_reference_idle
from reference_performance import ReferencePerformance
from reference_switches import build_switch_clips
from relaxed_idle import build_relaxed_idle

FPS = 60
HIP_SEED = 4
PATH_SEED = 1
ACCEPTED_CLIP = "Idle_ArmsCrossed"
OUTPUT = os.path.join(ROOT, "animations")
DATA = os.path.join(OUTPUT, "data")
DOWNLOADS = os.path.join(ROOT, "downloads")


def reference_clips(rig, geometry, performance):
    with open(os.path.join(DATA, "arms_crossed_pose.json"), "r", encoding="utf-8") as handle:
        crossed = {name: numpy.array(matrix) for name, matrix in json.load(handle)["arms"].items()}
    torso = geometry.torso_distance_grid(confirm_sign=True)
    solver = ArmSolver(rig, geometry, torso, HIP_SEED)
    waist = geometry.waist_distance_grid()
    hand = HandOnHip(solver, waist, geometry)
    solution, cost = hand.solve()
    print(f"HANDS on hips with cost {cost:.2f}")
    left = hand.solved_pose(solution)
    transition = ArmTransition(rig, crossed, {**left, **mirror_pose(left)}, transition_samples(solver), RefinedTorsoGrid(torso, waist))
    print(f"PATH solved with cost {transition.solve(ArmSolver(rig, geometry, torso, PATH_SEED)):.2f}")
    accepted = build_reference_idle(rig, performance, crossed, ACCEPTED_CLIP, FPS)
    return [accepted] + build_switch_clips(rig, performance, transition, FPS)


def main():
    armature = bpy.data.objects["Armature"]
    armature.animation_data_clear()
    scene = bpy.context.scene
    scene.render.fps = FPS
    rig = load_rig(armature)
    cuffs = bind_cuffs_to_forearms(bpy.data.objects["Body"], rig)
    geometry = CharacterGeometry(bpy.data.objects)
    planter = FootPlanter(rig, {side: geometry.sole_points(side) for side in ("L", "R")}, FPS)
    performance = ReferencePerformance(os.path.join(DATA, "reference_motion.json"))
    clips = reference_clips(rig, geometry, performance)
    relaxed = build_relaxed_idle(rig, performance, FPS)
    clips.append(relaxed)
    clips.extend(build_gesture_idles(rig, geometry, relaxed, FPS))
    clips.extend(build_all_gaits(rig, planter, DOWNLOADS))
    summary, failures, written = {}, [], []
    for clip in clips:
        action, last_frame = write_action(armature, rig, clip)
        problems = motion_problems(rig, planter, clip)
        found, worst = surface_problems(armature, rig, geometry, cuffs, last_frame, clip.loop)
        problems += found
        written.append((action, last_frame))
        velocity = clip.velocity.round(3).tolist()
        summary[clip.name] = {"frames": last_frame, "fps": FPS, "loop": clip.loop, "velocity": velocity}
        closest = {key: round(value * 1000, 1) for key, value in worst.items() if "badge" not in key and (value < 0.004 or "depth" in key)}
        print(f"CLIP {clip.name} {last_frame} frames, velocity {velocity}:", "; ".join(problems) or "ok", closest)
        failures += [f"{clip.name}: {problem}" for problem in problems]
    assert not failures, "Checks failed: " + "; ".join(failures)
    with open(os.path.join(DATA, "clips.json"), "w", encoding="utf-8") as handle:
        json.dump(summary, handle, indent=1)
    first_action, first_last = written[0]
    activate(armature, first_action)
    scene.frame_start, scene.frame_end = 0, first_last - 1
    scene.frame_set(0)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUTPUT, "Player_Animations.blend"))
    print("SAVED", len(written), "clips")
    folder = os.path.join(OUTPUT, "fbx")
    for action, last_frame in written:
        if action.name != ACCEPTED_CLIP:
            print("EXPORTED", export_fbx(armature, action, last_frame, folder), flush=True)


main()
