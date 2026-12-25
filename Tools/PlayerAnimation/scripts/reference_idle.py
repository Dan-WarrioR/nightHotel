import dataclasses

import numpy

from humanoid_rig import euler_rotation
from locomotion import Clip

KNEE_OUT_SHARE = 0.6
BREATH_CHEST_DEGREES = 1.1
BREATH_SHOULDER_DEGREES = 0.9
SPINE_SHARES = {"C_Spine": 0.35, "C_Chest": 0.7, "C_UpperChest": 1.0}


@dataclasses.dataclass(frozen=True)
class BodyStyle:
    """How strongly and how slowly the measured performance is played, and how the character stands."""

    seconds: float = None
    sway: float = 1.0
    torso: float = 1.0
    head: float = 1.0
    head_roll: float = 0.75
    head_yaw: float = 0.8
    gaze_pitch: float = -5.0
    pelvis_pitch: float = -2.0
    chest_pitch: float = 0.0
    breaths: int = 2
    stance: float = 0.82
    leg_reach: float = 0.9955
    height_softness: float = 0.004
    hip_rise: float = 0.45
    toe_out: tuple = (18.0, 18.0)
    foot_forward: tuple = (0.0, 0.0)


REFERENCE_STYLE = BodyStyle()


def pelvis_height(rig, sway, hip_rotation, ankles, leg_reach, softness):
    """Highest pelvis position at which both planted legs stay just short of fully straight."""
    reach = rig.leg_length * leg_reach
    limits = []
    for side in ("L", "R"):
        joint = numpy.einsum("fij,j->fi", hip_rotation, rig.offset("C_Hips", f"{side}_UpperLeg"))
        planar = sway + joint - ankles[side]
        across = (planar[:, :2] ** 2).sum(axis=1)
        limits.append(ankles[side][2] + numpy.sqrt(reach ** 2 - across) - joint[:, 2])
    limits = numpy.stack(limits)
    return -softness * numpy.log(numpy.exp(-(limits - limits.min()) / softness).sum(axis=0)) + limits.min()


def loaded_hip_roll(rig, sway, ankles, style):
    """Pelvis roll that lifts the hip of the weight-bearing leg, as in a natural weight shift."""
    height = {}
    for side in ("L", "R"):
        across = sway + rig.offset("C_Hips", f"{side}_UpperLeg")[0] - ankles[side][0]
        height[side] = numpy.sqrt((rig.leg_length * style.leg_reach) ** 2 - across ** 2)
    width = rig.length("L_UpperLeg", "R_UpperLeg")
    return style.hip_rise * numpy.degrees(numpy.arcsin((height["L"] - height["R"]) / width))


def reference_body(rig, performance, fps, style=REFERENCE_STYLE):
    """Torso, head and planted legs of the reference, without arms, plus the shoulder breathing angle."""
    count = int(round((style.seconds or performance.loop_seconds) * fps))
    curve = {key: performance.looped(key, count) for key in performance.curves}
    for key in ("chest_roll", "chest_yaw", "pelvis_yaw"):
        curve[key] = curve[key] * style.torso
    for key in ("head_roll", "head_yaw"):
        curve[key] = curve[key] * style.head
    phase = 2.0 * numpy.pi * numpy.arange(count) / count
    breath = numpy.sin(phase * style.breaths)
    breath_lag = numpy.sin(phase * style.breaths - 0.5)

    ankles = {}
    for index, (side, sign) in enumerate((("L", 1.0), ("R", -1.0))):
        half_width = sign * performance.stance_half_width * rig.leg_length * style.stance
        rest = rig.heads[f"{side}_Foot"]
        ankles[side] = numpy.array([half_width, rest[1] - style.foot_forward[index], rest[2]])
    sway = curve["sway"] * rig.leg_length * style.stance * style.sway
    curve["pelvis_roll"] = loaded_hip_roll(rig, sway, ankles, style)

    pose = {"C_Hips": euler_rotation(style.pelvis_pitch, curve["pelvis_roll"], curve["pelvis_yaw"])}
    for bone, share in SPINE_SHARES.items():
        roll = curve["pelvis_roll"] + (curve["chest_roll"] - curve["pelvis_roll"]) * share
        yaw = curve["pelvis_yaw"] + (curve["chest_yaw"] - curve["pelvis_yaw"]) * share
        pitch = style.pelvis_pitch * (1.0 - share) + style.chest_pitch * share - BREATH_CHEST_DEGREES * breath * share
        pose[bone] = euler_rotation(pitch, roll, yaw)
    head_roll = curve["chest_roll"] + (curve["head_roll"] - curve["chest_roll"]) * style.head_roll
    head_yaw = curve["chest_yaw"] + (curve["head_yaw"] - curve["chest_yaw"]) * style.head_yaw
    head_pitch = style.gaze_pitch + (curve["head_pitch"] - curve["head_pitch"].mean()) * style.head
    pose["C_Neck"] = euler_rotation(head_pitch * 0.5, (head_roll + curve["chest_roll"]) * 0.5, (head_yaw + curve["chest_yaw"]) * 0.5)
    pose["C_Head"] = euler_rotation(head_pitch, head_roll, head_yaw)

    for index, (side, sign) in enumerate((("L", 1.0), ("R", -1.0))):
        toe_out = sign * style.toe_out[index]
        knee = numpy.tile(euler_rotation(0.0, 0.0, toe_out * KNEE_OUT_SHARE), (count, 1, 1))
        foot = numpy.tile(euler_rotation(0.0, 0.0, toe_out), (count, 1, 1))
        pose[f"{side}_UpperLeg"], pose[f"{side}_LowerLeg"] = knee, knee.copy()
        pose[f"{side}_Foot"], pose[f"{side}_ToeBase"] = foot, foot.copy()

    hips = numpy.zeros((count, 3))
    hips[:, 0] = sway
    hips[:, 1] = rig.heads["C_Hips"][1]
    hips[:, 2] = pelvis_height(rig, hips * numpy.array([1.0, 1.0, 0.0]), pose["C_Hips"], ankles, style.leg_reach, style.height_softness)
    for side, ankle in ankles.items():
        missing = rig.solve_leg(pose, hips, side, numpy.tile(ankle, (count, 1))).max()
        assert missing < 1e-4, f"{side} foot cannot reach the floor by {missing:.4f} m"
    return pose, hips, BREATH_SHOULDER_DEGREES * breath_lag


def build_reference_idle(rig, performance, chest_arms, name, fps):
    pose, hips, shoulder_rise = reference_body(rig, performance, fps)
    for bone, relative in chest_arms.items():
        pose[bone] = pose["C_UpperChest"] @ relative
    for side, sign in (("L", 1.0), ("R", -1.0)):
        raised = euler_rotation(0.0, sign * shoulder_rise, 0.0)
        pose[f"{side}_Shoulder"] = pose["C_UpperChest"] @ raised @ chest_arms[f"{side}_Shoulder"]
    return Clip(name, pose, hips, True)
