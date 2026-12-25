"""Idles of the story characters, posed by who they are: cheerful Mira and tired, reserved Yuki."""
import dataclasses

import numpy

from arm_motion import ArmKey, reach_left_arm
from arm_solver import MIRROR, ArmSolver, arm_joints, mirror_pose
from gait_cycle import nearest_rotation
from humanoid_rig import blend_rotations, euler_rotation, rotate
from locomotion import Clip
from mira_apron import APRON_PLACEMENTS
from placed_hand import PlacedHand, Placement
from reference_idle import BodyStyle, reference_body

WAIST_BLEND = 0.5
MAXIMUM_REACH = 0.99


class MirroredSurface:
    """Lets the left-hand solver touch a surface that lies on the other side of the body."""

    def __init__(self, *grids):
        self.grids = grids

    def sample(self, points):
        return numpy.minimum.reduce([grid.sample(points @ MIRROR) for grid in self.grids])


@dataclasses.dataclass(frozen=True)
class Accent:
    """Small personal motion on top of the measured weight shift; cycles are whole numbers per loop."""

    twist_degrees: float = 0.0
    twist_cycles: int = 1
    bounce_meters: float = 0.0
    bounce_cycles: int = 2
    nod_degrees: float = 0.0


MIRA_STYLE = BodyStyle(
    seconds=10.4, sway=0.5, torso=0.28, head=0.26, gaze_pitch=-1.0, pelvis_pitch=-2.0, chest_pitch=2.0, breaths=3,
    stance=0.52, leg_reach=0.9992, height_softness=0.0008, hip_rise=0.6, toe_out=(5.0, 3.0), foot_forward=(0.0, 0.015),
)
MIRA_ACCENT = Accent(twist_degrees=2.2, twist_cycles=1, bounce_meters=0.003, bounce_cycles=3, nod_degrees=1.2)
MIRA_LOWER_HAND = Placement(
    start=(9.0, 4.0, 0.32, -0.2, -0.95, -0.55, -0.45, -0.75, 10.0, 10.0, 0.0),
    knuckles=(0.012, -0.172, 0.915),
    elbow=(0.2, -0.01, 1.085),
    fingers=(-0.62, -0.05, -0.75),
    palm=(-0.1, 0.97, -0.1),
    curls=(14.0, 16.0),
    elbow_scale=0.04,
    guard_upper_arm=True,
)
MIRA_UPPER_HAND = dataclasses.replace(MIRA_LOWER_HAND, knuckles=(-0.012, -0.203, 0.925), curls=(20.0, 22.0), knuckle_scale=0.008, thumb_contact=0.2)

YUKI_STYLE = BodyStyle(
    seconds=14.0, sway=0.22, torso=0.2, head=0.2, gaze_pitch=7.0, pelvis_pitch=-3.0, chest_pitch=6.0, breaths=4,
    stance=0.5, leg_reach=0.9992, height_softness=0.0008, hip_rise=0.8, toe_out=(3.0, 7.0), foot_forward=(0.03, 0.0),
)
YUKI_ACCENT = Accent(nod_degrees=1.0)
YUKI_HANGING_ARMS = {
    "L": (3.0, 0.0, 0.3, 0.1, -1.0, 0.31, -0.3, -1.0, 26.0, 9.0, 2.0),
    "R": (5.0, 0.5, 0.28, 0.09, -1.0, 0.26, -0.38, -1.0, 30.0, 12.0, 3.0),
}


def solve(rig, geometry, placement, surface, seed, obstacle=None):
    hand = PlacedHand(ArmSolver(rig, geometry, None, seed), placement, surface, geometry, obstacle)
    solution, cost = hand.solve()
    joints = arm_joints(rig, hand.pose(solution[None]))
    gaps = {name: round(value * 1000) for name, value in hand.finger_gaps(solution).items() if name.endswith("3")}
    reach = numpy.linalg.norm(joints["L_Hand"][0] - joints["L_UpperArm"][0]) / sum(rig.arm_segments)
    bend = numpy.degrees(numpy.arccos(numpy.clip((sum(length ** 2 for length in rig.arm_segments) - (reach * sum(rig.arm_segments)) ** 2) / (2.0 * rig.arm_segments[0] * rig.arm_segments[1]), -1.0, 1.0)))
    print(f"PLACED with cost {cost:.1f}, elbow bend {180.0 - bend:.0f}, wrist bend {solution[9]:.0f}, knuckles {joints['L_Middle1'][0].round(3)} wanted {numpy.round(placement.knuckles, 3)}, elbow {joints['L_LowerArm'][0].round(3)}, reach {reach:.2f}, fingertip gaps mm {gaps}")
    return hand.solved_pose(solution)


def solve_apron(rig, geometry, stage):
    """Left palm at every station of the apron gesture; the right one mirrors it."""
    front = stage.clothes((-0.02, -0.27, 0.74), (0.27, 0.1, 1.16), ("Skirt", "Apron", "Vest", "VestPanels"), margin=0.0)
    return {label: solve(rig, geometry, placement, front, 1) for label, placement in APRON_PLACEMENTS.items()}


def mira_arms(rig, geometry, stage):
    """Hands folded low in front of the apron, the left one over the right."""
    front = stage.clothes((-0.26, -0.27, 0.78), (0.26, 0.1, 1.16), ("Skirt", "Apron", "Vest", "VestPanels"))
    lower = mirror_pose(solve(rig, geometry, MIRA_LOWER_HAND, MirroredSurface(front), 1))
    right = stage.arm(lower, "R", (-0.14, -0.26, 0.8), (0.1, -0.08, 1.03))
    upper = solve(rig, geometry, MIRA_UPPER_HAND, right, 2, front)
    return {**lower, **upper}


def add_accent(pose, hips, accent):
    count = len(hips)
    phase = 2.0 * numpy.pi * numpy.arange(count) / count
    twist = accent.twist_degrees * numpy.sin(phase * accent.twist_cycles)
    for name, share in (("C_Hips", 1.0), ("C_Spine", 0.8), ("C_Chest", 0.5), ("C_UpperChest", 0.3)):
        pose[name] = euler_rotation(0.0, 0.0, twist * share) @ pose[name]
    nod = accent.nod_degrees * numpy.sin(phase * accent.bounce_cycles)
    for name, share in (("C_Neck", 0.5), ("C_Head", 1.0)):
        pose[name] = pose[name] @ euler_rotation(nod * share, 0.0, 0.0)
    return accent.bounce_meters * 0.5 * (1.0 - numpy.cos(phase * accent.bounce_cycles))


class Carrier:
    """The moving frame of joined hands: partly the shoulders, partly the waist. Points are given in the rest pose."""

    def __init__(self, rig, pose, hips, waist_share):
        joints = rig.positions(pose, hips)
        chest = pose["C_UpperChest"]
        waist = blend_rotations(pose["C_Hips"], pose["C_Spine"], numpy.full(len(hips), WAIST_BLEND))
        waist_origin = (joints["C_Hips"] + joints["C_Spine"]) * 0.5
        waist_rest = (rig.heads["C_Hips"] + rig.heads["C_Spine"]) * 0.5
        self.rotation = blend_rotations(chest, waist, numpy.full(len(hips), waist_share))
        self.linear = chest + waist_share * (waist - chest)
        on_chest = joints["C_UpperChest"] - rotate(chest, rig.heads["C_UpperChest"])
        on_waist = waist_origin - rotate(waist, waist_rest)
        self.shift = on_chest + waist_share * (on_waist - on_chest)

    def carry(self, point):
        return self.shift + rotate(self.linear, point)

    def to_rest(self, points, frame):
        return (points - self.shift[frame]) @ numpy.linalg.inv(self.linear[frame]).T


def carry_arms(rig, pose, hips, shoulder_rise, arms, waist_share):
    """Keeps both hands together while they follow partly the shoulders and partly the waist."""
    joints = rig.positions(pose, hips)
    chest = pose["C_UpperChest"]
    carrier = Carrier(rig, pose, hips, waist_share)
    for side, sign in (("L", 1.0), ("R", -1.0)):
        flip = MIRROR if side == "R" else numpy.eye(3)
        own = {name: matrix for name, matrix in arms.items() if name.startswith(side)}
        key = ArmKey(rig, own if side == "L" else mirror_pose(own))
        raised = euler_rotation(0.0, sign * shoulder_rise, 0.0)
        shoulder = chest @ raised @ (flip @ key.pose["L_Shoulder"] @ flip)
        clavicle = joints["C_UpperChest"] + rotate(chest, rig.offset("C_UpperChest", f"{side}_Shoulder"))
        root = clavicle + rotate(shoulder, rig.offset(f"{side}_Shoulder", f"{side}_UpperArm"))
        hand = carrier.rotation @ (flip @ key.pose["L_Hand"] @ flip)
        wanted = carrier.carry(key.wrist @ flip)
        longest = numpy.linalg.norm(wanted - root, axis=1).max() / sum(rig.arm_segments)
        assert longest < MAXIMUM_REACH, f"{side} hand is out of reach: {longest:.3f} of the arm length"
        solved = reach_left_arm(rig, flip @ shoulder @ flip, root @ flip, carrier.carry(key.wrist @ flip) @ flip, flip @ hand @ flip, carrier.carry(key.elbow @ flip) @ flip)
        for name, relative in key.fingers.items():
            solved[name] = solved[rig.parents[name]] @ relative
        pose.update(solved if side == "L" else mirror_pose(solved))


def replant(rig, pose, hips, ankles, dip):
    hips[:, 2] -= dip
    for side, ankle in ankles.items():
        missing = rig.solve_leg(pose, hips, side, ankle).max()
        assert missing < 1e-4, f"{side} foot cannot reach the floor by {missing:.4f} m"


def build_npc_body(rig, performance, style, accent, fps):
    pose, hips, shoulder_rise = reference_body(rig, performance, fps, style)
    planted = rig.positions(pose, hips)
    ankles = {side: planted[f"{side}_Foot"].copy() for side in ("L", "R")}
    dip = add_accent(pose, hips, accent)
    replant(rig, pose, hips, ankles, dip + 0.002)
    return pose, hips, shoulder_rise


def finish_npc_idle(rig, name, body, arms, waist_share):
    pose, hips, shoulder_rise = body
    pose = dict(pose)
    carry_arms(rig, pose, hips, shoulder_rise, arms, waist_share)
    return Clip(name, {bone: nearest_rotation(matrices) for bone, matrices in pose.items()}, hips, True)


@dataclasses.dataclass(frozen=True)
class StoryCharacter:
    meshes: tuple
    clip: str
    style: BodyStyle
    accent: Accent
    arms: object
    waist_share: float
    touching: tuple
    hanging: dict = None
    sleeve_depth: float = 0.008


CHARACTERS = {
    "Mira": StoryCharacter(
        ("Body", "Shirt", "Vest", "VestPanels", "Skirt", "Apron", "Cuffs"), "Mira_Idle_Cheerful", MIRA_STYLE, MIRA_ACCENT, mira_arms, 0.85, (("L", "other arm"),),
    ),
    "Yuki": StoryCharacter(
        ("Body", "Cardigan", "Shirt", "DressDetails", "CardiganButtons"), "Yuki_Idle_Reserved", YUKI_STYLE, YUKI_ACCENT, None, 0.0, (), YUKI_HANGING_ARMS, 0.02,
    ),
}
