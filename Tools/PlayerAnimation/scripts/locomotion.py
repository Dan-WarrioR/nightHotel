import dataclasses

import numpy

from arm_solver import mirror_pose
from gait_cycle import average_cycle, nearest_rotation, smooth
from humanoid_rig import axis_angle, euler_rotation, finger_pose

GAZE_PITCH_DEGREES = 3.0
NECK_SHARE = 0.5
CONTACT_HEIGHT = 0.018
FOOT_BLEND_SIGMA_FRAMES = 1.2
SOLE_COMPRESSION = 0.0015
MINIMUM_SLIP_TOLERANCE = 0.3
SLIP_TOLERANCE_SHARE = 0.25
MIDSTANCE = (0.35, 0.65)
TOE_OUT_DEGREES = 5.0
LOADED_KNEE_DEGREES = 52.0
HEEL_LIFT_SOFTNESS = 4.0
ELBOW_FOLD_INWARD = 0.22
COMFORTABLE_REACH = 0.993
MAXIMUM_PELVIS_DROP = 0.035
RELAXED_CURLS = {
    "Index": (14.0, 20.0, 10.0),
    "Middle": (19.0, 25.0, 13.0),
    "Ring": (23.0, 29.0, 15.0),
    "Little": (26.0, 31.0, 16.0),
    "Thumb": (6.0, 10.0, 12.0),
}
RUNNING_CURLS = {
    "Index": (38.0, 52.0, 28.0),
    "Middle": (44.0, 56.0, 30.0),
    "Ring": (48.0, 58.0, 32.0),
    "Little": (50.0, 58.0, 32.0),
    "Thumb": (12.0, 18.0, 22.0),
}


@dataclasses.dataclass
class Clip:
    name: str
    pose: dict
    hips: numpy.ndarray
    loop: bool
    velocity: numpy.ndarray = dataclasses.field(default_factory=lambda: numpy.zeros(3))
    contacts: dict = dataclasses.field(default_factory=dict)


def pitch_of(matrices):
    return numpy.degrees(numpy.arcsin(numpy.clip(-matrices[:, 1, 2], -1.0, 1.0)))


def level_gaze(pose, gaze_pitch=GAZE_PITCH_DEGREES):
    correction = gaze_pitch - pitch_of(pose["C_Head"]).mean()
    pose["C_Neck"] = euler_rotation(correction * NECK_SHARE, 0.0, 0.0) @ pose["C_Neck"]
    pose["C_Head"] = euler_rotation(correction, 0.0, 0.0) @ pose["C_Head"]


def add_fingers(rig, pose, curls, spread=3.0, thumb_fold=14.0):
    for side in ("L", "R"):
        pose.update(finger_pose(rig, side, pose[f"{side}_Hand"], curls, spread, thumb_fold))


def widen_arms(pose, left_degrees, right_degrees):
    for side, degrees in (("L", left_degrees), ("R", -right_degrees)):
        outward = euler_rotation(0.0, degrees, 0.0)
        for part in ("UpperArm", "LowerArm", "Hand"):
            pose[f"{side}_{part}"] = outward @ pose[f"{side}_{part}"]


@dataclasses.dataclass(frozen=True)
class ArmSwing:
    """Swing scale, resting pitch of the upper arm and the elbow bend that grows as the arm swings forward."""

    gain: float
    mean_pitch: float
    elbow_bend: float
    elbow_follow: float


def shape_arm_swing(pose, swing):
    for side, sign in (("L", 1.0), ("R", -1.0)):
        upper = pose[f"{side}_UpperArm"][:, :, 0] * sign
        pitch = numpy.degrees(numpy.arctan2(-upper[:, 1], -upper[:, 2]))
        deviation = pitch - pitch.mean()
        turn = euler_rotation(pitch - swing.mean_pitch - swing.gain * deviation, 0.0, 0.0)
        for part in ("UpperArm", "LowerArm", "Hand"):
            pose[f"{side}_{part}"] = turn @ pose[f"{side}_{part}"]
        axis = numpy.cross(pose[f"{side}_UpperArm"][:, :, 0] * sign, numpy.array([-sign * ELBOW_FOLD_INWARD, -1.0, 0.0]))
        bend = swing.elbow_bend + swing.elbow_follow * deviation / numpy.abs(deviation).max()
        fold = axis_angle(axis, numpy.radians(bend))
        for part in ("LowerArm", "Hand"):
            pose[f"{side}_{part}"] = fold @ pose[f"{side}_{part}"]


def symmetric_cycle(cycles, sample_count):
    """Averages the cycle with its own mirror image half a cycle later, so both sides move alike."""
    assert sample_count % 2 == 0, "A symmetric cycle needs an even number of frames"
    pose, root = average_cycle(cycles, sample_count, middle_phase=0.5)
    half = sample_count // 2
    mirrored = {name: numpy.roll(matrices, half, axis=0) for name, matrices in mirror_pose(pose).items()}
    pose = {name: nearest_rotation(matrices + mirrored[name]) for name, matrices in pose.items()}
    root = (root + numpy.roll(root * numpy.array([-1.0, 1.0, 1.0]), half, axis=0)) * 0.5
    return pose, root


def scale_stride(pose, gain):
    """Widens or shortens the stride by scaling how far each thigh swings around its average."""
    for side in ("L", "R"):
        thigh = pose[f"{side}_UpperLeg"][:, :, 2]
        pitch = numpy.degrees(numpy.arctan2(thigh[:, 1], thigh[:, 2]))
        turn = euler_rotation((gain - 1.0) * (pitch - pitch.mean()) * -1.0, 0.0, 0.0)
        for part in ("UpperLeg", "LowerLeg", "Foot", "ToeBase"):
            pose[f"{side}_{part}"] = turn @ pose[f"{side}_{part}"]


def soften_heel_lift(pose, gain):
    """Scales the swing knee bend above the bend used while the foot is loaded."""
    for side in ("L", "R"):
        thigh, shin = pose[f"{side}_UpperLeg"][:, :, 2], pose[f"{side}_LowerLeg"][:, :, 2]
        bend = numpy.degrees(numpy.arctan2(thigh[:, 1], thigh[:, 2]) - numpy.arctan2(shin[:, 1], shin[:, 2]))
        bend = numpy.abs((bend + 180.0) % 360.0 - 180.0)
        excess = numpy.logaddexp(0.0, (bend - LOADED_KNEE_DEGREES) / HEEL_LIFT_SOFTNESS) * HEEL_LIFT_SOFTNESS
        turn = euler_rotation(-(1.0 - gain) * excess, 0.0, 0.0)
        for part in ("LowerLeg", "Foot", "ToeBase"):
            pose[f"{side}_{part}"] = turn @ pose[f"{side}_{part}"]


def straighten_torso(pose, degrees):
    """Reduces the forward lean, growing from the pelvis to the shoulders and carrying the arms along."""
    shares = {"C_Hips": 0.0, "C_Spine": 0.6, "C_Chest": 0.8}
    for name in pose:
        if not name[2:].startswith(("UpperLeg", "LowerLeg", "Foot", "ToeBase")):
            pose[name] = euler_rotation(-degrees * shares.get(name, 1.0), 0.0, 0.0) @ pose[name]


class FootPlanter:
    """Removes foot sliding and floor penetration from a periodic in-place cycle."""

    def __init__(self, rig, soles, fps):
        self.rig, self.soles, self.fps = rig, soles, fps

    def sole_tracks(self, pose, hips, side):
        points = self.rig.positions(pose, hips)
        tracks = []
        for part, vertices in self.soles[side].items():
            joint = f"{side}_{part}"
            local = vertices - self.rig.heads[joint]
            tracks.append(points[joint][:, None] + numpy.einsum("fij,vj->fvi", pose[joint], local))
        return numpy.concatenate(tracks, axis=1), points[f"{side}_Foot"]

    def flatten_feet(self, pose, hips):
        """Removes the constant capture bias of the loaded foot and gives it a natural slight toe-out."""
        for side, sign in (("L", 1.0), ("R", -1.0)):
            tracks, _ = self.sole_tracks(pose, hips, side)
            lowest = tracks[..., 2].min(axis=1)
            run = contact_run(clean_periodic_mask(lowest < lowest.min() + CONTACT_HEIGHT))
            first, last = (int(round(share * (len(run) - 1))) for share in MIDSTANCE)
            steady = run[first:last + 1]
            forward = -pose[f"{side}_Foot"][steady][:, :, 1].mean(axis=0)
            yaw = sign * TOE_OUT_DEGREES - numpy.degrees(numpy.arctan2(forward[0], -forward[1]))
            for part in ("Foot", "ToeBase"):
                joint = f"{side}_{part}"
                up = pose[joint][steady][:, :, 2].mean(axis=0)
                pitch = numpy.degrees(numpy.arctan2(-up[1], up[2]))
                roll = numpy.degrees(numpy.arctan2(-up[0], up[2]))
                pose[joint] = euler_rotation(0.0, 0.0, yaw) @ euler_rotation(-pitch, -roll, 0.0) @ pose[joint]
                print(f"  {joint} bias pitch {pitch:.1f} roll {roll:.1f} yaw {-yaw:.1f}")

    def plant(self, pose, hips):
        self.flatten_feet(pose, hips)
        states = {side: self.sole_tracks(pose, hips, side) for side in ("L", "R")}
        floor = {side: tracks[..., 2].min(axis=1) for side, (tracks, _) in states.items()}
        ground = numpy.mean([numpy.percentile(low, 8) for low in floor.values()])
        hips[:, 2] -= ground
        low_enough, contacts, sliding = {}, {}, {}
        for side, (tracks, _) in states.items():
            low = floor[side] - ground
            low_enough[side] = low < CONTACT_HEIGHT
            weight = numpy.exp(-((tracks[..., 2] - floor[side][:, None]) / 0.004) ** 2)[..., None]
            step = numpy.roll(tracks, -1, axis=0) - tracks
            shared = weight * numpy.roll(weight, -1, axis=0) + 1e-9
            sliding[side] = (step * shared).sum(axis=1) / shared.sum(axis=1) * self.fps
        velocity = -numpy.median(numpy.concatenate([sliding[side][low_enough[side]] for side in states]), axis=0)
        velocity[2] = 0.0
        tolerance = max(MINIMUM_SLIP_TOLERANCE, SLIP_TOLERANCE_SHARE * numpy.linalg.norm(velocity))
        for side in states:
            slip = numpy.linalg.norm((sliding[side] + velocity)[:, :2], axis=1)
            contacts[side] = clean_periodic_mask(low_enough[side] & (slip < tolerance))
        velocity = -numpy.mean([sliding[side][contacts[side]].mean(axis=0) for side in states], axis=0) * numpy.array([1.0, 1.0, 0.0])
        targets = {}
        for side, (tracks, ankle) in states.items():
            correction = self.slip_correction(sliding[side], contacts[side], velocity)
            lifted = floor[side] - ground
            vertical = numpy.where(contacts[side], -lifted, numpy.maximum(0.0, -lifted))
            softened = smooth(vertical, FOOT_BLEND_SIGMA_FRAMES, periodic=True)
            correction[:, 2] = numpy.maximum(softened, -lifted - SOLE_COMPRESSION)
            targets[side] = ankle - numpy.array([0.0, 0.0, ground]) + correction
        drop = self._pelvis_drop(pose, hips, targets)
        hips[:, 2] -= drop
        worst_reach = max(self.rig.solve_leg(pose, hips, side, target).max() for side, target in targets.items())
        print(f"  speed {numpy.linalg.norm(velocity):.3f} contact L {contacts['L'].mean():.2f} R {contacts['R'].mean():.2f} pelvis drop {drop * 1000:.0f} mm, unreachable {worst_reach * 1000:.1f} mm")
        return velocity, contacts

    def _pelvis_drop(self, pose, hips, targets):
        """Smallest constant drop that keeps both knees from locking straight."""
        points = self.rig.positions(pose, hips)
        reach = self.rig.leg_length * COMFORTABLE_REACH
        needed = 0.0
        for side, target in targets.items():
            offset = target - points[f"{side}_UpperLeg"]
            across = (offset[:, :2] ** 2).sum(axis=1)
            needed = max(needed, float((-offset[:, 2] - numpy.sqrt(reach ** 2 - across)).max()))
        assert needed < MAXIMUM_PELVIS_DROP, f"Legs are overstretched by {needed:.3f} m"
        return needed

    def travel_velocity(self, pose, hips):
        samples = []
        for side in ("L", "R"):
            tracks, _ = self.sole_tracks(pose, hips, side)
            low = tracks[..., 2].min(axis=1)
            weight = numpy.exp(-((tracks[..., 2] - low[:, None]) / 0.004) ** 2)[..., None]
            step = ((numpy.roll(tracks, -1, axis=0) - tracks) * weight).sum(axis=1) / weight.sum(axis=1)
            samples.append(step[low < low.min() + CONTACT_HEIGHT] * self.fps)
        return -numpy.median(numpy.concatenate(samples), axis=0)

    def slip_correction(self, sliding, contact, velocity):
        count = len(contact)
        assert contact.any() and not contact.all(), "A gait cycle needs both stance and swing"
        start = next(i for i in range(count) if contact[i] and not contact[i - 1])
        order = (numpy.arange(count) + start) % count
        length = int(contact.sum())
        error = -(sliding[order] + velocity) / self.fps
        error[:, 2] = 0.0
        offsets = numpy.zeros((count, 3))
        offsets[1:length] = numpy.cumsum(error[:length - 1], axis=0)
        offsets[:length] -= offsets[:length].mean(axis=0)
        swing = numpy.arange(1, count - length + 1) / (count - length + 1)
        ease = (swing ** 2 * (3.0 - 2.0 * swing))[:, None]
        offsets[length:] = offsets[length - 1] * (1.0 - ease) + offsets[0] * ease
        result = numpy.zeros_like(offsets)
        result[order] = offsets
        return result


def clean_periodic_mask(mask):
    """Keeps only the longest contact run, closing single-frame gaps."""
    count = len(mask)
    mask = mask | (numpy.roll(mask, 1) & numpy.roll(mask, -1))
    best_start, best_length = 0, 0
    for start in range(count):
        if mask[start] and not mask[start - 1]:
            length = 0
            while length < count and mask[(start + length) % count]:
                length += 1
            if length > best_length:
                best_start, best_length = start, length
    cleaned = numpy.zeros(count, dtype=bool)
    cleaned[(best_start + numpy.arange(best_length)) % count] = True
    return cleaned


def contact_run(mask):
    """Frame indices of the single periodic contact run, in playback order."""
    count = len(mask)
    start = next(index for index in range(count) if mask[index] and not mask[index - 1])
    return (start + numpy.arange(int(mask.sum()))) % count


def mirrored_clip(clip, name):
    mirror = numpy.array([-1.0, 1.0, 1.0])
    swap = {"L": "R", "R": "L"}
    contacts = {swap[side]: mask for side, mask in clip.contacts.items()}
    return Clip(name, mirror_pose(clip.pose), clip.hips * mirror, clip.loop, clip.velocity * mirror, contacts)


def align_travel(pose, hips, velocity, direction):
    """Turns the whole cycle so that it travels exactly along the wanted direction."""
    angle = numpy.arctan2(direction[1], direction[0]) - numpy.arctan2(velocity[1], velocity[0])
    turn = euler_rotation(0.0, 0.0, numpy.degrees(numpy.arctan2(numpy.sin(angle), numpy.cos(angle))))
    for name in pose:
        pose[name] = turn @ pose[name]
    hips[:] = hips @ turn.T


def damp_bob(hips, scale):
    """Scales the vertical travel of the pelvis around its average height."""
    assert 0.0 <= scale <= 1.0, "Bob scale must be between 0 and 1"
    average = hips[:, 2].mean()
    hips[:, 2] = average + (hips[:, 2] - average) * scale


def build_gait(rig, planter, name, cycles, direction, tempo, curls, arm_widening, arm_swing=None, gaze_pitch=GAZE_PITCH_DEGREES, stride_gain=None, torso_raise=0.0, heel_lift=1.0, bob_scale=1.0):
    duration = numpy.mean([cycle["duration"] for cycle in cycles]) / tempo
    sample_count = int(round(duration * planter.fps))
    if stride_gain:
        sample_count += sample_count % 2
        pose, root = symmetric_cycle(cycles, sample_count)
        scale_stride(pose, stride_gain)
        soften_heel_lift(pose, heel_lift)
        straighten_torso(pose, torso_raise)
    else:
        pose, root = average_cycle(cycles, sample_count)
    scale = rig.leg_length / cycles[0]["take"].leg_length
    hips = root * scale
    hips[:, 2] += rig.heads["C_Hips"][2] - hips[:, 2].mean()
    damp_bob(hips, bob_scale)
    level_gaze(pose, gaze_pitch)
    if arm_swing:
        shape_arm_swing(pose, arm_swing)
    widen_arms(pose, *arm_widening)
    print(f"{name}: {len(cycles)} cycles, {sample_count} frames")
    align_travel(pose, hips, planter.travel_velocity(pose, hips), direction)
    velocity, contacts = planter.plant(pose, hips)
    add_fingers(rig, pose, curls)
    return Clip(name, pose, hips, True, velocity, contacts)
