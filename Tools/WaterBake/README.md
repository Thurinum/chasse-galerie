# Water bake

Bakes per-tile water levels from the LiDAR DTM used to make the terrain pack.

Water is detected as flat, locally low surfaces with a tight plane fit. Each
64 m terrain tile that touches water stores the four corner heights of the
fitted water plane, so the runtime can build a small water surface per tile
instead of one global plane.

```
python Tools/WaterBake/bake_water.py \
  --tiff "F:/Projects/Others/GeoTiff/data/ChasseGalerie30.tif" \
  --out Assets/ChasseGalerie/ProceduralTerrain/Heightmaps/ChasseGalerie.water.bytes
```

Assign the generated `.bytes` file to `Terrain Pack > Water Tile Data`.

The output format is a little-endian binary TextAsset:

- Header (32 bytes): `WATR`, version, header size, tile size, origin X/Z, entry count.
- Entry (24 bytes): tile X, tile Z, and the four corner water heights `h00, h10, h01, h11`.
