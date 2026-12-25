import numpy

from humanoid_rig import BONE_PREFIX, FINGERS, SIDE_SIGNS

WRIST_MARGIN = 0.04
WEIGHT_EPSILON = 1e-4
STORED_CUFFS = "cuff_vertices_"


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


def bind_cuffs_to_forearms(mesh_object, rig):
    """Moves the hand influence of the sleeve cuffs to the forearm so bending the wrist cannot tear them off."""
    if all(STORED_CUFFS + side in mesh_object for side in SIDE_SIGNS):
        return {side: list(mesh_object[STORED_CUFFS + side]) for side in SIDE_SIGNS}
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
        mesh_object[STORED_CUFFS + side] = vertices
    return bound


def cuff_shift(rig, rest_points, posed_points, armature, side, vertices):
    """Largest movement of the cuff relative to the forearm it surrounds, in meters."""
    bone = armature.pose.bones[f"{BONE_PREFIX}{side}_LowerArm"]
    posed, rest = numpy.array(bone.matrix), numpy.array(bone.bone.matrix_local)
    local_rest = (rest_points[vertices] - rest[:3, 3]) @ rest[:3, :3]
    local_posed = (posed_points[vertices] - posed[:3, 3]) @ posed[:3, :3]
    return float(numpy.linalg.norm(local_posed - local_rest, axis=1).max())
