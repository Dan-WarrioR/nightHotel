"""Builds the clips of one story character: blender -b animations/characters/Mira.blend --python scripts/build_npc_clips.py -- Mira"""
import json
import os
import sys

import bpy
import numpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(SCRIPTS)
sys.path.insert(0, SCRIPTS)

from character_geometry import load_rig, signed_distance
from clip_checks import motion_problems
from clip_writer import activate, export_fbx, write_action
from locomotion import Clip, FootPlanter
from mira_apron import build_apron_adjust
from npc_geometry import HAND_PARTS, BoundedGrid, ClothedGeometry, face_tree
from npc_idles import CHARACTERS, Carrier, build_npc_body, finish_npc_idle, solve_apron
from npc_walks import WALKS, build_npc_walk
from reference_performance import ReferencePerformance
from yuki_idle import YAWN_CONTACT, YAWN_MOVES, build_calm_idle, build_yuki_idle, face_curves

FPS = 60
APRON_CLIP = "Mira_Idle_ApronAdjust"
CALM_CLIP = "Yuki_Idle_Calm"
CHECKED_FRAMES = 11
CHECKED_GESTURE_SECONDS = 0.1
ARM_GRID_STEP = 0.006
EXTRA_CLOTH_FRAMES = 8
CLOTH_MARGIN = 0.004
MAXIMUM_HAND_DEPTH = 0.006
MAXIMUM_FACE_GAP = 0.01
MAXIMUM_WRIST_BEND, MAXIMUM_WRIST_TWIST = 40.0, 35.0
ELBOW_REGION = 0.06
MAXIMUM_CONTACT_GAP = 0.004
OUTPUT = os.path.join(ROOT, "animations")


class Stage:
    """Measures the clothes in the standing body and the arms in their solved pose, all in rest-pose space."""

    def __init__(self, armature, rig, geometry, body, waist_share):
        self.armature, self.rig, self.geometry = armature, rig, geometry
        self.pose, self.hips, _ = body
        self.carrier = Carrier(rig, self.pose, self.hips, waist_share)
        sway = self.hips[:, 0]
        spread = numpy.linspace(0, len(sway), EXTRA_CLOTH_FRAMES, endpoint=False).astype(int).tolist()
        self.frames = sorted({int(sway.argmin()), int(sway.argmax()), *spread})

    def _posed(self, pose, hips):
        action, _ = write_action(self.armature, self.rig, Clip("StagePreview", pose, hips, False))
        bpy.context.scene.frame_set(0)
        posed = self.geometry.posed_points(bpy.context.evaluated_depsgraph_get())
        self.armature.animation_data.action = None
        bpy.data.actions.remove(action)
        return posed

    def clothes(self, low, high, garments, margin=CLOTH_MARGIN):
        grids = []
        for frame in self.frames:
            posed = self._posed({name: matrices[[frame]] for name, matrices in self.pose.items()}, self.hips[[frame]])
            rest = [self.carrier.to_rest(points, frame) for points in posed]
            grids.append(self.geometry.grid(rest, self.geometry.is_trunk, low, high, garments))
        return BoundedGrid.union(grids, margin)

    def arm(self, arms, side, low, high):
        pose = {name: matrix[None] for name, matrix in arms.items()}
        pose["C_Hips"] = numpy.eye(3)[None]
        posed = self._posed(pose, self.rig.heads["C_Hips"][None])
        return self.geometry.grid(posed, self.geometry.is_arm(side), low, high, step=ARM_GRID_STEP)


def joint_problems(clip):
    """Wrists must stay in a natural range on the whole way, not only in the key poses."""
    problems = []
    for side in ("L", "R"):
        relative = numpy.swapaxes(clip.pose[f"{side}_LowerArm"], -1, -2) @ clip.pose[f"{side}_Hand"]
        swing = numpy.degrees(numpy.arccos(numpy.clip(relative[:, 0, 0], -1.0, 1.0)))
        twist = numpy.degrees(numpy.arctan2(relative[:, 2, 1] - relative[:, 1, 2], relative[:, 1, 1] + relative[:, 2, 2]))
        print(f"CHECK {side} wrist: bend up to {swing.max():.0f}, twist {twist.min():.0f}..{twist.max():.0f} degrees")
        if swing.max() > MAXIMUM_WRIST_BEND or numpy.abs(twist).max() > MAXIMUM_WRIST_TWIST:
            problems.append(f"{side} wrist bends {swing.max():.0f} and twists {numpy.abs(twist).max():.0f} degrees")
    return problems


def write_face_action(face, name, weights):
    shapes = face.data.shape_keys
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    shapes.animation_data_create()
    shapes.animation_data.action = action
    for shape, values in weights.items():
        curve = action.fcurve_ensure_for_datablock(shapes, f'key_blocks["{shape}"].value')
        curve.keyframe_points.add(len(values) + 1)
        looped = numpy.append(values, values[0])
        curve.keyframe_points.foreach_set("co", numpy.stack([numpy.arange(len(looped)), looped], axis=1).ravel())
        curve.update()


def face_problems(armature, geometry, face, frame, depsgraph):
    """The covering hand against the face: never inside, and close to the lips while the yawn lasts."""
    skin = face_tree(face, geometry._evaluated_points(face, depsgraph))
    posed = geometry.posed_points(depsgraph)
    prefixes = tuple(f"R_{part}" for part in HAND_PARTS)
    points = numpy.concatenate([cloud[[role.startswith(prefixes) for role in roles]] for cloud, roles in zip(posed, geometry.roles)])
    nearest = min(signed_distance(skin, point) for point in points)
    time = frame / FPS
    print(f"CHECK face frame {frame}: R hand to face {nearest * 1000:.1f} mm")
    if nearest < -MAXIMUM_HAND_DEPTH:
        return [f"R hand {-nearest * 1000:.1f} mm inside the face at frame {frame}"]
    if YAWN_CONTACT[0] < time < YAWN_CONTACT[1] and nearest > MAXIMUM_FACE_GAP:
        return [f"R hand hovers {nearest * 1000:.1f} mm from the face at frame {frame}"]
    return []


def cached_arms(name, group, solve_group):
    """Solved arm poses are kept next to the clip data; delete the file after changing the character or a placement."""
    path = os.path.join(OUTPUT, "data", f"arms_{name}_{group}.json")
    if not os.path.exists(path):
        solved = {label: {bone: matrix.tolist() for bone, matrix in arm.items()} for label, arm in solve_group().items()}
        with open(path, "w", encoding="utf-8") as handle:
            json.dump(solved, handle)
    with open(path, "r", encoding="utf-8") as handle:
        return {label: {bone: numpy.array(matrix) for bone, matrix in arm.items()} for label, arm in json.load(handle).items()}


def build_clips(name, character, armature, rig, geometry, planter):
    performance = ReferencePerformance(os.path.join(OUTPUT, "data", "reference_motion.json"))
    body = build_npc_body(rig, performance, character.style, character.accent, FPS)
    if character.hanging:
        idles = [build_yuki_idle(rig, character.clip, body, character.hanging, FPS), build_calm_idle(rig, CALM_CLIP, body, character.hanging, FPS)]
    else:
        def stage(waist_share):
            return Stage(armature, rig, geometry, body, waist_share)

        folded = cached_arms(name, "folded", lambda: {"folded": character.arms(rig, geometry, stage(character.waist_share))})["folded"]
        apron = cached_arms(name, "apron", lambda: solve_apron(rig, geometry, stage(1.0)))
        idle = finish_npc_idle(rig, character.clip, body, folded, character.waist_share)
        idles = [idle, build_apron_adjust(rig, idle, apron, APRON_CLIP, FPS)]
    return [*idles, build_npc_walk(rig, planter, os.path.join(ROOT, "downloads"), *WALKS[name])]


def checked_frames(clip, last_frame, face):
    if face is not None:
        moments = [moment for start, end in (*YAWN_MOVES, YAWN_CONTACT) for moment in numpy.arange(start, end, CHECKED_GESTURE_SECONDS)]
        return sorted({*numpy.linspace(0, last_frame, CHECKED_FRAMES, endpoint=False).astype(int).tolist(), *(int(moment * FPS) for moment in moments)})
    if clip.loop:
        return numpy.linspace(0, last_frame, CHECKED_FRAMES, endpoint=False).astype(int).tolist()
    return list(range(0, last_frame + 1, int(CHECKED_GESTURE_SECONDS * FPS)))


def cloth_problems(armature, geometry, character, clip, last_frame, face):
    problems, scene = [], bpy.context.scene
    resting = clip.name == character.clip
    for frame in checked_frames(clip, last_frame, face):
        scene.frame_set(int(frame))
        depsgraph = bpy.context.evaluated_depsgraph_get()
        if face is not None:
            problems += face_problems(armature, geometry, face, int(frame), depsgraph)
        for side in ("L", "R"):
            elbow = (armature.matrix_world @ armature.pose.bones[f"J_Bip_{side}_LowerArm"].head).z
            for part, bones, limit, below in (
                ("hand", HAND_PARTS, MAXIMUM_HAND_DEPTH, None),
                ("forearm", ("LowerArm",), character.sleeve_depth, None),
                ("elbow", ("UpperArm",), character.sleeve_depth, elbow + ELBOW_REGION),
            ):
                for obstacle, depth in geometry.arm_depths(depsgraph, side, bones, below).items():
                    print(f"CHECK {clip.name} frame {frame}: {side} {part} in {obstacle} {depth * 1000:.1f} mm")
                    if depth > limit:
                        problems.append(f"{side} {part} {depth * 1000:.1f} mm inside {obstacle} at frame {frame}")
                    if resting and part == "hand" and (side, obstacle) in character.touching and depth < -MAXIMUM_CONTACT_GAP:
                        problems.append(f"{side} hand hovers {-depth * 1000:.1f} mm from {obstacle} at frame {frame}")
    return problems


def main():
    name = sys.argv[sys.argv.index("--") + 1]
    character = CHARACTERS[name]
    armature = bpy.data.objects["Armature"]
    armature.animation_data_clear()
    scene = bpy.context.scene
    scene.render.fps = FPS
    for item in scene.objects:
        for modifier in item.modifiers:
            modifier.show_viewport = modifier.type == "ARMATURE"
    rig = load_rig(armature)
    geometry = ClothedGeometry(bpy.data.objects, character.meshes)
    planter = FootPlanter(rig, {side: geometry.sole_points(side) for side in ("L", "R")}, FPS)
    summary, written, failures = {}, [], []
    for clip in build_clips(name, character, armature, rig, geometry, planter):
        action, last_frame = write_action(armature, rig, clip)
        entry = {"frames": last_frame, "fps": FPS, "loop": clip.loop, "velocity": clip.velocity.round(3).tolist()}
        face = scene.objects["Face"] if character.hanging and clip.name == character.clip else None
        if face is not None:
            weights = face_curves(numpy.arange(len(clip.hips)) / FPS)
            write_face_action(face, f"{clip.name}_Face", weights)
            entry["face"] = {shape: values.round(3).tolist() for shape, values in weights.items()}
        problems = motion_problems(rig, planter, clip) + joint_problems(clip) + cloth_problems(armature, geometry, character, clip, last_frame, face)
        print(f"CLIP {clip.name} {last_frame} frames, velocity {entry['velocity']}:", "; ".join(problems) or "ok", flush=True)
        failures += [f"{clip.name}: {problem}" for problem in problems]
        summary[clip.name] = entry
        written.append((action, last_frame))
    first_action, first_last = written[0]
    activate(armature, first_action)
    scene.frame_start, scene.frame_end = 0, first_last - 1
    scene.frame_set(0)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUTPUT, f"{name}_Animations.blend"))
    with open(os.path.join(OUTPUT, "data", f"clips_{name}.json"), "w", encoding="utf-8") as handle:
        json.dump(summary, handle)
    assert not failures, "Checks failed: " + "; ".join(failures)
    for action, last_frame in written:
        print("EXPORTED", export_fbx(armature, action, last_frame, os.path.join(OUTPUT, "fbx"), prefix=""), flush=True)

main()
