import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector, noise

BLANKET_NAME = "FoldedBlanket"
WIDTH = 0.44
DEPTH = 0.32
LAYER_COUNT = 3
LAYER_THICKNESS = 0.028
LAYER_GAP = 0.002
BEVEL_WIDTH = 0.013
BEVEL_SEGMENTS = 4
SUBDIVISION_LEVELS = 2
PUFF_STRENGTH = 0.004
PUFF_SCALE = 9.0
LAYER_INSET_STEP = 0.004
FOLD_ROUNDING = 0.6


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)


def build_layer(index):
    inset = index * LAYER_INSET_STEP
    width = WIDTH - inset
    depth = DEPTH - inset * 0.5
    bottom = index * (LAYER_THICKNESS + LAYER_GAP)
    mesh = bpy.data.meshes.new(f"{BLANKET_NAME}_Layer_{index}")
    layer = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(layer)
    builder = bmesh.new()
    bmesh.ops.create_cube(builder, size=1.0)
    for vertex in builder.verts:
        vertex.co.x *= width
        vertex.co.y *= depth
        vertex.co.z = (vertex.co.z + 0.5) * LAYER_THICKNESS + bottom
    bmesh.ops.bevel(builder, geom=list(builder.edges), offset=BEVEL_WIDTH, segments=BEVEL_SEGMENTS, profile=0.5, affect="EDGES")
    builder.to_mesh(mesh)
    builder.free()
    subdivision = layer.modifiers.new("Subdivision", "SUBSURF")
    subdivision.levels = SUBDIVISION_LEVELS
    subdivision.render_levels = SUBDIVISION_LEVELS
    return layer


def apply_modifiers(layer):
    bpy.context.view_layer.objects.active = layer
    for modifier in list(layer.modifiers):
        bpy.ops.object.modifier_apply(modifier=modifier.name)


def round_fold_side(layer):
    half_width = (WIDTH - BEVEL_WIDTH) * 0.5
    for vertex in layer.data.vertices:
        side = max(0.0, vertex.co.x / half_width)
        vertex.co.z += (math.cos(side * math.pi * 0.5) - 1.0) * LAYER_THICKNESS * 0.15 * FOLD_ROUNDING * side


def puff(layer, seed):
    for vertex in layer.data.vertices:
        sample = Vector((vertex.co.x * PUFF_SCALE + seed, vertex.co.y * PUFF_SCALE, vertex.co.z * PUFF_SCALE))
        offset = noise.noise(sample) * PUFF_STRENGTH
        vertex.co += vertex.normal * offset


def join_layers(layers):
    bpy.ops.object.select_all(action="DESELECT")
    for layer in layers:
        layer.select_set(True)
    bpy.context.view_layer.objects.active = layers[0]
    bpy.ops.object.join()
    blanket = bpy.context.view_layer.objects.active
    blanket.name = BLANKET_NAME
    blanket.data.name = BLANKET_NAME
    return blanket


def unwrap(blanket):
    bpy.context.view_layer.objects.active = blanket
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=WIDTH)
    bpy.ops.object.mode_set(mode="OBJECT")
    for polygon in blanket.data.polygons:
        polygon.use_smooth = True


def assign_material(blanket):
    material = bpy.data.materials.new(BLANKET_NAME)
    blanket.data.materials.append(material)


def export(blanket, directory):
    os.makedirs(directory, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    blanket.select_set(True)
    bpy.context.view_layer.objects.active = blanket
    path = os.path.join(directory, f"{BLANKET_NAME}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, path_mode="STRIP", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, add_leaf_bones=False)
    return path


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not arguments:
        raise SystemExit("Pass the output directory after --")
    clear_scene()
    layers = []
    for index in range(LAYER_COUNT):
        layer = build_layer(index)
        apply_modifiers(layer)
        round_fold_side(layer)
        puff(layer, index * 3.7)
        layers.append(layer)
    blanket = join_layers(layers)
    unwrap(blanket)
    assign_material(blanket)
    print(export(blanket, arguments[0]))


main()
