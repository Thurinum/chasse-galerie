# Procedural Terrain

Runtime, streaming, GPU-tessellated terrain with deterministic decoration and impostor LODs.

## Contents

- Runtime: `Runtime/` (`ChasseGalerie.ProceduralTerrain`).
- Editor tools: `Editor/` (world inspector, point definition/palette inspectors, impostor baker, live editor streaming).
- Runtime data: `Palette/` (palette, point definitions, meshes, materials, textures, impostors).

## Runtime overview

`ProceduralTerrainWorld` owns a fixed ring-buffer of tiles around `viewer`:

- Ring size is `(2 * ringRadius + 1)^2`. Coordinates map directly into ring slots, so leaving tiles are released and their slots reused.
- New tiles are generated with `maxTileCreationsPerFrame` and `tileCreationBudgetMs`; meshes are built asynchronously with `maxMeshBuildsInFlight` jobs.
- Tiles outside the ring are disposed immediately.

Each tile has:

- A deterministic height map sampled from one global continuous height field. Neighbouring tiles share exact edge samples.
- A compute-shader generated mesh with four distance LODs.
- Downward side skirts that hide T-junction cracks between LODs.
- Point instances generated from a deterministic sampler.
- A per-tile spatial grid (`TerrainPointSpatialGrid`) for point culling and hit queries.

## Point types

`TerrainPointPalette` contains the point definitions and type rules. `TerrainPointDefinition` stores:

- Type (`Tree`, `Rock`, `Building`, `Obstacle`)
- Mesh
- Material (optional)
- Minimum and maximum scale
- Spawn weight
- Baked impostor texture and world size
- Optional point-light attachments

For each tile, points are placed with a uniform distribution and the palette's Markov sampler chooses each point's type. Base probabilities are normalized; the previous point's type gets a persistence boost, buildings use a hamlet cluster and cooldown, and a clearing removes trees around buildings.

## Rendering and culling

- Terrain tiles are regular `MeshRenderer`s with one shared material.
- Near point meshes use `Graphics.RenderMeshInstanced`; far tiles use camera-facing billboard impostors.
- Frustum culling runs per tile and per point spatial cell.
- Terrain-aware occlusion marches camera-to-bounds rays through the loaded height-field tiles and is refreshed on `occlusionUpdateInterval`.
- Near tiles are exempt from occlusion testing to avoid pop-in.

## Impostors

Open any `TerrainPointDefinition` and press `Generate Impostor`. The editor renders the mesh into a 96x96 alpha texture, writes a PNG next to the definition, configures the importer, and stores the texture plus world-space size.

## Tuning

The main knobs are public fields on `ProceduralTerrainWorld`:

- Streaming: `seed`, `tileSize`, `ringRadius`, `maxTileCreationsPerFrame`, `tileCreationBudgetMs`, `maxMeshBuildsInFlight`.
- Shape: frequency, amplitude, octaves, ridge strength, warp.
- LOD: four mesh resolutions and three distance thresholds.
- Points: `pointsPerTile`, `pointMeshDistance`, clearing and margin behavior.
- Culling: occlusion toggle, refresh interval, near distance, ray bias.

`TerrainPointPalette` controls type probabilities and clustering. `TerrainPointDefinition` controls per-mesh scale ranges.

## Notes

- The mesh path uses a compute shader to generate adaptive topology and vertex data.
- Occlusion is height-field occlusion; buildings and trees do not occlude other point batches.
