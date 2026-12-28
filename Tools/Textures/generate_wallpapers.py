import os
import sys

import bpy
import numpy as np

RESOLUTION = 1024
SUPERSAMPLE = 2
TILE_METERS = 1.0
NORMAL_STRENGTH = 6.0
SEED = 339


def hex_color(value):
    value = value.lstrip("#")
    return np.array([int(value[index:index + 2], 16) / 255.0 for index in (0, 2, 4)], dtype=np.float32)


def grid(size):
    coordinates = (np.arange(size, dtype=np.float32) + 0.5) / size
    u, v = np.meshgrid(coordinates, coordinates)
    return u, v


def periodic_noise(size, feature_pixels, rng):
    white = rng.standard_normal((size, size)).astype(np.float32)
    frequencies = np.fft.fftfreq(size)
    fx, fy = np.meshgrid(frequencies, frequencies)
    radius = np.sqrt(fx * fx + fy * fy)
    cutoff = 1.0 / max(feature_pixels, 1.0)
    falloff = np.exp(-(radius / cutoff) ** 2)
    filtered = np.real(np.fft.ifft2(np.fft.fft2(white) * falloff))
    filtered -= filtered.min()
    filtered /= max(filtered.max(), 1e-6)
    return filtered.astype(np.float32)


def coverage(distance, pixel_size):
    return np.clip(0.5 - distance / pixel_size, 0.0, 1.0)


def ellipse_distance(x, y, center_x, center_y, radius_x, radius_y, angle=0.0):
    cosine = np.cos(-angle)
    sine = np.sin(-angle)
    local_x = (x - center_x) * cosine - (y - center_y) * sine
    local_y = (x - center_x) * sine + (y - center_y) * cosine
    return (np.sqrt((local_x / radius_x) ** 2 + (local_y / radius_y) ** 2) - 1.0) * min(radius_x, radius_y)


def ring_distance(x, y, center_x, center_y, radius, thickness):
    return np.abs(np.sqrt((x - center_x) ** 2 + (y - center_y) ** 2) - radius) - thickness


def paper_grain(size, rng):
    fine = periodic_noise(size, 1.5, rng)
    blotches = periodic_noise(size, size / 10.0, rng)
    return fine, blotches


def finish(albedo, height, size, rng):
    fine, blotches = paper_grain(size, rng)
    shade = 1.0 + (fine - 0.5) * 0.08 + (blotches - 0.5) * 0.1
    albedo = np.clip(albedo * shade[..., None], 0.0, 1.0)
    height = height + fine * 0.15
    return albedo, height


def stripes(size, rng):
    u, v = grid(size)
    pixel = 1.0 / size
    stripe_count = 4
    phase = (u * stripe_count) % 1.0
    base = hex_color("#463a59")
    band = hex_color("#382e48")
    pinstripe = hex_color("#9b7b5a")
    band_mask = coverage(np.abs(phase - 0.75) - 0.25, pixel * stripe_count)
    pin_distance = np.minimum(np.abs(phase - 0.5), np.minimum(phase, 1.0 - phase)) / stripe_count
    pin_mask = coverage(pin_distance - 0.0025, pixel)
    weave = periodic_noise(size, 2.0, rng)
    streaks = np.tile(periodic_noise(size, 3.0, rng)[:1, :], (size, 1))
    albedo = base * (1.0 - band_mask[..., None]) + band * band_mask[..., None]
    albedo = albedo * (1.0 - pin_mask[..., None]) + pinstripe * pin_mask[..., None]
    albedo *= (1.0 + (streaks - 0.5) * 0.06)[..., None]
    height = band_mask * 0.3 + pin_mask * 0.6 + weave * 0.1
    return albedo, height


def damask_motif(x, y, pixel):
    x = np.abs(x)
    distance = ellipse_distance(x, y, 0.0, 0.0, 0.15, 0.34)
    distance = np.minimum(distance, ellipse_distance(x, y, 0.0, 0.5, 0.06, 0.15))
    distance = np.minimum(distance, ellipse_distance(x, y, 0.24, 0.2, 0.065, 0.28, -0.55))
    distance = np.minimum(distance, ellipse_distance(x, y, 0.43, -0.02, 0.05, 0.19, -0.95))
    distance = np.minimum(distance, ellipse_distance(x, y, 0.0, -0.52, 0.22, 0.05))
    scroll = np.maximum(ring_distance(x, y, 0.3, -0.48, 0.15, 0.022), -(y + 0.48))
    distance = np.minimum(distance, scroll)
    accent = np.abs(x - 1.0) + np.abs(y + 0.05) - 0.11
    distance = np.minimum(distance, accent)
    inner = ellipse_distance(x, y, 0.0, 0.0, 0.06, 0.2)
    fill = coverage(distance, pixel)
    outline = coverage(np.abs(distance) - pixel * 1.5, pixel)
    hollow = coverage(inner, pixel)
    return fill, outline, hollow


def damask(size, rng):
    u, v = grid(size)
    pixel = 4.0 / size
    columns = 2
    rows = 2
    row = np.floor(v * rows)
    shifted_u = u * columns + (row % 2) * 0.5
    cell_x = (shifted_u % 1.0) * 2.0 - 1.0
    cell_y = 1.0 - ((v * rows) % 1.0) * 2.0
    fill, outline, hollow = damask_motif(cell_x, cell_y, pixel)
    base = hex_color("#3c3050")
    motif = hex_color("#504264")
    gold = hex_color("#8c6d52")
    albedo = np.broadcast_to(base, fill.shape + (3,)).copy()
    motif_mask = fill * (1.0 - hollow * 0.6)
    albedo = albedo * (1.0 - motif_mask[..., None]) + motif * motif_mask[..., None]
    albedo = albedo * (1.0 - outline[..., None] * 0.55) + gold * outline[..., None] * 0.55
    height = motif_mask * 0.7 + outline * 0.3
    return albedo, height


def lattice(size, rng):
    u, v = grid(size)
    pixel = 1.0 / size
    cells = 4
    a = (u + v) * cells
    b = (u - v) * cells
    line_a = np.abs((a % 1.0) - 0.5)
    line_b = np.abs((b % 1.0) - 0.5)
    line_distance = (0.5 - np.maximum(line_a, line_b)) / cells
    lines = coverage(np.abs(line_distance) - 0.0018, pixel)
    node_x = (u * cells) % 1.0 - 0.5
    node_y = (v * cells) % 1.0 - 0.5
    corner_x = ((u * cells + 0.5) % 1.0) - 0.5
    corner_y = ((v * cells + 0.5) % 1.0) - 0.5
    petals = np.minimum(
        np.sqrt((np.abs(node_x) - 0.045) ** 2 + node_y ** 2),
        np.sqrt(node_x ** 2 + (np.abs(node_y) - 0.045) ** 2),
    ) / cells - 0.008
    dots = coverage(petals, pixel)
    small = coverage(np.sqrt(corner_x ** 2 + corner_y ** 2) / cells - 0.004, pixel)
    base = hex_color("#2f2740")
    line = hex_color("#7d6450")
    accent = hex_color("#a5845f")
    albedo = np.broadcast_to(base, lines.shape + (3,)).copy()
    albedo = albedo * (1.0 - lines[..., None]) + line * lines[..., None]
    albedo = albedo * (1.0 - dots[..., None]) + accent * dots[..., None]
    albedo = albedo * (1.0 - small[..., None]) + accent * small[..., None]
    height = lines * 0.5 + dots * 0.8 + small * 0.6
    return albedo, height


def downsample(image, factor):
    height, width = image.shape[:2]
    shape = (height // factor, factor, width // factor, factor) + image.shape[2:]
    return image.reshape(shape).mean(axis=(1, 3))


def normal_from_height(height, strength):
    gradient_x = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    gradient_y = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    normal = np.stack([-gradient_x * strength, gradient_y * strength, np.ones_like(height)], axis=-1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    return normal * 0.5 + 0.5


def save_png(pixels_rgb, path, color_space):
    height, width = pixels_rgb.shape[:2]
    rgba = np.concatenate([pixels_rgb, np.ones((height, width, 1), dtype=np.float32)], axis=-1)
    image = bpy.data.images.new(os.path.basename(path), width, height, alpha=False)
    image.colorspace_settings.name = color_space
    image.pixels.foreach_set(np.flipud(rgba).astype(np.float32).ravel())
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)


def main():
    output_directory = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(output_directory, exist_ok=True)
    rng = np.random.default_rng(SEED)
    size = RESOLUTION * SUPERSAMPLE
    variants = {
        "WallpaperStripes": stripes,
        "WallpaperDamask": damask,
        "WallpaperLattice": lattice,
    }
    for name, generator in variants.items():
        albedo, height = generator(size, rng)
        albedo, height = finish(albedo, height, size, rng)
        albedo = downsample(albedo.astype(np.float32), SUPERSAMPLE)
        height = downsample(height.astype(np.float32), SUPERSAMPLE)
        normal = normal_from_height(height, NORMAL_STRENGTH)
        save_png(np.clip(albedo, 0.0, 1.0), os.path.join(output_directory, name + "_Albedo.png"), "sRGB")
        save_png(normal.astype(np.float32), os.path.join(output_directory, name + "_Normal.png"), "Non-Color")
        print("GENERATED", name, "tile", TILE_METERS, "m")


if __name__ == "__main__":
    main()
