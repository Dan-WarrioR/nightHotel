import json

import numpy

from gait_cycle import resample, smooth
from humanoid_rig import normalize

SMOOTHING_FRAMES = 3.5
LOOP_START_FRAME = 21
LOOP_END_FRAME = 207


class ReferencePerformance:
    """Body curves measured on the tracked reference video, scaled by the performer's leg length."""

    def __init__(self, path):
        with open(path, "r", encoding="utf-8") as handle:
            tracked = json.load(handle)
        self.fps = tracked["fps"]
        self.names = {name: index for index, name in enumerate(tracked["names"])}
        self.image = numpy.array(tracked["image"]) * numpy.array([1.0, -1.0])
        world = numpy.array(tracked["world"])
        self.world = numpy.stack([world[..., 0], world[..., 2], -world[..., 1]], axis=-1)
        ankles = self.middle(self.image, "ANKLE")
        hips = self.middle(self.image, "HIP")
        leg = numpy.median(numpy.linalg.norm(self.image[:, self.names["LEFT_HIP"]] - self.image[:, self.names["LEFT_ANKLE"]], axis=1))
        spread = self.image[:, self.names["LEFT_ANKLE"], 0] - self.image[:, self.names["RIGHT_ANKLE"], 0]
        self.stance_half_width = float(numpy.median(spread) / leg * 0.5)
        head_across, head_forward = self._head_axes()
        head_yaw = numpy.degrees(numpy.arctan2(head_forward[:, 0], -head_forward[:, 1]))
        head_pitch = numpy.degrees(numpy.arcsin(-head_forward[:, 2]))
        self.curves = {
            "sway": (hips - ankles)[:, 0] / leg,
            "pelvis_roll": self.image_tilt("HIP"),
            "chest_roll": self.image_tilt("SHOULDER"),
            "head_roll": self.image_tilt("EAR"),
            "pelvis_yaw": self.world_yaw("HIP"),
            "chest_yaw": self.world_yaw("SHOULDER"),
            "head_yaw": head_yaw,
            "head_pitch": head_pitch,
        }

    def middle(self, source, joint):
        return (source[:, self.names["LEFT_" + joint]] + source[:, self.names["RIGHT_" + joint]]) * 0.5

    def across(self, source, joint):
        return source[:, self.names["LEFT_" + joint]] - source[:, self.names["RIGHT_" + joint]]

    def image_tilt(self, joint):
        across = self.across(self.image, joint)
        return numpy.degrees(numpy.arctan2(across[:, 1], across[:, 0]))

    def world_yaw(self, joint):
        across = self.across(self.world, joint)
        return numpy.degrees(numpy.arctan2(across[:, 1], across[:, 0]))

    def _head_axes(self):
        across = normalize(self.across(self.world, "EAR"))
        up = self.middle(self.world, "EYE") - (self.world[:, self.names["MOUTH_LEFT"]] + self.world[:, self.names["MOUTH_RIGHT"]]) * 0.5
        up = normalize(up - across * (up * across).sum(axis=1, keepdims=True))
        return across, numpy.cross(across, up)

    def looped(self, name, sample_count):
        curve = smooth(self.curves[name], SMOOTHING_FRAMES)[LOOP_START_FRAME:LOOP_END_FRAME + 1]
        ramp = numpy.linspace(-0.5, 0.5, len(curve))
        curve = curve - ramp * (curve[-1] - curve[0])
        sampled = resample(curve, numpy.arange(sample_count) * (len(curve) - 1) / sample_count)
        return smooth(sampled, 2.0, periodic=True)

    @property
    def loop_seconds(self):
        return (LOOP_END_FRAME - LOOP_START_FRAME) / self.fps
