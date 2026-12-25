import bmesh
import numpy
from mathutils import Vector

from humanoid_rig import BONE_PREFIX, SIDE_SIGNS

SKIN_MATERIAL = "N00_000_00_Body_00_SKIN"
SLEEVE_MATERIAL = "N00_007_02_Tops_01_CLOTH"
COVERED_ARM_WEIGHT = 0.99
SLEEVE_FOREARM_WEIGHT = 0.5
CUFF_MARGIN = 0.01
SKIN_INSET = 0.01
MIN_INSET_RADIUS_FRACTION = 0.5
REMOVED_MARKER = "covered_skin_removed"


def material_index(mesh_object, prefix):
    indices = [index for index, material in enumerate(mesh_object.data.materials) if material and material.name.startswith(prefix)]
    assert len(indices) == 1, f"{mesh_object.name} needs exactly one material named {prefix}*, found {len(indices)}"
    return indices[0]


def group_weight(vertex, group_index):
    return sum(item.weight for item in vertex.groups if item.group == group_index)


def forearm_frame(rig, side):
    elbow = rig.heads[f"{side}_LowerArm"]
    wrist = rig.heads[f"{side}_Hand"]
    direction = wrist - elbow
    return elbow, direction / numpy.linalg.norm(direction)


def cuff_end(mesh_object, side_groups, elbow, direction, sleeve_vertices):
    """Distance from the elbow to the open end of the sleeve, along the forearm."""
    lower_arm = side_groups["LowerArm"]
    along = [numpy.dot(numpy.array(mesh_object.matrix_world @ mesh_object.data.vertices[index].co) - elbow, direction)
             for index in sleeve_vertices if group_weight(mesh_object.data.vertices[index], lower_arm) > SLEEVE_FOREARM_WEIGHT]
    assert along, f"{mesh_object.name} has no sleeve around the {side_groups['side']} forearm"
    return max(along)


def covered_vertices(mesh_object, rig, side, skin_vertices, sleeve_vertices):
    """Skin bound to the arm that stays inside the sleeve, with how far each lies along the forearm."""
    groups = {name: mesh_object.vertex_groups[f"{BONE_PREFIX}{side}_{name}"].index for name in ("UpperArm", "LowerArm")}
    groups["side"] = side
    elbow, direction = forearm_frame(rig, side)
    covered_end = cuff_end(mesh_object, groups, elbow, direction, sleeve_vertices) - CUFF_MARGIN
    covered = {}
    for index in skin_vertices:
        vertex = mesh_object.data.vertices[index]
        arm_weight = group_weight(vertex, groups["UpperArm"]) + group_weight(vertex, groups["LowerArm"])
        along = numpy.dot(numpy.array(mesh_object.matrix_world @ vertex.co) - elbow, direction)
        if arm_weight >= COVERED_ARM_WEIGHT and along < covered_end:
            covered[index] = (along, group_weight(vertex, groups["LowerArm"]) >= COVERED_ARM_WEIGHT)
    return covered, elbow, direction


def inset_toward_forearm(mesh_object, index, elbow, direction, along):
    """Pulls a covered skin vertex toward the forearm axis so it cannot poke through the sleeve wall."""
    world = mesh_object.matrix_world
    point = numpy.array(world @ mesh_object.data.vertices[index].co)
    axis_point = elbow + direction * along
    radial = point - axis_point
    radius = numpy.linalg.norm(radial)
    if radius <= 0.0:
        return
    inset_radius = max(radius - SKIN_INSET, radius * MIN_INSET_RADIUS_FRACTION)
    moved = axis_point + radial * (inset_radius / radius)
    mesh_object.data.vertices[index].co = world.inverted() @ Vector(moved)


def remove_covered_skin(mesh_object, rig):
    """Deletes arm skin hidden by the sleeves and tucks the rest of it inside, so it never shows through the cloth."""
    if mesh_object.get(REMOVED_MARKER):
        return 0
    assert mesh_object.data.shape_keys is None, f"{mesh_object.name} has shape keys; covered skin removal edits the base mesh only"
    skin = material_index(mesh_object, SKIN_MATERIAL)
    sleeve = material_index(mesh_object, SLEEVE_MATERIAL)
    polygons = mesh_object.data.polygons
    skin_vertices = {index for polygon in polygons if polygon.material_index == skin for index in polygon.vertices}
    sleeve_vertices = {index for polygon in polygons if polygon.material_index == sleeve for index in polygon.vertices}
    assert not skin_vertices & sleeve_vertices, f"{mesh_object.name} shares vertices between skin and sleeve"

    covered = set()
    for side in SIDE_SIGNS:
        side_covered, elbow, direction = covered_vertices(mesh_object, rig, side, skin_vertices, sleeve_vertices)
        for index, (along, on_forearm) in side_covered.items():
            if on_forearm and along > 0.0:
                inset_toward_forearm(mesh_object, index, elbow, direction, along)
        covered.update(side_covered)

    mesh = bmesh.new()
    mesh.from_mesh(mesh_object.data)
    mesh.verts.ensure_lookup_table()
    hidden_faces = [face for face in mesh.faces if face.material_index == skin and all(vertex.index in covered for vertex in face.verts)]
    bmesh.ops.delete(mesh, geom=hidden_faces, context="FACES_ONLY")
    loose = [vertex for vertex in mesh.verts if vertex.index in covered and not vertex.link_faces]
    bmesh.ops.delete(mesh, geom=loose, context="VERTS")
    mesh.to_mesh(mesh_object.data)
    mesh.free()
    mesh_object.data.update()
    mesh_object[REMOVED_MARKER] = True
    return len(hidden_faces)
