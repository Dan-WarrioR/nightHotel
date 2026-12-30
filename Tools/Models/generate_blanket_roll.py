import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector, noise

ROLL_NAME = "RolledBlanket"
LENGTH = 0.40
INNER_RADIUS = 0.012
OUTER_RADIUS = 0.072
TURNS = 3.2
LAYER_FILL = 0.9
STEPS_PER_TURN = 40
LENGTH_SEGMENTS = 14
END_BULGE = 0.006
PUFF_STRENGTH = 0.003
PUFF_SCALE = 14.0
OVAL_SQUASH = 0.93


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)


def spiral_radius(angle):
    total_angle = TURNS * 2.0 * math.pi
    return INNER_RADIUS + (OUTER_RADIUS - INNER_RADIUS) * angle / total_angle


def layer_thickness():
    return (OUTER_RADIUS - INNER_RADIUS) / TURNS * LAYER_FILL


def cross_section_point(angle, radius):
    return radius * math.cos(angle), radius * math.sin(angle) * OVAL_SQUASH


def build_roll():
    mesh = bpy.data.meshes.new(ROLL_NAME)
    roll = bpy.data.objects.new(ROLL_NAME, mesh)
    bpy.context.collection.objects.link(roll)
    builder = bmesh.new()
    step_count = int(TURNS * STEPS_PER_TURN)
    thickness = layer_thickness()
    inner_rows = []
    outer_rows = []
    for step in range(step_count + 1):
        angle = TURNS * 2.0 * math.pi * step / step_count
        inner_radius = spiral_radius(angle)
        outer_radius = inner_radius + thickness
        inner_ring = []
        outer_ring = []
        for segment in range(LENGTH_SEGMENTS + 1):
            along = segment / LENGTH_SEGMENTS
            y = (along - 0.5) * LENGTH
            bulge = math.sin(along * math.pi) * END_BULGE
            ix, iz = cross_section_point(angle, inner_radius + bulge)
            ox, oz = cross_section_point(angle, outer_radius + bulge)
            inner_ring.append(builder.verts.new((ix, y, iz)))
            outer_ring.append(builder.verts.new((ox, y, oz)))
        inner_rows.append(inner_ring)
        outer_rows.append(outer_ring)
    for step in range(step_count):
        for segment in range(LENGTH_SEGMENTS):
            builder.faces.new((outer_rows[step][segment], outer_rows[step + 1][segment], outer_rows[step + 1][segment + 1], outer_rows[step][segment + 1]))
            builder.faces.new((inner_rows[step][segment + 1], inner_rows[step + 1][segment + 1], inner_rows[step + 1][segment], inner_rows[step][segment]))
        for segment, flip in ((0, False), (LENGTH_SEGMENTS, True)):
            quad = (inner_rows[step][segment], inner_rows[step + 1][segment], outer_rows[step + 1][segment], outer_rows[step][segment])
            builder.faces.new(tuple(reversed(quad)) if flip else quad)
    for step, flip in ((0, True), (step_count, False)):
        for segment in range(LENGTH_SEGMENTS):
            quad = (inner_rows[step][segment], outer_rows[step][segment], outer_rows[step][segment + 1], inner_rows[step][segment + 1])
            builder.faces.new(tuple(reversed(quad)) if flip else quad)
    bmesh.ops.recalc_face_normals(builder, faces=list(builder.faces))
    builder.to_mesh(mesh)
    builder.free()
    return roll


def puff(roll):
    for vertex in roll.data.vertices:
        radial = Vector((vertex.co.x, 0.0, vertex.co.z))
        if radial.length < 1e-6:
            continue
        sample = Vector((vertex.co.x * PUFF_SCALE, vertex.co.y * PUFF_SCALE, vertex.co.z * PUFF_SCALE))
        vertex.co += radial.normalized() * noise.noise(sample) * PUFF_STRENGTH


def unwrap(roll):
    bpy.context.view_layer.objects.active = roll
    roll.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=LENGTH)
    bpy.ops.object.mode_set(mode="OBJECT")
    for polygon in roll.data.polygons:
        polygon.use_smooth = True


def assign_material(roll):
    material = bpy.data.materials.new(ROLL_NAME)
    roll.data.materials.append(material)


def export(roll, directory):
    os.makedirs(directory, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    roll.select_set(True)
    bpy.context.view_layer.objects.active = roll
    path = os.path.join(directory, f"{ROLL_NAME}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, path_mode="STRIP", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, add_leaf_bones=False)
    return path


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not arguments:
        raise SystemExit("Pass the output directory after --")
    clear_scene()
    roll = build_roll()
    puff(roll)
    unwrap(roll)
    assign_material(roll)
    print(export(roll, arguments[0]))


main()
