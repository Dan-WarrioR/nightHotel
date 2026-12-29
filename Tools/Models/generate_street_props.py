import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ATLAS_NAME = "StreetProps"
ATLAS_SIZE = 256
ATLAS_CELLS = 8
SHARP_ANGLE_DEGREES = 40.0
NOISE_STRENGTH = 0.06
SEED = 2112

SWATCHES = {
    "bin_paint": ("#2c3b33", 0.55, 0.45),
    "bin_inside": ("#111214", 0.0, 0.2),
    "steel": ("#5a5d66", 0.9, 0.6),
    "hydrant_paint": ("#9a2f2b", 0.2, 0.55),
    "brass": ("#b8a25a", 0.9, 0.62),
    "mailbox_paint": ("#26406a", 0.4, 0.5),
    "slot": ("#0d0e12", 0.0, 0.2),
    "sign_board": ("#1d1a22", 0.3, 0.4),
    "sign_frame": ("#3a3540", 0.8, 0.5),
    "concrete": ("#4a4750", 0.0, 0.15),
    "wood_dark": ("#2b1d18", 0.0, 0.35),
    "awning_red": ("#6e1f2a", 0.0, 0.2),
    "awning_cream": ("#b9a88a", 0.0, 0.2),
    "stone": ("#3b3741", 0.0, 0.2),
    "chalk": ("#1a1f1c", 0.0, 0.1),
    "soil": ("#1f1712", 0.0, 0.1),
    "leaf": ("#2d4a2b", 0.0, 0.3),
    "iron": ("#1e1e23", 0.8, 0.45),
    "glass_dark": ("#0e1016", 0.0, 0.9),
    "cast_iron": ("#26252a", 0.7, 0.5),
    "brick_dark": ("#3a2526", 0.0, 0.15),
}

SIGNS = [
    {"name": "ShopSign_Cafe", "text": "CAFE", "glow": "#ffb35c", "strength": 2.2},
    {"name": "ShopSign_Bar", "text": "BAR", "glow": "#ff4f7a", "strength": 2.4},
    {"name": "ShopSign_Laundry", "text": "LAUNDRY", "glow": "#6f9bff", "strength": 2.4},
]

SIGN_HEIGHT = 0.42
SIGN_DEPTH = 0.08
SIGN_FRAME = 0.03
SIGN_PADDING = 0.16
LETTER_SIZE = 0.3
LETTER_DEPTH = 0.015

CAFE_WIDTH = 6.4
CAFE_PLINTH = 0.35
CAFE_FASCIA_BOTTOM = 2.15
CAFE_FASCIA_TOP = 2.45
CAFE_FRONT_DEPTH = 0.16
CAFE_TRANSOM = 1.85
CAFE_DOOR = (0.7, 1.7)
CAFE_PILASTERS = (-3.1, 0.6, 1.8, 3.1)
CAFE_WINDOWS = ((-3.0, 0.5), (1.9, 3.0))
AWNING_TOP = (-CAFE_FRONT_DEPTH, 2.25)
AWNING_FRONT = (-1.1, 2.0)
AWNING_STRIPE = 0.35
AWNING_VALANCE = 0.18

BALCONY_WIDTH = 1.4
BALCONY_DEPTH = 0.32
BALCONY_RAIL_HEIGHT = 0.95
BALUSTER_SPACING = 0.1

CORNICE_LENGTH = 1.0
DRAINPIPE_SEGMENT = 3.0
DRAINPIPE_RADIUS = 0.055
DRAINPIPE_OFFSET = 0.1

MANHOLE_RADIUS = 0.35
ANTENNA_HEIGHT = 2.6
ANTENNA_BOOMS = ((1.9, 1.2), (2.2, 1.0), (2.45, 0.8))
ANTENNA_ELEMENT_SPACING = 0.15


def hex_color(value):
    value = value.lstrip("#")
    return np.array([int(value[index:index + 2], 16) / 255.0 for index in (0, 2, 4)], dtype=np.float32)


def swatch_uv(name):
    index = list(SWATCHES).index(name)
    column = index % ATLAS_CELLS
    row = index // ATLAS_CELLS
    return Vector(((column + 0.5) / ATLAS_CELLS, 1.0 - (row + 0.5) / ATLAS_CELLS))


def build_atlas(rng):
    cell = ATLAS_SIZE // ATLAS_CELLS
    albedo = np.zeros((ATLAS_SIZE, ATLAS_SIZE, 3), dtype=np.float32)
    mask = np.zeros((ATLAS_SIZE, ATLAS_SIZE, 4), dtype=np.float32)
    for index, (color, metallic, smoothness) in enumerate(SWATCHES.values()):
        column = index % ATLAS_CELLS
        row = index // ATLAS_CELLS
        rows = slice(row * cell, (row + 1) * cell)
        columns = slice(column * cell, (column + 1) * cell)
        noise = 1.0 + (rng.random((cell, cell, 1)).astype(np.float32) - 0.5) * NOISE_STRENGTH
        albedo[rows, columns] = hex_color(color) * noise
        mask[rows, columns] = (metallic, 0.0, 0.0, smoothness)
    return np.clip(albedo, 0.0, 1.0), mask


def save_image(pixels, path, color_space):
    height, width, channels = pixels.shape
    rgba = pixels if channels == 4 else np.concatenate([pixels, np.ones((height, width, 1), dtype=np.float32)], axis=-1)
    image = bpy.data.images.new(os.path.basename(path), width, height, alpha=channels == 4)
    image.colorspace_settings.name = color_space
    image.pixels.foreach_set(np.flipud(rgba).astype(np.float32).ravel())
    settings = bpy.context.scene.render.image_settings
    settings.file_format = "PNG"
    settings.color_mode = "RGBA" if channels == 4 else "RGB"
    settings.color_depth = "8"
    image.save_render(path)
    bpy.data.images.remove(image)


def atlas_material(albedo_path):
    material = bpy.data.materials.get(ATLAS_NAME)
    if material:
        return material
    material = bpy.data.materials.new(ATLAS_NAME)
    material.use_nodes = True
    shader = material.node_tree.nodes["Principled BSDF"]
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(albedo_path)
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = 0.6
    return material


def glow_material(name, color, strength):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    shader = material.node_tree.nodes["Principled BSDF"]
    rgba = (*hex_color(color), 1.0)
    shader.inputs["Base Color"].default_value = rgba
    shader.inputs["Emission Color"].default_value = rgba
    shader.inputs["Emission Strength"].default_value = strength
    return material


class PartBuilder:
    def __init__(self):
        self.mesh = bmesh.new()
        self.uv_layer = self.mesh.loops.layers.uv.new("UVMap")

    def paint(self, verts, swatch):
        uv = swatch_uv(swatch)
        faces = {face for vert in verts for face in vert.link_faces}
        for face in faces:
            for loop in face.loops:
                loop[self.uv_layer].uv = uv

    def cylinder(self, radius, height, base, swatch, segments=24, axis=Vector((0.0, 0.0, 1.0)), top_radius=None):
        rotation = Vector((0.0, 0.0, 1.0)).rotation_difference(axis).to_matrix().to_4x4()
        center = Vector(base) + axis.normalized() * height * 0.5
        matrix = Matrix.Translation(center) @ rotation
        result = bmesh.ops.create_cone(self.mesh, cap_ends=True, segments=segments, radius1=radius, radius2=radius if top_radius is None else top_radius, depth=height, matrix=matrix)
        self.paint(result["verts"], swatch)

    def box(self, size, center, swatch, tilt=0.0):
        matrix = Matrix.Translation(Vector(center)) @ Matrix.Rotation(tilt, 4, "X") @ Matrix.Diagonal((*size, 1.0))
        result = bmesh.ops.create_cube(self.mesh, size=1.0, matrix=matrix)
        self.paint(result["verts"], swatch)

    def dome(self, radius, base, swatch, segments=24):
        matrix = Matrix.Translation(Vector(base))
        result = bmesh.ops.create_uvsphere(self.mesh, u_segments=segments, v_segments=12, radius=radius, matrix=matrix)
        below = [vert for vert in result["verts"] if vert.co.z < base[2] - 1e-4]
        kept = [vert for vert in result["verts"] if vert.co.z >= base[2] - 1e-4]
        bmesh.ops.delete(self.mesh, geom=below, context="VERTS")
        self.paint(kept, swatch)

    def to_object(self, name, material):
        mesh = bpy.data.meshes.new(name)
        for face in self.mesh.faces:
            face.smooth = True
        sharp_angle = math.radians(SHARP_ANGLE_DEGREES)
        for edge in self.mesh.edges:
            if len(edge.link_faces) != 2 or edge.calc_face_angle(0.0) > sharp_angle:
                edge.smooth = False
        self.mesh.to_mesh(mesh)
        self.mesh.free()
        mesh.materials.append(material)
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def street_bin(material):
    part = PartBuilder()
    part.cylinder(0.27, 0.05, (0.0, 0.0, 0.0), "concrete")
    part.cylinder(0.24, 0.72, (0.0, 0.0, 0.05), "bin_paint", top_radius=0.26)
    part.cylinder(0.275, 0.05, (0.0, 0.0, 0.77), "steel")
    part.cylinder(0.2, 0.012, (0.0, 0.0, 0.81), "bin_inside")
    for angle in range(0, 360, 45):
        direction = Vector((math.cos(math.radians(angle)), math.sin(math.radians(angle)), 0.0))
        part.box((0.03, 0.03, 0.6), direction * 0.25 + Vector((0.0, 0.0, 0.41)), "steel")
    return part.to_object("StreetBin", material)


def fire_hydrant(material):
    part = PartBuilder()
    part.cylinder(0.15, 0.05, (0.0, 0.0, 0.0), "hydrant_paint", segments=8)
    part.cylinder(0.1, 0.5, (0.0, 0.0, 0.05), "hydrant_paint")
    part.cylinder(0.125, 0.05, (0.0, 0.0, 0.52), "hydrant_paint", segments=8)
    part.dome(0.1, (0.0, 0.0, 0.57), "hydrant_paint")
    part.cylinder(0.025, 0.06, (0.0, 0.0, 0.66), "brass", segments=5)
    for side in (-1.0, 1.0):
        part.cylinder(0.04, 0.09, (side * 0.09, 0.0, 0.38), "hydrant_paint", axis=Vector((side, 0.0, 0.0)))
        part.cylinder(0.045, 0.025, (side * 0.18, 0.0, 0.38), "brass", segments=6, axis=Vector((side, 0.0, 0.0)))
    part.cylinder(0.055, 0.08, (0.0, -0.09, 0.34), "hydrant_paint", axis=Vector((0.0, -1.0, 0.0)))
    part.cylinder(0.06, 0.03, (0.0, -0.17, 0.34), "brass", segments=6, axis=Vector((0.0, -1.0, 0.0)))
    return part.to_object("FireHydrant", material)


def mailbox(material):
    part = PartBuilder()
    for x in (-0.17, 0.17):
        for y in (-0.15, 0.15):
            part.box((0.04, 0.04, 0.4), (x, y, 0.2), "mailbox_paint")
    part.box((0.46, 0.4, 0.62), (0.0, 0.0, 0.71), "mailbox_paint")
    part.cylinder(0.2, 0.46, (-0.23, 0.0, 1.02), "mailbox_paint", segments=24, axis=Vector((1.0, 0.0, 0.0)))
    part.box((0.26, 0.02, 0.035), (0.0, -0.205, 1.0), "slot")
    part.box((0.3, 0.012, 0.02), (0.0, -0.21, 1.04), "steel")
    part.box((0.18, 0.012, 0.12), (0.0, -0.205, 0.7), "steel")
    return part.to_object("Mailbox", material)


def letters_object(name, text, material):
    curve = bpy.data.curves.new(name, type="FONT")
    curve.body = text
    curve.size = LETTER_SIZE
    curve.extrude = LETTER_DEPTH * 0.5
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve_object = bpy.data.objects.new(name, curve)
    bpy.context.scene.collection.objects.link(curve_object)
    curve_object.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = curve_object.evaluated_get(depsgraph)
    mesh = bpy.data.meshes.new_from_object(evaluated, depsgraph=depsgraph)
    mesh.transform(curve_object.matrix_world)
    bpy.data.objects.remove(curve_object)
    bpy.data.curves.remove(curve)
    mesh.materials.clear()
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def shop_sign(definition, material):
    glow = glow_material(definition["name"] + "_Glow", definition["glow"], definition["strength"])
    letters = letters_object(definition["name"] + "_Glow", definition["text"], glow)
    width = max(vert.co.x for vert in letters.data.vertices) - min(vert.co.x for vert in letters.data.vertices)
    board_width = width + SIGN_PADDING * 2.0
    part = PartBuilder()
    part.box((board_width, SIGN_DEPTH, SIGN_HEIGHT), (0.0, -SIGN_DEPTH * 0.5, SIGN_HEIGHT * 0.5), "sign_board")
    frame_y = -SIGN_DEPTH - 0.005
    part.box((board_width + 0.01, 0.02, SIGN_FRAME), (0.0, frame_y, SIGN_FRAME * 0.5), "sign_frame")
    part.box((board_width + 0.01, 0.02, SIGN_FRAME), (0.0, frame_y, SIGN_HEIGHT - SIGN_FRAME * 0.5), "sign_frame")
    part.box((SIGN_FRAME, 0.02, SIGN_HEIGHT), (-board_width * 0.5, frame_y, SIGN_HEIGHT * 0.5), "sign_frame")
    part.box((SIGN_FRAME, 0.02, SIGN_HEIGHT), (board_width * 0.5, frame_y, SIGN_HEIGHT * 0.5), "sign_frame")
    board = part.to_object(definition["name"], material)
    letters.data.transform(Matrix.Translation((0.0, -SIGN_DEPTH - LETTER_DEPTH * 0.5, SIGN_HEIGHT * 0.5)))
    letters.parent = board
    return board


def cafe_front(material):
    half_width = CAFE_WIDTH * 0.5
    front = -CAFE_FRONT_DEPTH
    part = PartBuilder()
    part.box((CAFE_WIDTH, CAFE_FRONT_DEPTH, CAFE_PLINTH), (0.0, front * 0.5, CAFE_PLINTH * 0.5), "stone")
    fascia_height = CAFE_FASCIA_TOP - CAFE_FASCIA_BOTTOM
    part.box((CAFE_WIDTH, CAFE_FRONT_DEPTH, fascia_height), (0.0, front * 0.5, CAFE_FASCIA_BOTTOM + fascia_height * 0.5), "wood_dark")
    part.box((CAFE_WIDTH + 0.06, CAFE_FRONT_DEPTH + 0.04, 0.05), (0.0, front * 0.5 - 0.02, CAFE_FASCIA_TOP + 0.025), "stone")
    for pilaster_x in CAFE_PILASTERS:
        part.box((0.2, CAFE_FRONT_DEPTH, CAFE_FASCIA_BOTTOM), (pilaster_x, front * 0.5, CAFE_FASCIA_BOTTOM * 0.5), "wood_dark")

    for left, right in CAFE_WINDOWS:
        width = right - left
        center = (left + right) * 0.5
        part.box((width, 0.06, 0.05), (center, -0.03, CAFE_TRANSOM), "wood_dark")
        part.box((width, 0.08, 0.04), (center, -0.06, CAFE_PLINTH + 0.02), "wood_dark")
        if width > 2.0:
            part.box((0.06, 0.06, CAFE_FASCIA_BOTTOM - CAFE_PLINTH), (center, -0.03, (CAFE_FASCIA_BOTTOM + CAFE_PLINTH) * 0.5), "wood_dark")
        glass_height = CAFE_FASCIA_BOTTOM - CAFE_PLINTH
        part.box((width, 0.01, glass_height), (center, -0.01, CAFE_PLINTH + glass_height * 0.5), "glass_dark")

    door_left, door_right = CAFE_DOOR
    door_width = door_right - door_left
    door_center = (door_left + door_right) * 0.5
    part.box((door_width, 0.06, CAFE_FASCIA_BOTTOM), (door_center, -0.05, CAFE_FASCIA_BOTTOM * 0.5), "wood_dark")
    part.box((0.03, 0.04, 0.45), (door_left + 0.12, -0.1, 1.05), "brass")
    part.box((door_width - 0.3, 0.01, 0.85), (door_center, -0.085, 1.45), "glass_dark")

    run = AWNING_TOP[0] - AWNING_FRONT[0]
    drop = AWNING_TOP[1] - AWNING_FRONT[1]
    length = math.hypot(run, drop)
    tilt = math.atan2(drop, run)
    middle_y = (AWNING_TOP[0] + AWNING_FRONT[0]) * 0.5
    middle_z = (AWNING_TOP[1] + AWNING_FRONT[1]) * 0.5
    stripe_count = int(round((CAFE_WIDTH - 0.4) / AWNING_STRIPE))
    stripe_width = (CAFE_WIDTH - 0.4) / stripe_count
    for index in range(stripe_count):
        stripe_x = -half_width + 0.2 + stripe_width * (index + 0.5)
        swatch = "awning_red" if index % 2 == 0 else "awning_cream"
        part.box((stripe_width, length, 0.02), (stripe_x, middle_y, middle_z), swatch, tilt=tilt)
        part.box((stripe_width, 0.015, AWNING_VALANCE), (stripe_x, AWNING_FRONT[0], AWNING_FRONT[1] - AWNING_VALANCE * 0.5), swatch)
    for side in (-1.0, 1.0):
        arm_x = side * (half_width - 0.25)
        part.box((0.025, length, 0.025), (arm_x, middle_y, middle_z - 0.03), "iron", tilt=tilt)

    return part.to_object("CafeFront", material)


def sandwich_board(material):
    part = PartBuilder()
    lean = math.radians(12.0)
    for side in (-1.0, 1.0):
        offset_y = side * 0.1
        part.box((0.56, 0.03, 0.9), (0.0, offset_y, 0.44), "wood_dark", tilt=side * lean)
        part.box((0.46, 0.035, 0.66), (0.0, offset_y + side * 0.002, 0.48), "chalk", tilt=side * lean)
    part.box((0.5, 0.012, 0.012), (0.0, 0.0, 0.3), "steel")
    return part.to_object("SandwichBoard", material)


def planter(material):
    part = PartBuilder()
    part.box((0.5, 0.5, 0.45), (0.0, 0.0, 0.225), "stone")
    part.box((0.54, 0.54, 0.04), (0.0, 0.0, 0.45), "stone")
    part.box((0.44, 0.44, 0.02), (0.0, 0.0, 0.46), "soil")
    for offset, radius in (((0.0, 0.0, 0.75), 0.28), ((0.08, -0.05, 1.0), 0.2), ((-0.06, 0.04, 1.15), 0.14)):
        result = bmesh.ops.create_icosphere(part.mesh, subdivisions=2, radius=radius, matrix=Matrix.Translation(Vector(offset)))
        part.paint(result["verts"], "leaf")
    part.cylinder(0.025, 0.4, (0.0, 0.0, 0.46), "wood_dark", segments=6)
    return part.to_object("Planter", material)


def juliet_balcony(material):
    part = PartBuilder()
    part.box((BALCONY_WIDTH, BALCONY_DEPTH, 0.08), (0.0, -BALCONY_DEPTH * 0.5, 0.04), "stone")
    for bracket_x in (-BALCONY_WIDTH * 0.35, BALCONY_WIDTH * 0.35):
        part.box((0.06, BALCONY_DEPTH * 0.7, 0.16), (bracket_x, -BALCONY_DEPTH * 0.35, -0.08), "stone")
    rail_y = -BALCONY_DEPTH + 0.04
    rail_span = BALCONY_WIDTH - 0.08
    part.box((rail_span, 0.035, 0.035), (0.0, rail_y, BALCONY_RAIL_HEIGHT), "iron")
    part.box((rail_span, 0.025, 0.025), (0.0, rail_y, 0.16), "iron")
    for side in (-1.0, 1.0):
        part.box((0.03, BALCONY_DEPTH - 0.04, 0.03), (side * rail_span * 0.5, rail_y * 0.5, BALCONY_RAIL_HEIGHT), "iron")
        part.box((0.035, 0.035, BALCONY_RAIL_HEIGHT - 0.08), (side * rail_span * 0.5, rail_y, 0.08 + (BALCONY_RAIL_HEIGHT - 0.08) * 0.5), "iron")
    baluster_count = int(rail_span / BALUSTER_SPACING)
    for index in range(1, baluster_count):
        baluster_x = -rail_span * 0.5 + rail_span * index / baluster_count
        part.cylinder(0.011, BALCONY_RAIL_HEIGHT - 0.08, (baluster_x, rail_y, 0.08), "iron", segments=6)
    return part.to_object("JulietBalcony", material)


def roof_cornice(material):
    part = PartBuilder()
    part.box((CORNICE_LENGTH, 0.4, 0.18), (0.0, -0.2, -0.09), "stone")
    part.box((CORNICE_LENGTH, 0.3, 0.14), (0.0, -0.15, -0.25), "stone")
    part.box((CORNICE_LENGTH, 0.18, 0.12), (0.0, -0.09, -0.38), "stone")
    part.box((CORNICE_LENGTH, 0.1, 0.22), (0.0, -0.05, 0.11), "stone")
    return part.to_object("RoofCornice", material)


def drainpipe_segment(material):
    part = PartBuilder()
    part.cylinder(DRAINPIPE_RADIUS, DRAINPIPE_SEGMENT, (0.0, -DRAINPIPE_OFFSET, 0.0), "iron", segments=10)
    part.cylinder(DRAINPIPE_RADIUS * 1.25, 0.08, (0.0, -DRAINPIPE_OFFSET, DRAINPIPE_SEGMENT - 0.08), "iron", segments=10)
    part.box((0.04, DRAINPIPE_OFFSET, 0.04), (0.0, -DRAINPIPE_OFFSET * 0.5, DRAINPIPE_SEGMENT * 0.5), "iron")
    part.cylinder(DRAINPIPE_RADIUS * 1.3, 0.05, (0.0, -DRAINPIPE_OFFSET, DRAINPIPE_SEGMENT * 0.5 - 0.025), "iron", segments=10)
    return part.to_object("DrainpipeSegment", material)


def drainpipe_shoe(material):
    part = PartBuilder()
    part.cylinder(DRAINPIPE_RADIUS, 0.35, (0.0, -DRAINPIPE_OFFSET, 0.2), "iron", segments=10)
    part.cylinder(DRAINPIPE_RADIUS, 0.22, (0.0, -DRAINPIPE_OFFSET, 0.2), "iron", segments=10, axis=Vector((0.0, -1.0, 0.0)))
    part.cylinder(DRAINPIPE_RADIUS * 1.25, 0.05, (0.0, -DRAINPIPE_OFFSET - 0.2, 0.2), "iron", segments=10, axis=Vector((0.0, -1.0, 0.0)))
    return part.to_object("DrainpipeShoe", material)


def manhole_cover(material):
    part = PartBuilder()
    part.cylinder(MANHOLE_RADIUS + 0.04, 0.012, (0.0, 0.0, 0.0), "steel", segments=24)
    part.cylinder(MANHOLE_RADIUS, 0.022, (0.0, 0.0, 0.0), "cast_iron", segments=24)
    for offset in (-0.2, -0.1, 0.0, 0.1, 0.2):
        rib_length = 2.0 * math.sqrt(max(MANHOLE_RADIUS * MANHOLE_RADIUS - offset * offset, 0.0)) - 0.08
        part.box((rib_length, 0.025, 0.008), (0.0, offset, 0.026), "cast_iron")
        part.box((0.025, rib_length, 0.008), (offset, 0.0, 0.026), "cast_iron")
    return part.to_object("ManholeCover", material)


def roof_antenna(material):
    part = PartBuilder()
    part.box((0.3, 0.3, 0.04), (0.0, 0.0, 0.02), "cast_iron")
    part.cylinder(0.02, ANTENNA_HEIGHT, (0.0, 0.0, 0.04), "steel", segments=8)
    for height, boom_length in ANTENNA_BOOMS:
        part.box((boom_length, 0.02, 0.02), (0.0, 0.0, height), "steel")
        element_count = int(boom_length / ANTENNA_ELEMENT_SPACING)
        for index in range(element_count + 1):
            element_x = -boom_length * 0.5 + boom_length * index / element_count
            element_length = 0.5 - 0.2 * index / element_count
            part.box((0.012, element_length, 0.012), (element_x, 0.0, height + 0.016), "steel")
    strut_reach = 0.5
    strut_top = 1.0
    strut_length = math.hypot(strut_reach, strut_top)
    strut_tilt = math.atan2(strut_top, strut_reach)
    for side in (-1.0, 1.0):
        part.box((0.015, strut_length, 0.015), (0.0, side * strut_reach * 0.5, 0.04 + strut_top * 0.5), "steel", tilt=-side * strut_tilt)
    return part.to_object("RoofAntenna", material)


def roof_chimney(material):
    part = PartBuilder()
    part.box((0.6, 0.6, 1.2), (0.0, 0.0, 0.6), "brick_dark")
    part.box((0.7, 0.7, 0.06), (0.0, 0.0, 1.23), "stone")
    for pot_x in (-0.14, 0.14):
        part.cylinder(0.09, 0.3, (pot_x, 0.0, 1.26), "concrete", segments=12, top_radius=0.075)
    return part.to_object("RoofChimney", material)


def roof_vent_pipe(material):
    part = PartBuilder()
    part.box((0.3, 0.3, 0.08), (0.0, 0.0, 0.04), "cast_iron")
    part.cylinder(0.08, 1.1, (0.0, 0.0, 0.08), "steel", segments=12)
    part.cylinder(0.18, 0.14, (0.0, 0.0, 1.24), "steel", segments=12, top_radius=0.03)
    for angle in (0.0, 120.0, 240.0):
        direction = Vector((math.cos(math.radians(angle)), math.sin(math.radians(angle)), 0.0))
        part.box((0.015, 0.015, 0.08), direction * 0.07 + Vector((0.0, 0.0, 1.2)), "steel")
    return part.to_object("RoofVentPipe", material)


def export(root, directory):
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for child in root.children:
        child.select_set(True)
    path = os.path.join(directory, root.name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, path_mode="STRIP", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, add_leaf_bones=False)
    print("EXPORTED", path)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:]
    model_directory = arguments[0]
    texture_directory = arguments[1]
    os.makedirs(model_directory, exist_ok=True)
    os.makedirs(texture_directory, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    rng = np.random.default_rng(SEED)
    albedo, mask = build_atlas(rng)
    albedo_path = os.path.join(texture_directory, ATLAS_NAME + "_Albedo.png")
    save_image(albedo, albedo_path, "sRGB")
    save_image(mask, os.path.join(texture_directory, ATLAS_NAME + "_Mask.png"), "Non-Color")
    material = atlas_material(albedo_path)

    roots = [street_bin(material), fire_hydrant(material), mailbox(material)]
    roots += [shop_sign(definition, material) for definition in SIGNS]
    roots += [cafe_front(material), sandwich_board(material), planter(material), juliet_balcony(material)]
    roots += [roof_cornice(material), drainpipe_segment(material), drainpipe_shoe(material)]
    roots += [manhole_cover(material), roof_antenna(material), roof_chimney(material), roof_vent_pipe(material)]
    for root in roots:
        export(root, model_directory)


if __name__ == "__main__":
    main()
