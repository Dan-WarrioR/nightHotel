import numpy

BONE_PREFIX = "J_Bip_"
MAXIMUM_LEG_EXTENSION = 0.9995
FINGERS = ("Index", "Middle", "Ring", "Little", "Thumb")
FINGER_JOINTS = (1, 2, 3)
SIDE_SIGNS = {"L": 1.0, "R": -1.0}
EPSILON = 1e-9


def normalize(vectors):
    vectors = numpy.asarray(vectors, dtype=float)
    return vectors / numpy.maximum(numpy.linalg.norm(vectors, axis=-1, keepdims=True), EPSILON)


def dot(first, second):
    return (first * second).sum(axis=-1, keepdims=True)


def rotate(matrices, vectors):
    return numpy.einsum("...ij,...j->...i", matrices, vectors)


def axis_angle(axes, radians):
    axes = normalize(axes)
    radians = numpy.asarray(radians, dtype=float)
    axes, radians = numpy.broadcast_arrays(axes, radians[..., None])
    angle = radians[..., 0]
    x, y, z = axes[..., 0], axes[..., 1], axes[..., 2]
    zero = numpy.zeros_like(x)
    skew = numpy.stack([zero, -z, y, z, zero, -x, -y, x, zero], axis=-1).reshape(x.shape + (3, 3))
    sine, cosine = numpy.sin(angle)[..., None, None], numpy.cos(angle)[..., None, None]
    return numpy.eye(3) + sine * skew + (1.0 - cosine) * (skew @ skew)


def rotation_between(source, destination):
    source, destination = numpy.broadcast_arrays(normalize(source), normalize(destination))
    axis = numpy.cross(source, destination)
    angle = numpy.arctan2(numpy.linalg.norm(axis, axis=-1), dot(source, destination)[..., 0])
    fallback = numpy.linalg.norm(axis, axis=-1, keepdims=True) < EPSILON
    return axis_angle(numpy.where(fallback, numpy.array([0.0, 0.0, 1.0]), axis), angle)


def frame_from(primary, secondary):
    first = normalize(primary)
    second = normalize(secondary - first * dot(secondary, first))
    return numpy.stack([first, second, numpy.cross(first, second)], axis=-1)


def euler_rotation(pitch, roll, yaw):
    """Rotation in degrees: pitch leans forward, roll raises the left side, yaw turns to the left."""
    pitch, roll, yaw = numpy.broadcast_arrays(*(numpy.radians(numpy.asarray(v, dtype=float)) for v in (pitch, roll, yaw)))
    return axis_angle([0.0, 0.0, 1.0], yaw) @ axis_angle([0.0, 1.0, 0.0], -roll) @ axis_angle([1.0, 0.0, 0.0], pitch)


def blend_rotations(first, second, weight):
    relative = numpy.swapaxes(first, -1, -2) @ second
    skew = numpy.stack([relative[..., 2, 1] - relative[..., 1, 2], relative[..., 0, 2] - relative[..., 2, 0], relative[..., 1, 0] - relative[..., 0, 1]], axis=-1)
    trace = numpy.trace(relative, axis1=-2, axis2=-1)
    angle = numpy.arctan2(numpy.linalg.norm(skew, axis=-1), trace - 1.0)
    return first @ axis_angle(skew + EPSILON, angle * weight)


def matrices_to_quaternions(matrices):
    """Quaternions (w, x, y, z) with sign continuity along the first axis."""
    count = len(matrices)
    m = matrices
    symmetric = numpy.zeros((count, 4, 4))
    symmetric[:, 0, 0] = m[:, 0, 0] + m[:, 1, 1] + m[:, 2, 2]
    symmetric[:, 1, 1] = m[:, 0, 0] - m[:, 1, 1] - m[:, 2, 2]
    symmetric[:, 2, 2] = m[:, 1, 1] - m[:, 0, 0] - m[:, 2, 2]
    symmetric[:, 3, 3] = m[:, 2, 2] - m[:, 0, 0] - m[:, 1, 1]
    pairs = {(0, 1): m[:, 2, 1] - m[:, 1, 2], (0, 2): m[:, 0, 2] - m[:, 2, 0], (0, 3): m[:, 1, 0] - m[:, 0, 1], (1, 2): m[:, 0, 1] + m[:, 1, 0], (1, 3): m[:, 0, 2] + m[:, 2, 0], (2, 3): m[:, 1, 2] + m[:, 2, 1]}
    for (row, column), value in pairs.items():
        symmetric[:, row, column] = symmetric[:, column, row] = value
    quaternions = numpy.linalg.eigh(symmetric)[1][:, :, -1]
    if quaternions[0, 0] < 0:
        quaternions[0] *= -1.0
    flips = numpy.sign(numpy.sum(quaternions[1:] * quaternions[:-1], axis=1))
    flips[flips == 0] = 1.0
    quaternions[1:] *= numpy.cumprod(flips)[:, None]
    return quaternions


class HumanoidRig:
    """Rest skeleton of the character. Poses are armature-space rotations relative to the T-pose."""

    def __init__(self, rest_rotations, heads, parents):
        self.rest = rest_rotations
        self.heads = heads
        self.parents = parents
        self.order = []
        for name in parents:
            self._append(name)
        self.leg_segments = (self.length("L_UpperLeg", "L_LowerLeg"), self.length("L_LowerLeg", "L_Foot"))
        self.arm_segments = (self.length("L_UpperArm", "L_LowerArm"), self.length("L_LowerArm", "L_Hand"))
        self.leg_length = sum(self.leg_segments)

    def _append(self, name):
        if name in self.order:
            return
        if self.parents[name]:
            self._append(self.parents[name])
        self.order.append(name)

    def length(self, first, second):
        return float(numpy.linalg.norm(self.heads[second] - self.heads[first]))

    def offset(self, parent, child):
        return self.heads[child] - self.heads[parent]

    def complete(self, pose):
        count = len(pose["C_Hips"])
        full = {}
        for name in self.order:
            parent = self.parents[name]
            full[name] = pose.get(name, full[parent] if parent else numpy.tile(numpy.eye(3), (count, 1, 1)))
        return full

    def positions(self, pose, hips):
        full = self.complete(pose)
        result = {}
        for name in self.order:
            parent = self.parents[name]
            result[name] = result[parent] + rotate(full[parent], self.offset(parent, name)) if parent else numpy.array(hips)
        return result

    def local_quaternions(self, pose):
        full = self.complete(pose)
        result = {}
        for name in self.order:
            parent = self.parents[name]
            relative = numpy.swapaxes(full[parent], -1, -2) @ full[name] if parent else full[name]
            result[name] = matrices_to_quaternions(self.rest[name].T @ relative @ self.rest[name])
        return result

    def solve_leg(self, pose, hips, side, ankle_target):
        """Moves the ankle to its target, keeping the knee plane. Returns the unreachable distance."""
        upper, lower, foot = (f"{side}_{part}" for part in ("UpperLeg", "LowerLeg", "Foot"))
        points = self.positions(pose, hips)
        root, knee, ankle = points[upper], points[lower], points[foot]
        first, second = self.leg_segments
        direction = ankle_target - root
        wanted = numpy.linalg.norm(direction, axis=1, keepdims=True)
        distance = numpy.minimum(wanted, (first + second) * MAXIMUM_LEG_EXTENSION)
        direction = normalize(direction)
        forward = rotate(pose[upper], numpy.array([0.0, -1.0, 0.0]))
        bend = knee - (root + ankle) * 0.5 + forward * 0.02
        bend = normalize(bend - direction * dot(bend, direction))
        along = (first ** 2 - second ** 2 + distance ** 2) / (2.0 * distance)
        height = numpy.sqrt(numpy.maximum(first ** 2 - along ** 2, 0.0))
        new_knee = root + direction * along + bend * height
        new_ankle = root + direction * distance
        pose[upper] = rotation_between(knee - root, new_knee - root) @ pose[upper]
        pose[lower] = rotation_between(ankle - knee, new_ankle - new_knee) @ pose[lower]
        return (wanted - distance)[:, 0]


def finger_pose(rig, side, hand, curls, spread=0.0, thumb_fold=0.0):
    """Finger rotations following the hand; curls maps a finger to its three joint angles in degrees."""
    sign = SIDE_SIGNS[side]
    pose = {}
    for finger in FINGERS:
        current = hand
        for joint, degrees in zip(FINGER_JOINTS, curls[finger]):
            name = f"{side}_{finger}{joint}"
            if finger == "Thumb":
                along = rig.rest[name][:, 1]
                axis = normalize(numpy.cross([0.0, 0.0, -1.0], along)) * -1.0
                local = axis_angle(axis, numpy.radians(degrees))
                if joint == 1:
                    local = axis_angle([0.0, 0.0, 1.0], numpy.radians(sign * thumb_fold)) @ local
            else:
                local = axis_angle([0.0, sign, 0.0], numpy.radians(degrees))
                if joint == 1:
                    fan = {"Index": -1.0, "Middle": -0.2, "Ring": 0.5, "Little": 1.2}[finger]
                    local = axis_angle([0.0, 0.0, 1.0], numpy.radians(sign * fan * spread)) @ local
            current = current @ local
            pose[name] = current
    return pose
