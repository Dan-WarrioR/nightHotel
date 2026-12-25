import os

import bpy
import numpy

from humanoid_rig import BONE_PREFIX

KEYED_COMPONENTS = {"location": 3, "rotation_quaternion": 4}


def write_action(armature, rig, clip, first_frame=0):
    action = bpy.data.actions.new(clip.name)
    action.use_fake_user = True
    armature.animation_data_create()
    armature.animation_data.action = action
    closing = [0] if clip.loop else []
    indices = numpy.array(list(range(len(clip.hips))) + closing)
    frames = numpy.arange(len(indices)) + first_frame
    quaternions = rig.local_quaternions({name: matrices[indices] for name, matrices in clip.pose.items()})
    for name, values in quaternions.items():
        armature.pose.bones[BONE_PREFIX + name].rotation_mode = "QUATERNION"
        write_curves(action, armature, name, "rotation_quaternion", frames, values)
    location = (clip.hips[indices] - rig.heads["C_Hips"]) @ rig.rest["C_Hips"]
    write_curves(action, armature, "C_Hips", "location", frames, location)
    return action, int(frames[-1])


def write_curves(action, armature, role, channel, frames, values):
    bone = BONE_PREFIX + role
    assert numpy.isfinite(values).all(), f"Invalid keys for {bone}"
    for component in range(KEYED_COMPONENTS[channel]):
        curve = action.fcurve_ensure_for_datablock(armature, f'pose.bones["{bone}"].{channel}', index=component, group_name=bone)
        curve.keyframe_points.add(len(frames))
        curve.keyframe_points.foreach_set("co", numpy.stack([frames, values[:, component]], axis=1).ravel())
        curve.update()


def activate(armature, action):
    armature.animation_data.action = action
    if armature.animation_data.action_slot is None:
        armature.animation_data.action_slot = action.slots[0]


def export_fbx(armature, action, last_frame, folder, prefix="Player_"):
    scene = bpy.context.scene
    activate(armature, action)
    scene.frame_start, scene.frame_end = 0, last_frame
    for scene_object in bpy.context.view_layer.objects:
        scene_object.select_set(scene_object == armature)
    bpy.context.view_layer.objects.active = armature
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, f"{prefix}{action.name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"ARMATURE"},
        use_armature_deform_only=False,
        add_leaf_bones=False,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )
    return path
