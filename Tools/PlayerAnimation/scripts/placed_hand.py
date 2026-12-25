import dataclasses

import numpy

from arm_solver import PARAMETER_COUNT, arm_joints
from humanoid_rig import normalize, rotate
from resting_hand import (
    FINGER_PARAMETERS,
    GAP_SCALE,
    HAND_VERTICES,
    LONG_FINGERS,
    PENETRATION_SCALE,
    SKIN_ALLOWANCE,
    SLEEVE_ALLOWANCE,
    SLEEVE_PARTS,
    THUMB_PARAMETERS,
    RestingHand,
    outside,
)

FINGER_CASCADE_DEGREES = 5.0
ARMPIT_SHARE = 0.7
GUARDED_VERTICES = 60
SEGMENT_WEIGHTS = {1: 0.5, 2: 1.0, 3: 1.6}
ALONG_HAND = numpy.array([1.0, 0.0, 0.0])
OUT_OF_PALM = numpy.array([0.0, 0.0, -1.0])


@dataclasses.dataclass(frozen=True)
class Placement:
    """A left-hand contact: where the knuckles and elbow go, how the hand points and which way the palm faces."""

    start: tuple
    knuckles: tuple
    elbow: tuple
    fingers: tuple
    palm: tuple
    curls: tuple = (12.0, 14.0)
    thumb: tuple = (10.0, 6.0, 8.0, 8.0)
    knuckle_scale: float = 0.012
    elbow_scale: float = 0.035
    orientation_weight: float = 25.0
    thumb_contact: float = 0.4
    keep_left_of: float = None
    guard_upper_arm: bool = False


class PlacedHand(RestingHand):
    """Lays the left hand on any surface according to a placement."""

    palm_side_only = False
    segment_vertices = 30

    def __init__(self, solver, placement, surface, geometry, obstacle=None):
        self.placement, self.obstacle = placement, obstacle
        super().__init__(solver, placement.start, surface, geometry)
        sleeve = geometry.vertices_of("L_UpperArm") - self.rig.heads["L_UpperArm"]
        sleeve = sleeve[sleeve[:, 0] > ARMPIT_SHARE * self.rig.arm_segments[0]]
        if placement.guard_upper_arm:
            self.samples["L_UpperArm"] = sleeve[numpy.linspace(0, len(sleeve) - 1, GUARDED_VERTICES).astype(int)]

    def cost(self, population):
        placement = self.placement
        pose = self.pose(population)
        joints = arm_joints(self.rig, pose)
        total = (((joints["L_Middle1"] - placement.knuckles) / placement.knuckle_scale) ** 2).sum(axis=1)
        total += (((joints["L_LowerArm"] - placement.elbow) / placement.elbow_scale) ** 2).sum(axis=1)
        total += placement.orientation_weight * (1.0 - rotate(pose["L_Hand"], ALONG_HAND) @ normalize(placement.fingers))
        total += placement.orientation_weight * (1.0 - rotate(pose["L_Hand"], OUT_OF_PALM) @ normalize(placement.palm))
        for name, points in self.surfaces(pose).items():
            part = name[2:]
            if part == "UpperArm" and not placement.guard_upper_arm:
                continue
            if placement.keep_left_of is not None:
                crossing = numpy.maximum(0.0, placement.keep_left_of - points[..., 0]).max(axis=1)
                total += (crossing / PENETRATION_SCALE) ** 2
            to_surface = clearance = self.contact.sample(points)
            if self.obstacle is not None:
                clearance = numpy.minimum(to_surface, self.obstacle.sample(points))
            allowance = SLEEVE_ALLOWANCE if part in SLEEVE_PARTS else SKIN_ALLOWANCE
            depth = numpy.maximum(0.0, -clearance - allowance)
            total += (depth.max(axis=1) / PENETRATION_SCALE) ** 2
            nearest = numpy.sort(to_surface, axis=1)
            if part == "Hand":
                gap = numpy.maximum(0.0, nearest[:, :HAND_VERTICES // 6].mean(axis=1) - 0.004)
                total += (gap / 0.005) ** 2
            elif part not in SLEEVE_PARTS:
                gap = numpy.maximum(0.0, nearest[:, :4].mean(axis=1) + SKIN_ALLOWANCE)
                weight = SEGMENT_WEIGHTS[int(part[-1])] * (placement.thumb_contact if part.startswith("Thumb") else 1.0)
                total += weight * (numpy.minimum(gap, 0.03) / GAP_SCALE) ** 2
        return total + self.naturalness(population, pose)

    def naturalness(self, population, pose):
        arm = population[:, :PARAMETER_COUNT]
        total = outside(arm[:, 0], -4.0, 16.0, 2.0) + outside(arm[:, 1], -3.0, 12.0, 2.0)
        total += outside(arm[:, 8], -80.0, 80.0, 5.0) + outside(arm[:, 9], -50.0, 52.0, 4.0) + outside(arm[:, 10], -16.0, 20.0, 3.0)
        total += (arm[:, 8] / 90.0) ** 2 + (arm[:, 9] / 45.0) ** 2 + (arm[:, 10] / 20.0) ** 2
        fingers = population[:, PARAMETER_COUNT:PARAMETER_COUNT + FINGER_PARAMETERS].reshape(-1, len(LONG_FINGERS), 2)
        total += outside(fingers[..., 0], -6.0, 60.0, 3.0).sum(axis=1) + outside(fingers[..., 1], 5.0, 60.0, 3.0).sum(axis=1)
        total += (((numpy.diff(fingers, axis=1) - 1.5) / FINGER_CASCADE_DEGREES) ** 2).sum(axis=(1, 2))
        fold, first, second, third = population[:, -THUMB_PARAMETERS:].T
        return total + outside(fold, -25.0, 35.0, 3.0) + outside(first, -8.0, 30.0, 3.0) + outside(second, 0.0, 35.0, 3.0) + outside(third, 0.0, 40.0, 3.0)

    def solve(self):
        start = numpy.concatenate([self.base, self.placement.curls * len(LONG_FINGERS), self.placement.thumb])
        spread = numpy.concatenate([ARM_SPREAD, [9.0] * (FINGER_PARAMETERS + THUMB_PARAMETERS)])
        return self.solver.minimize(self.cost, start, spread)


ARM_SPREAD = (3.0, 3.0, 0.15, 0.18, 0.15, 0.18, 0.18, 0.18, 30.0, 18.0, 8.0)
