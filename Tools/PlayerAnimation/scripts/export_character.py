"""Exports the player VRM: blender -b animations/Player_Character.blend --python scripts/export_character.py"""
import os
import sys

import bpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, SCRIPTS)

from character_geometry import load_rig
from covered_skin import remove_covered_skin

PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(SCRIPTS)))
OUTPUT = os.path.join(PROJECT, "Assets", "_Game", "Content", "Characters", "Administrator", "HotelAdministrator_final.vrm")


def main():
    removed = remove_covered_skin(bpy.data.objects["Body"], load_rig(bpy.data.objects["Armature"]))
    if removed:
        bpy.ops.wm.save_mainfile()
        print("REMOVED COVERED SKIN FACES", removed)
    result = bpy.ops.export_scene.vrm(filepath=OUTPUT)
    assert result == {"FINISHED"}, f"VRM export failed: {result}"
    print("EXPORTED", OUTPUT)


main()
