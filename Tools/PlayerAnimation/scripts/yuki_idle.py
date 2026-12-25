"""Yuki alone in a strange hotel: she glances over her shoulder at a sound, then hides a tired yawn behind a loose fist."""
import numpy

from arm_motion import ArmKey, minimum_jerk, reach_left_arm
from arm_solver import MIRROR, arm_from_parameters, mirror_pose
from gait_cycle import nearest_rotation, smooth
from gesture_idles import window
from humanoid_rig import blend_rotations, dot, euler_rotation, frame_from, normalize, rotate
from locomotion import RELAXED_CURLS, Clip
from relaxed_idle import hang_arms

SPINE_SHARES = {"C_Spine": 0.35, "C_Chest": 0.7, "C_UpperChest": 1.0}
NECK_SHARE = 0.55
ROTATION_SMOOTHING_FRAMES = 2.0
MAXIMUM_REACH = 0.99

GLANCE_START, GLANCE_TURN, GLANCE_HOLD, GLANCE_RETURN = 1.7, 0.6, 1.5, 1.1
GLANCE_CHEST_YAW, GLANCE_HEAD_YAW, GLANCE_SEARCH_YAW = 13.0, 46.0, 9.0
GLANCE_HEAD_LIFT, GLANCE_SHOULDER_RISE = -9.0, 4.0

YAWN_START, YAWN_REACH, YAWN_HOLD, YAWN_RETURN = 6.4, 1.25, 1.9, 1.6
YAWN_MOVES = ((YAWN_START, YAWN_START + YAWN_REACH), (YAWN_START + YAWN_REACH + YAWN_HOLD, YAWN_START + YAWN_REACH + YAWN_HOLD + YAWN_RETURN))
YAWN_CONTACT = (YAWN_START + YAWN_REACH + 0.1, YAWN_START + YAWN_REACH + YAWN_HOLD - 0.1)
YAWN_BOW = (0.0, -0.16, -0.02)
INHALE_CHEST_PITCH, EXHALE_CHEST_PITCH = -5.0, 4.0
YAWN_HEAD_LIFT, YAWN_HEAD_ROLL, YAWN_SHOULDER_RISE = -10.0, 4.0, 5.0
YAWN_MOUTH = 0.7

FIST_ARM = (8.1, 3.4, 0.33, -0.9, -0.49, -0.62, 0.28, 0.94, -2.1, 4.2, 2.5)
FIST_CURLS = {
    "Index": (48.0, 62.0, 32.0),
    "Middle": (54.0, 68.0, 36.0),
    "Ring": (58.0, 72.0, 38.0),
    "Little": (60.0, 72.0, 38.0),
    "Thumb": (14.0, 22.0, 24.0),
}
FIST_SPREAD, FIST_THUMB_FOLD = 2.0, 24.0
BLINK_SECONDS = 0.22
BLINKS = (0.8, 1.72, 3.6, 5.3, 11.7, 12.9)


def turn_body(pose, pitch, roll, yaw):
    """Adds a motion that grows up the spine; neck and head follow it in full."""
    for name, share in SPINE_SHARES.items():
        pose[name] = euler_rotation(pitch * share, roll * share, yaw * share) @ pose[name]
    for name in ("C_Neck", "C_Head"):
        pose[name] = euler_rotation(numpy.zeros_like(yaw), roll, yaw) @ pose[name]


def turn_head(pose, pitch, roll, yaw):
    for name, share in (("C_Neck", NECK_SHARE), ("C_Head", 1.0)):
        pose[name] = euler_rotation(0.0 * yaw, 0.0 * yaw, yaw * share) @ pose[name] @ euler_rotation(pitch * share, roll * share, 0.0 * yaw)


def act_body(pose, time):
    """Returns the shoulder rise in degrees that belongs to the glance and the yawn."""
    glance = window(time, GLANCE_START, GLANCE_TURN, GLANCE_HOLD, GLANCE_RETURN)
    late_glance = window(time, GLANCE_START + 0.12, GLANCE_TURN + 0.1, GLANCE_HOLD, GLANCE_RETURN)
    search = window(time, GLANCE_START + GLANCE_TURN + 0.35, 0.3, 0.35, 0.5)
    inhale = window(time, YAWN_START + 0.35, 1.3, 0.55, 0.9)
    exhale = window(time, YAWN_START + 2.5, 0.8, 0.35, 1.6)
    chest_pitch = INHALE_CHEST_PITCH * inhale + EXHALE_CHEST_PITCH * exhale
    turn_body(pose, chest_pitch, 0.0 * time, GLANCE_CHEST_YAW * late_glance)
    head_yaw = (GLANCE_HEAD_YAW - GLANCE_CHEST_YAW) * glance + GLANCE_SEARCH_YAW * search
    head_pitch = GLANCE_HEAD_LIFT * glance + YAWN_HEAD_LIFT * inhale + EXHALE_CHEST_PITCH * exhale
    turn_head(pose, head_pitch, -YAWN_HEAD_ROLL * inhale, head_yaw)
    return GLANCE_SHOULDER_RISE * glance + YAWN_SHOULDER_RISE * inhale


def forearm_hinge(arm):
    """Untwisted forearm frame that turns with the elbow, so a hand blended inside it never breaks the wrist."""
    upper, lower = arm["L_UpperArm"][..., 0], arm["L_LowerArm"][..., 0]
    along = dot(lower, upper)
    fold = normalize(lower - upper * along)
    return frame_from(lower, -normalize(fold * along - upper * dot(lower, fold)))


def cover_mouth(rig, pose, hips, share):
    """Blends the hanging right arm into a loose fist held at the mouth, thumb side to the lips; the hand then belongs to the head."""
    arm = {name: matrices for name, matrices in mirror_pose(pose).items() if name.startswith("L_") and not name.endswith(("Leg", "Foot", "ToeBase"))}
    joints = {name: points @ MIRROR for name, points in rig.positions(pose, hips).items()}
    chest, head = (MIRROR @ pose[name] @ MIRROR for name in ("C_UpperChest", "C_Head"))
    fist = arm_from_parameters(rig, numpy.array([FIST_ARM]), FIST_CURLS, FIST_SPREAD, FIST_THUMB_FOLD)
    key = ArmKey(rig, {name: matrices[0] for name, matrices in fist.items()})
    on_chest = lambda point: joints["C_UpperChest"] + rotate(chest, point - rig.heads["C_UpperChest"])
    on_head = joints["C_Head"] + rotate(head, key.wrist - rig.heads["C_Head"])
    arc = (4.0 * share * (1.0 - share))[:, None] * rotate(chest, numpy.array(YAWN_BOW))
    weight = share[:, None]
    wrist = joints["R_Hand"] * (1.0 - weight) + on_head * weight + arc
    elbow = joints["R_LowerArm"] * (1.0 - weight) + on_chest(key.elbow) * weight + arc * 0.5
    shoulder = blend_rotations(arm["L_Shoulder"], chest @ key.pose["L_Shoulder"], share)
    root = joints["R_Shoulder"] + rotate(shoulder, rig.offset("L_Shoulder", "L_UpperArm"))
    longest = numpy.linalg.norm(wrist - root, axis=1).max() / sum(rig.arm_segments)
    assert longest < MAXIMUM_REACH, f"The hand is out of reach: {longest:.3f} of the arm length"
    raised = reach_left_arm(rig, shoulder, root, wrist, arm["L_Hand"], elbow)
    held = reach_left_arm(rig, shoulder, root, on_head + arc, head @ key.pose["L_Hand"], on_chest(key.elbow))
    hanging_hand = numpy.swapaxes(forearm_hinge(arm), -1, -2) @ arm["L_Hand"]
    held_hand = numpy.swapaxes(forearm_hinge(held), -1, -2) @ held["L_Hand"]
    hand = forearm_hinge(raised) @ blend_rotations(hanging_hand, held_hand, share)
    solved = reach_left_arm(rig, shoulder, root, wrist, hand, elbow)
    for name, relative in key.fingers.items():
        parent = rig.parents[name]
        hanging = numpy.swapaxes(arm[parent], -1, -2) @ arm[name]
        solved[name] = solved[parent] @ blend_rotations(hanging, numpy.broadcast_to(relative, hanging.shape), share)
    pose.update(mirror_pose(solved))


def face_curves(time):
    """Weights of the VRoid face shapes for every frame."""
    blink = numpy.zeros_like(time)
    for moment in BLINKS:
        blink = numpy.maximum(blink, numpy.sin(numpy.pi * numpy.clip((time - moment) / BLINK_SECONDS, 0.0, 1.0)) ** 2)
    yawn = window(time, YAWN_START + 0.8, 0.7, 1.1, 0.7)
    squeeze = window(time, YAWN_START + 0.7, 0.6, 1.6, 0.7)
    glance = window(time, GLANCE_START, 0.35, GLANCE_HOLD, GLANCE_RETURN)
    return {
        "Fcl_EYE_Close": numpy.maximum(blink, squeeze),
        "Fcl_MTH_A": YAWN_MOUTH * yawn,
        "Fcl_BRW_Sorrow": 0.5 * glance + 0.6 * squeeze,
        "Fcl_EYE_Surprised": 0.3 * glance * (1.0 - blink),
    }


def build_calm_idle(rig, name, body, arms, fps):
    """The same standing and breathing without the glance and the yawn, so the game can space them out."""
    pose, hips, shoulder_rise = body
    pose = dict(pose)
    hang_arms(rig, pose, shoulder_rise, arms, RELAXED_CURLS, fps)
    return Clip(name, {bone: nearest_rotation(matrices) for bone, matrices in pose.items()}, hips, True)


def build_yuki_idle(rig, name, body, arms, fps):
    pose, hips, shoulder_rise = body
    pose = dict(pose)
    time = numpy.arange(len(hips)) / fps
    shoulder_rise = shoulder_rise + act_body(pose, time)
    hang_arms(rig, pose, shoulder_rise, arms, RELAXED_CURLS, fps)
    share = smooth(window(time, YAWN_START, YAWN_REACH, YAWN_HOLD, YAWN_RETURN), ROTATION_SMOOTHING_FRAMES)
    cover_mouth(rig, pose, hips, share)
    return Clip(name, {bone: nearest_rotation(matrices) for bone, matrices in pose.items()}, hips, True)
