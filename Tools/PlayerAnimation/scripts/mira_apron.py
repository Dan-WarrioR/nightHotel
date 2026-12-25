"""Mira tidies her apron: both palms smooth it down twice, then she straightens up, pleased, and folds her hands again."""
import dataclasses

import numpy

from arm_motion import ArmKey
from gesture_idles import GestureBuilder, Station, window
from humanoid_rig import euler_rotation
from locomotion import Clip
from placed_hand import Placement

SECONDS = 5.4
MIDLINE_GAP = 0.008
CLOTH_OFFSET = (0.0, -0.002, 0.0)
APRON_TOP = Placement(
    start=(8.0, 2.0, 0.45, -0.1, -0.88, -0.45, -0.5, -0.72, 5.0, 12.0, 0.0),
    knuckles=(0.078, -0.158, 0.935),
    elbow=(0.225, -0.01, 1.09),
    fingers=(-0.3, -0.12, -0.94),
    palm=(-0.12, 0.98, -0.1),
    curls=(8.0, 10.0),
    knuckle_scale=0.006,
    elbow_scale=0.05,
    keep_left_of=MIDLINE_GAP,
    guard_upper_arm=True,
)
APRON_LOW = dataclasses.replace(APRON_TOP, knuckles=(0.08, -0.165, 0.862), elbow=(0.2, -0.02, 1.07), fingers=(-0.2, -0.14, -0.97))
APRON_TOP_WIDE = dataclasses.replace(APRON_TOP, knuckles=(0.098, -0.148, 0.932), fingers=(-0.2, -0.12, -0.97))
APRON_LOW_WIDE = dataclasses.replace(APRON_LOW, knuckles=(0.108, -0.155, 0.862), fingers=(-0.1, -0.14, -0.98))
APRON_PLACEMENTS = {"top": APRON_TOP, "low": APRON_LOW, "top_wide": APRON_TOP_WIDE, "low_wide": APRON_LOW_WIDE}

LEAVE = {"L": 0.1, "R": 0.22}
FIRST_TOUCH, FIRST_STROKE, LIFT, SECOND_STROKE = 1.0, 0.65, 0.5, 0.7
LET_GO = {"R": 3.05, "L": 3.25}
RETURN = {"R": 0.95, "L": 1.0}
APART_BOW = {"L": (0.03, -0.06, 0.02), "R": (0.03, -0.03, 0.0)}
LIFT_BOW = (0.0, -0.035, 0.0)
FOLD_BOW = {"L": (0.0, -0.07, 0.03), "R": (0.0, -0.02, 0.0)}
LOOK_DOWN, LEAN, PLEASED_TILT, PLEASED_LIFT, PLEASED_TWIST = 24.0, 8.0, 7.0, 4.0, 4.0


def build_apron_adjust(rig, idle, placed, name, fps):
    builder = GestureBuilder(rig, idle, fps)
    time, pose, hips = builder.body(SECONDS)
    stroked = FIRST_TOUCH + FIRST_STROKE
    lifted = stroked + LIFT
    finished = lifted + SECOND_STROKE
    looking = window(time, 0.15, 0.8, finished - 1.0, 0.9)
    pleased = window(time, finished + 0.35, 0.7, 0.5, 0.75)
    builder.lean_chest(pose, LEAN * looking - PLEASED_LIFT * pleased, 0.0, PLEASED_TWIST * pleased)
    for bone, share in (("C_Neck", 0.5), ("C_Head", 1.0)):
        pose[bone] = pose[bone] @ euler_rotation(share * (LOOK_DOWN * looking - PLEASED_LIFT * pleased), share * PLEASED_TILT * pleased, 0.0 * time)
    keys = {label: ArmKey(rig, arm) for label, arm in placed.items()}
    for side in ("L", "R"):
        folded = builder.hanging_key(side)
        stations = [
            Station(0.0, LEAVE[side], folded),
            Station(FIRST_TOUCH, FIRST_TOUCH, keys["top"], APART_BOW[side], True),
            Station(stroked, stroked, keys["low"], touches=True),
            Station(lifted, lifted, keys["top_wide"], LIFT_BOW, True),
            Station(finished, LET_GO[side], keys["low_wide"], touches=True),
            Station(LET_GO[side] + RETURN[side], SECONDS, folded, FOLD_BOW[side]),
        ]
        on_apron = window(time, LEAVE[side], 0.8, LET_GO[side] - LEAVE[side] - 0.8, RETURN[side])
        builder.animate_arm(pose, hips, time, side, stations, on_apron[:, None] * numpy.array(CLOTH_OFFSET), waist_share=on_apron)
    return Clip(name, pose, hips, False)
