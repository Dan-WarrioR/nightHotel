"""Draws preview videos on the CPU from preview_export.py data: python preview_render.py <folder> <output folder> [clip,...] [clip list file]"""
import json
import os
import subprocess
import sys

import cv2
import imageio_ffmpeg
import numba
import numpy

SUPERSAMPLE = 2
VIEW_WIDTH, VIEW_HEIGHT = 540, 760
METERS_HIGH = 1.98
CENTER_HEIGHT = 0.86
CAMERA_PITCH_DEGREES = 7.0
STANDING_ANGLES = (0.0, -42.0)
MOVING_ANGLES = (-38.0, -90.0)
KEY_LIGHT = (-0.45, -0.75, 0.62)
ALPHA_CUTOFF = 90
AMBIENT, DIFFUSE, RIM = 0.62, 0.46, 0.2
DARK_LIFT = 14.0
EDGE_DEPTH = 0.007
BACKGROUND = (206.0, 196.0, 188.0)
TILE_COLORS = ((150.0, 140.0, 132.0), (118.0, 110.0, 104.0))
FLOOR_RADIUS = 0.62
TILE_PERIOD = 0.46
SHADOW_CELLS = 220
SHADOW_STRENGTH = 0.45
STANDING_FPS, MOVING_FPS = 30, 60
MINIMUM_SECONDS = 9.0
QUALITY = "19"
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


@numba.njit(cache=True, fastmath=True)
def rasterize(points, normals, triangles, uv, material, atlas, offsets, sizes, light, color, depth):
    height, width = depth.shape
    for t in range(len(triangles)):
        a, b, c = triangles[t]
        ax, ay, bx, by, cx, cy = points[a, 0], points[a, 1], points[b, 0], points[b, 1], points[c, 0], points[c, 1]
        area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)
        if abs(area) < 1e-9:
            continue
        x0, x1 = max(0, int(min(ax, bx, cx))), min(width - 1, int(max(ax, bx, cx)) + 1)
        y0, y1 = max(0, int(min(ay, by, cy))), min(height - 1, int(max(ay, by, cy)) + 1)
        m = material[t]
        th, tw, start = sizes[m, 0], sizes[m, 1], offsets[m]
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                px, py = x + 0.5, y + 0.5
                wa = ((bx - px) * (cy - py) - (by - py) * (cx - px)) / area
                wb = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) / area
                wc = 1.0 - wa - wb
                if wa < 0 or wb < 0 or wc < 0:
                    continue
                z = wa * points[a, 2] + wb * points[b, 2] + wc * points[c, 2]
                if z >= depth[y, x]:
                    continue
                u = wa * uv[t, 0, 0] + wb * uv[t, 1, 0] + wc * uv[t, 2, 0]
                v = wa * uv[t, 0, 1] + wb * uv[t, 1, 1] + wc * uv[t, 2, 1]
                texel = start + (int((v % 1.0) * th) % th) * tw + int((u % 1.0) * tw) % tw
                if atlas[texel, 3] < ALPHA_CUTOFF:
                    continue
                nx = wa * normals[a, 0] + wb * normals[b, 0] + wc * normals[c, 0]
                ny = wa * normals[a, 1] + wb * normals[b, 1] + wc * normals[c, 1]
                nz = wa * normals[a, 2] + wb * normals[b, 2] + wc * normals[c, 2]
                scale = 1.0 / max(1e-6, (nx * nx + ny * ny + nz * nz) ** 0.5)
                if nz > 0:
                    scale = -scale
                nx, ny, nz = nx * scale, ny * scale, nz * scale
                lit = max(0.0, nx * light[0] + ny * light[1] + nz * light[2])
                rim = (1.0 + nz) ** 3 * RIM * 255.0
                depth[y, x] = z
                for k in range(3):
                    color[y, x, k] = min(255.0, (atlas[texel, 2 - k] + DARK_LIFT) * (AMBIENT + DIFFUSE * lit) + rim)


@numba.njit(cache=True)
def vertex_normals(points, triangles):
    result = numpy.zeros_like(points)
    for a, b, c in triangles:
        e, f = points[b] - points[a], points[c] - points[a]
        x, y, z = e[1] * f[2] - e[2] * f[1], e[2] * f[0] - e[0] * f[2], e[0] * f[1] - e[1] * f[0]
        for i in (a, b, c):
            result[i, 0] += x
            result[i, 1] += y
            result[i, 2] += z
    return result


@numba.njit(cache=True)
def draw_edges(color, depth):
    height, width = depth.shape
    for y in range(height - 1, 1, -1):
        for x in range(width - 1, 1, -1):
            here = depth[y, x]
            if here > 1e8:
                continue
            step = max(depth[y - 2, x] - here, depth[y, x - 2] - here, 0.0)
            back = max(here - depth[y - 2, x], here - depth[y, x - 2], 0.0)
            if max(step, back) > EDGE_DEPTH and max(step, back) < 1e8:
                for k in range(3):
                    color[y, x, k] *= 0.55


def shadow_mask(cloud, light):
    """Soft contact shadow of the character on the floor, in floor space."""
    height = numpy.maximum(cloud[:, 2:3], 0.0)
    ground = cloud[:, :2] - height * (numpy.array(light[:2]) / light[2]) * 0.35
    cells = ((ground / (2 * FLOOR_RADIUS) + 0.5) * SHADOW_CELLS).astype(int)
    inside = ((cells >= 0) & (cells < SHADOW_CELLS)).all(axis=1)
    mask = numpy.zeros((SHADOW_CELLS, SHADOW_CELLS), dtype=numpy.float32)
    weight = numpy.exp(-height[inside, 0] / 0.35)
    numpy.maximum.at(mask, (cells[inside, 1], cells[inside, 0]), weight)
    mask = cv2.dilate(mask, numpy.ones((5, 5), numpy.uint8))
    return cv2.GaussianBlur(mask, (0, 0), 3.0)


class View:
    def __init__(self, angle):
        yaw, pitch = numpy.radians(angle), numpy.radians(CAMERA_PITCH_DEGREES)
        turn = numpy.array([[numpy.cos(yaw), -numpy.sin(yaw), 0], [numpy.sin(yaw), numpy.cos(yaw), 0], [0, 0, 1]])
        right = numpy.array([1.0, 0.0, 0.0])
        ahead = numpy.array([0.0, numpy.cos(pitch), -numpy.sin(pitch)])
        down = numpy.cross(ahead, right)
        self.basis = numpy.stack([right, down, ahead]) @ turn
        self.width, self.height = VIEW_WIDTH * SUPERSAMPLE, VIEW_HEIGHT * SUPERSAMPLE
        self.scale = self.height / METERS_HIGH
        self.shift = numpy.array([self.width / 2, self.height / 2, 0.0]) - self.basis @ numpy.array([0, 0, CENTER_HEIGHT]) * numpy.array([self.scale, self.scale, 1.0])
        self.light = numpy.stack([right, down, ahead]) @ (numpy.array(KEY_LIGHT) / numpy.linalg.norm(KEY_LIGHT))
        columns, rows = numpy.meshgrid(numpy.arange(self.width) + 0.5, numpy.arange(self.height) + 0.5)
        floor = self.basis[:2, :2] * self.scale
        self.floor = numpy.stack([columns - self.shift[0], rows - self.shift[1]], axis=-1) @ numpy.linalg.inv(floor).T
        self.on_floor = numpy.hypot(self.floor[..., 0], self.floor[..., 1]) < FLOOR_RADIUS

    def draw(self, cloud, scene, travelled, period, shadow):
        color = numpy.empty((self.height, self.width, 3), dtype=numpy.float32)
        color[:] = BACKGROUND
        spot = self.floor[self.on_floor]
        tiles = numpy.floor((spot + travelled) / (period / 2)).astype(int).sum(axis=1) % 2
        cells = numpy.clip(((spot / (2 * FLOOR_RADIUS) + 0.5) * SHADOW_CELLS).astype(int), 0, SHADOW_CELLS - 1)
        dim = 1.0 - SHADOW_STRENGTH * shadow[cells[:, 1], cells[:, 0]]
        color[self.on_floor] = numpy.array(TILE_COLORS, dtype=numpy.float32)[tiles] * dim[:, None]
        points = cloud @ self.basis.T * numpy.array([self.scale, self.scale, 1.0]) + self.shift
        normals = vertex_normals(cloud.astype(numpy.float64), scene["triangles"]) @ self.basis.T
        depth = numpy.full((self.height, self.width), 1e9)
        rasterize(points, normals, scene["triangles"], scene["uv"], scene["material"], scene["atlas"], scene["offsets"], scene["sizes"], self.light, color, depth)
        draw_edges(color, depth)
        return cv2.resize(color, (VIEW_WIDTH, VIEW_HEIGHT), interpolation=cv2.INTER_AREA)


def load_scene(folder):
    data = numpy.load(os.path.join(folder, "static.npz"))
    textures = [data[f"texture{index}"] for index in range(sum(key.startswith("texture") for key in data.files))]
    sizes = numpy.array([texture.shape[:2] for texture in textures])
    lengths = sizes.prod(axis=1)
    offsets = numpy.concatenate([[0], numpy.cumsum(lengths)[:-1]])
    atlas = numpy.concatenate([texture.reshape(-1, 4) for texture in textures])
    return {"triangles": data["triangles"].astype(numpy.int64), "uv": data["uv"].astype(numpy.float64), "material": data["material"].astype(numpy.int64), "atlas": atlas, "sizes": sizes, "offsets": offsets}


def render_clip(name, clip, scene, folder, output):
    clouds = numpy.load(os.path.join(folder, f"{name}.npy"), mmap_mode="r")
    velocity = numpy.array(clip["velocity"][:2])
    moving = bool(velocity.any())
    fps = MOVING_FPS if moving else STANDING_FPS
    views = [View(angle) for angle in (MOVING_ANGLES if moving else STANDING_ANGLES)]
    travel = velocity * len(clouds) / fps
    distance = numpy.linalg.norm(travel)
    period = distance / max(1, round(distance / TILE_PERIOD)) if moving else TILE_PERIOD
    along = velocity / numpy.linalg.norm(velocity) if moving else numpy.zeros(2)
    along = numpy.round(along)
    speed = numpy.linalg.norm(velocity)
    images = []
    for index, cloud in enumerate(clouds):
        cloud = numpy.asarray(cloud, dtype=numpy.float64)
        shadow = shadow_mask(cloud, KEY_LIGHT)
        panes = [view.draw(cloud, scene, along * speed * index / fps, period, shadow) for view in views]
        images.append(numpy.clip(numpy.concatenate(panes, axis=1), 0, 255).astype(numpy.uint8))
    repeats = max(1, int(numpy.ceil(MINIMUM_SECONDS * fps / len(images)))) if clip["loop"] else 3
    path = os.path.join(output, f"{name}.mp4")
    size = f"{VIEW_WIDTH * 2}x{VIEW_HEIGHT}"
    command = [imageio_ffmpeg.get_ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", size, "-r", str(fps), "-i", "-", "-threads", "2", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", QUALITY, "-movflags", "+faststart", path]
    encoder = subprocess.Popen(command, stdin=subprocess.PIPE)
    for _ in range(repeats):
        for index, image in enumerate(images):
            frame = image.copy()
            label = f"{name}   {index / fps:4.1f}s" + (f"   {speed:.2f} m/s" if moving else "")
            cv2.putText(frame, label, (16, 30), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (40, 34, 30), 2, cv2.LINE_AA)
            encoder.stdin.write(frame.tobytes())
        if not clip["loop"]:
            encoder.stdin.write(image.tobytes() * (fps // 2))
    encoder.stdin.close()
    assert encoder.wait() == 0, f"Encoding {name} failed"
    print("VIDEO", name, len(images), "frames", flush=True)


def main():
    folder, output = sys.argv[1:3]
    os.makedirs(output, exist_ok=True)
    clip_list = sys.argv[4] if len(sys.argv) > 4 else "clips.json"
    with open(os.path.join(ROOT, "animations", "data", clip_list), "r", encoding="utf-8") as handle:
        clips = json.load(handle)
    names = sys.argv[3].split(",") if len(sys.argv) > 3 else list(clips)
    scene = load_scene(folder)
    for name in names:
        render_clip(name, clips[name], scene, folder, output)


if __name__ == "__main__":
    main()
