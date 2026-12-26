import numpy

from humanoid_rig import BONE_PREFIX, FINGERS, SIDE_SIGNS

WRIST_MARGIN = 0.04
CUFF_LENGTH = 0.06
WEIGHT_EPSILON = 1e-4
STORED_CUFFS = "cuff_vertices_"
STORED_VERTEX_COUNT = "cuff_vertex_count"


def cuff_vertices(mesh_object, rig, side):
    """Vertices bound to the hand although they lie on the forearm, clearly before the wrist joint."""
    names = [group.name for group in mesh_object.vertex_groups]
    hand_groups = {index for index, name in enumerate(names) if name.startswith(hand_prefixes(side))}
    wrist = rig.heads[f"{side}_Hand"][0] * SIDE_SIGNS[side]
    found = []
    for vertex in mesh_object.data.vertices:
        along = (mesh_object.matrix_world @ vertex.co).x * SIDE_SIGNS[side]
        weight = sum(item.weight for item in vertex.groups if item.group in hand_groups)
        if along < wrist - WRIST_MARGIN and weight > WEIGHT_EPSILON:
            found.append(vertex.index)
    return found, hand_groups


def hand_prefixes(side):
    return tuple(f"{BONE_PREFIX}{side}_{part}" for part in ("Hand", *FINGERS))


def bound_cuff_vertices(mesh_object, rig, side):
    """Forearm vertices just before the wrist, for a mesh whose cuffs were already bound before its vertices were renumbered."""
    names = [group.name for group in mesh_object.vertex_groups]
    forearm = names.index(f"{BONE_PREFIX}{side}_LowerArm")
    hand_groups = {index for index, name in enumerate(names) if name.startswith(hand_prefixes(side))}
    wrist = rig.heads[f"{side}_Hand"][0] * SIDE_SIGNS[side]
    found = []
    for vertex in mesh_object.data.vertices:
        along = (mesh_object.matrix_world @ vertex.co).x * SIDE_SIGNS[side]
        weights = {item.group: item.weight for item in vertex.groups}
        has_hand = any(weights.get(group, 0.0) > WEIGHT_EPSILON for group in hand_groups)
        if wrist - WRIST_MARGIN - CUFF_LENGTH < along < wrist - WRIST_MARGIN and weights.get(forearm, 0.0) > WEIGHT_EPSILON and not has_hand:
            found.append(vertex.index)
    assert found, f"No bound cuff vertices found on the {side} forearm"
    return found


def store_cuffs(mesh_object, bound):
    for side, vertices in bound.items():
        mesh_object[STORED_CUFFS + side] = vertices
    mesh_object[STORED_VERTEX_COUNT] = len(mesh_object.data.vertices)


def bind_cuffs_to_forearms(mesh_object, rig):
    """Moves the hand influence of the sleeve cuffs to the forearm so bending the wrist cannot tear them off."""
    if all(STORED_CUFFS + side in mesh_object for side in SIDE_SIGNS):
        if mesh_object.get(STORED_VERTEX_COUNT) == len(mesh_object.data.vertices):
            return {side: list(mesh_object[STORED_CUFFS + side]) for side in SIDE_SIGNS}
        bound = {side: bound_cuff_vertices(mesh_object, rig, side) for side in SIDE_SIGNS}
        print("CUFFS rebuilt after the mesh changed:", {side: len(vertices) for side, vertices in bound.items()})
        store_cuffs(mesh_object, bound)
        return bound
    bound = {}
    for side in SIDE_SIGNS:
        vertices, hand_groups = cuff_vertices(mesh_object, rig, side)
        forearm = mesh_object.vertex_groups[f"{BONE_PREFIX}{side}_LowerArm"]
        for index in vertices:
            influences = [(item.group, item.weight) for item in mesh_object.data.vertices[index].groups if item.group in hand_groups]
            for group, _ in influences:
                mesh_object.vertex_groups[group].remove([index])
            forearm.add([index], sum(weight for _, weight in influences), "ADD")
        bound[side] = vertices
    store_cuffs(mesh_object, bound)
    return bound


def cuff_shift(rig, rest_points, posed_points, armature, side, vertices):
    """Largest movement of the cuff relative to the forearm it surrounds, in meters."""
    bone = armature.pose.bones[f"{BONE_PREFIX}{side}_LowerArm"]
    posed, rest = numpy.array(bone.matrix), numpy.array(bone.bone.matrix_local)
    local_rest = (rest_points[vertices] - rest[:3, 3]) @ rest[:3, :3]
    local_posed = (posed_points[vertices] - posed[:3, 3]) @ posed[:3, :3]
    return float(numpy.linalg.norm(local_posed - local_rest, axis=1).max())
