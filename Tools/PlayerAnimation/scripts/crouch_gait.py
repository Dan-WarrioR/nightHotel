"""Crouched locomotion: the captured neutral walks lowered onto bent legs with fists held at the waist, and the matching crouched idle."""
import dataclasses
import os

import numpy

from arm_solver import arm_from_parameters, mirror_pose
from capture_source import STYLE100_ROLES, CaptureTake
from gait_cycle import HeadingFreeTake, nearest_rotation, smooth
from gait_library import BACKWARD, FORWARD
from humanoid_rig import axis_angle, dot, euler_rotation, frame_from, normalize, rotate
from locomotion import Clip, align_travel, level_gaze, mirrored_clip, pitch_of, symmetric_cycle
from npc_walks import scale_motion

SIDES = (("L", 1.0), ("R", -1.0))
LEG_PARTS = ("UpperLeg", "LowerLeg", "Foot", "ToeBase")
TORSO = ("C_Hips", "C_Spine", "C_Chest", "C_UpperChest", "C_Neck", "C_Head")
REST_FORWARD = numpy.array([0.0, -1.0, 0.0])
CYCLES = 6
HEAD_POSITION = numpy.array([0.0, -0.185, 1.198])
LEAN_DEGREES = 38.0
LEAN_SHARES = {"C_Hips": 0.45, "C_Spine": 0.75, "C_Chest": 1.0, "C_UpperChest": 1.05, "C_Neck": 0.7, "C_Head": 0.0}
GAZE_PITCH = 2.0
KNEE_OUT_DEGREES = 11.0
LANDING_SMOOTHING_FRAMES = 1.2
CONTACT_SOFTNESS = 0.004
UPPER_ARM_OUT, FOREARM_IN = 17.0, 12.0
UPPER_ARM_PITCH, FOREARM_PITCH = -16.0, 78.0
SHOULDER_FORWARD, SHOULDER_RAISE = 4.0, 1.0
FOREARM_SWING_SHARE = 1.2
FOREARM_ROLL, WRIST_FLEX, WRIST_DEVIATION = -28.0, 0.0, 0.0
FINGER_SPREAD, THUMB_FOLD = 0.0, 0.0
FIST_CURLS = {
    "Index": (62.0, 84.0, 46.0),
    "Middle": (66.0, 86.0, 48.0),
    "Ring": (70.0, 86.0, 48.0),
    "Little": (72.0, 86.0, 48.0),
    "Thumb": (0.0, 0.0, 0.0),
}
LOCKED_THUMB = ((24.1, 28.1, 17.1), (-3.6, -6.3, 29.4), (-6.5, -11.3, 52.9))
SQUEEZE_DEGREES = 14.0
ARM_LAG_FRAMES = 3
MAXIMUM_LEG_SHORTAGE = 0.0005


@dataclasses.dataclass(frozen=True)
class HalfTurn:
    """Degrees to the left by which a walk is turned: its travel, its feet with the knees, and the torso from the pelvis up."""

    travel: float = 0.0
    feet: float = 0.0
    torso: tuple = (0.0, 0.0, 0.0, 0.0)
    feet_ahead: float = 0.0


SIDEWAYS = HalfTurn(-90.0, -58.0, (-42.0, -27.0, -11.0, -3.0), -0.05)


@dataclasses.dataclass(frozen=True)
class CrouchGait:
    """Speed is the in-game speed of the direction, so the clip needs no time scaling."""

    name: str
    take: str
    cut: tuple
    direction: numpy.ndarray
    speed: float
    stance_widening: float
    torso_motion: float
    head_steadiness: tuple
    arm_swing: float
    turn: HalfTurn = HalfTurn()


GAITS = (
    CrouchGait("Crouch_Walk_Forward", "Neutral_FW", (327, 7445), FORWARD, 1.0, 0.025, 0.7, (0.75, 0.6, 0.75), 13.0),
    CrouchGait("Crouch_Walk_Backward", "Neutral_BW", (380, 8235), BACKWARD, 0.75, 0.01, 0.7, (0.85, 0.6, 0.75), 8.0),
    CrouchGait("Crouch_Walk_Right", "Neutral_FW", (327, 7445), FORWARD, 1.0, 0.04, 0.7, (0.75, 0.75, 0.75), 9.0, SIDEWAYS),
)


@dataclasses.dataclass(frozen=True)
class CrouchIdle:
    """Two breaths over a still pelvis: the chest, the shoulders and the fists move, the hips and the legs do not."""

    seconds: float = 7.0
    breaths: int = 2
    inhale_skew: float = 0.45
    breath_pitch: float = 2.3
    shoulder_rise: float = 7.0
    arm_lift: float = 5.0
    arm_lag: float = 0.55
    chest_yaw: float = 3.5
    feet: tuple = ((0.135, -0.09), (-0.135, 0.11))
    toe_out: float = 11.0


def lean_torso(pose, degrees):
    """Brings the average pitch of the torso to the crouched lean and carries the shoulders along."""
    turns = {name: euler_rotation(degrees * LEAN_SHARES[name] - pitch_of(pose[name]).mean(), 0.0, 0.0) for name in TORSO}
    turns["L_Shoulder"] = turns["R_Shoulder"] = turns["C_UpperChest"]
    for name, turn in turns.items():
        pose[name] = turn @ pose[name]


def turn_torso(pose, yaws):
    """Brings the average heading of the torso to the given turn; the neck and the head keep facing forward."""
    turns = {}
    for name, yaw in zip(TORSO, tuple(yaws) + (0.0, 0.0)):
        ahead = -pose[name][:, :, 1].mean(axis=0)
        turns[name] = euler_rotation(0.0, 0.0, yaw - numpy.degrees(numpy.arctan2(ahead[0], -ahead[1])))
    turns["L_Shoulder"] = turns["R_Shoulder"] = turns["C_UpperChest"]
    for name, turn in turns.items():
        pose[name] = turn @ pose[name]


def limb_direction(pitch, outward):
    """Direction of a left limb: pitch swings it from hanging down to pointing forward."""
    pitch, outward = numpy.radians(pitch), numpy.radians(outward)
    return numpy.stack([numpy.sin(outward) * numpy.ones_like(pitch), -numpy.sin(pitch) * numpy.cos(outward), -numpy.cos(pitch) * numpy.cos(outward)], axis=-1)


def lock_thumb(arm):
    """Lays the left thumb across the closed fingers; the joint turns are rotation vectors in degrees."""
    current = arm["L_Hand"]
    for joint, turn in enumerate(LOCKED_THUMB, start=1):
        current = current @ axis_angle(turn, numpy.radians(numpy.linalg.norm(turn)))
        arm[f"L_Thumb{joint}"] = current


def hold_fists(rig, pose, swings, rise=0.0, squeeze=0.0):
    """Bent arms with the elbows at the ribs and closed fists in front of the waist; swings are degrees per side."""
    count = len(pose["C_UpperChest"])
    curls = {finger: tuple(degrees + squeeze * share for degrees, share in zip(joints, (0.4, 1.0, 0.6))) for finger, joints in FIST_CURLS.items()}
    for side, _ in SIDES:
        chest = pose["C_UpperChest"] if side == "L" else mirror_pose({"C_UpperChest": pose["C_UpperChest"]})["C_UpperChest"]
        to_chest = numpy.swapaxes(chest, -1, -2)
        parameters = numpy.empty((count, 11))
        parameters[:, 0], parameters[:, 1] = SHOULDER_FORWARD, SHOULDER_RAISE + rise
        parameters[:, 2:5] = rotate(to_chest, limb_direction(UPPER_ARM_PITCH + swings[side], UPPER_ARM_OUT))
        parameters[:, 5:8] = rotate(to_chest, limb_direction(FOREARM_PITCH + FOREARM_SWING_SHARE * swings[side], -FOREARM_IN))
        parameters[:, 8:] = FOREARM_ROLL, WRIST_FLEX, WRIST_DEVIATION
        arm = arm_from_parameters(rig, parameters, curls, FINGER_SPREAD, THUMB_FOLD)
        lock_thumb(arm)
        arm = {name: chest @ matrices for name, matrices in arm.items()}
        pose.update(arm if side == "L" else mirror_pose(arm))


def opposite_swing(ankles, ahead, degrees):
    """Each arm follows the opposite foot, slightly late."""
    lead = (ankles["R"] - ankles["L"]) @ ahead
    lead = numpy.roll(smooth(lead - lead.mean(), ARM_LAG_FRAMES, periodic=True), ARM_LAG_FRAMES)
    lead = degrees * lead / numpy.abs(lead).max()
    return {"L": lead, "R": -lead}


def bend_legs(rig, pose, hips, ankles, heading=0.0):
    """Places both ankles exactly, with the knees pointing along the heading and slightly outward."""
    first, second = rig.leg_segments
    for side, sign in SIDES:
        upper, lower, foot = (f"{side}_{part}" for part in LEG_PARTS[:3])
        root = hips + rotate(pose["C_Hips"], rig.offset("C_Hips", upper))
        offset = ankles[side] - root
        distance = numpy.linalg.norm(offset, axis=1, keepdims=True)
        shortage = float(distance.max() - (first + second))
        assert shortage < MAXIMUM_LEG_SHORTAGE, f"{side} leg is {shortage * 1000:.1f} mm too short for the crouch"
        direction = normalize(offset)
        pole = euler_rotation(0.0, 0.0, heading + sign * KNEE_OUT_DEGREES) @ REST_FORWARD
        bend = normalize(pole - direction * dot(pole, direction))
        along = (first ** 2 - second ** 2 + distance ** 2) / (2.0 * distance)
        knee = root + direction * along + bend * numpy.sqrt(numpy.maximum(first ** 2 - along ** 2, 0.0))
        for joint, child, limb in ((upper, lower, knee - root), (lower, foot, ankles[side] - knee)):
            rest = frame_from(rig.offset(joint, child), REST_FORWARD)
            pose[joint] = frame_from(limb, numpy.broadcast_to(bend, limb.shape)) @ rest.T


def steady_head(rig, pose, hips, shares=(0.0, 0.0, 0.0)):
    """Puts the head at the crouched eye level and moves the pelvis against its travel, because the first person camera follows the eyes."""
    head = rig.positions(pose, hips)["C_Head"]
    average = head.mean(axis=0)
    return hips + HEAD_POSITION - average - (head - average) * numpy.array(shares)


def stretch_steps(ankles, velocity, spec):
    """Scales the foot travel around its average until the planted feet move exactly at the in-game speed, and softens the landings."""
    gain = spec.speed / numpy.linalg.norm(velocity)
    for side, track in ankles.items():
        along = (track - track.mean(axis=0)) @ spec.direction
        ankles[side] = smooth(track + (gain - 1.0) * along[:, None] * spec.direction, LANDING_SMOOTHING_FRAMES, periodic=True)
    print(f"  steps stretched by {gain:.3f}")
    return velocity * gain


def captured_cycle(downloads, spec, fps):
    path = os.path.join(downloads, "100style", "Neutral", f"{spec.take}.bvh")
    take = HeadingFreeTake(CaptureTake(path, STYLE100_ROLES, *spec.cut))
    cycles = sorted(take.cycles(spec.direction), key=lambda cycle: -cycle["speed"])[:CYCLES]
    return cycles, take.leg_length


def planted_walk(rig, planter, cycles, leg_length, spec, sample_count):
    """The upright walk with planted feet, whose foot tracks the crouch keeps."""
    pose, root = symmetric_cycle(cycles, sample_count)
    hips = root * rig.leg_length / leg_length
    hips[:, 2] += rig.heads["C_Hips"][2] - hips[:, 2].mean()
    align_travel(pose, hips, planter.travel_velocity(pose, hips), spec.direction)
    velocity, contacts = planter.plant(pose, hips)
    return pose, hips, velocity, contacts


def turn_steps(pose, ankles, velocity, turn):
    """Turns the walk to its travel, while the feet point only part of the way there."""
    travel, feet = (euler_rotation(0.0, 0.0, degrees) for degrees in (turn.travel, turn.feet))
    for side in ankles:
        ankles[side] = ankles[side] @ travel.T + numpy.array([0.0, turn.feet_ahead, 0.0])
        for part in ("Foot", "ToeBase"):
            pose[f"{side}_{part}"] = feet @ pose[f"{side}_{part}"]
    return travel @ velocity


def hold_planted_feet(planter, pose, hips, ankles, velocity, contacts):
    """Cancels the sliding that turning and stretching the steps add to the rolling feet."""
    for side in ankles:
        tracks, _ = planter.sole_tracks(pose, hips, side)
        low = tracks[..., 2].min(axis=1, keepdims=True)
        weight = numpy.exp(-((tracks[..., 2] - low) / CONTACT_SOFTNESS) ** 2)[..., None]
        shared = weight * numpy.roll(weight, -1, axis=0) + 1e-9
        sliding = ((numpy.roll(tracks, -1, axis=0) - tracks) * shared).sum(axis=1) / shared.sum(axis=1) * planter.fps
        correction = planter.slip_correction(sliding, contacts[side], velocity)
        ankles[side] = smooth(ankles[side] + correction, LANDING_SMOOTHING_FRAMES, periodic=True)


def build_crouch_walk(rig, planter, downloads, spec):
    cycles, leg_length = captured_cycle(downloads, spec, planter.fps)
    stride = numpy.mean([cycle["speed"] * cycle["duration"] for cycle in cycles]) * rig.leg_length / leg_length
    sample_count = 2 * int(round(stride / spec.speed * planter.fps / 2))
    print(f"{spec.name}: stride {stride:.2f} m, {sample_count} frames")
    pose, hips, velocity, contacts = planted_walk(rig, planter, cycles, leg_length, spec, sample_count)
    points = rig.positions(pose, hips)
    ankles = {side: points[f"{side}_Foot"] + numpy.array([sign * spec.stance_widening, 0.0, 0.0]) for side, sign in SIDES}
    velocity = stretch_steps(ankles, velocity, spec)
    swings = opposite_swing(ankles, FORWARD, spec.arm_swing)
    velocity = turn_steps(pose, ankles, velocity, spec.turn)
    for name in TORSO:
        pose[name] = scale_motion(pose[name], spec.torso_motion)
    turn_torso(pose, spec.turn.torso)
    lean_torso(pose, LEAN_DEGREES)
    level_gaze(pose, GAZE_PITCH)
    hold_fists(rig, pose, swings)
    hips = steady_head(rig, pose, hips @ euler_rotation(0.0, 0.0, spec.turn.travel).T, spec.head_steadiness)
    bend_legs(rig, pose, hips, ankles, spec.turn.feet)
    hold_planted_feet(planter, pose, hips, ankles, velocity, contacts)
    bend_legs(rig, pose, hips, ankles, spec.turn.feet)
    return Clip(spec.name, pose, hips, True, velocity, contacts)


def build_crouch_idle(rig, walk, fps, style=CrouchIdle()):
    """The average torso of the forward walk over planted feet: deep breaths, a slow turn of the chest and tightening fists."""
    count = int(round(style.seconds * fps))
    phase = 2.0 * numpy.pi * numpy.arange(count) / count

    def breathe(lag):
        cycle = phase * style.breaths - lag
        return numpy.sin(cycle + style.inhale_skew * numpy.cos(cycle))

    pose = {name: numpy.tile(nearest_rotation(walk.pose[name].sum(axis=0)), (count, 1, 1)) for name in TORSO}
    for name, share in (("C_Spine", 0.2), ("C_Chest", 0.8), ("C_UpperChest", 1.0)):
        pose[name] = euler_rotation(-share * style.breath_pitch * breathe(0.0), 0.0, share * style.chest_yaw * numpy.sin(phase)) @ pose[name]
    swings = {side: style.arm_lift * breathe(style.arm_lag * (1.0 + 0.3 * sign)) for side, sign in SIDES}
    squeeze = SQUEEZE_DEGREES * numpy.maximum(0.0, breathe(0.2)) ** 2
    hold_fists(rig, pose, swings, style.shoulder_rise * breathe(0.0), squeeze)
    hips = numpy.tile(walk.hips.mean(axis=0), (count, 1))
    ankles = {}
    for (side, sign), (across, ahead) in zip(SIDES, style.feet):
        turn = numpy.tile(euler_rotation(0.0, 0.0, sign * style.toe_out), (count, 1, 1))
        pose[f"{side}_Foot"] = pose[f"{side}_ToeBase"] = turn
        ankles[side] = numpy.tile([across, ahead + rig.heads["L_Foot"][1], rig.heads["L_Foot"][2]], (count, 1))
    hips = steady_head(rig, pose, hips)
    bend_legs(rig, pose, hips, ankles)
    return Clip("Crouch_Idle", pose, hips, True)


def build_crouch_clips(rig, planter, downloads):
    walks = [build_crouch_walk(rig, planter, downloads, spec) for spec in GAITS]
    idle = build_crouch_idle(rig, walks[0], planter.fps)
    return [idle] + walks + [mirrored_clip(walks[-1], "Crouch_Walk_Left")]
