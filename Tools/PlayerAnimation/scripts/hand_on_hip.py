import numpy

from arm_solver import PARAMETER_COUNT, arm_joints
from humanoid_rig import normalize, rotate
from resting_hand import FINGER_PARAMETERS, GAP_SCALE, HAND_VERTICES, LONG_FINGERS, PENETRATION_SCALE, SKIN_ALLOWANCE, SLEEVE_ALLOWANCE, THUMB_PARAMETERS, RestingHand, outside

START_ARM = (2.67, 2.43, 0.87, 0.24, -0.47, -0.51, -0.29, -0.6, 13.64, -24.79, -15.37)
ARM_SPREAD = (1.0, 1.0, 0.04, 0.05, 0.04, 0.05, 0.05, 0.04, 9.0, 9.0, 5.0)
DIGIT_SPREAD = 6.0
START_FINGERS = (6.21, 9.52, 11.1, 11.6, 18.55, 16.41, 27.73, 22.9)
START_THUMB = (-45.48, 38.66, 32.43, 22.12)
FINGER_SPREAD_DEGREES = 7.0
ELBOW_TARGET = numpy.array([0.35, 0.055, 1.24])
ELBOW_SCALE = numpy.array([0.02, 0.03, 0.02])
THUMB_TIP_TARGET = numpy.array([0.1, 0.06, 1.085])
THUMB_TIP_SCALE = numpy.array([0.02, 0.02, 0.03])
FINGERTIP_TARGETS = {
    "Index": numpy.array([0.085, -0.108, 1.01]),
    "Middle": numpy.array([0.095, -0.104, 0.985]),
    "Ring": numpy.array([0.108, -0.098, 0.965]),
    "Little": numpy.array([0.122, -0.085, 0.95]),
}
FINGERTIP_SCALE = 0.025
WEB_TARGET = numpy.array([0.145, -0.01, 1.075])
WEB_SCALE = 0.012
WEB_PARTS = ("Hand", "Thumb1", "Thumb2", "Thumb3", "Index1", "Index2")
WEB_VERTICES = 130
SKIN_CLEARANCE = 0.0005
FINGER_DIRECTION = normalize(numpy.array([-0.7, -0.5, -0.5]))
PALM_DIRECTION = normalize(numpy.array([-0.05, 0.75, -0.62]))
ORIENTATION_WEIGHT = 20.0
TIP_LENGTH = 0.02
SEGMENT_WEIGHTS = {1: 0.3, 2: 0.6, 3: 1.0}
FINGER_CASCADE_DEGREES = 5.0


class HandOnHip(RestingHand):
    """Left hand planted on the hip as in the reference: elbow out, four fingers over the front of the hip and the thumb wrapped around its side to the back."""

    spread = FINGER_SPREAD_DEGREES
    palm_side_only = False
    segment_vertices = 40

    def __init__(self, solver, torso, geometry):
        super().__init__(solver, START_ARM, torso, geometry)
        points, roles, weights = geometry.hand_skin("L", WEB_PARTS)
        picks = numpy.arange(0, len(points), max(1, len(points) // WEB_VERTICES))
        self.web = [(role, points[picks] - self.rig.heads[role], weights[picks, column]) for column, role in enumerate(roles)]

    def web_surface(self, pose, joints):
        """Blended skin between the palm, the thumb and the index finger, which rigid segments cannot describe."""
        return sum(
            weight[:, None] * (joints[role][:, None] + numpy.einsum("fij,vj->fvi", pose[role], local))
            for role, local, weight in self.web
        )

    def tip(self, pose, joints, finger):
        name = f"L_{finger}3"
        return joints[name] + rotate(pose[name], self.rig.rest[name][:, 1]) * TIP_LENGTH

    def cost(self, population):
        pose = self.pose(population)
        joints = arm_joints(self.rig, pose)
        total = (((joints["L_LowerArm"] - ELBOW_TARGET) / ELBOW_SCALE) ** 2).sum(axis=1)
        total += 2.0 * (((self.tip(pose, joints, "Thumb") - THUMB_TIP_TARGET) / THUMB_TIP_SCALE) ** 2).sum(axis=1)
        for finger, target in FINGERTIP_TARGETS.items():
            total += 0.5 * (((self.tip(pose, joints, finger) - target) / FINGERTIP_SCALE) ** 2).sum(axis=1)
        skin_depth = numpy.maximum(0.0, SKIN_CLEARANCE - self.contact.sample(self.web_surface(pose, joints)))
        total += (skin_depth.max(axis=1) / PENETRATION_SCALE) ** 2 + (skin_depth.mean(axis=1) / PENETRATION_SCALE) ** 2
        web = (joints["L_Index1"] + joints["L_Thumb2"]) * 0.5
        total += (((web - WEB_TARGET) / WEB_SCALE) ** 2).sum(axis=1)
        total += ORIENTATION_WEIGHT * (1.0 - rotate(pose["L_Hand"], numpy.array([1.0, 0.0, 0.0])) @ FINGER_DIRECTION)
        total += ORIENTATION_WEIGHT * (1.0 - rotate(pose["L_Hand"], numpy.array([0.0, 0.0, -1.0])) @ PALM_DIRECTION)
        for name, points in self.surfaces(pose).items():
            part = name[2:]
            if part == "UpperArm":
                continue
            clearance = self.contact.sample(points)
            allowance = SLEEVE_ALLOWANCE if part == "LowerArm" else SKIN_ALLOWANCE
            depth = numpy.maximum(0.0, -clearance - allowance)
            total += (depth.max(axis=1) / PENETRATION_SCALE) ** 2
            nearest = numpy.sort(clearance, axis=1)
            if part == "Hand":
                gap = numpy.maximum(0.0, nearest[:, :HAND_VERTICES // 8].mean(axis=1) - 0.004)
                total += 0.4 * (gap / 0.005) ** 2
            elif part != "LowerArm":
                gap = numpy.maximum(0.0, nearest[:, :4].mean(axis=1) + SKIN_ALLOWANCE)
                weight = SEGMENT_WEIGHTS[int(part[-1])]
                total += weight * (gap / GAP_SCALE) ** 2
        return total + self.naturalness(population, pose)

    def naturalness(self, population, pose):
        arm = population[:, :PARAMETER_COUNT]
        total = outside(arm[:, 0], -6.0, 10.0, 2.0) + outside(arm[:, 1], 0.0, 10.0, 2.0)
        total += outside(arm[:, 8], -80.0, 80.0, 5.0) + outside(arm[:, 9], -55.0, 50.0, 4.0) + outside(arm[:, 10], -18.0, 22.0, 3.0)
        total += (arm[:, 8] / 90.0) ** 2 + (arm[:, 9] / 45.0) ** 2 + (arm[:, 10] / 20.0) ** 2
        fingers = population[:, PARAMETER_COUNT:PARAMETER_COUNT + FINGER_PARAMETERS].reshape(-1, len(LONG_FINGERS), 2)
        total += outside(fingers[..., 0], -8.0, 45.0, 3.0).sum(axis=1) + outside(fingers[..., 1], 4.0, 50.0, 3.0).sum(axis=1)
        total += (((numpy.diff(fingers, axis=1) - 1.5) / FINGER_CASCADE_DEGREES) ** 2).sum(axis=(1, 2))
        fold, first, second, third = population[:, -THUMB_PARAMETERS:].T
        return total + outside(fold, -48.0, 10.0, 3.0) + outside(first, -10.0, 38.0, 3.0) + outside(second, 0.0, 40.0, 3.0) + outside(third, 0.0, 45.0, 3.0)

    def solve(self):
        start = numpy.concatenate([START_ARM, START_FINGERS, START_THUMB])
        spread = numpy.concatenate([ARM_SPREAD, [DIGIT_SPREAD] * (FINGER_PARAMETERS + THUMB_PARAMETERS)])
        return self.solver.minimize(self.cost, start, spread)
