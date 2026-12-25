import numpy

from arm_solver import HAND_PARTS, PARAMETER_COUNT, arm_from_parameters, arm_joints
from humanoid_rig import FINGER_JOINTS, FINGERS, rotate

LONG_FINGERS = ("Index", "Middle", "Ring", "Little")
TIP_BEND_SHARE = 0.55
FINGER_PARAMETERS = 2 * len(LONG_FINGERS)
THUMB_PARAMETERS = 4
FINGER_SPREAD = 3.0
SEGMENT_VERTICES = 24
HAND_VERTICES = 60
SLEEVE_VERTICES = 60
SLEEVE_PARTS = ("LowerArm", "UpperArm")
ELBOW_FREEDOM = 0.012
SKIN_ALLOWANCE = -0.0015
SLEEVE_ALLOWANCE = 0.005
PENETRATION_SCALE = 0.0015
GAP_SCALE = 0.003
ARM_FREEDOM = (5.0, 4.0, 0.14, 0.14, 0.14, 0.2, 0.2, 0.2, 60.0, 40.0, 14.0)
FINGER_CASCADE_DEGREES = 5.0
NATURAL_CASCADE = 2.0
FINGERTIP_REACH = 0.21
FINGERTIP_REACH_SCALE = 0.006
SEGMENT_WEIGHTS = {1: 0.6, 2: 1.5, 3: 2.5}
START_ARM_CHANGE = (0.6, 0.6, -0.08, -0.09, 0.05, -0.15, 0.05, -0.08, 8.0, 14.0, 4.0)
START_FINGERS = (27.0, 24.0, 26.0, 30.0, 28.0, 30.0, 31.0, 29.0)
START_THUMB = (8.0, 6.0, 20.0, 16.0)
START_SPREAD_SHARE = 0.3
FINGER_DEVIATION = 20.0
FLEXION_LIMITS = (-20.0, 58.0)


def outside(values, low, high, scale):
    return ((numpy.maximum(0.0, values - high) + numpy.maximum(0.0, low - values)) / scale) ** 2


class RestingHand:
    """Lays the left hand on the posed right arm: the palm follows the sleeve and every finger wraps until contact."""

    spread = FINGER_SPREAD
    palm_side_only = True
    segment_vertices = SEGMENT_VERTICES

    def __init__(self, solver, arm_parameters, contact_grid, geometry):
        self.solver, self.rig = solver, solver.rig
        self.base = numpy.array(arm_parameters)
        self.contact = contact_grid
        base_pose = arm_from_parameters(self.rig, self.base[None], dict.fromkeys(FINGERS, (0.0, 0.0, 0.0)), 0.0, 0.0)
        self.base_elbow = arm_joints(self.rig, base_pose)["L_LowerArm"][0]
        self.samples = {}
        for name in self.rig.order:
            part = name[2:]
            if name.startswith("L_") and part.startswith(HAND_PARTS + SLEEVE_PARTS):
                vertices = geometry.vertices_of(name) - self.rig.heads[name]
                if self.palm_side_only and part.startswith(HAND_PARTS):
                    vertices = vertices[vertices[:, 2] <= numpy.median(vertices[:, 2])]
                wanted = {"Hand": HAND_VERTICES, "LowerArm": SLEEVE_VERTICES, "UpperArm": SLEEVE_VERTICES}.get(part, self.segment_vertices)
                self.samples[name] = vertices[numpy.linspace(0, len(vertices) - 1, min(wanted, len(vertices))).astype(int)]

    def pose(self, population):
        fingers = population[:, PARAMETER_COUNT:PARAMETER_COUNT + FINGER_PARAMETERS]
        fold, first, second, third = population[:, -THUMB_PARAMETERS:].T
        curls = {"Thumb": (first, second, third)}
        for index, finger in enumerate(LONG_FINGERS):
            base, middle = fingers[:, 2 * index], fingers[:, 2 * index + 1]
            curls[finger] = (base, middle, middle * TIP_BEND_SHARE)
        return arm_from_parameters(self.rig, population[:, :PARAMETER_COUNT], curls, self.spread, fold)

    def surfaces(self, pose):
        joints = arm_joints(self.rig, pose)
        return {name: joints[name][:, None] + numpy.einsum("fij,vj->fvi", pose[name], local) for name, local in self.samples.items()}

    def cost(self, population):
        pose = self.pose(population)
        surfaces = self.surfaces(pose)
        elbow = arm_joints(self.rig, pose)["L_LowerArm"]
        total = (((elbow - self.base_elbow) / ELBOW_FREEDOM) ** 2).sum(axis=1)
        for name, points in surfaces.items():
            part = name[2:]
            clearance = self.contact.sample(points)
            if part != "UpperArm":
                clearance = numpy.minimum(clearance, self.solver.torso_distance(points))
            allowance = SLEEVE_ALLOWANCE if part in SLEEVE_PARTS else SKIN_ALLOWANCE
            depth = numpy.maximum(0.0, -clearance - allowance)
            total = total + (depth.max(axis=1) / PENETRATION_SCALE) ** 2 + (depth.mean(axis=1) / PENETRATION_SCALE) ** 2
            if part in SLEEVE_PARTS:
                continue
            to_sleeve = self.contact.sample(points)
            if part == "Hand":
                palm = numpy.sort(to_sleeve, axis=1)[:, :HAND_VERTICES // 3].mean(axis=1)
                total = total + 1.5 * (numpy.maximum(0.0, palm - 0.004) / 0.005) ** 2
                continue
            joint = int(part[-1])
            gap = numpy.maximum(0.0, numpy.sort(to_sleeve, axis=1)[:, :4].mean(axis=1) + SKIN_ALLOWANCE)
            weight = SEGMENT_WEIGHTS[joint] * (0.5 if part.startswith("Thumb") else 1.0)
            total = total + weight * (gap / GAP_SCALE) ** 2
        fingertips = numpy.stack([-surfaces[f"L_{finger}3"][..., 0].min(axis=1) for finger in LONG_FINGERS], axis=1)
        short = numpy.maximum(0.0, FINGERTIP_REACH - fingertips) / FINGERTIP_REACH_SCALE
        return total + (short ** 2).mean(axis=1) + self.naturalness(population, pose)

    def naturalness(self, population, pose):
        arm = population[:, :PARAMETER_COUNT]
        total = (((arm - self.base) / numpy.array(ARM_FREEDOM)) ** 2).sum(axis=1)
        total += outside(arm[:, 9], *FLEXION_LIMITS, 4.0) + outside(arm[:, 10], -18.0, 20.0, 3.0) + outside(arm[:, 8], -75.0, 75.0, 5.0)
        fingers = population[:, PARAMETER_COUNT:PARAMETER_COUNT + FINGER_PARAMETERS].reshape(-1, len(LONG_FINGERS), 2)
        total += outside(fingers[..., 0], 5.0, 75.0, 4.0).sum(axis=1) + outside(fingers[..., 1], 8.0, 80.0, 4.0).sum(axis=1)
        total += (((numpy.diff(fingers, axis=1) - NATURAL_CASCADE) / FINGER_CASCADE_DEGREES) ** 2).sum(axis=(1, 2))
        fold, first, second, third = population[:, -THUMB_PARAMETERS:].T
        total += outside(fold, 0.0, 35.0, 4.0) + outside(first, -5.0, 35.0, 4.0) + outside(second, 0.0, 40.0, 4.0) + outside(third, 0.0, 45.0, 4.0)
        direction = rotate(pose["L_Hand"], numpy.array([1.0, 0.0, 0.0]))
        return total + 4.0 * outside(direction[:, 2], 0.05, 0.6, 0.1)

    def solve(self):
        start = numpy.concatenate([self.base + START_ARM_CHANGE, START_FINGERS, START_THUMB])
        spread = numpy.concatenate([ARM_FREEDOM, [FINGER_DEVIATION] * (FINGER_PARAMETERS + THUMB_PARAMETERS)])
        return self.solver.minimize(self.cost, start, spread * START_SPREAD_SHARE)

    def solved_pose(self, solution):
        return {name: matrices[0] for name, matrices in self.pose(solution[None]).items()}

    def finger_gaps(self, solution):
        surfaces = self.surfaces(self.pose(solution[None]))
        return {
            f"{finger}{joint}": float(self.contact.sample(surfaces[f"L_{finger}{joint}"]).min())
            for finger in FINGERS for joint in FINGER_JOINTS
        }
