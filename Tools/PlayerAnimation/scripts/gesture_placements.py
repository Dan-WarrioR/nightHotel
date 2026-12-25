from placed_hand import Placement

NECK_RUB = Placement(
    start=(12.0, 6.0, -0.05, -0.75, -0.45, -0.55, 0.3, 0.65, 0.0, 15.0, 0.0),
    knuckles=(-0.075, -0.012, 1.45),
    elbow=(0.13, -0.19, 1.25),
    fingers=(-0.35, 0.85, 0.05),
    palm=(0.4, 0.15, -0.85),
    curls=(22.0, 22.0),
    knuckle_scale=0.014,
    elbow_scale=0.04,
    orientation_weight=16.0,
)
MIDLINE_GAP = 0.008
VEST_MIDDLE = Placement(
    start=(4.0, 0.0, 0.45, 0.05, -0.85, -0.6, -0.6, 0.0, -5.0, 25.0, 0.0),
    knuckles=(0.096, -0.123, 1.1),
    elbow=(0.28, 0.025, 1.165),
    fingers=(-0.55, 0.05, -0.7),
    palm=(-0.15, 1.0, 0.0),
    keep_left_of=MIDLINE_GAP,
)
VEST_BOTTOM = Placement(
    start=(2.0, -1.0, 0.45, 0.1, -0.85, -0.55, -0.55, -0.4, 0.0, 25.0, 0.0),
    knuckles=(0.1, -0.12, 1.015),
    elbow=(0.28, 0.05, 1.16),
    fingers=(-0.5, 0.05, -0.8),
    palm=(-0.2, 1.0, 0.0),
    keep_left_of=MIDLINE_GAP,
)
