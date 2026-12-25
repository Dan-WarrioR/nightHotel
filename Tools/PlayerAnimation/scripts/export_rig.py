"""Exports the character skeleton in its T-pose, the avatar source for every clip: blender -b Player_Character.blend --python export_rig.py -- <file.fbx>"""
import os
import sys

import bpy
from mathutils import Matrix


def main():
    path = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    armature = bpy.data.objects["Armature"]
    armature.animation_data_clear()
    for bone in armature.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    for item in bpy.context.view_layer.objects:
        item.select_set(item == armature)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"ARMATURE"},
        use_armature_deform_only=False,
        add_leaf_bones=False,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_anim=False,
    )
    print("EXPORTED", path)


main()
