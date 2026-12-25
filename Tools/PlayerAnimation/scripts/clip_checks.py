import bpy
import numpy

from cuff_binding import cuff_shift

CHECKED_FRAMES = 8
TRANSITION_CHECK_STEP = 4
MAXIMUM_CUFF_SHIFT = 0.002
MAXIMUM_HAND_DEPTH = 0.006
MAXIMUM_FOREARM_DEPTH = 0.015
MAXIMUM_FOOT_DRIFT = 0.0005
MAXIMUM_STANCE_SLIP = 0.12
MAXIMUM_FLOOR_DEPTH = 0.004
MAXIMUM_SEAM_RATIO = 1.6
SEAM_FLOOR = 0.0004


def motion_problems(rig, planter, clip):
    """Loop seam, planted feet and floor contact, from the pose data alone."""
    problems = []
    points = rig.positions(clip.pose, clip.hips)
    tracked = numpy.stack([points[name] for name in ("C_Head", "L_Hand", "R_Hand", "C_Hips", "L_LowerLeg", "R_LowerLeg")], axis=1)
    if clip.loop:
        acceleration = numpy.linalg.norm(numpy.roll(tracked, -1, axis=0) - 2 * tracked + numpy.roll(tracked, 1, axis=0), axis=2).max(axis=1)
        seam, elsewhere = max(acceleration[0], acceleration[-1]), acceleration[1:-1].max()
        if seam > max(elsewhere * MAXIMUM_SEAM_RATIO, SEAM_FLOOR):
            problems.append(f"seam jerk {seam * 1000:.2f} mm against {elsewhere * 1000:.2f}")
    for side in ("L", "R"):
        tracks, ankle = planter.sole_tracks(clip.pose, clip.hips, side)
        deepest = -tracks[..., 2].min()
        if deepest > MAXIMUM_FLOOR_DEPTH:
            problems.append(f"{side} foot {deepest * 1000:.1f} mm under the floor")
        if not clip.contacts:
            drift = numpy.ptp(ankle, axis=0).max()
            if drift > MAXIMUM_FOOT_DRIFT:
                problems.append(f"{side} foot drifts {drift * 1000:.1f} mm")
            continue
        held = clip.contacts[side] & numpy.roll(clip.contacts[side], -1)
        weight = numpy.exp(-((tracks[..., 2] - tracks[..., 2].min(axis=1, keepdims=True)) / 0.004) ** 2)[..., None]
        step = ((numpy.roll(tracks, -1, axis=0) - tracks) * weight).sum(axis=1) / weight.sum(axis=1) * planter.fps
        slip = numpy.linalg.norm((step + clip.velocity)[held][:, :2], axis=1)
        if slip.mean() > MAXIMUM_STANCE_SLIP:
            problems.append(f"{side} stance slips {slip.mean():.2f} m/s")
    return problems


def surface_problems(armature, rig, geometry, cuffs, last_frame, loop):
    """Hands, forearms and cuffs against the posed character mesh."""
    worst, where = {}, {}
    count = CHECKED_FRAMES if loop else last_frame // TRANSITION_CHECK_STEP + 1
    for frame in numpy.linspace(0, last_frame, count).astype(int):
        bpy.context.scene.frame_set(int(frame))
        depsgraph = bpy.context.evaluated_depsgraph_get()
        posed = geometry.posed_points(depsgraph)[0]
        for side in ("L", "R"):
            for obstacle, distance in geometry.hand_clearances(depsgraph, side).items():
                key = f"{side} hand to {obstacle}"
                if distance < worst.get(key, 1.0):
                    worst[key], where[key] = distance, int(frame)
            key = f"{side} forearm depth"
            worst[key] = max(worst.get(key, 0.0), geometry.arm_penetration(depsgraph, side))
            key = f"{side} cuff shift"
            worst[key] = max(worst.get(key, 0.0), cuff_shift(rig, geometry.body_points, posed, armature, side, cuffs[side]))
    limits = {"depth": MAXIMUM_FOREARM_DEPTH, "shift": MAXIMUM_CUFF_SHIFT}
    problems = []
    for key, value in worst.items():
        limit = limits.get(key.split()[-1])
        failed = value > limit if limit is not None else value < -MAXIMUM_HAND_DEPTH
        if failed:
            problems.append(f"{key} {value * 1000:.1f} mm at frame {where.get(key)}")
    return problems, worst


