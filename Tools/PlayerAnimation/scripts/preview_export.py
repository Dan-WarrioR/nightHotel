"""Writes posed vertices, triangles and textures for the preview renderer: blender -b Player_Animations.blend --python preview_export.py -- <folder> [clip,...] [clip list file]"""
import json
import os
import sys

import bpy
import numpy

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(SCRIPTS)
sys.path.insert(0, SCRIPTS)

from clip_writer import activate

HIDDEN_MATERIALS = ("EyeGlow", "FaceDecal")
TEXTURE_LIMIT = 1024
STANDING_STEP = 2


def texture_pixels(material):
    if material is None or material.name.startswith(HIDDEN_MATERIALS):
        return None
    image = next((node.image for node in material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image), None)
    if image is None or not image.size[0]:
        return None
    width, height = image.size
    flat = numpy.empty(width * height * 4, dtype=numpy.float32)
    image.pixels.foreach_get(flat)
    stride = max(1, max(width, height) // TEXTURE_LIMIT)
    pixels = flat.reshape(height, width, 4)
    rows, columns = height // stride, width // stride
    pixels = pixels[:rows * stride, :columns * stride].reshape(rows, stride, columns, stride, 4).mean(axis=(1, 3))
    return (numpy.clip(pixels, 0.0, 1.0) * 255).astype(numpy.uint8)


def export_static(meshes, folder):
    textures, triangles, coordinates, materials, offset = [], [], [], [], 0
    for item in meshes:
        mesh = item.data
        slots = []
        for slot in item.material_slots:
            pixels = texture_pixels(slot.material)
            slots.append(-1 if pixels is None else len(textures))
            if pixels is not None:
                textures.append(pixels)
        mesh.calc_loop_triangles()
        count = len(mesh.loop_triangles)
        corners, loops, slot_index = (numpy.empty(count * size, dtype=numpy.int32) for size in (3, 3, 1))
        mesh.loop_triangles.foreach_get("vertices", corners)
        mesh.loop_triangles.foreach_get("loops", loops)
        mesh.loop_triangles.foreach_get("material_index", slot_index)
        layer = numpy.empty(len(mesh.loops) * 2, dtype=numpy.float32)
        mesh.uv_layers.active.uv.foreach_get("vector", layer)
        material = numpy.array(slots)[slot_index]
        visible = material >= 0
        triangles.append(corners.reshape(-1, 3)[visible] + offset)
        coordinates.append(layer.reshape(-1, 2)[loops.reshape(-1, 3)][visible])
        materials.append(material[visible])
        offset += len(mesh.vertices)
    numpy.savez(os.path.join(folder, "static.npz"), triangles=numpy.concatenate(triangles), uv=numpy.concatenate(coordinates), material=numpy.concatenate(materials), **{f"texture{index}": pixels for index, pixels in enumerate(textures)})


def posed_vertices(meshes, depsgraph):
    clouds = []
    for item in meshes:
        evaluated = item.evaluated_get(depsgraph)
        data = evaluated.to_mesh()
        assert len(data.vertices) == len(item.data.vertices), f"{item.name} changes topology"
        flat = numpy.empty(len(data.vertices) * 3, dtype=numpy.float32)
        data.vertices.foreach_get("co", flat)
        matrix = numpy.array(item.matrix_world, dtype=numpy.float32)
        clouds.append(flat.reshape(-1, 3) @ matrix[:3, :3].T + matrix[:3, 3])
        evaluated.to_mesh_clear()
    return numpy.concatenate(clouds)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:]
    folder = arguments[0]
    os.makedirs(folder, exist_ok=True)
    clip_list = arguments[2] if len(arguments) > 2 else "clips.json"
    with open(os.path.join(ROOT, "animations", "data", clip_list), "r", encoding="utf-8") as handle:
        clips = json.load(handle)
    names = arguments[1].split(",") if len(arguments) > 1 else list(clips)
    armature = bpy.data.objects["Armature"]
    meshes = [child for child in armature.children_recursive if child.type == "MESH"]
    for item in meshes:
        for modifier in item.modifiers:
            modifier.show_viewport = modifier.type == "ARMATURE"
    export_static(meshes, folder)
    for name in names:
        clip = clips[name]
        activate(armature, bpy.data.actions[name])
        step = 1 if any(clip["velocity"]) else STANDING_STEP
        frames = range(0, clip["frames"] + (0 if clip["loop"] else 1), step)
        clouds = []
        for frame in frames:
            bpy.context.scene.frame_set(frame)
            clouds.append(posed_vertices(meshes, bpy.context.evaluated_depsgraph_get()))
        numpy.save(os.path.join(folder, f"{name}.npy"), numpy.stack(clouds))
        print("POSED", name, len(clouds), flush=True)


if __name__ == "__main__":
    main()
