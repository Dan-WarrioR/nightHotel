import os
import sys

import numpy as np

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from generate_wallpapers import coverage, downsample, hex_color, periodic_noise, save_png

RESOLUTION = 2048
SUPERSAMPLE = 1
TILE_METERS = 12.0
FLOORS = 4
FRAME_WIDTH = 0.07
MULLION_WIDTH = 0.035
TRANSOM_HEIGHT = 0.64
BAND_HEIGHT = 0.16
SILL_DEPTH = 0.06
BRICK_HEIGHT = 0.075
BRICK_LENGTH = 0.25
MORTAR_WIDTH = 0.012
DARK_CURTAIN_SHARE = 0.35
SKY_REFLECTION = 0.08

LIGHT_COLORS = {
    "warm": ("#ffb06a", 1.0),
    "yellow": ("#ffd28a", 0.9),
    "white": ("#e6e2d2", 0.75),
    "tv": ("#7f93ff", 0.6),
}

STYLE_WEIGHTS = {
    "room": 0.3,
    "curtains": 0.3,
    "blinds": 0.2,
    "tv": 0.1,
    "dim": 0.1,
}

CURTAIN_COLORS = ["#3a2630", "#2c2a3e", "#3b3026", "#26322f"]

VARIANTS = [
    {
        "name": "Facade",
        "seed": 3339,
        "columns": 6,
        "window_width": 1.0,
        "window_height": 1.5,
        "sill_height": 0.9,
        "lit_count": 3,
        "plaster": "#2a2433",
        "band": "#3a3343",
        "frame": "#463d50",
        "glass": "#121018",
        "bricks": False,
    },
    {
        "name": "FacadeBrick",
        "seed": 4127,
        "columns": 8,
        "window_width": 0.8,
        "window_height": 1.7,
        "sill_height": 0.8,
        "lit_count": 4,
        "plaster": "#2f2027",
        "band": "#3d2c33",
        "frame": "#4a3a42",
        "glass": "#110e14",
        "bricks": True,
    },
    {
        "name": "FacadeModern",
        "seed": 5813,
        "columns": 4,
        "window_width": 1.7,
        "window_height": 1.4,
        "sill_height": 0.95,
        "lit_count": 3,
        "plaster": "#22252e",
        "band": "#2d313b",
        "frame": "#3a3f4b",
        "glass": "#0f1016",
        "bricks": False,
    },
]


def smoothstep(edge0, edge1, value):
    t = np.clip((value - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def box_mask(u, v, left, right, bottom, top, pixel_u, pixel_v):
    horizontal = coverage(np.maximum(left - u, u - right), pixel_u)
    vertical = coverage(np.maximum(bottom - v, v - top), pixel_v)
    return horizontal * vertical


def disc_mask(u, v, center_u, center_v, radius, aspect, pixel_v):
    distance = np.sqrt(((u - center_u) * aspect) ** 2 + (v - center_v) ** 2) - radius
    return coverage(distance, pixel_v)


def brick_mortar(x, y, pixel):
    course = np.floor(y / BRICK_HEIGHT)
    shifted_x = x + (course % 2) * BRICK_LENGTH * 0.5
    horizontal = np.abs((y % BRICK_HEIGHT) - MORTAR_WIDTH * 0.5) - MORTAR_WIDTH * 0.5
    vertical = np.abs((shifted_x % BRICK_LENGTH) - MORTAR_WIDTH * 0.5) - MORTAR_WIDTH * 0.5
    return np.maximum(coverage(horizontal, pixel), coverage(vertical, pixel))


def room_light(u, v, rng, aspect, pixel_u, pixel_v):
    lamp_u = rng.uniform(-0.25, 0.25)
    hotspot = np.exp(-(((u - lamp_u) * aspect) ** 2 + (v - 1.0) ** 2) / 0.18)
    light = 0.45 + 0.55 * hotspot
    light *= 0.55 + 0.45 * smoothstep(0.0, 0.45, v)
    shadow = np.zeros_like(u)
    furniture = rng.choice(["sofa", "lamp", "plant", "shelf"], size=rng.integers(1, 3), replace=False)
    for piece in furniture:
        center = rng.uniform(-0.3, 0.3)
        if piece == "sofa":
            shadow = np.maximum(shadow, box_mask(u, v, center - 0.22, center + 0.22, -0.1, 0.16, pixel_u, pixel_v))
        elif piece == "lamp":
            shadow = np.maximum(shadow, box_mask(u, v, center - 0.012, center + 0.012, -0.1, 0.42, pixel_u, pixel_v))
            shadow = np.maximum(shadow, box_mask(u, v, center - 0.07, center + 0.07, 0.42, 0.52, pixel_u, pixel_v) * 0.6)
        elif piece == "plant":
            shadow = np.maximum(shadow, disc_mask(u, v, center, 0.2, 0.09, aspect, pixel_v))
            shadow = np.maximum(shadow, box_mask(u, v, center - 0.05, center + 0.05, -0.1, 0.1, pixel_u, pixel_v))
        else:
            shadow = np.maximum(shadow, box_mask(u, v, center - 0.12, center + 0.12, -0.1, 0.55, pixel_u, pixel_v) * 0.85)
    return light * (1.0 - shadow * 0.85)


def curtain_light(u, v, rng, aspect, pixel_u, pixel_v):
    room = room_light(u, v, rng, aspect, pixel_u, pixel_v)
    gap_center = rng.uniform(-0.15, 0.15)
    gap_half = rng.uniform(0.04, 0.16)
    folds = 0.7 + 0.3 * np.sin((u * rng.uniform(16.0, 24.0) + rng.uniform(0.0, 6.28)) * np.pi)
    curtain = coverage(gap_half - np.abs(u - gap_center), pixel_u * 2.0)
    return room * (1.0 - curtain) + 0.32 * folds * (0.75 + 0.25 * v) * curtain


def blinds_light(u, v, rng, aspect, pixel_u, pixel_v):
    room = room_light(u, v, rng, aspect, pixel_u, pixel_v)
    raised = rng.uniform(0.25, 0.75)
    slats = 0.5 + 0.5 * np.sin(v * rng.uniform(26.0, 34.0) * 2.0 * np.pi)
    covered = smoothstep(raised - 0.01, raised + 0.01, v)
    blinds = 0.22 + 0.4 * smoothstep(0.3, 0.7, slats)
    return room * (1.0 - covered) + blinds * covered


def tv_light(u, v, rng, aspect, pixel_u, pixel_v):
    screen_u = rng.choice([-0.35, 0.35])
    glow = np.exp(-(((u - screen_u) * aspect) ** 2 + (v - 0.25) ** 2) / 0.12)
    return 0.18 + 0.55 * glow


def dim_light(u, v, rng, aspect, pixel_u, pixel_v):
    side = rng.choice([-1.0, 1.0])
    return 0.12 + 0.12 * smoothstep(-0.5, 0.5, u * side)


STYLES = {
    "room": room_light,
    "curtains": curtain_light,
    "blinds": blinds_light,
    "tv": tv_light,
    "dim": dim_light,
}


def pick_light(style, rng):
    if style == "tv":
        return "tv"
    return rng.choice(["warm", "warm", "yellow", "white"])


def facade(size, rng, variant):
    columns = variant["columns"]
    window_width = variant["window_width"]
    window_height = variant["window_height"]
    coordinates = (np.arange(size, dtype=np.float32) + 0.5) / size * TILE_METERS
    x, y_down = np.meshgrid(coordinates, coordinates)
    y = TILE_METERS - y_down
    pixel = TILE_METERS / size
    floor_height = TILE_METERS / FLOORS
    column_width = TILE_METERS / columns

    floor_index = np.floor(y / floor_height)
    column_index = np.floor(x / column_width)
    local_x = x - (column_index + 0.5) * column_width
    local_y = y - floor_index * floor_height - variant["sill_height"] - window_height * 0.5

    half_width = window_width * 0.5
    half_height = window_height * 0.5
    window_distance = np.maximum(np.abs(local_x) - half_width, np.abs(local_y) - half_height)
    opening = coverage(window_distance, pixel)
    glass = coverage(window_distance + FRAME_WIDTH, pixel)
    u = local_x / window_width
    v = (local_y + half_height) / window_height
    mullion_distance = np.minimum(np.abs(local_x), np.abs(local_y + half_height - window_height * TRANSOM_HEIGHT)) - MULLION_WIDTH * 0.5
    glass *= 1.0 - coverage(mullion_distance, pixel)
    frame = opening - glass
    sill_distance = np.maximum(np.abs(local_x) - half_width - 0.05, np.abs(local_y + half_height + SILL_DEPTH * 0.5) - SILL_DEPTH * 0.5)
    sill = coverage(sill_distance, pixel)
    band_distance = np.abs((y % floor_height) - BAND_HEIGHT * 0.5) - BAND_HEIGHT * 0.5
    band = coverage(band_distance, pixel) * (1.0 - opening)

    plaster = hex_color(variant["plaster"])
    plaster_band = hex_color(variant["band"])
    frame_color = hex_color(variant["frame"])
    glass_color = hex_color(variant["glass"])
    grime = periodic_noise(size, size / 24.0, rng)
    streaks = np.tile(periodic_noise(size, 3.0, rng)[:1, :], (size, 1))

    albedo = np.broadcast_to(plaster, x.shape + (3,)).copy()
    albedo *= (0.85 + grime * 0.25 + (streaks - 0.5) * 0.08)[..., None]
    if variant["bricks"]:
        brick_tone = periodic_noise(size, size / 160.0, rng)
        albedo *= (0.9 + brick_tone * 0.2)[..., None]
        albedo *= (1.0 - brick_mortar(x, y, pixel) * 0.35)[..., None]
    albedo = albedo * (1.0 - band[..., None]) + plaster_band * band[..., None]
    albedo = albedo * (1.0 - sill[..., None]) + plaster_band * 1.25 * sill[..., None]
    albedo = albedo * (1.0 - frame[..., None]) + frame_color * frame[..., None]

    window_count = FLOORS * columns
    window_id = (floor_index * columns + column_index).astype(np.int32) % window_count
    style_names = list(STYLE_WEIGHTS)
    style_weights = np.array(list(STYLE_WEIGHTS.values()))
    style_weights /= style_weights.sum()
    aspect = window_width / window_height
    pixel_u = pixel / window_width
    pixel_v = pixel / window_height

    glass_albedo = np.broadcast_to(glass_color, x.shape + (3,)).copy()
    glass_albedo *= (1.0 + SKY_REFLECTION * 4.0 * smoothstep(0.55, 1.0, v))[..., None]
    emission = np.zeros(x.shape + (3,), dtype=np.float32)
    lit_windows = set(rng.choice(window_count, size=variant["lit_count"], replace=False).tolist())
    for index in range(window_count):
        mask = (window_id == index) * glass
        if index in lit_windows:
            style = rng.choice(style_names, p=style_weights)
            color_name = pick_light(style, rng)
            color, strength = LIGHT_COLORS[color_name]
            brightness = STYLES[style](u, v, rng, aspect, pixel_u, pixel_v) * strength
            emission += hex_color(color) * (mask * np.clip(brightness, 0.0, 1.0))[..., None]
        elif rng.random() < DARK_CURTAIN_SHARE:
            curtain_color = hex_color(rng.choice(CURTAIN_COLORS)) * 0.6
            folds = 0.75 + 0.25 * np.sin((u * rng.uniform(16.0, 24.0) + rng.uniform(0.0, 6.28)) * np.pi)
            gap_half = rng.uniform(0.0, 0.2)
            curtain = coverage(gap_half - np.abs(u), pixel_u * 2.0) * mask
            glass_albedo = glass_albedo * (1.0 - curtain[..., None]) + (curtain_color * folds[..., None]) * curtain[..., None]
    albedo = albedo * (1.0 - glass[..., None]) + glass_albedo * glass[..., None]
    return np.clip(albedo, 0.0, 1.0), np.clip(emission, 0.0, 1.0)


def main():
    output_directory = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(output_directory, exist_ok=True)
    size = RESOLUTION * SUPERSAMPLE
    for variant in VARIANTS:
        rng = np.random.default_rng(variant["seed"])
        albedo, emission = facade(size, rng, variant)
        if SUPERSAMPLE > 1:
            albedo = downsample(albedo, SUPERSAMPLE)
            emission = downsample(emission, SUPERSAMPLE)
        name = variant["name"]
        save_png(albedo.astype(np.float32), os.path.join(output_directory, name + "_Albedo.png"), "sRGB")
        save_png(emission.astype(np.float32), os.path.join(output_directory, name + "_Emission.png"), "sRGB")
        print("GENERATED", name, "tile", TILE_METERS, "m")


if __name__ == "__main__":
    main()
