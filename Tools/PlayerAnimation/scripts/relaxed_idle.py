import numpy

from arm_solver import arm_from_parameters, mirror_pose
from humanoid_rig import blend_rotations, euler_rotation
from locomotion import RELAXED_CURLS, Clip
from reference_idle import BodyStyle, reference_body

RELAXED_STYLE = BodyStyle(
    seconds=9.0,
    sway=0.62,
    torso=0.42,
    head=0.4,
    gaze_pitch=1.0,
    pelvis_pitch=-3.0,
    chest_pitch=2.5,
    stance=0.66,
    leg_reach=0.9992,
    height_softness=0.0008,
    hip_rise=0.75,
    toe_out=(20.0, 11.0),
    foot_forward=(0.05, 0.0),
)
HANGING_ARMS = {
    "L": (2.0, -2.0, 0.21, 0.09, -1.0, 0.085, -0.33, -1.0, 26.0, 10.0, 3.0),
    "R": (3.0, -2.5, 0.185, 0.12, -1.0, 0.05, -0.43, -1.0, 32.0, 14.0, 4.0),
}
FINGER_SPREAD = 3.0
THUMB_FOLD = 14.0
UPPER_ARM_FOLLOW, FOREARM_FOLLOW = 0.5, 0.35
UPPER_ARM_LAG_SECONDS, FOREARM_LAG_SECONDS = 0.18, 0.34


def hanging_rotation(chest, follow, lag_frames):
    """Rotation of a freely hanging limb: a delayed share of the chest motion."""
    delayed = numpy.roll(chest, lag_frames, axis=0)
    upright = numpy.tile(numpy.eye(3), (len(chest), 1, 1))
    return blend_rotations(upright, delayed, numpy.full(len(chest), follow))


def hang_arms(rig, pose, shoulder_rise, arms, curls, fps):
    """Adds loosely bent arms that hang from the shoulders and trail the chest."""
    chest = pose["C_UpperChest"]
    upper = hanging_rotation(chest, UPPER_ARM_FOLLOW, int(round(UPPER_ARM_LAG_SECONDS * fps)))
    lower = hanging_rotation(chest, FOREARM_FOLLOW, int(round(FOREARM_LAG_SECONDS * fps)))
    for side, sign in (("L", 1.0), ("R", -1.0)):
        arm = arm_from_parameters(rig, numpy.array([arms[side]]), curls, FINGER_SPREAD, THUMB_FOLD)
        arm = arm if side == "L" else mirror_pose(arm)
        for name, relative in arm.items():
            if name.endswith("Shoulder"):
                pose[name] = chest @ euler_rotation(0.0, sign * shoulder_rise, 0.0) @ relative[0]
            else:
                pose[name] = (upper if name.endswith("UpperArm") else lower) @ relative[0]


def build_relaxed_idle(rig, performance, fps):
    """A calm weight shift onto one leg with loosely bent arms trailing the body."""
    pose, hips, shoulder_rise = reference_body(rig, performance, fps, RELAXED_STYLE)
    hang_arms(rig, pose, shoulder_rise, HANGING_ARMS, RELAXED_CURLS, fps)
    return Clip("Idle_Relaxed", pose, hips, True)
