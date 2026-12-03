# Water bake

Bakes per-tile water levels and a shoreline mask from the LiDAR DTM used to make
the terrain pack.

Water is detected as flat, locally low surfaces with a tight plane fit. Each
64 m terrain tile that touches water stores the four corner heights of the
fitted water plane, so the runtime can build a small water surface per tile
instead of one global plane. A bit mask at DTM resolution is baked alongside the
tiles so the runtime can trim the water to the actual shoreline and blend it
into the land instead of following the 64 m tile grid.

```
python Tools/WaterBake/bake_water.py \
  --tiff "F:/Projects/Others/GeoTiff/data/ChasseGalerie30.tif" \
  --out Assets/ChasseGalerie/ProceduralTerrain/Heightmaps/ChasseGalerie.water.bytes
```

Assign the generated `.bytes` file to `Terrain Pack > Water Tile Data`.

The output format is a little-endian binary TextAsset:

- Header (48 bytes):
  - `WATR`, version (2), header size (48)
  - tile size, tile origin X/Z, tile entry count
  - mask offset, mask origin X/Z, mask texel size
  - mask width/height and row stride in bytes
- Entry (24 bytes): tile X, tile Z, and the four corner water heights `h00, h10, h01, h11`.
- Mask: one bit per DTM texel, rows packed little-endian, row 0 = south, bit set when the texel is water.

Version 1 files (32 byte header, no mask) still load; the runtime then treats
every tile as fully covered water.
