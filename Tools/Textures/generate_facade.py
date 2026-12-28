import os
import sys

import numpy as np

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from generate_wallpapers import coverage, downsample, hex_color, periodic_noise, save_png

RESOLUTION = 2048
SUPERSAMPLE = 1
TILE_METERS = 12.0
FLOORS = 4
COLUMNS = 6
WINDOW_WIDTH = 1.0
WINDOW_HEIGHT = 1.5
SILL_HEIGHT = 0.9
FRAME_WIDTH = 0.07
BAND_HEIGHT = 0.16
WARM_SHARE = 0.27
COOL_SHARE = 0.06
CURTAIN_SHARE = 0.5
SEED = 3339


def facade(size, rng):
    coordinates = (np.arange(size, dtype=np.float32) + 0.5) / size * TILE_METERS
    x, y_down = np.meshgrid(coordinates, coordinates)
    y = TILE_METERS - y_down
    pixel = TILE_METERS / size
    floor_height = TILE_METERS / FLOORS
    column_width = TILE_METERS / COLUMNS

    floor_index = np.floor(y / floor_height)
    column_index = np.floor(x / column_width)
    local_x = x - (column_index + 0.5) * column_width
    local_y = y - floor_index * floor_height - SILL_HEIGHT - WINDOW_HEIGHT * 0.5

    half_width = WINDOW_WIDTH * 0.5
    half_height = WINDOW_HEIGHT * 0.5
    window_distance = np.maximum(np.abs(local_x) - half_width, np.abs(local_y) - half_height)
    glass = coverage(window_distance + FRAME_WIDTH, pixel)
    frame = coverage(window_distance, pixel) - glass
    band_distance = np.abs((y % floor_height) - BAND_HEIGHT * 0.5) - BAND_HEIGHT * 0.5
    band = coverage(band_distance, pixel) * (1.0 - coverage(window_distance, pixel))

    plaster = hex_color("#2a2433")
    plaster_band = hex_color("#3a3343")
    frame_color = hex_color("#463d50")
    glass_color = hex_color("#121018")
    grime = periodic_noise(size, size / 24.0, rng)
    streaks = np.tile(periodic_noise(size, 3.0, rng)[:1, :], (size, 1))

    albedo = np.broadcast_to(plaster, x.shape + (3,)).copy()
    albedo *= (0.85 + grime * 0.25 + (streaks - 0.5) * 0.08)[..., None]
    albedo = albedo * (1.0 - band[..., None]) + plaster_band * band[..., None]
    albedo = albedo * (1.0 - frame[..., None]) + frame_color * frame[..., None]
    albedo = albedo * (1.0 - glass[..., None]) + glass_color * glass[..., None]

    window_count = FLOORS * COLUMNS
    roll = rng.random(window_count)
    curtain_roll = rng.random(window_count)
    curtain_split = rng.uniform(0.25, 0.75, window_count)
    warm = hex_color("#ffb06a")
    cool = hex_color("#7f93ff")
    emission = np.zeros(x.shape + (3,), dtype=np.float32)
    window_id = (floor_index * COLUMNS + column_index).astype(np.int32) % window_count
    for index in range(window_count):
        if roll[index] >= WARM_SHARE + COOL_SHARE:
            continue
        color = warm if roll[index] < WARM_SHARE else cool * 0.6
        mask = (window_id == index) * glass
        brightness = 0.55 + 0.45 * np.clip(1.0 - (local_y + half_height) / WINDOW_HEIGHT, 0.0, 1.0)
        if curtain_roll[index] < CURTAIN_SHARE:
            curtain_edge = (curtain_split[index] - 0.5) * WINDOW_WIDTH
            behind_curtain = coverage(local_x - curtain_edge, pixel * 3.0)
            brightness = brightness * (0.35 + 0.65 * (1.0 - behind_curtain))
        emission += color * (mask * brightness)[..., None]
    return np.clip(albedo, 0.0, 1.0), np.clip(emission, 0.0, 1.0)


def main():
    output_directory = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(output_directory, exist_ok=True)
    rng = np.random.default_rng(SEED)
    size = RESOLUTION * SUPERSAMPLE
    albedo, emission = facade(size, rng)
    if SUPERSAMPLE > 1:
        albedo = downsample(albedo, SUPERSAMPLE)
        emission = downsample(emission, SUPERSAMPLE)
    save_png(albedo.astype(np.float32), os.path.join(output_directory, "Facade_Albedo.png"), "sRGB")
    save_png(emission.astype(np.float32), os.path.join(output_directory, "Facade_Emission.png"), "sRGB")
    print("GENERATED Facade tile", TILE_METERS, "m")


if __name__ == "__main__":
    main()
