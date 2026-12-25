"""Builds the corrected character: blender -b Administrator_import.blend --python prepare_character.py"""
import os
import sys

import bpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, SCRIPTS)

from arm_proportions import apply_arm_proportions
from character_geometry import load_rig
from covered_skin import remove_covered_skin
from cuff_binding import bind_cuffs_to_forearms
from shoulder_proportions import apply_shoulder_proportions

OUTPUT = os.path.join(os.path.dirname(SCRIPTS), "animations", "Player_Character.blend")


def main():
    armature = bpy.data.objects["Armature"]
    armature.animation_data_clear()
    bind_cuffs_to_forearms(bpy.data.objects["Body"], load_rig(armature))
    apply_arm_proportions(armature)
    apply_shoulder_proportions(armature)
    remove_covered_skin(bpy.data.objects["Body"], load_rig(armature))
    bpy.ops.wm.save_as_mainfile(filepath=OUTPUT)
    print("SAVED", OUTPUT)


main()
