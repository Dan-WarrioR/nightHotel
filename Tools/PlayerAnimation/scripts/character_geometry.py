import bpy
import numpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from humanoid_rig import BONE_PREFIX, HumanoidRig

GRID_STEP = 0.0125
GRID_LOW = numpy.array([-0.36, -0.36, 0.55])
GRID_HIGH = numpy.array([0.36, 0.30, 1.48])
WAIST_STEP = 0.007
WAIST_LOW = numpy.array([0.02, -0.18, 0.86])
WAIST_HIGH = numpy.array([0.23, 0.16, 1.17])
NECK_STEP = 0.008
NECK_LOW = numpy.array([-0.22, -0.17, 1.3])
NECK_HIGH = numpy.array([0.06, 0.16, 1.54])
FRONT_STEP = 0.008
FRONT_LOW = numpy.array([-0.04, -0.21, 0.9])
FRONT_HIGH = numpy.array([0.2, -0.03, 1.3])
ARM_GRID_STEP = 0.008
ARM_GRID_MARGIN = 0.05
BADGE_MARGIN = 0.003
HAND_GRID_STEP = 0.005
HAND_GRID_MARGIN = 0.025
SOLE_HEIGHT = 0.012
TORSO_ROLES = ("C_Hips", "C_Spine", "C_Chest", "C_UpperChest", "C_Neck", "L_UpperLeg", "R_UpperLeg")
BODY_MESHES = ("Body", "VestDetails")
BADGE_MESH = "NameTag"
ENCLOSURE_RAYS = [Vector((x - 1, y - 1, z - 1)).normalized() for x, y, z in numpy.ndindex(3, 3, 3) if (x, y, z) != (1, 1, 1)]
ENCLOSURE_SHARE = 0.5


def load_rig(armature):
    bones = [bone for bone in armature.data.bones if bone.name.startswith(BONE_PREFIX)]
    role = lambda name: name[len(BONE_PREFIX):]
    rest = {role(b.name): numpy.array(b.matrix_local.to_3x3()) for b in bones}
    heads = {role(b.name): numpy.array(b.head_local) for b in bones}
    parents = {role(b.name): role(b.parent.name) if b.parent and b.parent.name.startswith(BONE_PREFIX) else None for b in bones}
    return HumanoidRig(rest, heads, parents)


class SignedDistanceGrid:
    """Distance to a surface, negative inside, sampled trilinearly."""

    def __init__(self, trees, low=GRID_LOW, high=GRID_HIGH, step=GRID_STEP, confirm_sign=False, distance=None):
        self.low, self.step = numpy.array(low), step
        trees = list(trees)
        axes = [numpy.arange(first, last + step, step) for first, last in zip(low, high)]
        self.shape = numpy.array([len(axis) for axis in axes])
        points = numpy.stack(numpy.meshgrid(*axes, indexing="ij"), axis=-1).reshape(-1, 3)
        distance = distance or (confirmed_distance if confirm_sign else signed_distance)
        values = numpy.empty(len(points))
        for index, point in enumerate(points):
            values[index] = min(distance(tree, point) for tree in trees)
        self.values = values.reshape(self.shape)

    def sample(self, points):
        scaled = numpy.clip((points - self.low) / self.step, 0.0, self.shape - 1.001)
        cell = scaled.astype(int)
        weight = scaled - cell
        total = 0.0
        for corner in numpy.ndindex(2, 2, 2):
            factor = numpy.prod(numpy.where(corner, weight, 1.0 - weight), axis=-1)
            index = cell + corner
            total = total + factor * self.values[index[..., 0], index[..., 1], index[..., 2]]
        return total


class RefinedTorsoGrid:
    """The whole torso, with the finer waist grid used on both sides wherever it applies."""

    def __init__(self, torso, waist):
        self.torso, self.waist = torso, waist
        self.low = waist.low
        self.high = waist.low + (waist.shape - 1) * waist.step

    def sample(self, points):
        mirrored = numpy.array(points)
        mirrored[..., 0] = numpy.abs(points[..., 0])
        inside = ((mirrored >= self.low) & (mirrored <= self.high)).all(axis=-1)
        return numpy.where(inside, self.waist.sample(mirrored), self.torso.sample(points))


def signed_distance(tree, point):
    location, normal, _, distance = tree.find_nearest(point)
    if location is None:
        return 1.0
    offset = numpy.asarray(point) - numpy.asarray(location)
    return distance if offset @ numpy.asarray(normal) >= 0.0 else -distance


def is_enclosed(tree, point):
    """Ray vote that rejects the ambiguous sign of the distance near open mesh borders."""
    leaving = 0
    for direction in ENCLOSURE_RAYS:
        location, normal, _, _ = tree.ray_cast(point, direction)
        leaving += location is not None and normal.dot(direction) > 0.0
    return leaving >= len(ENCLOSURE_RAYS) * ENCLOSURE_SHARE


def confirmed_distance(tree, point):
    distance = signed_distance(tree, point)
    return distance if distance >= 0.0 or is_enclosed(tree, point) else -distance


def layered_distance(tree, point):
    """Signed only by the ray vote, for places where cloth layers overlap and normals are unreliable."""
    distance = abs(signed_distance(tree, point))
    return -distance if is_enclosed(tree, point) else distance


def depth_inside(tree, point):
    return max(0.0, -confirmed_distance(tree, point))


def dominant_roles(mesh_object):
    names = [group.name for group in mesh_object.vertex_groups]
    roles = []
    for vertex in mesh_object.data.vertices:
        strongest = max(vertex.groups, key=lambda item: item.weight, default=None)
        name = names[strongest.group] if strongest else ""
        roles.append(name[len(BONE_PREFIX):] if name.startswith(BONE_PREFIX) else "")
    return roles


def surface_tree(points, faces, roles, allowed_roles):
    allowed = [role in allowed_roles for role in roles]
    kept = [face for face in faces if all(allowed[index] for index in face)]
    assert kept, "No torso faces found"
    return BVHTree.FromPolygons([tuple(p) for p in points], kept)


class CharacterGeometry:
    def __init__(self, scene_objects):
        self.meshes = [scene_objects[name] for name in BODY_MESHES]
        self.roles = [dominant_roles(mesh) for mesh in self.meshes]
        self.faces = [[tuple(polygon.vertices) for polygon in mesh.data.polygons] for mesh in self.meshes]
        self.rest_points = [self._points(mesh, mesh.data) for mesh in self.meshes]
        self.badge = scene_objects[BADGE_MESH]
        self.badge_faces = [tuple(polygon.vertices) for polygon in self.badge.data.polygons]
        self.body_points = self.rest_points[0]
        self.body_roles = numpy.array(self.roles[0])

    @staticmethod
    def _points(mesh_object, data):
        flat = numpy.empty(len(data.vertices) * 3)
        data.vertices.foreach_get("co", flat)
        matrix = numpy.array(mesh_object.matrix_world)
        return flat.reshape(-1, 3) @ matrix[:3, :3].T + matrix[:3, 3]

    def torso_distance_grid(self, confirm_sign=False):
        trees = [surface_tree(*item, TORSO_ROLES) for item in zip(self.rest_points, self.faces, self.roles)]
        return SignedDistanceGrid(trees, confirm_sign=confirm_sign)

    def waist_distance_grid(self):
        """Fine grid of the left side of the waist and hip, where the hand rests."""
        trees = [surface_tree(*item, TORSO_ROLES) for item in zip(self.rest_points, self.faces, self.roles)]
        return SignedDistanceGrid(trees, WAIST_LOW, WAIST_HIGH, WAIST_STEP, distance=layered_distance)

    def neck_distance_grid(self):
        """Fine grid of the right side of the neck, the collar and the top of the shoulder."""
        roles = TORSO_ROLES + ("C_Head", "L_Shoulder", "R_Shoulder")
        trees = [surface_tree(*item, roles) for item in zip(self.rest_points, self.faces, self.roles)]
        return SignedDistanceGrid(trees, NECK_LOW, NECK_HIGH, NECK_STEP, distance=layered_distance)

    def chest_front_grid(self):
        """Fine grid of the left half of the vest front."""
        trees = [surface_tree(*item, TORSO_ROLES) for item in zip(self.rest_points, self.faces, self.roles)]
        return SignedDistanceGrid(trees, FRONT_LOW, FRONT_HIGH, FRONT_STEP, distance=layered_distance)

    def arm_distance_grid(self, depsgraph, side, to_chest):
        """Distance to the posed arm surface around the upper arm, in rest-chest space."""
        posed = to_chest(self.posed_points(depsgraph)[0])
        tree = surface_tree(posed, self.faces[0], self.roles[0], [role for role in set(self.roles[0]) if role.startswith(side + "_")])
        points = posed[numpy.isin(self.body_roles, [f"{side}_{part}" for part in ("UpperArm", "LowerArm", "Hand")])]
        low, high = points.min(axis=0) - ARM_GRID_MARGIN, points.max(axis=0) + ARM_GRID_MARGIN
        return SignedDistanceGrid([tree], low, high, ARM_GRID_STEP, confirm_sign=True)

    def vertices_of(self, role):
        return self.body_points[self.body_roles == role]

    def hand_skin(self, side, parts):
        """Rest vertices dominated by the given hand parts with their full bone weights."""
        body = self.meshes[0]
        names = [group.name[len(BONE_PREFIX):] if group.name.startswith(BONE_PREFIX) else "" for group in body.vertex_groups]
        indices = numpy.where(numpy.isin(self.body_roles, [f"{side}_{part}" for part in parts]))[0]
        roles = sorted({names[item.group] for index in indices for item in body.data.vertices[index].groups if names[item.group]})
        weights = numpy.zeros((len(indices), len(roles)))
        for row, index in enumerate(indices):
            for item in body.data.vertices[index].groups:
                if names[item.group]:
                    weights[row, roles.index(names[item.group])] = item.weight
        return self.body_points[indices], roles, weights / weights.sum(axis=1, keepdims=True)

    def sole_points(self, side):
        result = {}
        for part in ("Foot", "ToeBase"):
            points = self.vertices_of(f"{side}_{part}")
            result[part] = points[points[:, 2] < SOLE_HEIGHT]
            assert len(result[part]), f"No sole vertices for {side} {part}"
        return result

    def _evaluated_points(self, mesh, depsgraph):
        evaluated = mesh.evaluated_get(depsgraph)
        points = self._points(mesh, evaluated.to_mesh())
        evaluated.to_mesh_clear()
        return points

    def posed_points(self, depsgraph):
        return [self._evaluated_points(mesh, depsgraph) for mesh in self.meshes]

    def badge_tree(self, depsgraph):
        points = self._evaluated_points(self.badge, depsgraph)
        return BVHTree.FromPolygons([tuple(point) for point in points], self.badge_faces)

    def obstacle_trees(self, depsgraph, posed, side):
        """Everything the hand of the given side must not enter: torso, vest, opposite arm and badge."""
        opposite = "R" if side == "L" else "L"
        arm = [f"{opposite}_{part}" for part in ("Shoulder", "UpperArm", "LowerArm")]
        trees = {"torso": surface_tree(posed[0], self.faces[0], self.roles[0], TORSO_ROLES)}
        trees["vest"] = surface_tree(posed[1], self.faces[1], self.roles[1], TORSO_ROLES)
        trees["arm"] = surface_tree(posed[0], self.faces[0], self.roles[0], arm)
        trees["badge"] = self.badge_tree(depsgraph)
        return trees

    def hand_mask(self, side):
        parts = tuple(f"{side}_{part}" for part in ("Hand", "Index", "Middle", "Ring", "Little", "Thumb"))
        return numpy.array([role.startswith(parts) for role in self.roles[0]])

    def hand_obstacle_grid(self, depsgraph, side):
        posed = self.posed_points(depsgraph)
        points = posed[0][self.hand_mask(side)]
        low, high = points.min(axis=0) - HAND_GRID_MARGIN, points.max(axis=0) + HAND_GRID_MARGIN
        trees = self.obstacle_trees(depsgraph, posed, side)
        badge = SignedDistanceGrid([trees.pop("badge")], low, high, HAND_GRID_STEP, confirm_sign=True)
        grid = SignedDistanceGrid(trees.values(), low, high, HAND_GRID_STEP, confirm_sign=True)
        grid.values = numpy.minimum(grid.values, badge.values - BADGE_MARGIN)
        return grid

    def hand_clearances(self, depsgraph, side):
        """Smallest signed distance of the hand to each obstacle, in meters."""
        posed = self.posed_points(depsgraph)
        points = posed[0][self.hand_mask(side)]
        return {name: min(confirmed_distance(tree, point) for point in points) for name, tree in self.obstacle_trees(depsgraph, posed, side).items()}

    def arm_penetration(self, depsgraph, side):
        """Deepest hand and forearm vertices inside the posed torso and thighs, in meters."""
        posed = self.posed_points(depsgraph)
        trees = [surface_tree(points, faces, roles, TORSO_ROLES) for points, faces, roles in zip(posed, self.faces, self.roles)]
        parts = tuple(f"{side}_{part}" for part in ("Hand", "LowerArm", "Index", "Middle", "Ring", "Little", "Thumb"))
        mask = numpy.array([role.startswith(parts) for role in self.roles[0]])
        return max(depth_inside(tree, point) for point in posed[0][mask] for tree in trees)
