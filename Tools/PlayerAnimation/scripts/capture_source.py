import re

import numpy

METERS_PER_CENTIMETER = 0.01
BVH_TO_BLENDER = numpy.array([[1.0, 0.0, 0.0], [0.0, 0.0, -1.0], [0.0, 1.0, 0.0]])
AXIS_INDEX = {"X": 0, "Y": 1, "Z": 2}
STYLE100_SIDE_ROLES = {
    "Shoulder": "Collar",
    "UpperArm": "Shoulder",
    "LowerArm": "Elbow",
    "Hand": "Wrist",
    "UpperLeg": "Hip",
    "LowerLeg": "Knee",
    "Foot": "Ankle",
    "ToeBase": "Toe",
}
CMU_SIDE_ROLES = {
    "Shoulder": "Shoulder",
    "UpperArm": "Arm",
    "LowerArm": "ForeArm",
    "Hand": "Hand",
    "UpperLeg": "UpLeg",
    "LowerLeg": "Leg",
    "Foot": "Foot",
    "ToeBase": "ToeBase",
}
STYLE100_CENTER_ROLES = {
    "C_Hips": "Hips",
    "C_Spine": "Chest",
    "C_Chest": "Chest2",
    "C_UpperChest": "Chest4",
    "C_Neck": "Neck",
    "C_Head": "Head",
}
CMU_CENTER_ROLES = {
    "C_Hips": "Hips",
    "C_Spine": "LowerBack",
    "C_Chest": "Spine",
    "C_UpperChest": "Spine1",
    "C_Neck": "Neck",
    "C_Head": "Head",
}


def role_map(center_roles, side_roles):
    roles = dict(center_roles)
    for prefix, side in (("L_", "Left"), ("R_", "Right")):
        roles.update({prefix + role: side + joint for role, joint in side_roles.items()})
    return roles


STYLE100_ROLES = role_map(STYLE100_CENTER_ROLES, STYLE100_SIDE_ROLES)
CMU_ROLES = role_map(CMU_CENTER_ROLES, CMU_SIDE_ROLES)


def axis_rotation(axis, degrees):
    radians = numpy.radians(degrees)
    cosine, sine = numpy.cos(radians), numpy.sin(radians)
    first, second = (axis + 1) % 3, (axis + 2) % 3
    matrix = numpy.zeros((len(radians), 3, 3))
    matrix[:, axis, axis] = 1.0
    matrix[:, first, first] = cosine
    matrix[:, second, second] = cosine
    matrix[:, first, second] = -sine
    matrix[:, second, first] = sine
    return matrix


class CaptureTake:
    """World-space rotations relative to the T-pose and positions, keyed by humanoid role, in Blender axes."""

    def __init__(self, path, roles, first_frame, last_frame, has_t_pose_frame=False):
        with open(path, "r", encoding="utf-8") as handle:
            hierarchy, motion = handle.read().split("MOTION")
        self.names, self.parents, self.offsets, channels = self._parse_hierarchy(hierarchy)
        lines = motion.strip().splitlines()
        self.fps = round(1.0 / float(lines[1].split(":")[1]))
        rows = lines[2:][first_frame:last_frame]
        assert rows, f"No frames in range {first_frame}-{last_frame} of {path}"
        if has_t_pose_frame:
            rows = [lines[2]] + rows
        values = numpy.array([numpy.array(row.split(), dtype=float) for row in rows])
        assert values.shape[1] == sum(len(c) for c in channels), f"Channel mismatch in {path}"
        self._solve(values, channels, roles, has_t_pose_frame)

    @staticmethod
    def _parse_hierarchy(text):
        names, parents, offsets, channels, stack = [], [], [], [], []
        for line in text.splitlines():
            tokens = line.split()
            if not tokens:
                continue
            if tokens[0] in ("ROOT", "JOINT", "End"):
                is_end = tokens[0] == "End"
                names.append(names[stack[-1]] + "End" if is_end else tokens[1])
                parents.append(stack[-1] if stack else -1)
                offsets.append([0.0, 0.0, 0.0])
                channels.append([])
            elif tokens[0] == "{":
                stack.append(len(names) - 1)
            elif tokens[0] == "}":
                stack.pop()
            elif tokens[0] == "OFFSET":
                offsets[stack[-1]] = [float(value) for value in tokens[1:4]]
            elif tokens[0] == "CHANNELS":
                channels[stack[-1]] = tokens[2:]
        return names, parents, numpy.array(offsets), channels

    def _solve(self, values, channels, roles, has_t_pose_frame):
        count = len(values)
        rotations, positions, cursor = [], [], 0
        for index, joint_channels in enumerate(channels):
            local = numpy.tile(numpy.eye(3), (count, 1, 1))
            translation = numpy.tile(self.offsets[index], (count, 1))
            for channel in joint_channels:
                kind = re.fullmatch(r"([XYZ])(rotation|position)", channel)
                assert kind, f"Unexpected channel {channel}"
                axis = AXIS_INDEX[kind.group(1)]
                if kind.group(2) == "position":
                    translation[:, axis] = values[:, cursor]
                else:
                    local = local @ axis_rotation(axis, values[:, cursor])
                cursor += 1
            parent = self.parents[index]
            if parent < 0:
                rotations.append(local)
                positions.append(translation)
            else:
                rotations.append(rotations[parent] @ local)
                positions.append(positions[parent] + numpy.einsum("fij,fj->fi", rotations[parent], translation))
        basis = BVH_TO_BLENDER
        first = 1 if has_t_pose_frame else 0
        self.rotations, self.positions = {}, {}
        for role, joint in roles.items():
            index = self.names.index(joint)
            world = basis @ rotations[index] @ basis.T
            self.rotations[role] = world[first:] @ world[0].T if has_t_pose_frame else world
            self.positions[role] = positions[index][first:] @ basis.T * METERS_PER_CENTIMETER
        self.frame_count = count - first
        self.leg_length = sum(
            float(numpy.linalg.norm(self.offsets[self.names.index(roles[role])])) for role in ("L_LowerLeg", "L_Foot")
        ) * METERS_PER_CENTIMETER
