import numpy

from arm_solver import (
    ALONG_LEFT_ARM,
    ARM_RADII,
    FOREARM_TWIST_SHARE,
    HAND_PARTS,
    MIRROR,
    UPPER_ARM_TWIST_SHARE,
    arm_joints,
    capsule_distance,
    mirror_pose,
)
from humanoid_rig import FINGER_JOINTS, FINGERS, axis_angle, blend_rotations, dot, frame_from, normalize, rotate, rotation_between

MAXIMUM_ARM_EXTENSION = 0.995
KEY_TIMES = numpy.array([0.0, 0.3, 0.55, 0.8, 1.0])
INNER_KEYS = 3
RIGHT_ARM_LAG = 0.1
PATH_SAMPLES = 17
PATH_POPULATION = 110
PATH_ELITE = 16
PATH_ITERATIONS = 45
PATH_VERTEX_STRIDE = 3
PATH_PENETRATION_SCALE = 0.0025
PATH_ALLOWANCE = 0.001
KEY_SPREAD = 0.06
GUIDE_WEIGHT = 0.25
WRIST_GUIDES = {
    "L": ((0.06, -0.27, 1.13), (0.22, -0.18, 1.11), (0.24, -0.06, 1.09)),
    "R": ((0.0, -0.2, 1.13), (-0.23, -0.17, 1.11), (-0.24, -0.05, 1.09)),
}
ELBOW_GUIDES = {
    "L": ((0.21, -0.07, 1.16), (0.28, -0.02, 1.2), (0.33, 0.04, 1.23)),
    "R": ((-0.21, -0.05, 1.16), (-0.28, -0.01, 1.2), (-0.33, 0.04, 1.23)),
}
HAND_CAPSULE_RADII = (0.022, 0.014)
HAND_LENGTH = 0.15


def minimum_jerk(time):
    time = numpy.clip(time, 0.0, 1.0)
    return time ** 3 * (10.0 - 15.0 * time + 6.0 * time ** 2)


def key_curve(keys, progress):
    """C1 curve through keys (..., n, 3) at KEY_TIMES, resting at both ends."""
    slopes = numpy.zeros_like(keys)
    slopes[..., 1:-1, :] = (keys[..., 2:, :] - keys[..., :-2, :]) / (KEY_TIMES[2:] - KEY_TIMES[:-2])[:, None]
    segment = numpy.clip(numpy.searchsorted(KEY_TIMES, progress, side="right") - 1, 0, len(KEY_TIMES) - 2)
    width = (KEY_TIMES[segment + 1] - KEY_TIMES[segment])[:, None]
    local = ((progress - KEY_TIMES[segment])[:, None]) / width
    first, second = keys[..., segment, :], keys[..., segment + 1, :]
    first_slope, second_slope = slopes[..., segment, :] * width, slopes[..., segment + 1, :] * width
    square, cube = local ** 2, local ** 3
    return (2 * cube - 3 * square + 1) * first + (cube - 2 * square + local) * first_slope + (3 * square - 2 * cube) * second + (cube - square) * second_slope


def reach_left_arm(rig, shoulder, root, wrist, hand, elbow_hint):
    """Two-bone solution for the left arm; the forearm shares the twist of the hand."""
    first, second = rig.arm_segments
    direction = wrist - root
    distance = numpy.linalg.norm(direction, axis=-1, keepdims=True)
    distance = numpy.clip(distance, abs(first - second) + 1e-3, (first + second) * MAXIMUM_ARM_EXTENSION)
    direction = normalize(direction)
    hint = elbow_hint - root
    bend = normalize(hint - direction * dot(hint, direction))
    along = (first ** 2 - second ** 2 + distance ** 2) / (2.0 * distance)
    elbow = root + direction * along + bend * numpy.sqrt(numpy.maximum(first ** 2 - along ** 2, 0.0))
    upper, lower = normalize(elbow - root), normalize(root + direction * distance - elbow)
    fold = normalize(lower - upper * dot(lower, upper))
    hinge_upper = frame_from(upper, -fold)
    hinge_lower = frame_from(lower, -normalize(fold * dot(lower, upper) - upper * dot(lower, fold)))
    swing = rotation_between(rotate(shoulder, ALONG_LEFT_ARM), upper) @ shoulder
    relative = numpy.swapaxes(hinge_lower, -1, -2) @ hand
    twist = numpy.arctan2(relative[..., 2, 1] - relative[..., 1, 2], relative[..., 1, 1] + relative[..., 2, 2])
    return {
        "L_Shoulder": shoulder,
        "L_UpperArm": blend_rotations(swing, hinge_upper, UPPER_ARM_TWIST_SHARE),
        "L_LowerArm": axis_angle(lower, twist * FOREARM_TWIST_SHARE) @ hinge_lower,
        "L_Hand": hand,
    }


class ArmKey:
    """One arm pose relative to the chest, expressed for the left side."""

    def __init__(self, rig, pose):
        self.pose = pose
        joints = arm_joints(rig, {name: matrix[None] for name, matrix in pose.items()})
        self.elbow, self.wrist = joints["L_LowerArm"][0], joints["L_Hand"][0]
        self.fingers = {}
        for finger in FINGERS:
            for joint in FINGER_JOINTS:
                name = f"L_{finger}{joint}"
                parent = rig.parents[name]
                self.fingers[name] = pose[parent].T @ pose[name]


def left_side(pose, side):
    selected = {name: matrix for name, matrix in pose.items() if name.startswith(side)}
    return selected if side == "L" else mirror_pose(selected)


class ArmTransition:
    """Moves both arms from crossed to hips along a collision-free path. Positions are in rest-chest space."""

    def __init__(self, rig, crossed, hips, samples, torso):
        self.rig, self.torso, self.samples = rig, torso, samples
        self.start = {side: ArmKey(rig, left_side(crossed, side)) for side in ("L", "R")}
        self.end = {side: ArmKey(rig, left_side(hips, side)) for side in ("L", "R")}
        self.keys = None

    def guide(self):
        rows = []
        for side in ("L", "R"):
            sign = MIRROR if side == "R" else numpy.eye(3)
            rows.extend([numpy.array(WRIST_GUIDES[side]) @ sign, numpy.array(ELBOW_GUIDES[side]) @ sign])
        return numpy.concatenate(rows).ravel()

    def side_keys(self, keys, side):
        block = keys.reshape(keys.shape[:-1] + (4, INNER_KEYS, 3))
        offset = 0 if side == "L" else 2
        start, end = self.start[side], self.end[side]
        full = []
        for row, first, last in ((offset, start.wrist, end.wrist), (offset + 1, start.elbow, end.elbow)):
            inner = block[..., row, :, :]
            ends = [numpy.broadcast_to(point, inner.shape[:-2] + (1, 3)) for point in (first, last)]
            full.append(numpy.concatenate([ends[0], inner, ends[1]], axis=-2))
        return full

    def side_progress(self, time, side):
        if side == "L":
            return minimum_jerk(time / (1.0 - RIGHT_ARM_LAG))
        return minimum_jerk((time - RIGHT_ARM_LAG) / (1.0 - RIGHT_ARM_LAG))

    def side_pose(self, keys, time, side):
        """Left-side pose along the path; time and keys broadcast to the same leading shape."""
        start, end = self.start[side], self.end[side]
        progress = self.side_progress(time, side)
        wrist_keys, elbow_keys = self.side_keys(keys, side)
        wrist, elbow = key_curve(wrist_keys, progress), key_curve(elbow_keys, progress)
        shape = wrist.shape[:-1]
        weight = numpy.broadcast_to(progress, shape)
        blend = lambda first, last: blend_rotations(numpy.broadcast_to(first, shape + (3, 3)), numpy.broadcast_to(last, shape + (3, 3)), weight)
        shoulder = blend(start.pose["L_Shoulder"], end.pose["L_Shoulder"])
        fingers = {name: blend(start.fingers[name], end.fingers[name]) for name in start.fingers}
        return {"progress": weight, "wrist": wrist, "elbow": elbow, "shoulder": shoulder, "hand": blend(start.pose["L_Hand"], end.pose["L_Hand"]), "fingers": fingers}

    def assemble(self, state, hand=None, wrist=None, shoulder=None, root=None, elbow=None):
        shoulder = state["shoulder"] if shoulder is None else shoulder
        if root is None:
            root = self.rig.heads["L_Shoulder"] + rotate(shoulder, self.rig.offset("L_Shoulder", "L_UpperArm"))
        hand = state["hand"] if hand is None else hand
        pose = reach_left_arm(self.rig, shoulder, root, state["wrist"] if wrist is None else wrist, hand, state["elbow"] if elbow is None else elbow)
        for name, relative in state["fingers"].items():
            pose[name] = pose[self.rig.parents[name]] @ relative
        return pose

    def cost(self, population):
        time = numpy.linspace(0.0, 1.0, PATH_SAMPLES)
        size = len(population)
        poses, joints, points = {}, {}, {}
        for side in ("L", "R"):
            state = self.side_pose(population, time, side)
            flat = {name: matrix.reshape(-1, 3, 3) for name, matrix in self.assemble(state).items()}
            sign = MIRROR if side == "R" else numpy.eye(3)
            joints[side] = arm_joints(self.rig, flat)
            clouds = [joints[side][name][:, None] + numpy.einsum("fij,vj->fvi", flat[name], local) for name, local in self.samples.items()]
            points[side] = numpy.concatenate(clouds, axis=1) @ sign
            tip = joints[side]["L_Hand"] + rotate(flat["L_Hand"], ALONG_LEFT_ARM) * HAND_LENGTH
            joints[side] = {name: value @ sign for name, value in joints[side].items()}
            joints[side]["tip"] = tip @ sign
        total = numpy.zeros(size)
        for side, other in (("L", "R"), ("R", "L")):
            clearances = [self.torso.sample(points[side])]
            segments = (("L_UpperArm", "L_LowerArm", ARM_RADII["UpperArm"]), ("L_LowerArm", "L_Hand", ARM_RADII["LowerArm"]), ("L_Hand", "tip", HAND_CAPSULE_RADII))
            for first, last, radii in segments:
                clearances.append(capsule_distance(points[side], joints[other][first], joints[other][last], radii))
            for clearance in clearances:
                depth = numpy.maximum(0.0, -clearance - PATH_ALLOWANCE).max(axis=1).reshape(size, PATH_SAMPLES)
                total += ((depth / PATH_PENETRATION_SCALE) ** 2).sum(axis=1)
        total += (((population - self.guide()) / KEY_SPREAD) ** 2).sum(axis=1) * GUIDE_WEIGHT
        for side in ("L", "R"):
            for keys in self.side_keys(population, side):
                total += (numpy.diff(keys, n=2, axis=1) ** 2).sum(axis=(1, 2)) * 60.0
        return total

    def solve(self, solver):
        guide = self.guide()
        self.keys, cost = solver.minimize(self.cost, guide, numpy.full(len(guide), KEY_SPREAD * 0.7), PATH_POPULATION, PATH_ELITE, PATH_ITERATIONS)
        return cost


def transition_samples(solver):
    names = [name for name in solver.samples if name[2:].startswith(HAND_PARTS + ("LowerArm",))]
    return {name: solver.samples[name][:: 1 if "Thumb" in name else PATH_VERTEX_STRIDE] for name in names}
