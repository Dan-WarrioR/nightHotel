import numpy

GAUSSIAN_REACH = 3.0
HEADING_SMOOTHING_SECONDS = 0.5
STRIKE_SMOOTHING_SECONDS = 0.05
MINIMUM_CYCLE_SECONDS = 0.45
MAXIMUM_CYCLE_SECONDS = 2.2
MAXIMUM_CYCLE_TURN_DEGREES = 16.0
MAXIMUM_TRAVEL_DEVIATION_DEGREES = 14.0
MINIMUM_SELECTED_CYCLES = 3
SIDES = ("L", "R")


def gaussian_kernel(sigma):
    radius = max(1, int(round(sigma * GAUSSIAN_REACH)))
    offsets = numpy.arange(-radius, radius + 1)
    weights = numpy.exp(-0.5 * (offsets / sigma) ** 2)
    return weights / weights.sum(), radius


def smooth(values, sigma, periodic=False):
    values = numpy.asarray(values, dtype=float)
    if sigma <= 0:
        return values.copy()
    kernel, radius = gaussian_kernel(sigma)
    flat = values.reshape(len(values), -1)
    margin = ((radius, radius), (0, 0))
    if periodic:
        padded = numpy.pad(flat, margin, mode="wrap")
    else:
        padded = numpy.pad(flat, margin, mode="reflect", reflect_type="odd")
    result = numpy.stack([numpy.convolve(column, kernel, "valid") for column in padded.T], axis=1)
    return result.reshape(values.shape)


def yaw_matrices(angles):
    cosine, sine = numpy.cos(angles), numpy.sin(angles)
    matrices = numpy.zeros((len(angles), 3, 3))
    matrices[:, 0, 0], matrices[:, 0, 1] = cosine, -sine
    matrices[:, 1, 0], matrices[:, 1, 1] = sine, cosine
    matrices[:, 2, 2] = 1.0
    return matrices


def nearest_rotation(matrices):
    left, _, right = numpy.linalg.svd(matrices)
    determinant = numpy.linalg.det(left @ right)
    left[..., :, 2] *= determinant[..., None]
    return left @ right


def resample(values, positions):
    lower = numpy.clip(numpy.floor(positions).astype(int), 0, len(values) - 2)
    weight = (positions - lower).reshape((-1,) + (1,) * (values.ndim - 1))
    return values[lower] * (1.0 - weight) + values[lower + 1] * weight


class HeadingFreeTake:
    """A take with the wandering heading removed, facing -Y, plus detected foot strikes."""

    def __init__(self, take):
        self.fps = take.fps
        across = take.positions["L_UpperLeg"] - take.positions["R_UpperLeg"]
        across = across + take.positions["L_UpperArm"] - take.positions["R_UpperArm"]
        yaw = numpy.unwrap(numpy.arctan2(across[:, 1], across[:, 0]))
        self.heading = smooth(yaw, HEADING_SMOOTHING_SECONDS * self.fps)
        unturn = yaw_matrices(-self.heading)
        self.rotations = {name: unturn @ matrices for name, matrices in take.rotations.items()}
        root = take.positions["C_Hips"]
        self.leg_length = take.leg_length
        ground = root * numpy.array([1.0, 1.0, 0.0])
        self.relative = {name: numpy.einsum("fij,fj->fi", unturn, points - ground) for name, points in take.positions.items()}
        velocity = numpy.gradient(ground, axis=0) * self.fps
        self.velocity = numpy.einsum("fij,fj->fi", unturn, velocity)

    def strikes(self, side, travel_direction):
        reach = (self.relative[side + "_Foot"] - self.relative["C_Hips"]) @ travel_direction
        reach = smooth(reach, STRIKE_SMOOTHING_SECONDS * self.fps)
        peaks = numpy.where((reach[1:-1] > reach[:-2]) & (reach[1:-1] >= reach[2:]) & (reach[1:-1] > numpy.median(reach)))[0] + 1
        return peaks

    def cycles(self, travel_direction, lead_side="L"):
        trail_side = SIDES[1 - SIDES.index(lead_side)]
        lead, trail = (self.strikes(side, travel_direction) for side in (lead_side, trail_side))
        for start, end in zip(lead[:-1], lead[1:]):
            duration = (end - start) / self.fps
            middle = trail[(trail > start) & (trail < end)]
            if len(middle) != 1 or not MINIMUM_CYCLE_SECONDS < duration < MAXIMUM_CYCLE_SECONDS:
                continue
            velocity = self.velocity[start:end].mean(axis=0)
            speed = numpy.linalg.norm(velocity)
            turn = numpy.degrees(abs(self.heading[end] - self.heading[start]))
            deviation = numpy.degrees(numpy.arccos(numpy.clip(velocity @ travel_direction / max(speed, 1e-6), -1.0, 1.0)))
            if turn > MAXIMUM_CYCLE_TURN_DEGREES or deviation > MAXIMUM_TRAVEL_DEVIATION_DEGREES:
                continue
            yield {"take": self, "start": start, "middle": int(middle[0]), "end": end, "speed": speed, "duration": duration}


def average_cycle(cycles, sample_count, middle_phase=None):
    """Averages phase-aligned cycles into one exactly periodic cycle with linear travel removed."""
    assert len(cycles) >= MINIMUM_SELECTED_CYCLES, f"Only {len(cycles)} usable cycles"
    joints = cycles[0]["take"].rotations.keys()
    middle_phase = middle_phase or numpy.mean([(c["middle"] - c["start"]) / (c["end"] - c["start"]) for c in cycles])
    phase = numpy.arange(sample_count + 1) / sample_count
    rotation_sum = {name: 0.0 for name in joints}
    root_sum = 0.0
    for cycle in cycles:
        take, start, end = cycle["take"], cycle["start"], cycle["end"]
        frames = numpy.interp(phase, [0.0, middle_phase, 1.0], [start, cycle["middle"], end])
        for name in joints:
            rotation_sum[name] = rotation_sum[name] + resample(take.rotations[name], frames)
        steps = numpy.cumsum(take.velocity[start:end + 1], axis=0) / take.fps
        root = steps - steps[0] + take.relative["C_Hips"][start:end + 1]
        root = resample(root, frames - start)
        root = root - phase[:, None] * (root[-1] - root[0])
        root[:, :2] -= root[:-1, :2].mean(axis=0)
        root_sum = root_sum + root
    rotations = {name: periodic_rotations(nearest_rotation(total / len(cycles))) for name, total in rotation_sum.items()}
    root = (root_sum / len(cycles))[:-1]
    return rotations, root


def periodic_rotations(matrices):
    count = len(matrices) - 1
    ramp = (numpy.arange(count) / count)[:, None, None]
    drift = matrices[-1] - matrices[0]
    return nearest_rotation(matrices[:-1] - (ramp - 0.5) * drift)
