import numpy

from arm_solver import HAND_PARTS, PARAMETER_COUNT, ArmPoint, capsule_distance, mirror_pose, penetration
from humanoid_rig import normalize

CURLS_OVER = {
    "Index": (16.0, 18.0, 10.0),
    "Middle": (20.0, 22.0, 12.0),
    "Ring": (24.0, 24.0, 13.0),
    "Little": (27.0, 26.0, 14.0),
    "Thumb": (4.0, 8.0, 10.0),
}
CURLS_TUCKED = {
    "Index": (8.0, 10.0, 6.0),
    "Middle": (9.0, 11.0, 7.0),
    "Ring": (10.0, 12.0, 7.0),
    "Little": (12.0, 13.0, 8.0),
    "Thumb": (4.0, 6.0, 8.0),
}
FINGER_SPREAD = 2.0
THUMB_FOLD = 18.0
RESTARTS = 1
ELBOW_ACROSS = 0.185
ELBOW_HEIGHT = 1.16
MILLIMETER_WEIGHT = 4.0e6
START_OVER = (8.91, 0.02, 0.11, -0.37, -1.03, -1.17, -0.52, 0.03, -31.48, 16.75, -4.25)
START_TUCKED = (14.16, 0.52, 0.05, -0.51, -0.94, -1.15, -0.03, 0.37, -20.23, 23.43, -6.56)
SPREAD = (2.0, 1.5, 0.08, 0.08, 0.08, 0.08, 0.1, 0.08, 12.0, 8.0, 4.0)


def soft_limit(values, low, high, scale):
    return ((numpy.maximum(0.0, values - high) + numpy.maximum(0.0, low - values)) / scale) ** 2


def comfort(parameters):
    total = soft_limit(parameters[:, 0], 0.0, 18.0, 3.0) + soft_limit(parameters[:, 1], -3.0, 7.0, 2.0)
    total += soft_limit(parameters[:, 8], -75.0, 75.0, 8.0) + soft_limit(parameters[:, 9], -35.0, 40.0, 8.0)
    total += soft_limit(parameters[:, 10], -12.0, 18.0, 5.0)
    return total + (parameters[:, 8] / 90.0) ** 2 + (parameters[:, 9] / 40.0) ** 2 + (parameters[:, 10] / 25.0) ** 2


class CrossedArms:
    """Left hand rests on the right upper arm, right hand is tucked under the left upper arm."""

    def __init__(self, solver):
        self.solver = solver

    def arms(self, population):
        over = ArmPoint(self.solver, population[:, :PARAMETER_COUNT], False, CURLS_OVER, FINGER_SPREAD, THUMB_FOLD)
        tucked = ArmPoint(self.solver, population[:, PARAMETER_COUNT:], True, CURLS_TUCKED, FINGER_SPREAD, THUMB_FOLD)
        return over, tucked

    def clearances(self, over, tucked):
        torso = self.solver.torso_distance
        result = {}
        for label, arm, other in (("over", over, tucked), ("tucked", tucked, over)):
            result[label + "_forearm_torso"] = torso(arm.points(("LowerArm",)))
            result[label + "_hand_torso"] = torso(arm.points(HAND_PARTS))
            upper, lower = other.capsules()
            for part, prefixes in (("forearm", ("LowerArm",)), ("hand", HAND_PARTS)):
                points = arm.points(prefixes)
                result[f"{label}_{part}_upper"] = capsule_distance(points, *upper)
                result[f"{label}_{part}_lower"] = capsule_distance(points, *lower)
        return result

    def cost(self, population):
        over, tucked = self.arms(population)
        clear = self.clearances(over, tucked)
        total = MILLIMETER_WEIGHT * sum(penetration(values) for values in clear.values()) / 40.0
        gap = lambda values: (numpy.maximum(0.0, values.min(axis=-1)) / 0.006) ** 2
        total += 2.0 * gap(clear["over_forearm_torso"]) + 2.0 * gap(clear["tucked_forearm_lower"])
        total += 3.0 * gap(clear["over_hand_upper"]) + 2.0 * gap(clear["tucked_hand_torso"]) + gap(clear["tucked_hand_upper"])

        shoulder, elbow = tucked.joints["UpperArm"], tucked.joints["LowerArm"]
        rest_spot = shoulder + (elbow - shoulder) * 0.68
        outward = over.palm_center - rest_spot
        total += (numpy.linalg.norm(outward, axis=1) / 0.03 - 1.7).clip(0.0) ** 2 * 2.0
        toward = normalize(rest_spot - over.palm_center)
        total += 4.0 * (1.0 - (over.palm * toward).sum(axis=1)) ** 2
        total += 2.0 * (1.0 - over.fingers @ normalize(numpy.array([-0.8, 0.0, 0.55]))) ** 2

        armpit = over.joints["UpperArm"] + (over.joints["LowerArm"] - over.joints["UpperArm"]) * 0.62
        fingertip = tucked.joints["Middle3"]
        total += (numpy.abs(fingertip[:, 0] - armpit[:, 0]) / 0.03) ** 2 + (numpy.abs(fingertip[:, 2] - armpit[:, 2]) / 0.03) ** 2
        total += (numpy.maximum(0.0, armpit[:, 1] - fingertip[:, 1]) / 0.015) ** 2 * 2.0

        for arm, sign in ((over, 1.0), (tucked, -1.0)):
            joint = arm.joints["LowerArm"]
            total += ((sign * joint[:, 0] - ELBOW_ACROSS) / 0.02) ** 2 + ((joint[:, 2] - ELBOW_HEIGHT) / 0.02) ** 2
            total += (numpy.maximum(0.0, -0.13 - joint[:, 1]) / 0.02) ** 2
        rise = tucked.joints["Hand"][:, 2] - tucked.joints["LowerArm"][:, 2]
        total += ((rise - 0.05) / 0.03) ** 2
        rise = over.joints["Hand"][:, 2] - over.joints["LowerArm"][:, 2]
        total += ((rise - 0.06) / 0.03) ** 2
        return total + comfort(population[:, :PARAMETER_COUNT]) + comfort(population[:, PARAMETER_COUNT:])

    def solve(self):
        start = numpy.array(START_OVER + START_TUCKED)
        spread = numpy.array(SPREAD + SPREAD)
        candidates = [self.solver.minimize(self.cost, start, spread) for _ in range(RESTARTS)]
        return min(candidates, key=lambda candidate: candidate[1])

    def chest_pose(self, solution):
        over, tucked = self.arms(solution[None])
        pose = dict(over.pose)
        pose.update(mirror_pose(tucked.pose))
        return {name: matrices[0] for name, matrices in pose.items()}
