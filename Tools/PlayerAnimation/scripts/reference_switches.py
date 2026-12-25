import numpy

from arm_solver import MIRROR, mirror_pose
from humanoid_rig import blend_rotations, euler_rotation, rotate
from locomotion import Clip
from reference_idle import reference_body
from reference_performance import LOOP_START_FRAME

UNCROSS_FRAMES = (76.0, 103.0)
RECROSS_FRAMES = (178.0, 205.0)
TRANSITION_MARGIN_FRAMES = 6.0
WAIST_SPINE_SHARE = 0.5
WAIST_TAKEOVER = (0.15, 0.6)


def switch_time(performance, count, fps):
    """0 while the arms are crossed, 1 while the hands are on the hips, following the reference timing."""
    frames = numpy.arange(count) / fps * performance.fps + LOOP_START_FRAME
    opening = numpy.clip((frames - UNCROSS_FRAMES[0]) / (UNCROSS_FRAMES[1] - UNCROSS_FRAMES[0]), 0.0, 1.0)
    closing = numpy.clip((frames - RECROSS_FRAMES[0]) / (RECROSS_FRAMES[1] - RECROSS_FRAMES[0]), 0.0, 1.0)
    return opening - closing


def anchored(rig, body, hips, bone, points):
    joints = rig.positions(body, hips)
    return joints[bone] + rotate(body[bone], points - rig.heads[bone])


def on_waist(rig, body, hips, points):
    """Follows the skin of the waist, which moves halfway between the pelvis and the lower spine."""
    pelvis = anchored(rig, body, hips, "C_Hips", points)
    return pelvis + WAIST_SPINE_SHARE * (anchored(rig, body, hips, "C_Spine", points) - pelvis)


def animate_arms(rig, body, hips, shoulder_rise, transition, time):
    """Arms carried by the chest while crossed and planted on the moving pelvis while on the hips."""
    pose = dict(body)
    joints = rig.positions(body, hips)
    chest = body["C_UpperChest"]
    waist = blend_rotations(body["C_Hips"], body["C_Spine"], numpy.full(len(hips), WAIST_SPINE_SHARE))
    for side, sign in (("L", 1.0), ("R", -1.0)):
        flip = MIRROR if side == "R" else numpy.eye(3)
        state = transition.side_pose(transition.keys, time, side)
        share = numpy.clip((state["progress"] - WAIST_TAKEOVER[0]) / (WAIST_TAKEOVER[1] - WAIST_TAKEOVER[0]), 0.0, 1.0)
        weight = share ** 2 * (3.0 - 2.0 * share)
        rest_shoulder = flip @ state["shoulder"] @ flip
        shoulder = chest @ euler_rotation(0.0, sign * shoulder_rise, 0.0) @ rest_shoulder
        clavicle = joints["C_UpperChest"] + rotate(chest, rig.offset("C_UpperChest", f"{side}_Shoulder"))
        reach = rig.offset(f"{side}_Shoulder", f"{side}_UpperArm")
        root = clavicle + rotate(shoulder, reach)
        lift = root - clavicle - rotate(chest @ rest_shoulder, reach)
        on_chest = anchored(rig, body, hips, "C_UpperChest", state["wrist"] @ flip) + lift
        near_waist = on_waist(rig, body, hips, state["wrist"] @ flip)
        wrist = on_chest + weight[:, None] * (near_waist - on_chest)
        elbow = anchored(rig, body, hips, "C_UpperChest", state["elbow"] @ flip) + lift
        hand = blend_rotations(chest @ (flip @ state["hand"] @ flip), waist @ (flip @ state["hand"] @ flip), weight)
        solved = transition.assemble(state, flip @ hand @ flip, wrist @ flip, flip @ shoulder @ flip, root @ flip, elbow @ flip)
        pose.update(solved if side == "L" else mirror_pose(solved))
    return pose


def cut(clip, name, first, last):
    indices = numpy.arange(first, last + 1) % len(clip.hips)
    return Clip(name, {bone: matrices[indices] for bone, matrices in clip.pose.items()}, clip.hips[indices], False)


def build_switch_clips(rig, performance, transition, fps):
    body, hips, shoulder_rise = reference_body(rig, performance, fps)
    count = len(hips)
    time = switch_time(performance, count, fps)
    full = Clip("Idle_Thinking", animate_arms(rig, body, hips, shoulder_rise, transition, time), hips, True)
    planted = Clip("Idle_HandsOnHips", animate_arms(rig, body, hips, shoulder_rise, transition, numpy.ones(count)), hips, True)
    to_clip = lambda frame: int(round((frame - LOOP_START_FRAME) / performance.fps * fps))
    margin = TRANSITION_MARGIN_FRAMES
    opening = cut(full, "Idle_CrossedToHips", to_clip(UNCROSS_FRAMES[0] - margin), to_clip(UNCROSS_FRAMES[1] + margin))
    closing = cut(full, "Idle_HipsToCrossed", to_clip(RECROSS_FRAMES[0] - margin), to_clip(RECROSS_FRAMES[1] + margin))
    return [full, planted, opening, closing]
