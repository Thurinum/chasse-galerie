"""Bake per-tile water levels from a LiDAR DTM.

Water is detected as flat, locally low surfaces that fit a plane. Each 64 m
terrain tile that touches water stores the four corner heights of that plane,
so the runtime can build a small water surface per tile instead of one global
plane.

Usage:
  python Tools/WaterBake/bake_water.py \
    --tiff "F:/Projects/Others/GeoTiff/data/ChasseGalerie30.tif" \
    --out Assets/ChasseGalerie/ProceduralTerrain/Heightmaps/ChasseGalerie.water.bytes

The output is a TextAsset binary:
  header: magic "WATR", version, headerSize, tileSize, originX, originZ, count,
          maskOffset, maskOriginX, maskOriginZ, maskTexelSize, maskWidth,
          maskHeight, maskStride
  entry:  int32 tileX, int32 tileZ, float h00, h10, h01, h11
  mask:   bit-packed u8 rows, row 0 = south, bit set when the texel is water

The per-tile planes alone make the shoreline follow the 64 m terrain tile grid.
The bit mask keeps the baked 30 m shape so the runtime can trim the water and
blend a soft shore.
"""

import argparse
import struct
from collections import defaultdict

import numpy as np
import tifffile
from scipy import ndimage

MAGIC = b"WATR"
VERSION = 2
HEADER_SIZE = 48
ENTRY_SIZE = 24


def fit_plane(xs, ys, heights):
    design = np.column_stack((xs, ys, np.ones_like(xs)))
    coef, *_ = np.linalg.lstsq(design, heights, rcond=None)
    residual = heights - design @ coef
    return coef, float(np.sqrt(np.mean(residual * residual)))


def detect_water(a, meter_per_texel):
    smooth = ndimage.gaussian_filter(a, 1.0)
    gy, gx = np.gradient(smooth, meter_per_texel)
    slope = np.hypot(gx, gy)
    local = ndimage.uniform_filter(a, size=31, mode="nearest")

    main_seed = (slope < 0.012) & (a < local - 4.0)

    # Large water bodies have no dry land in their local mean window, so they
    # need a separate, very-flat pass.
    large_seed = slope < 0.0035
    large_labels, large_count = ndimage.label(large_seed, structure=np.ones((3, 3), bool))
    large_objects = ndimage.find_objects(large_labels)
    large_sizes = ndimage.sum(large_seed, large_labels, range(1, large_count + 1))
    large_water = np.zeros(a.shape, bool)
    for index, size in enumerate(large_sizes):
        if size < 20000:
            continue
        label = index + 1
        sl = large_objects[index]
        mask = large_labels[sl] == label
        ys, xs = np.nonzero(mask)
        heights = a[sl][ys, xs]
        yy = ys.astype(np.float64) + sl[0].start
        xx = xs.astype(np.float64) + sl[1].start
        coef, rms = fit_plane(xx, yy, heights)
        if rms > 0.5:
            continue
        ring = ndimage.binary_dilation(mask, iterations=10) & ~mask
        if not ring.any():
            continue
        ring_mean = float(a[sl][ring].mean())
        if float(heights.mean()) < ring_mean - 2.0 or rms < 0.2:
            large_water[sl] |= mask

    candidate = main_seed | large_water
    labels, count = ndimage.label(candidate, structure=np.ones((3, 3), bool))
    objects = ndimage.find_objects(labels)
    sizes = ndimage.sum(candidate, labels, range(1, count + 1))

    water = np.zeros(a.shape, bool)
    component = np.zeros(a.shape, np.int32)
    planes = {}

    for index, size in enumerate(sizes):
        if size < 3:
            continue
        label = index + 1
        sl = objects[index]
        mask = labels[sl] == label
        ys, xs = np.nonzero(mask)
        heights = a[sl][ys, xs]
        yy = ys.astype(np.float64) + sl[0].start
        xx = xs.astype(np.float64) + sl[1].start
        coef, rms = fit_plane(xx, yy, heights)
        height_range = float(heights.max() - heights.min())
        if rms > 0.8 or height_range > 20.0:
            continue

        ring = ndimage.binary_dilation(mask, iterations=6) & ~mask
        if not ring.any():
            continue
        ring_mean = float(a[sl][ring].mean())
        mean = float(heights.mean())
        is_large = size >= 20000 and rms < 0.5 and (mean < ring_mean - 2.0 or rms < 0.2)
        if mean < ring_mean - 2.0 or is_large:
            water[sl] |= mask
            component[sl][mask] = label
            planes[label] = coef

    return water, component, planes


def tile_min_height(a, height, width, origin_x, origin_z, meter_per_texel, tile_size, tile_x, tile_z):
    world_x0 = tile_x * tile_size
    world_x1 = world_x0 + tile_size
    world_z0 = tile_z * tile_size
    world_z1 = world_z0 + tile_size
    col0 = max(0, int(np.floor((world_x0 - origin_x) / meter_per_texel)))
    col1 = min(width, int(np.ceil((world_x1 - origin_x) / meter_per_texel)) + 1)
    row0 = max(0, int(np.floor((height - 1) - (world_z1 - origin_z) / meter_per_texel)))
    row1 = min(height, int(np.ceil((height - 1) - (world_z0 - origin_z) / meter_per_texel)) + 1)
    if col0 >= col1 or row0 >= row1:
        return None
    return float(a[row0:row1, col0:col1].min())


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--tiff", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--tile-size", type=float, default=64.0)
    parser.add_argument("--origin-x", type=float, default=-2048.0)
    parser.add_argument("--origin-z", type=float, default=-2048.0)
    parser.add_argument("--meter-per-texel", type=float, default=30.0)
    parser.add_argument("--margin-tiles", type=int, default=1)
    parser.add_argument("--preview")
    args = parser.parse_args()

    a = tifffile.imread(args.tiff).astype(np.float32)
    a = ndimage.median_filter(a, size=3)
    height, width = a.shape
    print("dtm", width, "x", height, "at", args.meter_per_texel, "m")

    water, component, planes = detect_water(a, args.meter_per_texel)
    print("water fraction", round(float(water.mean()) * 100.0, 2), "%")

    ys, xs = np.nonzero(water)
    world_x = xs.astype(np.float64) * args.meter_per_texel + args.origin_x + args.meter_per_texel * 0.5
    world_z = (height - 1 - ys).astype(np.float64) * args.meter_per_texel + args.origin_z + args.meter_per_texel * 0.5
    tile_x = np.floor(world_x / args.tile_size).astype(np.int64)
    tile_z = np.floor(world_z / args.tile_size).astype(np.int64)
    components = component[ys, xs].astype(np.int64)

    tiles = defaultdict(lambda: defaultdict(int))
    for tx, tz, comp in zip(tile_x, tile_z, components):
        tiles[(int(tx), int(tz))][int(comp)] += 4

    for (tx, tz), counter in list(tiles.items()):
        comp = max(counter, key=counter.get)
        for dz in range(-args.margin_tiles, args.margin_tiles + 1):
            for dx in range(-args.margin_tiles, args.margin_tiles + 1):
                if dx == 0 and dz == 0:
                    continue
                tiles[(tx + dx, tz + dz)][comp] += 1

    entries = []
    for (tx, tz), counter in tiles.items():
        comp = max(counter, key=counter.get)
        coef = planes[comp]
        x0 = tx * args.tile_size
        z0 = tz * args.tile_size
        x1 = x0 + args.tile_size
        z1 = z0 + args.tile_size

        def level(x, z):
            col = (x - args.origin_x) / args.meter_per_texel
            row = (height - 1) - (z - args.origin_z) / args.meter_per_texel
            return float(coef[0] * col + coef[1] * row + coef[2])

        h00 = level(x0, z0)
        h10 = level(x1, z0)
        h01 = level(x0, z1)
        h11 = level(x1, z1)
        minimum = tile_min_height(
            a, height, width, args.origin_x, args.origin_z,
            args.meter_per_texel, args.tile_size, tx, tz)
        if minimum is None:
            continue
        entries.append((tx, tz, h00, h10, h01, h11))

    entries.sort(key=lambda e: (e[0], e[1]))
    print("water tiles", len(entries))

    mask = np.packbits(water[::-1], axis=1, bitorder="little")
    mask_offset = HEADER_SIZE + len(entries) * ENTRY_SIZE

    with open(args.out, "wb") as stream:
        stream.write(MAGIC)
        stream.write(struct.pack("<HH", VERSION, HEADER_SIZE))
        stream.write(struct.pack("<fff", args.tile_size, args.origin_x, args.origin_z))
        stream.write(struct.pack("<I", len(entries)))
        stream.write(struct.pack("<I", mask_offset))
        stream.write(struct.pack("<fff", args.origin_x, args.origin_z, args.meter_per_texel))
        stream.write(struct.pack("<HH", width, height))
        stream.write(struct.pack("<I", mask.shape[1]))
        for tx, tz, h00, h10, h01, h11 in entries:
            stream.write(struct.pack("<iiffff", tx, tz, h00, h10, h01, h11))
        stream.write(mask.tobytes())

    print("wrote", args.out)

    if args.preview:
        gy, gx = np.gradient(ndimage.gaussian_filter(a, 1.0), args.meter_per_texel)
        base = np.clip((a - a.min()) / (a.max() - a.min()), 0, 1)
        shade = np.clip(0.55 + (gx * -0.7 + gy * -0.7) * 4.0, 0.15, 1.2)
        gray = np.clip(base * shade, 0, 1)
        rgb = np.stack([gray, gray, gray], axis=-1)
        rgb[water] = rgb[water] * 0.25 + np.array([0.15, 0.45, 0.8]) * 0.75
        from PIL import Image
        image = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8))
        image.resize((image.width // 4, image.height // 4), Image.LANCZOS).save(args.preview)
        print("preview", args.preview)


if __name__ == "__main__":
    main()
