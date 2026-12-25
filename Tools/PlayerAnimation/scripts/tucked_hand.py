import numpy

from arm_solver import HAND_PARTS, MIRROR, PARAMETER_COUNT, arm_from_parameters, arm_joints, capsule_distance, mirror_pose
from crossed_arms import CURLS_TUCKED, FINGER_SPREAD
from humanoid_rig import FINGERS, FINGER_JOINTS

LONG_FINGERS = tuple(finger for finger in FINGERS if finger != "Thumb")
WRIST_PARAMETERS = (8, 9, 10)
WRIST_FREEDOM = (5.0, 5.0, 5.0)
THUMB_START = (28.0, 8.0, 8.0, 8.0)
THUMB_FREEDOM = (16.0, 16.0, 14.0, 14.0)
THUMB_LIMITS = ((18.0, 55.0), (-5.0, 40.0), (0.0, 50.0), (0.0, 55.0))
FINGER_FREEDOM = 7.0
SEGMENT_VERTICES = 24
HAND_VERTICES = 80
CLEARANCE = 0.0025
SLEEVE_PRESS = 0.0015
DEPTH_SCALE = 0.001
INDEX_RADII = (0.0095, 0.0085)
LIMIT_SCALE = 0.7


class TuckedHand:
    """Clears the tucked right hand of the left sleeve, the chest and the badge without moving the right arm."""

    def __init__(self, solver, arm_parameters, obstacles, geometry):
        self.solver, self.rig = solver, solver.rig
        self.base = numpy.array(arm_parameters)
        self.obstacles = obstacles
        self.samples = {}
        for name in self.rig.order:
            if name.startswith("L_") and name[2:].startswith(HAND_PARTS):
                vertices = geometry.vertices_of(name) - self.rig.heads[name]
                wanted = HAND_VERTICES if name == "L_Hand" else SEGMENT_VERTICES
                self.samples[name] = vertices[numpy.linspace(0, len(vertices) - 1, min(wanted, len(vertices))).astype(int)]

    def pose(self, population):
        arm = numpy.tile(self.base, (len(population), 1))
        arm[:, WRIST_PARAMETERS] += population[:, :3]
        fold, first, second, third = population[:, 3:7].T
        curls = {"Thumb": (first, second, third)}
        for index, finger in enumerate(LONG_FINGERS):
            base, middle, tip = CURLS_TUCKED[finger]
            curls[finger] = (base + population[:, 7 + index], middle, tip)
        return arm_from_parameters(self.rig, arm, curls, FINGER_SPREAD, fold)

    def cost(self, population):
        pose = self.pose(population)
        joints = arm_joints(self.rig, pose)
        total = ((population[:, :3] / WRIST_FREEDOM) ** 2).sum(axis=1)
        total += ((population[:, 3:7] - THUMB_START) ** 2 / numpy.square(THUMB_FREEDOM)).sum(axis=1)
        total += ((population[:, 7:] / FINGER_FREEDOM) ** 2).sum(axis=1)
        for values, (low, high) in zip(population[:, 3:7].T, THUMB_LIMITS):
            total += ((numpy.maximum(0.0, values - high) + numpy.maximum(0.0, low - values)) / LIMIT_SCALE) ** 2
        for name, local in self.samples.items():
            points = joints[name][:, None] + numpy.einsum("fij,vj->fvi", pose[name], local)
            allowed = -CLEARANCE if "Thumb" in name else SLEEVE_PRESS
            depth = numpy.maximum(0.0, -self.obstacles.sample(points @ MIRROR) - allowed)
            total += (depth.max(axis=1) / DEPTH_SCALE) ** 2
            if name in ("L_Thumb2", "L_Thumb3"):
                for start, end in (("L_Index1", "L_Index2"), ("L_Hand", "L_Index1")):
                    overlap = numpy.maximum(0.0, -capsule_distance(points, joints[start], joints[end], INDEX_RADII))
                    total += (overlap.max(axis=1) / DEPTH_SCALE) ** 2 * 0.5
        return total

    def solve(self):
        start = numpy.concatenate([numpy.zeros(3), THUMB_START, numpy.zeros(len(LONG_FINGERS))])
        spread = numpy.concatenate([WRIST_FREEDOM, THUMB_FREEDOM, [FINGER_FREEDOM] * len(LONG_FINGERS)])
        return self.solver.minimize(self.cost, start, spread)

    def solved_pose(self, solution):
        return {name: matrices[0] for name, matrices in mirror_pose(self.pose(solution[None])).items()}

    def clearances(self, solution):
        pose = self.pose(solution[None])
        joints = arm_joints(self.rig, pose)
        return {name[2:]: float(self.obstacles.sample((joints[name][:, None] + numpy.einsum("fij,vj->fvi", pose[name], local)) @ MIRROR).min()) for name, local in self.samples.items()}
