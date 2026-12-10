# Terrain Pack

Baked height and water data for the streaming world. `TerrainPack` decodes a checked-in `TPAK` file, samples height bilinearly, and exposes per-tile water levels plus a shoreline mask. It is a data source, not a renderer: tile meshes, streaming, points and water meshes are owned by `Assets/ChasseGalerie/ProceduralTerrain`.

## Contents

Three assemblies. Core and Runtime types are in `ChasseGalerie.Terrain`; the editor tools are in `ChasseGalerie.Terrain.EditorTools`.

- **Core** (`ChasseGalerie.Terrain.Core`, `noEngineReferences`): `TerrainChunkKey`, `TerrainChunkInfo`, `HeightChunk`, `TerrainChunkCodec`, `TerrainPackReader`, `TerrainPackWriter`. Pure .NET binary format code with no UnityEngine dependency.
- **Runtime** (`ChasseGalerie.Terrain.Runtime`, references Core): `TerrainPack` ScriptableObject, `TerrainHeightSourceAsset`, `ITerrainHeightSource`, `TerrainWaterTiles`. This is what the game loads and samples.
- **Editor** (`ChasseGalerie.Terrain.Editor`, Editor platform only, references Core, Runtime and `ChasseGalerie.ProceduralTerrain`): `TerrainMapBaker` bakes a shaded preview texture, `TerrainMapWindow` is the interactive map/teleport window.

## Format

- Container: little-endian, magic `TPAK`, version `1`, 64-byte header, 32-byte directory entries, optional Deflate payloads.
- Key: `TerrainChunkKey(x, z, level)` where `x`/`z` are `floor(localMetres / chunkSizeMetres)` and `level` is `0` (full), `1` (4x) or `2` (16x). Keys are stored as `u16`, so pack-local chunk coordinates must be non-negative. The runtime only reads level 0.
- Payload: 24-byte header — `f32` base height at byte 0, `f32` height step at byte 4, four reserved water floats at bytes 8–23 — followed by `u16[n*n]` heights, row-major, row 0 south.
- Encoding: `height = base + step * sample`; `TerrainChunkCodec.Quantise` rounds and clamps to `ushort`. Base is normally the chunk minimum and step is 5 cm, so a chunk spans 3276 m of relief. The codec writes and reads the `u16` values explicitly little-endian.
- Directory entry: `u16` chunk X, `u16` chunk Z, `u16` level, `u16` flags (bit 0 = water), `f32` min height, `f32` max height, `u32` payload offset, `u32` stored length, `u32` raw length, `u32` reserved. Stored length less than raw length means Deflate.
- Pack extent: header stores chunk size, texels per chunk, metres per texel, chunk counts, EPSG:3979 origin east/north, directory offset, chunk count and payload start. `TerrainPackReader` derives `MinHeight`/`MaxHeight` from the directory entries.
- Shipped pack (`ChasseGalerie Story.pack.bytes`, referenced by `ChasseGalerie Pack.asset`): 1020 m chunks, 34 texels per chunk at 30 m, 205 x 80 chunks (16,400 chunks, about 209 x 82 km), EPSG:3979 origin `(1472880, -134640)`, step 0.05 m, 34.5 MB on disk.

Full byte tables, rationale and measured error are in [Docs/ChunkFormat.md](Docs/ChunkFormat.md).

## Runtime API

### TerrainPack

Asset fields: `pack` (TextAsset), `waterTileData` (TextAsset), `origin` (Vector2, pack corner inside the terrain root frame), `elevationOffset`, `fallbackHeight`, `borderFalloff` (default 512 m), `residentChunks` (default 48).

- `EnsureLoaded()` / `IsLoaded` — opens `pack.bytes` through a seekable `MemoryStream` and parses the header and directory. `OnDisable` and `OnValidate` close the reader and clear caches.
- `HasChunk(TerrainChunkKey)` / `HasChunkAt(float x, float z)` — true where the directory has a level-0 chunk. `x`/`z` are terrain-root local metres; `origin` is subtracted first.
- `HasData(float x, float z)` — alias for `HasChunkAt`; false outside the pack and in holes.
- `SampleHeight(float x, float z)` — bilinear interpolation over the global texel grid. Outside the pack span it returns `fallbackHeight + elevationOffset`. Inside the span, a missing chunk samples as `fallbackHeight`. Within `borderFalloff` of the outer boundary it blends from fallback with `SmoothStep`. `elevationOffset` is added last.
- `MinHeight` / `MaxHeight` — directory extrema plus `elevationOffset`.
- `Origin` — `origin` field; `OriginEast` / `OriginNorth` — header EPSG:3979 values; `SizeMetres`, `ChunkCounts`, `ChunkSizeMetres`, `ChunkCount`, `Coverage`, `ResidentChunkCount`, `WaterTiles`.
- Chunk cache: decoded chunks live in a dictionary with a FIFO queue capped at `residentChunks`. A cache hit does not refresh its position, so it is not an LRU.

### ITerrainHeightSource / TerrainHeightSourceAsset

`ITerrainHeightSource` has `MinHeight`, `MaxHeight`, `HasData(x, z)` and `SampleHeight(x, z)`. `TerrainHeightSourceAsset` is an abstract `ScriptableObject` that implements it; `HasData` defaults to `true`, and `TerrainPack` overrides it with a chunk lookup.

### TerrainWaterTiles

Parsed from the optional water TextAsset. Exposes `TileSize`, `OriginX`, `OriginZ`, `Count`, `HasMask`, `TryGet(tileCoordinate, out tile)`, `TrySample(worldX, worldZ, out level)` and `SampleCoverage(worldX, worldZ)`.

- `TryGet` binary-searches sorted 24-byte entries; a `TerrainWaterTile` holds the four corner levels `H00`, `H10`, `H01`, `H11` and bilinear `Sample(u, v)`, plus `MinLevel`/`MaxLevel`.
- `TrySample` maps world metres to `floor(world / TileSize)`, returns false when no entry exists, and bilinearly interpolates the corners at the tile fraction.
- `SampleCoverage` bilinearly samples the packed bit mask (half-texel offset); outside the mask it returns 0, and with no mask it returns 1.

Height is in metres. X is east, Z is north; texel (0,0) and the pack origin are the south-west corner. `TerrainPack.SampleHeight` expects terrain-root local coordinates; `ProceduralTerrainWorld` converts world positions with `InverseTransformPoint` before sampling.

## Pipeline

The pack is authored outside Unity. `TerrainPack.pack` is documented as "produced by the geotiff importer", no script in this repo calls `TerrainPackWriter`, and the shipped `.bytes` files are checked in. `TerrainPackWriter` and `TerrainChunkCodec.Encode` define the contract if a pack is rebuilt: chunks are appended (Deflate when smaller), the directory is written, then the header is back-filled.

`TerrainMapBaker` is a consumer, not a pack producer. Its `Bake` menu loads `Assets/_ChasseGalerie/Environment/Terrain/Environment/Terrain/Heightmaps/ChasseGalerie Pack.asset`, calls `Build(pack, 8)`, samples `HasChunkAt` and `SampleHeight` at pixel centres, shades with neighbour height differences, tints by `MinHeight`..`MaxHeight`, and writes `Environment/Terrain/Heightmaps/ChasseGalerie.map.asset` (copying into the existing asset when present). Uncovered pixels are dark grey.

`TerrainMapWindow` workflow: assign or auto-find the first `TerrainPack` and first `ProceduralTerrainWorld`; it reuses `ChasseGalerie.map.asset` when present, otherwise builds an in-memory map at 2–32 pixels per chunk. It overlays water (using `WaterTiles` and `world.waterSurfaceOffset`), chunk grid, active streaming tiles and villages. Scroll zooms, drag pans, double-click or middle-click teleports the viewer to `pack.SampleHeight` at that point. Toolbar buttons: Fit, Refresh, Google Maps, Grid, Tiles, Villages, Follow.

Water companion generation is the Python tool in [Tools/WaterBake/README.md](../../../Tools/WaterBake/README.md): `bake_water.py` reads the same DTM and writes `.water.bytes`, assigned to `Terrain Pack > Water Tile Data`.

Wiring: `ProceduralTerrainWorld.heightmapSource` is assigned `ChasseGalerie Pack.asset` in `Assets/_ChasseGalerie/Scenes/MainScene.unity` and `Canoe/Canoe.unity`. When null, the world falls back to the procedural `TerrainHeightField`. On initialize the world publishes `_TerrainHeightRange` from the source's `MinHeight`/`MaxHeight` and reads `pack.WaterTiles`.

## Water

The companion file uses magic `WATR`, version 2, a 48-byte header and 24-byte entries; version 1 (32-byte header, no mask) still parses. Each entry stores tile X/Z and four corner water heights `h00, h10, h01, h11` for one terrain tile. The mask stores one bit per DTM texel with a byte stride, origin and texel size; rows run south to north and a set bit marks water. The shipped file uses 64 m tiles, origin `(-6208, -6784)`, 31,491 water tiles and a 30 m, 6732 x 2652 mask.

`ProceduralTerrainWorld` consumes it as follows:

- On initialize it takes `pack.WaterTiles`. If `TileSize` differs from `ProceduralTerrainWorld.tileSize` by more than 0.01 m, or the water origin differs from the pack origin by more than 0.01 m, it logs a warning and disables water entirely.
- Per water tile it builds a 16 x 16 water mesh at the four baked corner levels, plus `waterSurfaceOffset` (default 0.35 m). Vertex alpha is `SampleCoverage`, and triangles whose corners are all at or below 0.02 coverage are skipped.
- It removes generated points that sit below `water level + waterSurfaceOffset + 0.5 m`, or where coverage is at most 0.5. The village generator rejects sites where water coverage exceeds 0.1.

Constraints: the bake tile size must equal `ProceduralTerrainWorld.tileSize` (both default 64 m), the baked tile origin must equal `TerrainPack.origin`, and entries are optional per tile, so a tile without water simply gets no water mesh.

## Tools

- [Tools/WaterBake/README.md](../../../Tools/WaterBake/README.md) — `bake_water.py` flags: `--tiff`, `--out`, `--tile-size` (64), `--origin-x`/`--origin-z`, `--meter-per-texel` (30), `--margin-tiles`, `--preview`.
- `Chasse Galerie > Terrain > World Map` — opens `TerrainMapWindow`.
- `Chasse Galerie > Terrain > Bake World Map` — runs `TerrainMapBaker.Bake`.
- `Assets > Create > Chasse Galerie > Terrain > Terrain Pack` — creates a new `TerrainPack` asset.

## Gotchas

- Call `EnsureLoaded()` before `HasChunkAt`: `ChunkSizeMetres` is 0 until the reader opens, and the chunk key divides by it.
- Sampling a chunk for the first time inflates its Deflate payload and allocates a `ushort[]` on the calling thread. The 48-chunk FIFO cache absorbs repeated sampling but can evict a still-hot chunk after 48 new ones.
- The format assumes `ChunkSizeMetres == TexelsPerChunk * MeterPerTexel`. `HasChunkAt` keys by chunk size while `SampleHeight` indexes texels by `TexelsPerChunk`; the shipped pack satisfies 1020 = 34 x 30.
- Outside the pack span, `SampleHeight` returns the fallback immediately; the `borderFalloff` blend applies only inside the span. Holes inside the span also read as fallback per sample.
- `elevationOffset` shifts height samples and `MinHeight`/`MaxHeight`, but not water levels or `waterSurfaceOffset`. A non-zero elevation offset leaves water at its baked height.
- The terrain shader's global `_TerrainHeightRange` comes from the active source's `MinHeight`/`MaxHeight`; swapping packs rescales the shader's normalized height and high-altitude material band without touching the shader.
- The pack is a `TextAsset` held fully in memory (34.5 MB shipped). There is no streaming of pack bytes.
- The chunk water flag and the four reserved payload floats are not read by `TerrainPack`; water comes only from the companion file.
- A version 1 water file has no mask, so `SampleCoverage` returns 1 and every listed tile is treated as fully wet.
- `TerrainMapBaker` hardcodes `ChasseGalerie Pack.asset` and 8 pixels per chunk; pointing it at another pack still overwrites `Environment/Terrain/Heightmaps/ChasseGalerie.map.asset`.
- Authored locations outside the pack log a warning at startup, and generated points outside `HasData` are removed.

## Key files

| File | Purpose |
| --- | --- |
| `Core/HeightChunk.cs` | Decoded chunk: `HeightAt(x, z)` returns `base + step * sample`, clamped to the texel grid. |
| `Core/TerrainChunkCodec.cs` | Payload decode/encode and float-to-`ushort` quantisation. |
| `Core/TerrainChunkInfo.cs` | Directory entry data, flags and `HasWater`. |
| `Core/TerrainChunkKey.cs` | Chunk coordinate, `At(...)` from metres, equality and hashing. |
| `Core/TerrainPackReader.cs` | Header/directory parsing, chunk lookup and payload inflation. |
| `Core/TerrainPackWriter.cs` | Pack description, chunk append, compression, directory and header write. |
| `Runtime/ITerrainHeightSource.cs` | Height source contract used by the streaming world. |
| `Runtime/TerrainHeightSourceAsset.cs` | `ScriptableObject` base implementing the contract. |
| `Runtime/TerrainPack.cs` | Pack asset, sample/border/fallback logic, chunk cache, water access. |
| `Runtime/TerrainWaterTiles.cs` | Water header, entries, binary search, level and coverage sampling. |
| `Editor/TerrainMapBaker.cs` | Bakes the shaded world map preview texture. |
| `Editor/TerrainMapWindow.cs` | Map window, overlays, navigation, teleport, live map/water build. |
| `Docs/ChunkFormat.md` | Binary format tables and design notes. |

## Related docs

- [Docs/ChunkFormat.md](Docs/ChunkFormat.md) — exact header, directory and payload byte layout.
- [Tools/WaterBake/README.md](../../../Tools/WaterBake/README.md) — water bake purpose, command and output format.
- [ProceduralTerrain/README.md](../ProceduralTerrain/README.md) — streaming renderer; "Terrain pack" covers how the shipped pack and forest grid were produced.
- [ProceduralTerrain/Docs/AuthoredLocations.md](../ProceduralTerrain/Docs/AuthoredLocations.md) — authored sites that depend on pack coverage.
