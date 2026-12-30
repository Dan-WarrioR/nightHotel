import math
import os
import sys

import bmesh
import bpy

TONGUE_NAME = "Tongue"
LENGTH = 0.034
BASE_WIDTH = 0.023
TIP_WIDTH = 0.019
BASE_THICKNESS = 0.009
TIP_THICKNESS = 0.006
BEND_DEGREES = 60.0
GROOVE_DEPTH = 0.0018
TIP_ROUND_START = 0.55
LENGTH_STEPS = 28
RING_STEPS = 24


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)


def centerline(along):
    bend = math.radians(BEND_DEGREES)
    if bend < 1e-6:
        return (0.0, along * LENGTH, 0.0), 0.0
    radius = LENGTH / bend
    angle = bend * along
    return (0.0, radius * math.sin(angle), radius * (math.cos(angle) - 1.0)), angle


def tip_round(along):
    if along <= TIP_ROUND_START:
        return 1.0
    local = (along - TIP_ROUND_START) / (1.0 - TIP_ROUND_START)
    return math.sqrt(max(0.0, 1.0 - local * local))


def build_tongue():
    mesh = bpy.data.meshes.new(TONGUE_NAME)
    tongue = bpy.data.objects.new(TONGUE_NAME, mesh)
    bpy.context.collection.objects.link(tongue)
    builder = bmesh.new()
    rings = []
    for step in range(LENGTH_STEPS + 1):
        along = step / LENGTH_STEPS
        (cx, cy, cz), angle = centerline(along)
        rounding = max(tip_round(along), 0.04)
        half_width = (BASE_WIDTH + (TIP_WIDTH - BASE_WIDTH) * along) * 0.5 * rounding
        half_thickness = (BASE_THICKNESS + (TIP_THICKNESS - BASE_THICKNESS) * along) * 0.5 * rounding
        normal_y = -math.sin(angle)
        normal_z = math.cos(angle)
        ring = []
        for index in range(RING_STEPS):
            around = 2.0 * math.pi * index / RING_STEPS
            side = math.cos(around)
            up = math.sin(around)
            lateral = side * half_width * (1.0 + 0.12 * (1.0 - abs(up)))
            vertical = up * half_thickness
            if up > 0.0:
                vertical -= GROOVE_DEPTH * rounding * max(0.0, 1.0 - abs(side) * 2.2) * up
            ring.append(builder.verts.new((cx + lateral, cy + normal_y * vertical, cz + normal_z * vertical)))
        rings.append(ring)
    for step in range(LENGTH_STEPS):
        for index in range(RING_STEPS):
            following = (index + 1) % RING_STEPS
            builder.faces.new((rings[step][index], rings[step][following], rings[step + 1][following], rings[step + 1][index]))
    builder.faces.new(list(reversed(rings[0])))
    builder.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(builder, faces=list(builder.faces))
    builder.to_mesh(mesh)
    builder.free()
    for polygon in tongue.data.polygons:
        polygon.use_smooth = True
    return tongue


def assign_material(tongue):
    material = bpy.data.materials.new(TONGUE_NAME)
    tongue.data.materials.append(material)


def export(tongue, directory):
    os.makedirs(directory, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    tongue.select_set(True)
    bpy.context.view_layer.objects.active = tongue
    path = os.path.join(directory, f"{TONGUE_NAME}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, path_mode="STRIP", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, add_leaf_bones=False)
    return path


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not arguments:
        raise SystemExit("Pass the output directory after --")
    clear_scene()
    tongue = build_tongue()
    assign_material(tongue)
    print(export(tongue, arguments[0]))


main()
