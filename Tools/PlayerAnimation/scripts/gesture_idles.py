"""First-person idle and one-shot gestures sharing one start pose, with the head held still for the player camera."""
import dataclasses

import numpy

from arm_motion import ArmKey, left_side, minimum_jerk, reach_left_arm
from arm_solver import MIRROR, ArmSolver, mirror_pose
from gait_cycle import nearest_rotation, resample, smooth
from gesture_placements import NECK_RUB, VEST_BOTTOM, VEST_MIDDLE
from humanoid_rig import blend_rotations, euler_rotation, rotate
from locomotion import Clip
from placed_hand import PlacedHand
from reference_switches import WAIST_SPINE_SHARE

BODY_DRIFT_FRAMES = 36.0
ROTATION_SMOOTHING_FRAMES = 2.0
HANGING_FOLLOW = 0.4
BOW_PEAK_SCALE = 6.75
BOW_BALANCE = 0.65
SKIN_OFFSET = 0.002
NECK_SEED, VEST_SEED = 2, 1

STEADY_SECONDS = 8.0
STEADY_DRIFT_FRAMES = 16.0
STEADY_BREATHS = 2
STEADY_CHEST_DEGREES = 1.3
STEADY_SHOULDER_DEGREES = 1.1

NECK_SECONDS = 5.4
NECK_REACH, NECK_HOLD, NECK_RETURN = 1.0, 2.0, 1.0
NECK_STROKES = 3
NECK_BOW = (0.05, -0.15, 0.0)
NECK_STROKE_METERS = 0.013
NECK_SQUEEZE_DEGREES = 4.0
SHOULDER_ROLL_START, SHOULDER_ROLL_SECONDS = 3.75, 1.45
SHOULDER_ROLL_RAISE_DEGREES, SHOULDER_ROLL_FORWARD_DEGREES = 4.5, 5.0

VEST_SECONDS = 3.9
VEST_REACH, VEST_SLIDE, VEST_TUG, VEST_RETURN = 0.85, 0.75, 0.5, 1.05
VEST_TUG_METERS = 0.012
VEST_CHEST_LIFT_DEGREES = 2.5


@dataclasses.dataclass
class Station:
    """An arm pose reached at a given time and left after a dwell; bow curves the way there, over its whole length and more near the contact."""

    arrive: float
    leave: float
    key: ArmKey
    bow: tuple = (0.0, 0.0, 0.0)
    touches: bool = False


def window(time, start, rise, hold, fall):
    return minimum_jerk((time - start) / rise) * (1.0 - minimum_jerk((time - start - rise - hold) / fall))


def solve_placements(rig, geometry):
    neck = geometry.neck_distance_grid()
    front = geometry.chest_front_grid()
    solved = {}
    for name, placement, surface, seed in (
        ("neck", NECK_RUB, neck, NECK_SEED),
        ("vest_middle", VEST_MIDDLE, front, VEST_SEED),
        ("vest_bottom", VEST_BOTTOM, front, VEST_SEED),
    ):
        hand = PlacedHand(ArmSolver(rig, geometry, None, seed), placement, surface, geometry)
        solution, cost = hand.solve()
        print(f"PLACED {name} with cost {cost:.1f}")
        solved[name] = hand.solved_pose(solution)
    return solved


class GestureBuilder:
    def __init__(self, rig, relaxed, fps):
        self.rig, self.relaxed, self.fps = rig, relaxed, fps
        self.start = {name: matrices[0] for name, matrices in relaxed.pose.items()}

    def body(self, seconds, drift=BODY_DRIFT_FRAMES):
        """The relaxed idle played forward and back along itself, so feet stay planted and both ends match."""
        count = int(round(seconds * self.fps)) + 1
        time = numpy.arange(count) / self.fps
        position = drift * numpy.sin(numpy.pi * time / time[-1]) ** 2
        pose = {name: nearest_rotation(resample(matrices, position)) for name, matrices in self.relaxed.pose.items()}
        for name in ("C_Neck", "C_Head"):
            pose[name] = numpy.tile(self.start[name], (count, 1, 1))
        return time, pose, resample(self.relaxed.hips, position)

    def hanging_key(self, side):
        chest = self.start["C_UpperChest"]
        relative = {name: chest.T @ matrix for name, matrix in self.start.items() if name.startswith(side) and "Leg" not in name and "Foot" not in name and "Toe" not in name}
        return ArmKey(self.rig, left_side(relative, side))

    def lean_chest(self, pose, pitch, roll=0.0, yaw=0.0):
        """Adds a chest motion that grows up the spine; the neck and head stay where they were."""
        for name, share in (("C_Spine", 0.4), ("C_Chest", 0.75), ("C_UpperChest", 1.0)):
            pose[name] = euler_rotation(pitch * share, roll * share, yaw * share) @ pose[name]

    def swing_free_arm(self, pose, side):
        """Keeps an idle arm hanging, following only part of the extra chest motion."""
        chest = self.start["C_UpperChest"]
        change = pose["C_UpperChest"] @ chest.T
        follow = blend_rotations(numpy.broadcast_to(numpy.eye(3), change.shape), change, numpy.full(len(change), HANGING_FOLLOW))
        for name, matrix in self.start.items():
            if name.startswith(side) and "Leg" not in name and "Foot" not in name and "Toe" not in name:
                pose[name] = (change if name.endswith("Shoulder") else follow) @ matrix

    def animate_arm(self, pose, hips, time, side, stations, slide=None, curl=None, waist_share=None):
        """Carries one arm through its stations relative to the chest, or to the waist where waist_share is one."""
        flip = MIRROR if side == "R" else numpy.eye(3)
        count = len(time)
        wrist, elbow = numpy.empty((count, 3)), numpy.empty((count, 3))
        parts = {name: numpy.empty((count, 3, 3)) for name in ("shoulder", "hand", *stations[0].key.fingers)}
        segment = numpy.clip(numpy.searchsorted([station.leave for station in stations], time, side="right") - 1, 0, len(stations) - 2)
        for index, (first, second) in enumerate(zip(stations[:-1], stations[1:])):
            inside = segment == index
            share = minimum_jerk((time[inside] - first.leave) / (second.arrive - first.leave))
            near = share if second.touches else 1.0 - share
            arch = 4.0 * share * (1.0 - share) + BOW_PEAK_SCALE * near ** 2 * (1.0 - near)
            arc = (BOW_BALANCE * arch)[:, None] * numpy.array(second.bow)
            wrist[inside] = first.key.wrist + (second.key.wrist - first.key.wrist) * share[:, None] + arc
            elbow[inside] = first.key.elbow + (second.key.elbow - first.key.elbow) * share[:, None] + arc * 0.5
            pairs = {"shoulder": (first.key.pose["L_Shoulder"], second.key.pose["L_Shoulder"]), "hand": (first.key.pose["L_Hand"], second.key.pose["L_Hand"])}
            pairs.update({name: (first.key.fingers[name], second.key.fingers[name]) for name in first.key.fingers})
            for name, (before, after) in pairs.items():
                shape = (int(inside.sum()), 3, 3)
                parts[name][inside] = blend_rotations(numpy.broadcast_to(before, shape), numpy.broadcast_to(after, shape), share)
        assert numpy.isfinite(wrist).all() and numpy.abs(wrist).max() < 3.0, "Some frames were not covered by the stations"
        if slide is not None:
            wrist, elbow = wrist + slide, elbow + slide * 0.5
        if curl is not None:
            for name in parts:
                if name.startswith("L_") and not name.startswith("L_Thumb"):
                    parts[name] = parts[name] @ self._finger_bend(name, curl)
        chest = flip @ pose["C_UpperChest"] @ flip
        origin = self.rig.positions(pose, hips)["C_UpperChest"] @ flip
        to_world = lambda points: origin + rotate(chest, points - self.rig.heads["C_UpperChest"])
        reached, hand = to_world(wrist), chest @ parts["hand"]
        if waist_share is not None:
            mirrored = {name: flip @ pose[name] @ flip for name in ("C_Hips", "C_Spine")}
            waist = blend_rotations(mirrored["C_Hips"], mirrored["C_Spine"], numpy.full(count, WAIST_SPINE_SHARE))
            on_waist = 0.0
            for name, share in (("C_Hips", 1.0 - WAIST_SPINE_SHARE), ("C_Spine", WAIST_SPINE_SHARE)):
                joint = self.rig.positions(pose, hips)[name] @ flip
                on_waist = on_waist + share * (joint + rotate(mirrored[name], wrist - self.rig.heads[name]))
            reached = reached + waist_share[:, None] * (on_waist - reached)
            hand = blend_rotations(hand, waist @ parts["hand"], waist_share)
        shoulder = chest @ parts["shoulder"]
        root = to_world(numpy.broadcast_to(self.rig.heads["L_Shoulder"], (count, 3))) + rotate(shoulder, self.rig.offset("L_Shoulder", "L_UpperArm"))
        solved = reach_left_arm(self.rig, shoulder, root, reached, hand, to_world(elbow))
        for name in stations[0].key.fingers:
            solved[name] = solved[self.rig.parents[name]] @ parts[name]
        solved = {name: nearest_rotation(smooth(matrices, ROTATION_SMOOTHING_FRAMES)) for name, matrices in solved.items()}
        pose.update(solved if side == "L" else mirror_pose(solved))

    @staticmethod
    def _finger_bend(name, degrees):
        return euler_rotation(0.0, -degrees * (0.6 if name.endswith("1") else 0.4), 0.0)

    def roll_shoulders(self, pose, time):
        """Both shoulders circle once: up, back and down."""
        turn = numpy.clip((time - SHOULDER_ROLL_START) / SHOULDER_ROLL_SECONDS, 0.0, 1.0)
        angle = 2.0 * numpy.pi * minimum_jerk(turn)
        raised = SHOULDER_ROLL_RAISE_DEGREES * (1.0 - numpy.cos(angle))
        forward = SHOULDER_ROLL_FORWARD_DEGREES * numpy.sin(angle)
        for side, sign in (("L", 1.0), ("R", -1.0)):
            pose[f"{side}_Shoulder"] = pose["C_UpperChest"] @ euler_rotation(0.0, sign * raised, -sign * forward) @ numpy.swapaxes(pose["C_UpperChest"], -1, -2) @ pose[f"{side}_Shoulder"]
        return raised / (2.0 * SHOULDER_ROLL_RAISE_DEGREES)

    def steady_idle(self):
        """The looping first-person idle: breathing and trailing arms with an almost motionless head."""
        time, pose, hips = self.body(STEADY_SECONDS, STEADY_DRIFT_FRAMES)
        breath = numpy.sin(2.0 * numpy.pi * STEADY_BREATHS * time / time[-1])
        self.lean_chest(pose, -STEADY_CHEST_DEGREES * breath)
        for side, sign in (("L", 1.0), ("R", -1.0)):
            self.swing_free_arm(pose, side)
            lift = euler_rotation(0.0, sign * STEADY_SHOULDER_DEGREES * breath, 0.0)
            pose[f"{side}_Shoulder"] = pose["C_UpperChest"] @ lift @ numpy.swapaxes(pose["C_UpperChest"], -1, -2) @ pose[f"{side}_Shoulder"]
        return Clip("Idle_Steady", {name: matrices[:-1] for name, matrices in pose.items()}, hips[:-1], True)

    def neck_rub(self, neck):
        time, pose, hips = self.body(NECK_SECONDS)
        busy = window(time, 0.15, NECK_REACH, NECK_HOLD - 0.2, NECK_RETURN)
        opening = minimum_jerk((time - SHOULDER_ROLL_START) / 0.7) * (1.0 - minimum_jerk((time - SHOULDER_ROLL_START - 0.75) / 0.75))
        self.lean_chest(pose, 2.0 * busy - 2.5 * opening, -1.5 * busy, 5.0 * busy)
        self.swing_free_arm(pose, "L")
        rest, contact = self.hanging_key("R"), ArmKey(self.rig, neck)
        reached = 0.1 + NECK_REACH
        stations = [
            Station(0.0, 0.1, rest),
            Station(reached, reached + NECK_HOLD, contact, NECK_BOW, True),
            Station(reached + NECK_HOLD + NECK_RETURN, NECK_SECONDS, rest, NECK_BOW),
        ]
        rub = numpy.clip((time - reached) / NECK_HOLD, 0.0, 1.0)
        envelope = numpy.sin(numpy.pi * rub) ** 0.5 * (rub > 0.0) * (rub < 1.0)
        stroke = 0.5 * (1.0 - numpy.cos(2.0 * numpy.pi * NECK_STROKES * rub)) * envelope
        along = contact.pose["L_Hand"][:, 0]
        self.animate_arm(pose, hips, time, "R", stations, smooth(stroke, 2.0)[:, None] * along * NECK_STROKE_METERS + contact.pose["L_Hand"][:, 2] * SKIN_OFFSET * busy[:, None], smooth(stroke, 2.0) * NECK_SQUEEZE_DEGREES)
        self.roll_shoulders(pose, time)
        return Clip("Idle_NeckRub", pose, hips, False)

    def vest_adjust(self, middle, bottom):
        time, pose, hips = self.body(VEST_SECONDS)
        reached = 0.1 + VEST_REACH
        slid = reached + VEST_SLIDE
        tugged = slid + VEST_TUG
        lift = window(time, slid - 0.35, 0.45, 0.25, 0.8)
        self.lean_chest(pose, 2.0 * window(time, 0.2, 0.8, 0.5, 0.7) - VEST_CHEST_LIFT_DEGREES * lift)
        on_vest = window(time, 0.25, VEST_REACH - 0.25, tugged - reached + 0.1, 0.7)
        tug = numpy.sin(numpy.pi * numpy.clip((time - slid) / VEST_TUG, 0.0, 1.0)) ** 2
        for side in ("L", "R"):
            rest = self.hanging_key(side)
            stations = [
                Station(0.0, 0.1, rest),
                Station(reached, reached, ArmKey(self.rig, middle), (0.03, -0.05, 0.02), True),
                Station(slid, tugged, ArmKey(self.rig, bottom), touches=True),
                Station(tugged + VEST_RETURN, VEST_SECONDS, rest, (0.05, -0.05, 0.0)),
            ]
            self.animate_arm(pose, hips, time, side, stations, tug[:, None] * numpy.array([0.0, 0.0, -VEST_TUG_METERS]), waist_share=on_vest)
        return Clip("Idle_VestAdjust", pose, hips, False)


def build_gesture_idles(rig, geometry, relaxed, fps):
    placed = solve_placements(rig, geometry)
    builder = GestureBuilder(rig, relaxed, fps)
    clips = [builder.steady_idle(), builder.neck_rub(placed["neck"]), builder.vest_adjust(placed["vest_middle"], placed["vest_bottom"])]
    for clip in clips:
        for name, matrices in clip.pose.items():
            for end in (0,) if clip.loop else (0, -1):
                assert numpy.allclose(matrices[end], relaxed.pose[name][0], atol=0.02), f"{clip.name} does not meet the relaxed idle at {name}"
    return clips
