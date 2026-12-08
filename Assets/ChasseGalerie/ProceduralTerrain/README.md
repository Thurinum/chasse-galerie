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
- Mesh LOD meshes and per-level distances
- Baked impostor texture and world size, plus a `useImpostor` opt-out
- Optional point-light attachments

For each tile, points are placed with a uniform distribution and the palette's Markov sampler chooses each point's type. Base probabilities are normalized and the previous point's type gets a persistence boost. Trees, rocks and obstacles come from that sampler; buildings do not (see below), and a clearing removes trees around buildings and along roads.

## Villages

Buildings are placed by `TerrainVillageGenerator`, which is deterministic in world space and independent of tile boundaries:

- One candidate village per `villageCellSize` cell. A candidate is kept only when the height field has data across its footprint, the ground is flat enough and it is clear of water.
- Each village gets a bent main street plus two to five side roads. The road count is capped at `TerrainVillage.MaxRoads` because the whole network is uploaded per chunk.
- Houses are laid out on both sides of every road, facing the street, with a seeded mix of gaps and overlaps rejected against the plots already placed. A landmark definition is placed on the main street for `villageLandmarkChance` of villages.
- Trees are removed inside the road corridor and around buildings.

Roads are painted by the terrain material: each terrain chunk uploads up to eight road segments through a `MaterialPropertyBlock`, and `Terrain.shader` evaluates the distance to those segments per pixel, but only when the chunk has roads.

Tuning is on `ProceduralTerrainWorld` under **Villages** (`villageCellSize`, `villageChance`, radius range, road width, spacing, setback, skip chance, landmark chance, tree clearance, `maxVillageBuildingsPerTile`). `TerrainPointDefinition.VillageRole` decides whether a definition is used as a house, a landmark, or both (`Any`).

## Rendering and culling

- Terrain tiles are regular `MeshRenderer`s with one shared material.
- Near point meshes use `Graphics.RenderMeshInstanced`; far tiles use camera-facing billboard impostors for definitions that enable them, while definitions with mesh LODs keep drawing their cheapest mesh.
- Frustum culling runs per tile and per point spatial cell.
- Terrain-aware occlusion marches camera-to-bounds rays through the loaded height-field tiles and is refreshed on `occlusionUpdateInterval`.
- Near tiles are exempt from occlusion testing to avoid pop-in.

## Impostors

Open any `TerrainPointDefinition` and press `Generate Impostor`. The editor renders the mesh into a 96x96 alpha texture, writes a PNG next to the definition, configures the importer, and stores the texture plus world-space size.

## Far LODs

`TerrainPointDefinition` also stores `lodMeshes` plus one `lodDistances` entry per level. A distance of `0` means "any distance", so the last level covers the far band. Press `Generate Far LODs` in the inspector to bake decimated copies of the base mesh into `Palette/Meshes/LODs` (vertex clustering with averaged normals and UVs), then clear `useImpostor` for definitions that should stay geometric at every distance.

Buildings ship with three levels (base, 50%, 20%) switched at 160 m and 380 m and no impostor, so their silhouettes and lighting stay correct out to the fog wall. Trees keep billboard impostors because there are thousands of them.

## Tuning

The main knobs are public fields on `ProceduralTerrainWorld`:

- Streaming: `seed`, `tileSize`, `ringRadius`, `maxTileCreationsPerFrame`, `tileCreationBudgetMs`, `maxMeshBuildsInFlight`.
- Shape: frequency, amplitude, octaves, ridge strength, warp.
- LOD: four mesh resolutions and three distance thresholds.
- Points: `pointsPerTile`, `pointMeshDistance`, clearing and margin behavior.
- Villages: cell size, chance, radius range and the road/house layout knobs.
- Culling: occlusion toggle, refresh interval, near distance, ray bias.

`TerrainPointPalette` controls type probabilities and clustering. `TerrainPointDefinition` controls per-mesh scale ranges.

## Notes

- The mesh path uses a compute shader to generate adaptive topology and vertex data.
- Occlusion is height-field occlusion; buildings and trees do not occlude other point batches.
