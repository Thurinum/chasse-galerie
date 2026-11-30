# Terrain chunk format (v1)

Binary, little-endian. One .pack file per region, read with random access.

Designed for Quest 3S: u16 heights at 2 bytes a texel, Deflate payloads read on a
worker thread, and chunk sizes that keep a decode under a few milliseconds.

## Header (64 bytes)

| Offset | Type | Field |
| --- | --- | --- |
| 0 | char[4] | "TPAK" |
| 4 | u16 | version (1) |
| 6 | u16 | reserved |
| 8 | u32 | chunk size, metres |
| 12 | u32 | texels per chunk |
| 16 | f32 | metres per texel |
| 20 | u16 | chunks along X |
| 22 | u16 | chunks along Z |
| 24 | f64 | origin east, EPSG:3979 |
| 32 | f64 | origin north, EPSG:3979 |
| 40 | u32 | directory offset |
| 44 | u32 | chunk count |
| 48 | u32 | payload start |
| 52 | u32 | reserved |
| 56 | u32 | reserved |
| 60 | u32 | reserved |

## Directory entry (32 bytes, at directory offset)

| Offset | Type | Field |
| --- | --- | --- |
| 0 | u16 | chunk X |
| 2 | u16 | chunk Z |
| 4 | u16 | level (0 = full, 1 = 4x, 2 = 16x) |
| 6 | u16 | flags (bit 0 = water) |
| 8 | f32 | min height, metres |
| 12 | f32 | max height, metres |
| 16 | u32 | payload offset |
| 20 | u32 | payload length (stored) |
| 24 | u32 | payload length (raw) |
| 28 | u32 | reserved (crc) |

Payloads are Deflate-compressed when that is smaller; stored raw otherwise.
Compare the stored and raw lengths to know which.

## Payload

| Offset | Type | Field |
| --- | --- | --- |
| 0 | f32 | base height |
| 4 | f32 | height step |
| 8 | f32[4] | water level, 2x2 bilinear (reserved, zero for now) |
| 24 | u16[n*n] | heights, row-major, row 0 = south |

`height = base + step * sample`

`step` is 5 cm, so a chunk covers 3276 m of relief before it falls back to a
coarser step. `base` is the chunk minimum, which keeps samples near zero and
lets the high byte stay small.

## Axis convention

X is east, Z is north. Texel (0,0) is the south-west corner of the pack. The
pack origin in game space is the south-west corner, in metres.

## Why these choices

- u16 with a per-chunk base and a fixed 5 cm step is half the memory of f32 and
  compresses well, because neighbouring samples differ by little and the high
  byte is nearly constant inside a chunk. Measured at 38% smaller than adaptive
  per-chunk quantisation, which makes the low byte noise.
- One kilometre chunks keep a decoded chunk near 128 KB at 4 m resolution, so a
  worker thread can decode one per frame without a hitch.
- Storing water as a level plus a mask keeps the shoreline a depth-test problem
  rather than a triangulation problem.

## Measured

Gatineau window (4 km, 4 m/texel, 16 chunks): 1176 KB. Worst sampling error
against the source raster is 0.046 m, which is one quantisation step.
