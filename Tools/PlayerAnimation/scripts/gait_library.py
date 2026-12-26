import dataclasses
import os

import numpy

import locomotion
from capture_source import CMU_ROLES, STYLE100_ROLES, CaptureTake
from gait_cycle import HeadingFreeTake

FORWARD = numpy.array([0.0, -1.0, 0.0])
BACKWARD = numpy.array([0.0, 1.0, 0.0])
RIGHT = numpy.array([-1.0, 0.0, 0.0])
RUN_TAKES = ("09_01", "09_02", "09_03", "09_06")


@dataclasses.dataclass(frozen=True)
class GaitSpec:
    name: str
    take: str
    cut: tuple
    direction: numpy.ndarray
    cycle_count: int
    tempo: float
    curls: dict
    arm_widening: tuple = (0.0, 0.0)
    arm_swing: locomotion.ArmSwing = None
    stride_gain: float = None
    bob_scale: float = 1.0


NEUTRAL_GAITS = (
    GaitSpec("Walk_Forward", "Neutral_FW", (327, 7445), FORWARD, 6, 1.55, locomotion.RELAXED_CURLS, (2.6, 3.0), locomotion.ArmSwing(1.6, -4.0, 17.0, 8.0), 1.6, 0.5),
    GaitSpec("Walk_Backward", "Neutral_BW", (380, 8235), BACKWARD, 6, 1.1, locomotion.RELAXED_CURLS, (2.4, 3.2), locomotion.ArmSwing(1.2, -4.0, 17.0, 5.0)),
    GaitSpec("Walk_Right", "Neutral_SW", (354, 5730), RIGHT, 6, 1.15, locomotion.RELAXED_CURLS, (0.4, 1.6), locomotion.ArmSwing(1.2, -4.0, 17.0, 4.0)),
)


def neutral_gait(rig, planter, downloads, spec):
    path = os.path.join(downloads, "100style", "Neutral", f"{spec.take}.bvh")
    take = HeadingFreeTake(CaptureTake(path, STYLE100_ROLES, *spec.cut))
    cycles = sorted(take.cycles(spec.direction), key=lambda cycle: -cycle["speed"])[:spec.cycle_count]
    return locomotion.build_gait(
        rig, planter, spec.name, cycles, spec.direction, spec.tempo, spec.curls, spec.arm_widening, spec.arm_swing,
        stride_gain=spec.stride_gain, bob_scale=spec.bob_scale,
    )


@dataclasses.dataclass(frozen=True)
class RunSpec:
    name: str
    tempo: float
    stride_gain: float
    torso_raise: float
    heel_lift: float
    arm_swing: locomotion.ArmSwing


RUNS = (
    RunSpec("Jog_Forward", 1.06, 0.84, 4.0, 0.6, locomotion.ArmSwing(0.95, -13.0, -4.0, 6.0)),
    RunSpec("Run_Forward", 1.24, 1.12, 0.0, 1.0, locomotion.ArmSwing(1.45, -13.0, -8.0, 10.0)),
)


def run_gaits(rig, planter, downloads):
    cycles = []
    for name in RUN_TAKES:
        take = CaptureTake(os.path.join(downloads, "cmu", f"{name}.bvh"), CMU_ROLES, 1, None, has_t_pose_frame=True)
        cycles.extend(HeadingFreeTake(take).cycles(FORWARD, lead_side="R"))
    return [
        locomotion.build_gait(
            rig, planter, spec.name, cycles, FORWARD, spec.tempo, locomotion.RUNNING_CURLS, (0.0, 0.0),
            arm_swing=spec.arm_swing, stride_gain=spec.stride_gain, torso_raise=spec.torso_raise, heel_lift=spec.heel_lift,
        )
        for spec in RUNS
    ]


def build_all_gaits(rig, planter, downloads):
    clips = [neutral_gait(rig, planter, downloads, spec) for spec in NEUTRAL_GAITS]
    clips.extend(run_gaits(rig, planter, downloads))
    strafe = next(clip for clip in clips if clip.name == "Walk_Right")
    clips.append(locomotion.mirrored_clip(strafe, "Walk_Left"))
    return clips
