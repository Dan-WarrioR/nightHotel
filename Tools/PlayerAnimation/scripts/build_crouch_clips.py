"""Builds the crouched player clips: blender -b animations/Player_Character.blend --python scripts/build_crouch_clips.py"""
import json
import os
import sys

import bpy
import numpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(SCRIPTS)
sys.path.insert(0, SCRIPTS)

from character_geometry import CharacterGeometry, load_rig
from clip_checks import motion_problems, surface_problems
from clip_writer import activate, export_fbx, write_action
from crouch_gait import build_crouch_clips
from humanoid_rig import SIDE_SIGNS
from locomotion import FootPlanter

FPS = 60
MAXIMUM_HEAD_TRAVEL = 0.02
MAXIMUM_HEAD_HEIGHT_SPREAD = 0.015
CUFF_REGION = (0.04, 0.09)
CUFF_RADIUS = 0.1
OUTPUT = os.path.join(ROOT, "animations")


def cuff_vertices(geometry, rig, side):
    """Sleeve vertices just before the wrist, found by position."""
    offset = geometry.body_points - rig.heads[f"{side}_Hand"]
    before = -offset[:, 0] * SIDE_SIGNS[side]
    near = numpy.linalg.norm(offset[:, 1:], axis=1) < CUFF_RADIUS
    found = numpy.where((before > CUFF_REGION[0]) & (before < CUFF_REGION[1]) & near)[0]
    assert len(found), f"No {side} cuff vertices found"
    return found


def bend_degrees(first, second):
    cosine = (first * second).sum(axis=1) / numpy.linalg.norm(first, axis=1) / numpy.linalg.norm(second, axis=1)
    return numpy.degrees(numpy.arccos(numpy.clip(cosine, -1.0, 1.0)))


def camera_problems(rig, clip):
    """The first person camera follows the head, so its travel is limited."""
    points = rig.positions(clip.pose, clip.hips)
    head = points["C_Head"]
    travel = numpy.ptp(head, axis=0)
    knees = [bend_degrees(points[f"{s}_LowerLeg"] - points[f"{s}_UpperLeg"], points[f"{s}_Foot"] - points[f"{s}_LowerLeg"]) for s in ("L", "R")]
    elbows = [bend_degrees(points[f"{s}_LowerArm"] - points[f"{s}_UpperArm"], points[f"{s}_Hand"] - points[f"{s}_LowerArm"]) for s in ("L", "R")]
    feet = (points["L_Foot"] - points["R_Foot"])[:, 0]
    print(
        f"CHECK {clip.name}: head at {head.mean(axis=0).round(3)} travels {(travel * 1000).round(1)} mm,",
        f"hips {clip.hips[:, 2].min():.3f}..{clip.hips[:, 2].max():.3f}, knees {numpy.min(knees):.0f}..{numpy.max(knees):.0f},",
        f"elbows {numpy.min(elbows):.0f}..{numpy.max(elbows):.0f}, feet apart {feet.min():.3f}..{feet.max():.3f}",
    )
    return [f"head travels {travel.max() * 1000:.1f} mm"] if travel.max() > MAXIMUM_HEAD_TRAVEL else []


def main():
    armature = bpy.data.objects["Armature"]
    armature.animation_data_clear()
    scene = bpy.context.scene
    scene.render.fps = FPS
    rig = load_rig(armature)
    geometry = CharacterGeometry(bpy.data.objects)
    cuffs = {side: cuff_vertices(geometry, rig, side) for side in SIDE_SIGNS}
    planter = FootPlanter(rig, {side: geometry.sole_points(side) for side in ("L", "R")}, FPS)
    clips = build_crouch_clips(rig, planter, os.path.join(ROOT, "downloads"))
    summary, written, failures = {}, [], []
    for clip in clips:
        action, last_frame = write_action(armature, rig, clip)
        problems = motion_problems(rig, planter, clip) + camera_problems(rig, clip)
        found, worst = surface_problems(armature, rig, geometry, cuffs, last_frame, clip.loop)
        problems += found
        velocity = clip.velocity.round(3).tolist()
        closest = {key: round(value * 1000, 1) for key, value in worst.items() if value < 0.02}
        print(f"CLIP {clip.name} {last_frame} frames, velocity {velocity}:", "; ".join(problems) or "ok", closest, flush=True)
        failures += [f"{clip.name}: {problem}" for problem in problems]
        summary[clip.name] = {"frames": last_frame, "fps": FPS, "loop": clip.loop, "velocity": velocity}
        written.append((action, last_frame))
    heights = [rig.positions(clip.pose, clip.hips)["C_Head"][:, 2].mean() for clip in clips]
    if numpy.ptp(heights) > MAXIMUM_HEAD_HEIGHT_SPREAD:
        failures.append(f"head height differs by {numpy.ptp(heights) * 1000:.1f} mm between clips")
    first_action, first_last = written[0]
    activate(armature, first_action)
    scene.frame_start, scene.frame_end = 0, first_last - 1
    scene.frame_set(0)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUTPUT, "Player_Crouch_Animations.blend"))
    with open(os.path.join(OUTPUT, "data", "clips_Crouch.json"), "w", encoding="utf-8") as handle:
        json.dump(summary, handle, indent=1)
    assert not failures, "Checks failed: " + "; ".join(failures)
    for action, last_frame in written:
        print("EXPORTED", export_fbx(armature, action, last_frame, os.path.join(OUTPUT, "fbx")), flush=True)


main()
