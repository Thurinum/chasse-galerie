import os
import re
import sqlite3
import struct
import sys

import numpy as np
from PIL import Image, ImageDraw
from pyproj import Transformer

GPKG = os.environ.get(
    "CGFOREST_GPKG",
    r"C:\tmp\opencode\ecoforest\31J\CARTE_ECO_MAJ_31J.gpkg",
)
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUTPUT = os.path.join(ROOT, "Assets", "ChasseGalerie", "ProceduralTerrain", "Forest", "ChasseGalerie.forest.bytes")

CELL_SIZE = 60.0
ORIGIN_X = -2048.0
ORIGIN_Z = -2048.0
SPAN_X = 201960.0
SPAN_Z = 79560.0
ORIGIN_EAST = 1475543.23
ORIGIN_NORTH = -57253.16

SPECIES = {
    "ES": 1,
    "BJ": 2,
    "SB": 3,
    "BP": 4,
    "PE": 5,
    "EN": 6,
    "EB": 7,
    "TO": 8,
    "HG": 9,
    "ER": 10,
    "PB": 11,
    "PG": 12,
    "PR": 13,
    "ML": 14,
    "FT": 15,
    "FN": 15,
    "FX": 15,
    "FO": 15,
    "PU": 15,
    "SE": 15,
    "TA": 15,
    "FH": 15,
    "EV": 15,
    "EA": 15,
    "BG": 15,
    "FR": 15,
    "OR": 15,
    "CH": 15,
    "PS": 15,
    "RX": 16,
    "RZ": 16,
    "CR": 16,
    "EP": 16,
    "EO": 17,
    "EU": 17,
    "FZ": 17,
    "PA": 17,
    "PH": 17,
    "MH": 17,
}


def parse_wkb(data, offset):
    endian = "<" if data[offset] == 1 else ">"
    type_value = struct.unpack_from(endian + "I", data, offset + 1)[0]
    offset += 5
    has_z = (type_value & 0x80000000) != 0
    has_m = (type_value & 0x40000000) != 0
    has_srid = (type_value & 0x20000000) != 0
    geometry_type = type_value & 0x1FFFFFFF
    if geometry_type > 1000:
        geometry_type %= 1000
    dimensions = 2 + (1 if has_z else 0) + (1 if has_m else 0)
    if has_srid:
        offset += 4
    if geometry_type == 6:
        count = struct.unpack_from(endian + "I", data, offset)[0]
        offset += 4
        polygons = []
        for _ in range(count):
            parts, offset = parse_wkb(data, offset)
            polygons.extend(parts)
        return polygons, offset
    if geometry_type == 3:
        rings, offset = parse_polygon(data, offset, endian, dimensions)
        return [rings], offset
    if geometry_type == 1:
        return [], offset + 16
    raise ValueError(f"Unsupported WKB type {geometry_type}")


def parse_polygon(data, offset, endian, dimensions):
    ring_count = struct.unpack_from(endian + "I", data, offset)[0]
    offset += 4
    rings = []
    for _ in range(ring_count):
        point_count = struct.unpack_from(endian + "I", data, offset)[0]
        offset += 4
        values = struct.unpack_from(endian + "d" * (point_count * dimensions), data, offset)
        offset += point_count * dimensions * 8
        xs = values[0::dimensions]
        ys = values[1::dimensions]
        rings.append((xs, ys))
    return rings, offset


def parse_gpkg_geometry(blob):
    if blob is None or len(blob) < 8 or blob[0] != 0x47 or blob[1] != 0x50:
        return []
    flags = blob[3]
    envelope = (flags >> 1) & 0x07
    offsets = {0: 0, 1: 32, 2: 48, 3: 48, 4: 64}
    polygons, _ = parse_wkb(blob, 8 + offsets.get(envelope, 0))
    return polygons


def parse_composition(text, cover):
    if not text:
        return []
    matches = re.findall(r"([A-Z]{2})(\d{1,3})", text)
    if matches:
        parts = [(code, int(percent)) for code, percent in matches]
    else:
        codes = re.findall(r"[A-Z]{2}", text)
        if not codes:
            return []
        share = 100 // len(codes)
        parts = [(code, share) for code in codes]
    parts.sort(key=lambda item: item[1], reverse=True)
    resolved = []
    for code, percent in parts[:4]:
        if code in ("EO", "EU", "FZ", "PA", "PH", "MH"):
            species = 16 if cover in ("R", "MR", "MM") else 15
        else:
            species = SPECIES.get(code, 15)
        resolved.append((species, percent))
    return resolved


def main():
    if not os.path.exists(GPKG):
        print("missing", GPKG)
        return 1

    width = int(np.ceil(SPAN_X / CELL_SIZE))
    height = int(np.ceil(SPAN_Z / CELL_SIZE))
    print("grid", width, height, "cells", width * height)

    db = sqlite3.connect(GPKG)
    db.row_factory = sqlite3.Row
    cur = db.cursor()

    attributes = {}
    for row in cur.execute(
        "select geoc_maj, densite, hauteur, eta_ess_pc, ty_couv_et from etage_maj_31j"
        " where eta_ess_pc is not null and length(eta_ess_pc) > 0"
        " and densite is not null and hauteur is not null"
    ):
        attributes[str(row["geoc_maj"]).strip()] = (
            float(row["densite"]),
            float(row["hauteur"]),
            str(row["eta_ess_pc"]),
            str(row["ty_couv_et"] or ""),
        )
    print("attributes", len(attributes))

    layer = Image.new("I", (width, height), 0)
    draw = ImageDraw.Draw(layer)
    transformer = Transformer.from_crs(32198, 3979, always_xy=True)

    ids = {}
    next_id = 1
    inserted = 0
    skipped = 0

    cur.execute("select geoc_maj, geocode, geom from pee_maj_31j")
    while True:
        rows = cur.fetchmany(2000)
        if not rows:
            break
        for row in rows:
            key = str(row["geoc_maj"] or row["geocode"] or "").strip()
            attribute = attributes.get(key)
            if attribute is None:
                skipped += 1
                continue
            density, stand_height, composition, cover = attribute
            parts = parse_composition(composition, cover)
            if not parts:
                skipped += 1
                continue
            polygons = parse_gpkg_geometry(row["geom"])
            if not polygons:
                skipped += 1
                continue
            identifier = next_id
            next_id += 1
            ids[identifier] = (parts, density, stand_height)
            for rings in polygons:
                if not rings:
                    continue
                xs, ys = rings[0]
                wx, wy = transformer.transform(xs, ys)
                points = [
                    (int(round((x - ORIGIN_EAST) / CELL_SIZE)), int(round((z - ORIGIN_NORTH) / CELL_SIZE)))
                    for x, z in zip(wx, wy)
                ]
                if len(points) < 3:
                    continue
                draw.polygon(points, fill=identifier)
                for hole in rings[1:]:
                    hx, hy = transformer.transform(hole[0], hole[1])
                    hole_points = [
                        (int(round((x - ORIGIN_EAST) / CELL_SIZE)), int(round((z - ORIGIN_NORTH) / CELL_SIZE)))
                        for x, z in zip(hx, hy)
                    ]
                    if len(hole_points) >= 3:
                        draw.polygon(hole_points, fill=0)
            inserted += 1
        print("polygons", inserted, "skipped", skipped, "attributes kept", len(ids))

    if inserted == 0:
        print("no polygons rasterized")
        return 1

    lookup_size = max(ids.keys()) + 2
    species_lut = np.zeros((4, lookup_size), dtype=np.uint8)
    weight_lut = np.zeros((4, lookup_size), dtype=np.uint8)
    density_lut = np.zeros(lookup_size, dtype=np.uint8)
    height_lut = np.zeros(lookup_size, dtype=np.uint8)

    for identifier, (parts, density, stand_height) in ids.items():
        total = sum(max(1, percent) for _, percent in parts)
        for index, (species, percent) in enumerate(parts):
            species_lut[index, identifier] = species
            weight_lut[index, identifier] = int(round(max(1, percent) / total * 255))
        density_lut[identifier] = int(round(np.clip(density / 100.0 * 255.0, 1, 255)))
        height_lut[identifier] = int(round(np.clip(stand_height, 1, 255)))

    raster = np.asarray(layer, dtype=np.int32)
    raster = np.where(raster < 0, 0, raster)
    raster = np.where(raster >= lookup_size, 0, raster)
    print("filled cells", int(np.count_nonzero(raster)), "of", raster.size)

    cells = np.zeros((height, width, 10), dtype=np.uint8)
    cells[..., 0] = species_lut[0, raster]
    cells[..., 1] = species_lut[1, raster]
    cells[..., 2] = species_lut[2, raster]
    cells[..., 3] = species_lut[3, raster]
    cells[..., 4] = weight_lut[0, raster]
    cells[..., 5] = weight_lut[1, raster]
    cells[..., 6] = weight_lut[2, raster]
    cells[..., 7] = weight_lut[3, raster]
    cells[..., 8] = density_lut[raster]
    cells[..., 9] = height_lut[raster]

    species_table = bytes(range(18))
    header = b"CGFOREST"
    header += struct.pack("<i", 1)
    header += struct.pack("<f", CELL_SIZE)
    header += struct.pack("<f", ORIGIN_X)
    header += struct.pack("<f", ORIGIN_Z)
    header += struct.pack("<i", width)
    header += struct.pack("<i", height)
    header += struct.pack("<i", len(species_table))
    header += struct.pack("<i", 0)
    header += species_table

    os.makedirs(os.path.dirname(OUTPUT), exist_ok=True)
    with open(OUTPUT, "wb") as handle:
        handle.write(header)
        handle.write(cells.tobytes())

    print("written", OUTPUT, os.path.getsize(OUTPUT))
    return 0


if __name__ == "__main__":
    sys.exit(main())
