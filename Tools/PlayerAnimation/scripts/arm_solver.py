import numpy

from humanoid_rig import (
    axis_angle,
    blend_rotations,
    dot,
    euler_rotation,
    finger_pose,
    frame_from,
    normalize,
    rotate,
    rotation_between,
)

PARAMETER_COUNT = 11
UPPER_ARM_TWIST_SHARE = 0.6
FOREARM_TWIST_SHARE = 0.65
ALONG_LEFT_ARM = numpy.array([1.0, 0.0, 0.0])
MIRROR = numpy.diag([-1.0, 1.0, 1.0])
CONTACT_ALLOWANCE = 0.003
SAMPLED_VERTICES = {"LowerArm": 55, "Hand": 36}
FINGER_VERTICES = 5
ARM_RADII = {"UpperArm": (0.053, 0.048), "LowerArm": (0.047, 0.032)}
POPULATION = 260
ELITE = 30
ITERATIONS = 90
SPREAD_FLOOR = 0.004


def mirror_pose(pose):
    swap = {"L": "R", "R": "L", "C": "C"}
    return {swap[name[0]] + name[1:]: MIRROR @ matrices @ MIRROR for name, matrices in pose.items()}


def arm_from_parameters(rig, parameters, curls, spread, thumb_fold):
    """Left arm relative to the upper chest: shoulder forward/up, two directions, pronation, wrist flex/deviation."""
    forward, raised = parameters[:, 0], parameters[:, 1]
    upper, lower = normalize(parameters[:, 2:5]), normalize(parameters[:, 5:8])
    pronation, flexion, deviation = (parameters[:, index] for index in (8, 9, 10))
    shoulder = euler_rotation(0.0, raised, -forward)
    bend = normalize(lower - upper * dot(lower, upper))
    hinge_upper = frame_from(upper, -bend)
    lower_bend = normalize(bend * dot(lower, upper) - upper * dot(lower, bend))
    hinge_lower = frame_from(lower, -lower_bend)
    swing = rotation_between(rotate(shoulder, ALONG_LEFT_ARM), upper) @ shoulder
    hand = axis_angle(lower, numpy.radians(pronation)) @ hinge_lower
    hand = hand @ axis_angle([0.0, 1.0, 0.0], numpy.radians(flexion)) @ axis_angle([0.0, 0.0, 1.0], numpy.radians(deviation))
    pose = {
        "L_Shoulder": shoulder,
        "L_UpperArm": blend_rotations(swing, hinge_upper, UPPER_ARM_TWIST_SHARE),
        "L_LowerArm": axis_angle(lower, numpy.radians(pronation * FOREARM_TWIST_SHARE)) @ hinge_lower,
        "L_Hand": hand,
    }
    pose.update(finger_pose(rig, "L", hand, curls, spread, thumb_fold))
    return pose


def arm_joints(rig, pose):
    points = {"L_Shoulder": numpy.broadcast_to(rig.heads["L_Shoulder"], (len(pose["L_Hand"]), 3))}
    for name in pose:
        if name != "L_Shoulder":
            parent = rig.parents[name]
            points[name] = points[parent] + rotate(pose[parent], rig.offset(parent, name))
    return points


class ArmPoint:
    """Sampled surface of one posed arm in rest-chest space."""

    def __init__(self, solver, parameters, mirrored, curls, spread, thumb_fold):
        self.pose = arm_from_parameters(solver.rig, parameters, curls, spread, thumb_fold)
        joints = arm_joints(solver.rig, self.pose)
        sign = MIRROR if mirrored else numpy.eye(3)
        self.surface = {}
        for name, local in solver.samples.items():
            points = joints[name][:, None] + numpy.einsum("fij,vj->fvi", self.pose[name], local)
            self.surface[name] = points @ sign
        self.joints = {name[2:]: points @ sign for name, points in joints.items()}
        self.fingers = rotate(self.pose["L_Hand"], ALONG_LEFT_ARM) @ sign
        self.palm = rotate(self.pose["L_Hand"], numpy.array([0.0, 0.0, -1.0])) @ sign
        self.palm_center = self.joints["Hand"] + self.fingers * 0.075 + self.palm * 0.014

    def capsules(self):
        for part, end in (("UpperArm", "LowerArm"), ("LowerArm", "Hand")):
            yield self.joints[part], self.joints[end], ARM_RADII[part]

    def points(self, prefixes):
        return numpy.concatenate([v for name, v in self.surface.items() if name[2:].startswith(prefixes)], axis=1)


HAND_PARTS = ("Hand", "Index", "Middle", "Ring", "Little", "Thumb")


def capsule_distance(points, start, end, radii):
    axis = (end - start)[:, None]
    along = numpy.clip(dot(points - start[:, None], axis) / dot(axis, axis), 0.0, 1.0)
    closest = start[:, None] + axis * along
    radius = radii[0] + (radii[1] - radii[0]) * along[..., 0]
    return numpy.linalg.norm(points - closest, axis=-1) - radius


def penetration(distances):
    return (numpy.maximum(0.0, -distances - CONTACT_ALLOWANCE) ** 2).sum(axis=-1)


class ArmSolver:
    def __init__(self, rig, geometry, grid, seed=7):
        self.rig, self.grid = rig, grid
        self.random = numpy.random.default_rng(seed)
        self.samples = {}
        for name in rig.order:
            part = name[2:]
            if not name.startswith("L_") or not part.startswith(HAND_PARTS + ("LowerArm",)):
                continue
            vertices = geometry.vertices_of(name) - rig.heads[name]
            wanted = SAMPLED_VERTICES.get(part, FINGER_VERTICES)
            picks = numpy.linspace(0, len(vertices) - 1, min(wanted, len(vertices))).astype(int)
            self.samples[name] = vertices[picks]

    def torso_distance(self, points):
        return self.grid.sample(points)

    def minimize(self, cost, start, spread, population_size=POPULATION, elite=ELITE, iterations=ITERATIONS):
        mean, deviation = numpy.array(start, dtype=float), numpy.array(spread, dtype=float)
        best, best_cost = mean, numpy.inf
        for _ in range(iterations):
            population = mean + deviation * self.random.standard_normal((population_size, len(mean)))
            population[0], population[1] = mean, best
            costs = cost(population)
            order = numpy.argsort(costs)[:elite]
            if costs[order[0]] < best_cost:
                best, best_cost = population[order[0]].copy(), costs[order[0]]
            chosen = population[order]
            mean = 0.3 * mean + 0.7 * chosen.mean(axis=0)
            deviation = 0.3 * deviation + 0.7 * numpy.maximum(chosen.std(axis=0), SPREAD_FLOOR)
        return best, best_cost
