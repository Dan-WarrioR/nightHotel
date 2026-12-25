import bpy
import numpy

from arm_proportions import store_points, world_points
from humanoid_rig import BONE_PREFIX, FINGER_JOINTS, FINGERS, SIDE_SIGNS

SHOULDER_WIDENING = 0.018
SHOULDER_LIFT = 0.015
UPPER_ARM_EXTENSION = 0.02
LIFT_HEIGHTS = (1.17, 1.34)
LIFT_RAMP = (0.05, 0.135)
WAIST_HEIGHT, FULL_HEIGHT = 1.1, 1.32
CHEST_RAMP_START, COLLAR_RAMP_START = 0.03, 0.066
COLLAR_LOW, COLLAR_HIGH = 1.3, 1.385
RAMP_END = 0.135
ARM_BLEND = (0.155, 0.19)
ARM_LOWEST = 1.2
UPPER_ARM_STRETCH = (0.16, 0.34)
DEFORMED_MESHES = ("Body", "VestDetails", "Watch")
RIGID_MESHES = ("NameTag",)
ARM_BONES = ("UpperArm", "LowerArm", "Hand") + tuple(f"{finger}{joint}" for finger in FINGERS for joint in FINGER_JOINTS)
MARKER = "shoulder_proportions_applied"


def smoothstep(values, low, high):
    share = numpy.clip((values - low) / (high - low), 0.0, 1.0)
    return share ** 2 * (3.0 - 2.0 * share)


def reshaped(points, arm_extension, lift):
    """Moves the T-posed arms outward and up and spreads the chest smoothly, keeping the neck and the waist."""
    across, height = numpy.abs(points[:, 0]), points[:, 2]
    collar = smoothstep(height, COLLAR_LOW, COLLAR_HIGH)
    start = CHEST_RAMP_START + (COLLAR_RAMP_START - CHEST_RAMP_START) * collar
    lateral = numpy.clip((across - start) / (RAMP_END - start), 0.0, 1.0)
    lateral = lateral ** 2 * (3.0 - 2.0 * lateral)
    above_arms = height > ARM_LOWEST
    level = numpy.maximum(smoothstep(height, WAIST_HEIGHT, FULL_HEIGHT), smoothstep(across, *ARM_BLEND) * above_arms)
    stretch = numpy.clip((across - UPPER_ARM_STRETCH[0]) / (UPPER_ARM_STRETCH[1] - UPPER_ARM_STRETCH[0]), 0.0, 1.0)
    result = points.copy()
    result[:, 0] += numpy.sign(points[:, 0]) * (SHOULDER_WIDENING * lateral * level + arm_extension * stretch * above_arms)
    raised = numpy.maximum(smoothstep(height, *LIFT_HEIGHTS), smoothstep(across, *ARM_BLEND) * above_arms)
    result[:, 2] += lift * smoothstep(across, *LIFT_RAMP) * raised
    return result


def move_bones(armature, arm_extension, lift):
    names = [f"{BONE_PREFIX}{side}_{part}" for side in SIDE_SIGNS for part in ARM_BONES]
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.mode_set(mode="EDIT")
    bones = armature.data.edit_bones
    planned = {}
    for name in names:
        ends = reshaped(numpy.array([bones[name].head[:], bones[name].tail[:]]), arm_extension, lift)
        planned[name] = (ends[0], ends[1], bones[name].roll)
    for name, (head, tail, roll) in planned.items():
        bones[name].head, bones[name].tail, bones[name].roll = head, tail, roll
    bpy.ops.object.mode_set(mode="OBJECT")


def apply_shoulder_proportions(armature, arm_extension=UPPER_ARM_EXTENSION, lift=SHOULDER_LIFT):
    if armature.get(MARKER):
        return
    for name in DEFORMED_MESHES:
        item = bpy.data.objects[name]
        store_points(item, reshaped(world_points(item), arm_extension, lift))
    for name in RIGID_MESHES:
        item = bpy.data.objects[name]
        points = world_points(item)
        center = points.mean(axis=0, keepdims=True)
        store_points(item, points + reshaped(center, arm_extension, lift) - center)
    move_bones(armature, arm_extension, lift)
    armature[MARKER] = True
