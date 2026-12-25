"""Walks of the story characters: the captured neutral walk, reshaped by who is walking."""
import dataclasses
import os

import numpy

from capture_source import STYLE100_ROLES, CaptureTake
from gait_cycle import HeadingFreeTake, nearest_rotation
from gait_library import FORWARD
from humanoid_rig import blend_rotations, euler_rotation
from locomotion import (
    RELAXED_CURLS,
    ArmSwing,
    Clip,
    add_fingers,
    align_travel,
    level_gaze,
    scale_stride,
    shape_arm_swing,
    symmetric_cycle,
)

TAKE, CUT = "Neutral_FW", (327, 7445)
CYCLES = 6
LEAN_SHARES = {"C_Hips": 0.0, "C_Spine": 0.35, "C_Chest": 0.7}
LEGS = ("UpperLeg", "LowerLeg", "Foot", "ToeBase")
TORSO = ("C_Spine", "C_Chest", "C_UpperChest")


@dataclasses.dataclass(frozen=True)
class WalkStyle:
    tempo: float
    stride: float
    bounce: float
    sway: float
    hip_motion: float
    torso_motion: float
    lean_degrees: float
    gaze_pitch: float
    head_motion: float
    leg_narrowing: float
    shoulder_forward: float
    shoulder_raise: float
    arm_swing: ArmSwing
    upper_arm_out: float
    forearm_out: float


WALKS = {
    "Yuki": ("Yuki_Walk_Tired", WalkStyle(
        tempo=1.02, stride=0.74, bounce=0.7, sway=0.8, hip_motion=0.8, torso_motion=0.7, lean_degrees=7.0, gaze_pitch=13.0, head_motion=0.8, leg_narrowing=1.5,
        shoulder_forward=5.0, shoulder_raise=0.5, arm_swing=ArmSwing(0.75, -1.0, 13.0, 4.0), upper_arm_out=21.5, forearm_out=15.0,
    )),
    "Mira": ("Mira_Walk_Cheerful", WalkStyle(
        tempo=1.35, stride=1.1, bounce=1.35, sway=0.8, hip_motion=1.6, torso_motion=1.2, lean_degrees=-2.0, gaze_pitch=0.0, head_motion=1.1, leg_narrowing=2.0,
        shoulder_forward=0.0, shoulder_raise=0.0, arm_swing=ArmSwing(1.9, -4.0, 17.0, 11.0), upper_arm_out=18.5, forearm_out=15.0,
    )),
}


def scale_motion(matrices, gain):
    """Strengthens or calms the motion of a bone around its average orientation."""
    average = nearest_rotation(matrices.sum(axis=0))
    return blend_rotations(numpy.broadcast_to(average, matrices.shape), matrices, numpy.full(len(matrices), gain))


def lean_torso(pose, degrees):
    for name in pose:
        if not name[2:].startswith(LEGS + ("UpperArm", "LowerArm", "Hand")):
            pose[name] = euler_rotation(degrees * LEAN_SHARES.get(name, 1.0), 0.0, 0.0) @ pose[name]


def outward_angle(matrices, sign):
    along = matrices[:, :, 0].mean(axis=0) * sign
    return numpy.degrees(numpy.arctan2(along[0] * sign, -along[2]))


def set_arm_width(pose, upper_out, forearm_out):
    """Turns each arm sideways until its average outward angles leave room for sleeves and skirt."""
    for side, sign in (("L", 1.0), ("R", -1.0)):
        for part, wanted, carried in (("UpperArm", upper_out, ("UpperArm", "LowerArm", "Hand")), ("LowerArm", forearm_out, ("LowerArm", "Hand"))):
            turn = euler_rotation(0.0, sign * (wanted - outward_angle(pose[f"{side}_{part}"], sign)), 0.0)
            for bone in carried:
                pose[f"{side}_{bone}"] = turn @ pose[f"{side}_{bone}"]


def build_npc_walk(rig, planter, downloads, name, style):
    path = os.path.join(downloads, "100style", "Neutral", f"{TAKE}.bvh")
    take = HeadingFreeTake(CaptureTake(path, STYLE100_ROLES, *CUT))
    cycles = sorted(take.cycles(FORWARD), key=lambda cycle: -cycle["speed"])[:CYCLES]
    count = int(round(numpy.mean([cycle["duration"] for cycle in cycles]) / style.tempo * planter.fps))
    count += count % 2
    pose, root = symmetric_cycle(cycles, count)
    scale_stride(pose, style.stride)
    for side, sign in (("L", 1.0), ("R", -1.0)):
        inward = euler_rotation(0.0, -sign * style.leg_narrowing, 0.0)
        for part in LEGS:
            pose[f"{side}_{part}"] = inward @ pose[f"{side}_{part}"]
        pose[f"{side}_Shoulder"] = pose[f"{side}_Shoulder"] @ euler_rotation(0.0, sign * style.shoulder_raise, -sign * style.shoulder_forward)
    pose["C_Hips"] = scale_motion(pose["C_Hips"], style.hip_motion)
    for bone in TORSO:
        pose[bone] = scale_motion(pose[bone], style.torso_motion)
    for bone in ("C_Neck", "C_Head"):
        pose[bone] = scale_motion(pose[bone], style.head_motion)
    lean_torso(pose, style.lean_degrees)
    level_gaze(pose, style.gaze_pitch)
    shape_arm_swing(pose, style.arm_swing)
    set_arm_width(pose, style.upper_arm_out, style.forearm_out)
    hips = root * rig.leg_length / cycles[0]["take"].leg_length
    hips[:, 0] *= style.sway
    height = hips[:, 2] - hips[:, 2].mean()
    hips[:, 2] = rig.heads["C_Hips"][2] + height * style.bounce
    align_travel(pose, hips, planter.travel_velocity(pose, hips), FORWARD)
    velocity, contacts = planter.plant(pose, hips)
    add_fingers(rig, pose, RELAXED_CURLS)
    return Clip(name, pose, hips, True, velocity, contacts)
