import copy

import numpy
from mathutils.bvhtree import BVHTree

from character_geometry import SOLE_HEIGHT, CharacterGeometry, SignedDistanceGrid, confirmed_distance, layered_distance, signed_distance, surface_tree

HAND_PARTS = ("Hand", "Index", "Middle", "Ring", "Little", "Thumb")
CLOTH_BONES = ("Skirt", "Cardigan", "Apron", "Ribbon")
TRUNK_ROLES = ("C_Hips", "C_Spine", "C_Chest", "C_UpperChest", "C_Neck", "L_UpperLeg", "R_UpperLeg")
GRID_STEP = 0.01
RAY_VOTE_DISTANCE = 0.025
FREE_SPACE = 0.05
FACE_SKIN = "Face_00_SKIN"
MAXIMUM_TESTED_VERTICES = 700


def near_surface_distance(tree, point):
    """Costly ray votes only where the sign can matter for a contact."""
    distance = signed_distance(tree, point)
    return confirmed_distance(tree, point) if abs(distance) > RAY_VOTE_DISTANCE else layered_distance(tree, point)


def face_tree(face, points):
    """Search tree of the facial skin only, without eyes, teeth and the inside of the mouth."""
    skin = {index for index, slot in enumerate(face.material_slots) if FACE_SKIN in slot.name}
    faces = [tuple(polygon.vertices) for polygon in face.data.polygons if polygon.material_index in skin]
    assert faces, "The face has no skin material"
    return BVHTree.FromPolygons([tuple(point) for point in points], faces)


class BoundedGrid(SignedDistanceGrid):
    """Reports free space outside its box instead of repeating the border values."""

    def sample(self, points):
        high = self.low + (self.shape - 1) * self.step
        inside = ((points >= self.low) & (points <= high)).all(axis=-1)
        return numpy.where(inside, super().sample(points), FREE_SPACE)

    @staticmethod
    def union(grids, margin):
        """One grid with the nearest of several surfaces measured in the same box, thickened by a margin."""
        joined = copy.copy(grids[0])
        assert all(numpy.array_equal(grid.shape, joined.shape) and numpy.allclose(grid.low, joined.low) for grid in grids)
        joined.values = numpy.minimum.reduce([grid.values for grid in grids]) - margin
        return joined


class ClothedGeometry(CharacterGeometry):
    """Character surfaces made of any number of garment meshes; loose cloth bones count as part of the trunk."""

    def __init__(self, scene_objects, mesh_names):
        self.meshes = [scene_objects[name] for name in mesh_names]
        self.roles = [self._cloth_roles(mesh) for mesh in self.meshes]
        self.faces = [[tuple(polygon.vertices) for polygon in mesh.data.polygons] for mesh in self.meshes]
        self.rest_points = [self._points(mesh, mesh.data) for mesh in self.meshes]
        self.body_points = self.rest_points[0]
        self.body_roles = numpy.array(self.roles[0])

    @staticmethod
    def _cloth_roles(mesh):
        names = [group.name for group in mesh.vertex_groups]
        roles = []
        for vertex in mesh.data.vertices:
            strongest = max(vertex.groups, key=lambda item: item.weight, default=None)
            name = names[strongest.group] if strongest else ""
            if name.startswith("J_Bip_"):
                roles.append(name[len("J_Bip_"):])
            else:
                roles.append("C_Hips" if any(part in name for part in CLOTH_BONES) else "")
        return roles

    def vertices_of(self, role):
        """Skin and sleeves together: the arms of some characters exist only as cloth."""
        return numpy.concatenate([points[numpy.array(roles) == role] for points, roles in zip(self.rest_points, self.roles)])

    def sole_points(self, side):
        own = {part: self.body_points[self.body_roles == f"{side}_{part}"] for part in ("Foot", "ToeBase")}
        return {part: points[points[:, 2] < SOLE_HEIGHT] for part, points in own.items()}

    def trees(self, posed, allowed, garments=None):
        """One search tree per garment that has faces on the allowed roles."""
        found = []
        for mesh, points, faces, roles in zip(self.meshes, posed, self.faces, self.roles):
            if garments and mesh.name not in garments:
                continue
            usable = {role for role in roles if allowed(role)}
            if any(all(roles[index] in usable for index in face) for face in faces):
                found.append(surface_tree(points, faces, roles, usable))
        assert found, "No garment covers the requested part"
        return found

    def grid(self, posed, allowed, low, high, garments=None, step=GRID_STEP):
        trees = self.trees(posed, allowed, garments)
        return BoundedGrid(trees, numpy.array(low), numpy.array(high), step, distance=near_surface_distance)

    @staticmethod
    def is_trunk(role):
        return role in TRUNK_ROLES

    @staticmethod
    def is_arm(side):
        return lambda role: role.startswith(side + "_") and "Leg" not in role and "Foot" not in role and "Toe" not in role

    def arm_depths(self, depsgraph, side, parts, elbow_height=None):
        """Deepest skin or sleeve vertex of the given arm parts inside the clothes and the opposite arm, in meters."""
        posed = self.posed_points(depsgraph)
        prefixes = tuple(f"{side}_{part}" for part in parts)
        points = numpy.concatenate([cloud[[role.startswith(prefixes) for role in roles]] for cloud, roles in zip(posed, self.roles)])
        if elbow_height is not None:
            points = points[points[:, 2] < elbow_height]
        points = points[:: max(1, len(points) // MAXIMUM_TESTED_VERTICES)]
        if not len(points):
            return {}
        other = "R" if side == "L" else "L"
        result = {}
        for name, allowed in (("clothes", self.is_trunk), ("other arm", self.is_arm(other))):
            trees = self.trees(posed, allowed)
            result[name] = -min(confirmed_distance(tree, point) for point in points for tree in trees)
        return result
