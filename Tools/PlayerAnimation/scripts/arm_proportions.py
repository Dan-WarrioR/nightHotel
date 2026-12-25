import bpy
import numpy

from humanoid_rig import BONE_PREFIX, FINGER_JOINTS, FINGERS, SIDE_SIGNS

HAND_SCALE = 0.92
SKIN_WIDTH = ((0.54, 1.06), (0.562, 1.05), (0.576, 0.98), (0.589, 0.96), (0.602, 0.945), (0.615, 0.93), (0.66, HAND_SCALE))
SKIN_THICKNESS = ((0.54, 1.2), (0.562, 1.2), (0.576, 1.16), (0.589, 1.14), (0.602, 1.14), (0.615, 1.11), (0.628, 1.05), (0.675, HAND_SCALE))
SLEEVE_THICKNESS = ((0.24, 1.0), (0.366, 1.03), (0.48, 1.08), (0.566, 1.1))
SLEEVE_STRETCH_RANGE = (0.4, 0.535)
SLEEVE_EXTENSION = {"L": 0.038, "R": 0.013}
SLEEVE_MATERIAL = "Tops"
ARM_START = 0.24
ARM_LOWEST = 1.2
MARKER = "arm_proportions_applied"


def profile(stations, positions):
    return numpy.interp(positions, *zip(*stations))[:, None]


def reshape_skin(points, wrist):
    """Tapers the wrist toward the hand and shortens the hand."""
    result = points.copy()
    along = numpy.abs(points[:, 0])
    result[:, 1:2] = wrist[1] + (points[:, 1:2] - wrist[1]) * profile(SKIN_WIDTH, along)
    result[:, 2:3] = wrist[2] + (points[:, 2:3] - wrist[2]) * profile(SKIN_THICKNESS, along)
    beyond = numpy.maximum(0.0, along - wrist[0])
    result[:, 0] = numpy.sign(points[:, 0]) * (along - beyond * (1.0 - HAND_SCALE))
    return result


def reshape_sleeve(points, wrist):
    """Lengthens the sleeve so the cuff ends at the wrist, or right above the watch, and loosens it slightly."""
    result = points.copy()
    along = numpy.abs(points[:, 0])
    result[:, 1:] = wrist[1:] + (points[:, 1:] - wrist[1:]) * profile(SLEEVE_THICKNESS, along)
    share = numpy.clip((along - SLEEVE_STRETCH_RANGE[0]) / (SLEEVE_STRETCH_RANGE[1] - SLEEVE_STRETCH_RANGE[0]), 0.0, 1.0)
    extension = numpy.where(points[:, 0] > 0.0, SLEEVE_EXTENSION["L"], SLEEVE_EXTENSION["R"])
    result[:, 0] = numpy.sign(points[:, 0]) * (along + extension * share)
    return result


def world_points(item):
    flat = numpy.empty(len(item.data.vertices) * 3)
    item.data.vertices.foreach_get("co", flat)
    matrix = numpy.array(item.matrix_world)
    return flat.reshape(-1, 3) @ matrix[:3, :3].T + matrix[:3, 3]


def store_points(item, points):
    assert item.data.shape_keys is None, f"{item.name} has shape keys that would need the same change"
    matrix = numpy.array(item.matrix_world)
    local = (points - matrix[:3, 3]) @ numpy.linalg.inv(matrix[:3, :3]).T
    item.data.vertices.foreach_set("co", local.ravel())
    item.data.update()


def reshape_body(body, wrist):
    points = world_points(body)
    slots = [index for index, material in enumerate(body.data.materials) if SLEEVE_MATERIAL in material.name]
    cloth = numpy.zeros(len(points), dtype=bool)
    for polygon in body.data.polygons:
        if polygon.material_index in slots:
            cloth[list(polygon.vertices)] = True
    arm = (numpy.abs(points[:, 0]) > ARM_START) & (points[:, 2] > ARM_LOWEST)
    for mask, reshape in ((arm & cloth, reshape_sleeve), (arm & ~cloth, reshape_skin)):
        assert mask.any(), "No arm vertices found"
        points[mask] = reshape(points[mask], wrist)
    store_points(body, points)


def reshape_fingers(armature, wrist):
    names = [f"{BONE_PREFIX}{side}_{finger}{joint}" for side in SIDE_SIGNS for finger in FINGERS for joint in FINGER_JOINTS]
    before = {name: numpy.array(armature.data.bones[name].matrix_local)[:3, :3] for name in names}
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.mode_set(mode="EDIT")
    bones = armature.data.edit_bones
    planned = {}
    for name in names:
        center = wrist * numpy.array([SIDE_SIGNS[name[len(BONE_PREFIX)]], 1.0, 1.0])
        ends = [center + (numpy.array(point) - center) * HAND_SCALE for point in (bones[name].head, bones[name].tail)]
        planned[name] = (*ends, bones[name].roll)
    for name, (head, tail, roll) in planned.items():
        bones[name].head, bones[name].tail, bones[name].roll = head, tail, roll
    bpy.ops.object.mode_set(mode="OBJECT")
    for name, rotation in before.items():
        after = numpy.array(armature.data.bones[name].matrix_local)[:3, :3]
        assert numpy.allclose(rotation, after, atol=1e-3), f"{name} changed its rest orientation"


def apply_arm_proportions(armature):
    """Requires the cuffs to be bound to the forearms first, while they still lie clearly before the wrist."""
    if armature.get(MARKER):
        return
    wrist = numpy.array(armature.data.bones[f"{BONE_PREFIX}L_Hand"].head_local)
    reshape_body(bpy.data.objects["Body"], wrist)
    watch = bpy.data.objects["Watch"]
    store_points(watch, reshape_skin(world_points(watch), wrist))
    reshape_fingers(armature, wrist)
    armature[MARKER] = True
