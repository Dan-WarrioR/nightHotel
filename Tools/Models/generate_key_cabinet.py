import math
import os
import sys

import bmesh
import bpy
import numpy
from mathutils import Matrix, Vector

CABINET_NAME = "KeyCabinet"
FLOOR_COUNT = 5
ROWS = 4
COLUMNS = 10
HOOK_PITCH = 0.055
ROW_PITCH = 0.135
SECTION_SIDE_MARGIN = 0.035
SECTION_GAP = 0.025
SECTION_HEADER = 0.07
SECTION_BOTTOM_MARGIN = 0.04
OUTER_FRAME = 0.04
BACK_DEPTH = 0.018
BOARD_DEPTH = 0.012
FRAME_DEPTH = 0.04
HOOK_RADIUS = 0.0025
HOOK_LENGTH = 0.03
HOOK_SEGMENTS = 8
PLATE_WIDTH = 0.034
PLATE_HEIGHT = 0.013
PLATE_DEPTH = 0.002
PLATE_ABOVE_HOOK = 0.022
PLATE_TEXT_SIZE = 0.0095
HEADER_PLATE_WIDTH = 0.07
HEADER_PLATE_HEIGHT = 0.05
HEADER_TEXT_SIZE = 0.04
TEXT_DEPTH = 0.0004
TEXT_CURVE_RESOLUTION = 3
KEY_TAG_TEXT_SIZE = 0.0085
KEY_TAG_TEXT_DROP = 0.059
KEY_HOOK_SINK = 0.55
RING_WIRE_SHARE = 0.3
BOUNDARY_SECTION = 2
HANGING_ROOMS = ("212", "305", "339")
ATLAS_SIZE = 1024
WOOD_REGION = (0.0, 0.0, 0.75, 1.0)
FRAME_REGION = (0.75, 0.0, 0.125, 0.5)
BRASS_REGION = (0.875, 0.0, 0.125, 0.25)
PLATE_REGION = (0.875, 0.25, 0.125, 0.25)
TEXT_REGION = (0.75, 0.5, 0.125, 0.125)
WOOD_BASE = (0.29, 0.12, 0.17)
WOOD_STREAK = (0.43, 0.19, 0.22)
WOOD_DARK = (0.16, 0.07, 0.11)
FRAME_BASE = (0.19, 0.08, 0.12)
BRASS_COLOR = (0.85, 0.66, 0.36)
PLATE_COLOR = (0.91, 0.83, 0.66)
TEXT_COLOR = (0.15, 0.09, 0.12)
WOOD_SMOOTHNESS = 0.35
BRASS_SMOOTHNESS = 0.65
PLATE_SMOOTHNESS = 0.2


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)


def section_width():
    return SECTION_SIDE_MARGIN * 2.0 + COLUMNS * HOOK_PITCH


def section_height():
    return SECTION_HEADER + ROWS * ROW_PITCH + SECTION_BOTTOM_MARGIN


def cabinet_size():
    width = OUTER_FRAME * 2.0 + FLOOR_COUNT * section_width() + (FLOOR_COUNT - 1) * SECTION_GAP
    height = OUTER_FRAME * 2.0 + section_height()
    return width, height


def cabinet_left():
    width, _ = cabinet_size()
    boundary = OUTER_FRAME + BOUNDARY_SECTION * section_width() + (BOUNDARY_SECTION - 0.5) * SECTION_GAP
    return -boundary


def section_left(section):
    return cabinet_left() + OUTER_FRAME + section * (section_width() + SECTION_GAP)


def board_front():
    return -(BACK_DEPTH + BOARD_DEPTH)


def hook_point(section, row, column):
    x = section_left(section) + SECTION_SIDE_MARGIN + (column + 0.5) * HOOK_PITCH
    z = OUTER_FRAME + SECTION_BOTTOM_MARGIN + (ROWS - 1 - row + 0.5) * ROW_PITCH
    return Vector((x, board_front(), z))


def room_number(section, row, column):
    return f"{section + 1}{row * COLUMNS + column + 1:02d}"


def region_uv(region, u, v):
    return Vector((region[0] + region[2] * min(max(u, 0.0), 1.0), region[1] + region[3] * min(max(v, 0.0), 1.0)))


def planar_uvs(builder, faces, region, span):
    uv_layer = builder.loops.layers.uv.verify()
    for face in faces:
        normal = face.normal
        axis = max(range(3), key=lambda index: abs(normal[index]))
        for loop in face.loops:
            co = loop.vert.co
            if axis == 1:
                u, v = co.x, co.z
            elif axis == 0:
                u, v = co.y, co.z
            else:
                u, v = co.x, co.y
            loop[uv_layer].uv = region_uv(region, (u - span[0]) / span[2], (v - span[1]) / span[3])


def solid_uvs(builder, faces, region):
    uv_layer = builder.loops.layers.uv.verify()
    center = region_uv(region, 0.5, 0.5)
    for face in faces:
        for loop in face.loops:
            loop[uv_layer].uv = center


def add_box(builder, minimum, maximum, region, span=None):
    result = bmesh.ops.create_cube(builder, size=1.0)
    size = maximum - minimum
    center = (minimum + maximum) * 0.5
    for vertex in result["verts"]:
        vertex.co = Vector((center.x + vertex.co.x * size.x, center.y + vertex.co.y * size.y, center.z + vertex.co.z * size.z))
    faces = list({face for vertex in result["verts"] for face in vertex.link_faces})
    bmesh.ops.recalc_face_normals(builder, faces=faces)
    if span:
        planar_uvs(builder, faces, region, span)
    else:
        solid_uvs(builder, faces, region)


def add_hook(builder, point):
    result = bmesh.ops.create_cone(builder, cap_ends=True, segments=HOOK_SEGMENTS, radius1=HOOK_RADIUS, radius2=HOOK_RADIUS * 1.25, depth=HOOK_LENGTH)
    rotation = Matrix.Rotation(math.radians(90.0), 4, "X")
    bmesh.ops.transform(builder, matrix=rotation, verts=result["verts"])
    bmesh.ops.translate(builder, vec=Vector((point.x, point.y - HOOK_LENGTH * 0.5, point.z)), verts=result["verts"])
    faces = list({face for vertex in result["verts"] for face in vertex.link_faces})
    solid_uvs(builder, faces, BRASS_REGION)


def build_cabinet():
    width, height = cabinet_size()
    left = cabinet_left()
    span = (left, 0.0, width, height)
    builder = bmesh.new()
    add_box(builder, Vector((left, -BACK_DEPTH, 0.0)), Vector((left + width, 0.0, height)), WOOD_REGION, span)
    for section in range(FLOOR_COUNT):
        x0 = section_left(section)
        add_box(builder, Vector((x0, board_front(), OUTER_FRAME)), Vector((x0 + section_width(), -BACK_DEPTH, OUTER_FRAME + section_height())), WOOD_REGION, span)
        for row in range(ROWS):
            for column in range(COLUMNS):
                add_hook(builder, hook_point(section, row, column))
                plate_center = hook_point(section, row, column) + Vector((0.0, 0.0, PLATE_ABOVE_HOOK))
                add_box(builder, plate_center + Vector((-PLATE_WIDTH * 0.5, -PLATE_DEPTH, -PLATE_HEIGHT * 0.5)), plate_center + Vector((PLATE_WIDTH * 0.5, 0.0, PLATE_HEIGHT * 0.5)), PLATE_REGION)
        header_center = Vector((x0 + section_width() * 0.5, board_front(), OUTER_FRAME + section_height() - SECTION_HEADER * 0.5))
        add_box(builder, header_center + Vector((-HEADER_PLATE_WIDTH * 0.5, -PLATE_DEPTH, -HEADER_PLATE_HEIGHT * 0.5)), header_center + Vector((HEADER_PLATE_WIDTH * 0.5, 0.0, HEADER_PLATE_HEIGHT * 0.5)), BRASS_REGION)
    frame_front = -FRAME_DEPTH
    add_box(builder, Vector((left, frame_front, 0.0)), Vector((left + width, -BACK_DEPTH, OUTER_FRAME)), FRAME_REGION, span)
    add_box(builder, Vector((left, frame_front, height - OUTER_FRAME)), Vector((left + width, -BACK_DEPTH, height)), FRAME_REGION, span)
    add_box(builder, Vector((left, frame_front, 0.0)), Vector((left + OUTER_FRAME, -BACK_DEPTH, height)), FRAME_REGION, span)
    add_box(builder, Vector((left + width - OUTER_FRAME, frame_front, 0.0)), Vector((left + width, -BACK_DEPTH, height)), FRAME_REGION, span)
    for section in range(1, FLOOR_COUNT):
        x0 = section_left(section) - SECTION_GAP
        add_box(builder, Vector((x0, frame_front, OUTER_FRAME)), Vector((x0 + SECTION_GAP, -BACK_DEPTH, height - OUTER_FRAME)), FRAME_REGION, span)
    mesh = bpy.data.meshes.new(CABINET_NAME)
    builder.to_mesh(mesh)
    builder.free()
    cabinet = bpy.data.objects.new(CABINET_NAME, mesh)
    bpy.context.collection.objects.link(cabinet)
    return cabinet


def make_text(body, size, location, region_material):
    curve = bpy.data.curves.new(f"Text_{body}", type="FONT")
    curve.body = body
    curve.size = size
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.resolution_u = TEXT_CURVE_RESOLUTION
    text = bpy.data.objects.new(curve.name, curve)
    bpy.context.collection.objects.link(text)
    text.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    text.location = location
    bpy.context.view_layer.objects.active = text
    bpy.ops.object.select_all(action="DESELECT")
    text.select_set(True)
    bpy.ops.object.convert(target="MESH")
    text = bpy.context.view_layer.objects.active
    builder = bmesh.new()
    builder.from_mesh(text.data)
    solid_uvs(builder, builder.faces, TEXT_REGION)
    builder.to_mesh(text.data)
    builder.free()
    text.data.materials.clear()
    text.data.materials.append(region_material)
    return text


def build_labels(material):
    labels = []
    for section in range(FLOOR_COUNT):
        for row in range(ROWS):
            for column in range(COLUMNS):
                plate_center = hook_point(section, row, column) + Vector((0.0, -PLATE_DEPTH - TEXT_DEPTH, PLATE_ABOVE_HOOK))
                labels.append(make_text(room_number(section, row, column), PLATE_TEXT_SIZE, plate_center, material))
        header_center = Vector((section_left(section) + section_width() * 0.5, board_front() - PLATE_DEPTH - TEXT_DEPTH, OUTER_FRAME + section_height() - SECTION_HEADER * 0.5))
        labels.append(make_text(str(section + 1), HEADER_TEXT_SIZE, header_center, material))
    return labels


def connected_components(builder):
    builder.verts.ensure_lookup_table()
    visited = set()
    components = []
    for start in builder.verts:
        if start.index in visited:
            continue
        stack = [start]
        visited.add(start.index)
        component = []
        while stack:
            vertex = stack.pop()
            component.append(vertex)
            for edge in vertex.link_edges:
                other = edge.other_vert(vertex)
                if other.index not in visited:
                    visited.add(other.index)
                    stack.append(other)
        components.append(component)
    return components


def turn_ring_across_hook(key):
    builder = bmesh.new()
    builder.from_mesh(key.data)
    components = connected_components(builder)
    ring = max(components, key=lambda component: max(vertex.co.z for vertex in component))
    print("key components", len(components), "ring vertices", len(ring), "of", len(builder.verts))
    minimum = Vector((min(vertex.co[axis] for vertex in ring) for axis in range(3)))
    maximum = Vector((max(vertex.co[axis] for vertex in ring) for axis in range(3)))
    center = (minimum + maximum) * 0.5
    turn = Matrix.Translation(center) @ Matrix.Rotation(math.radians(90.0), 4, "Z") @ Matrix.Translation(-center)
    bmesh.ops.transform(builder, matrix=turn, verts=ring)
    builder.to_mesh(key.data)
    builder.free()
    outer_radius = (maximum.z - minimum.z) * 0.5
    return center, outer_radius * (1.0 - RING_WIRE_SHARE)


def import_key(key_path):
    bpy.ops.import_scene.fbx(filepath=key_path)
    key = next(obj for obj in bpy.context.selected_objects if obj.type == "MESH")
    bpy.context.view_layer.objects.active = key
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ring_center, ring_inner_radius = turn_ring_across_hook(key)
    rest_point = ring_center + Vector((0.0, 0.0, ring_inner_radius - HOOK_RADIUS))
    key.data.transform(Matrix.Translation(-rest_point))
    key.location = (0.0, 0.0, 0.0)
    key.name = "KeyTemplate"
    return key


def key_front_offset(template):
    return min(vertex.co.y for vertex in template.data.vertices)


def place_key(template, number, hang_point, material):
    key = template.copy()
    key.data = template.data.copy()
    bpy.context.collection.objects.link(key)
    key.location = hang_point
    tag_point = hang_point + Vector((0.0, key_front_offset(template) - TEXT_DEPTH, -KEY_TAG_TEXT_DROP))
    tag = make_text(number, KEY_TAG_TEXT_SIZE, tag_point, material)
    return key, tag


def join(objects, name, origin):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    joined.data.name = name
    offset = Matrix.Translation(-origin)
    joined.data.transform(offset @ joined.matrix_world)
    joined.matrix_world = Matrix.Translation(origin)
    return joined


def hang_point(section, row, column):
    hook = hook_point(section, row, column)
    return Vector((hook.x, hook.y - HOOK_LENGTH * KEY_HOOK_SINK, hook.z))


def build_keys(template, material):
    results = []
    for section in range(FLOOR_COUNT):
        for row in range(ROWS):
            for column in range(COLUMNS):
                number = room_number(section, row, column)
                if number not in HANGING_ROOMS:
                    continue
                point = hang_point(section, row, column)
                key, tag = place_key(template, number, point, material)
                results.append(join([key, tag], f"Key_{number}", point))
    return results


def wood_pixels(width, height, rng):
    columns = numpy.arange(width) / width
    rows = numpy.arange(height) / height
    grain = numpy.zeros((height, width))
    for frequency in (11.0, 23.0, 47.0, 97.0):
        phase = rng.uniform(0.0, math.tau)
        wobble = numpy.sin(rows[:, None] * rng.uniform(2.0, 5.0) * math.tau + rng.uniform(0.0, math.tau)) * 0.015
        grain += numpy.sin((columns[None, :] + wobble) * frequency * math.tau + phase) / frequency
    grain = (grain - grain.min()) / (grain.max() - grain.min())
    streak = numpy.clip((grain - 0.62) / 0.25, 0.0, 1.0)
    dark = numpy.clip((0.3 - grain) / 0.3, 0.0, 1.0)
    base = numpy.array(WOOD_BASE)
    color = base[None, None, :] + (numpy.array(WOOD_STREAK) - base)[None, None, :] * streak[:, :, None] + (numpy.array(WOOD_DARK) - base)[None, None, :] * dark[:, :, None] * 0.6
    return color


def build_atlas(directory):
    rng = numpy.random.default_rng(339)
    albedo = numpy.zeros((ATLAS_SIZE, ATLAS_SIZE, 4))
    mask = numpy.zeros((ATLAS_SIZE, ATLAS_SIZE, 4))
    albedo[:, :, 3] = 1.0

    def fill(region, color=None, pixels=None, metallic=0.0, smoothness=WOOD_SMOOTHNESS):
        x0 = int(region[0] * ATLAS_SIZE)
        y0 = int(region[1] * ATLAS_SIZE)
        x1 = int((region[0] + region[2]) * ATLAS_SIZE)
        y1 = int((region[1] + region[3]) * ATLAS_SIZE)
        albedo[y0:y1, x0:x1, :3] = pixels if pixels is not None else color
        mask[y0:y1, x0:x1, 0] = metallic
        mask[y0:y1, x0:x1, 3] = smoothness

    wood_width = int(WOOD_REGION[2] * ATLAS_SIZE)
    wood_height = int(WOOD_REGION[3] * ATLAS_SIZE)
    fill(WOOD_REGION, pixels=wood_pixels(wood_width, wood_height, rng))
    frame_width = int(FRAME_REGION[2] * ATLAS_SIZE)
    frame_height = int(FRAME_REGION[3] * ATLAS_SIZE)
    fill(FRAME_REGION, pixels=wood_pixels(frame_width, frame_height, rng) * (numpy.array(FRAME_BASE) / numpy.array(WOOD_BASE))[None, None, :])
    fill(BRASS_REGION, color=BRASS_COLOR, metallic=1.0, smoothness=BRASS_SMOOTHNESS)
    fill(PLATE_REGION, color=PLATE_COLOR, smoothness=PLATE_SMOOTHNESS)
    fill(TEXT_REGION, color=TEXT_COLOR, smoothness=PLATE_SMOOTHNESS)
    paths = []
    for suffix, pixels in (("Albedo", albedo), ("Mask", mask)):
        image = bpy.data.images.new(f"{CABINET_NAME}_{suffix}", ATLAS_SIZE, ATLAS_SIZE, alpha=True)
        image.colorspace_settings.name = "sRGB" if suffix == "Albedo" else "Non-Color"
        image.pixels = numpy.clip(pixels, 0.0, 1.0).ravel().tolist()
        path = os.path.join(directory, f"{CABINET_NAME}_{suffix}.png")
        image.filepath_raw = path
        image.file_format = "PNG"
        image.save()
        paths.append(path)
    return paths[0]


def make_material(albedo_path):
    material = bpy.data.materials.new(CABINET_NAME)
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(albedo_path, check_existing=True)
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    return material


def export(objects, directory):
    os.makedirs(directory, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    path = os.path.join(directory, f"{CABINET_NAME}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, path_mode="STRIP", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, add_leaf_bones=False, mesh_smooth_type="FACE")
    return path


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arguments) < 3:
        raise SystemExit("Pass the model directory, the texture directory and the RoomKey.fbx path after --")
    model_directory, texture_directory, key_path = arguments[:3]
    clear_scene()
    os.makedirs(texture_directory, exist_ok=True)
    material = make_material(build_atlas(texture_directory))
    cabinet = build_cabinet()
    cabinet.data.materials.append(material)
    labels = build_labels(material)
    cabinet = join([cabinet] + labels, CABINET_NAME, Vector((0.0, 0.0, 0.0)))
    template = import_key(key_path)
    keys = build_keys(template, material)
    bpy.data.objects.remove(template)
    print("cabinet size", cabinet_size(), "left", cabinet_left())
    print(export([cabinet] + keys, model_directory))


main()
