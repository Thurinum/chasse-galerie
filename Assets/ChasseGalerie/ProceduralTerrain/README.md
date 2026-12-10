# Procedural Terrain

Runtime, streaming, GPU-tessellated terrain with deterministic decoration and impostor LODs.

## Contents

- Runtime: `Runtime/` (`ChasseGalerie.ProceduralTerrain`).
- Editor tools: `Editor/` (world inspector, point definition/palette inspectors, impostor baker, live editor streaming).
- Runtime data: `Assets/_ChasseGalerie/Environment/` (terrain palette, point definitions, meshes, materials, impostor textures), grouped by identity.
- Docs: `Docs/AuthoredLocations.md` (authoring workflow, field reference, limits and troubleshooting).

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
- Optional fake-light attachments, used for projected ground pools and window/door lighting (no realtime Lights)

For each tile, points are placed with a uniform distribution and the palette's Markov sampler chooses each point's type. Base probabilities are normalized and the previous point's type gets a persistence boost. Trees, rocks and obstacles come from that sampler; buildings do not (see below), and a clearing removes trees around buildings and along roads.

## Monoliths

`TerrainMonolithField` scatters deterministic clusters of giant obsidian columns. One candidate is seeded per `monolithCellSize` cell, and a kept cluster places three to seven monoliths in a ring of `monolithClusterRadiusMin`..`max` metres. Heights come from the `Monolith` point definition (50-150 m), so a cluster reads as a landmark from anywhere inside the streamed ring. Cluster sites are rejected inside villages, cities and authored locations.

Monoliths use the `Monolith` point definition: the menhir mesh from the Polytope Studio pack with its three baked LODs, the `ChasseGalerie/Monolith` shader (a textureless procedural obsidian material), no impostor, no render-distance cap, and `ignoreOcclusion` so their tops stay visible over ridges. Their type is `Obstacle`, so `TerrainPointHitDetector` reports them as flight obstacles.

Tuning is under **Monoliths** on `ProceduralTerrainWorld` (`monoliths`, `monolithCellSize`, `monolithChance`, cluster radius and count, `monolithMinSpacing`).

## Villages

Buildings are placed by `TerrainVillageGenerator`, which is deterministic in world space and independent of tile boundaries:

- One candidate village per `villageCellSize` cell. A candidate is kept only when the height field has data across its footprint, the ground is flat enough and it is clear of water.
- Each village gets a bent main street plus two to five side roads. The road count is capped at `TerrainVillage.MaxRoads` because the whole network is uploaded per chunk.
- Houses are laid out on both sides of every road, facing the street, with a seeded mix of gaps and overlaps rejected against the plots already placed. A landmark definition is placed on the main street for `villageLandmarkChance` of villages.
- Trees are removed inside the road corridor and around buildings.

Roads are painted by the terrain material: each terrain chunk uploads up to eight road segments through a `MaterialPropertyBlock`, and `Terrain.shader` evaluates the distance to those segments per pixel, but only when the chunk has roads.

Tuning is on `ProceduralTerrainWorld` under **Villages** (`villageCellSize`, `villageChance`, radius range, road width, spacing, setback, skip chance, landmark chance, tree clearance, `maxVillageBuildingsPerTile`). `TerrainPointDefinition.VillageRole` decides whether a definition is used as a house, a landmark, or both (`Any`).

## Cities

A `TerrainCity` component turns one closed spline into a continuous street grid instead of individual villages. Each `blockSize` cell whose centre lands inside the spline gets one north/south and one east/west street, and houses line both sides of every street with the same spacing, setback, skip chance and landmark settings the villages use. Streets sit at the block centre and run edge to edge, so neighbour blocks join into continuous avenues; the avenue offset is hashed per column and row, so the grid is not perfectly regular.

Cities reuse the village pipeline: `ProceduralTerrainWorld` prepares them alongside authored locations, merges them into `TerrainVillageGenerator` as `TerrainVillageRegion` entries, and they emit into the same `TerrainVillage` plot and road lists. They therefore share the eight-slot per-chunk road budget and `maxVillageBuildingsPerTile`. Procedural villages are suppressed inside a city, and non-tree default scatter (rocks, obstacles) is removed there.

`TerrainCityFactory.BuildMontreal` builds the shipped pair under `Cities`: `Montreal Island` and `Montreal South Shore`, both traced from real coordinates through `TerrainGeoProjection`. Blocks are rejected when their centre falls outside the spline, on water, or across too much relief; individual houses are re-tested against water, so the shoreline comes out ragged.

Buildings do not spawn realtime Lights. Each light attachment becomes a fake light:

- Ground pools are projected per-pixel by `Terrain.shader`. Every chunk uploads up to 32 nearby pools through its `MaterialPropertyBlock`; the shader evaluates a distance-and-facing falloff, so the pool follows the terrain instead of floating on a quad.
- Walls and doors are lit per-pixel by `ChasseGalerie/Lit` when `_RECEIVE_FAKE_LIGHTS` is enabled. The material receives the nearest pools as global uniforms and adds a normal-aware falloff to the surface colour.
- Impostors use the baked `_EmissionMap` produced by `TerrainImpostorBaker` from the same attachments, gated on the global `_TerrainNightFactor`, so distant buildings keep cheap window lights without any per-pixel light loop.
- `lightDecalDistance` on `ProceduralTerrainWorld` is the cutoff for collecting fake-light pools.

Light colors, intensity, range and local position come from `TerrainPointDefinition`'s light attachments. They drive both the runtime fake lights and the baked impostor emission.

## Authored locations

Each authored location is a scene GameObject with a `SplineContainer` (Unity Splines) and a `TerrainAuthoredLocation` component. The transform is the origin, the container's closed splines are the area, and the component holds the hand-placed placements plus two scatter rule lists:

- `surroundingScatter` spawns points in a distance band outside the area edge (stumps around the lumber camp).
- `insideScatter` scatters points inside the area (crates and barrels in Lavaltrie).

The transform can be snapped to the site's real latitude/longitude through `TerrainGeoProjection` (EPSG:3979 Lambert Conformal Conic) with the inspector button. `TerrainAuthoredLocationRegistry` buckets every location by the terrain tiles its bounds touch, so the point generator resolves the locations for a tile with a dictionary lookup instead of a scene scan. Locations suppress default scatter inside their areas and block procedural village sites that overlap them; placements and scatter are drawn through the terrain's instanced point batches in terrain-local space.

`TerrainAuthoredLocationFactory.BuildAll` recreates the shipped pair at their geographic anchors; the prop definitions come from `TerrainPropFactory` (stump 24, crate 12, lantern 36, barrel 50, log pile 72, campfire 112 triangles, all instanced).

The painted street is a single straight segment derived from the polygon's principal axis (`paintStreet`, `streetWidth`, `streetInset`); multi-road authoring is not implemented. Authored points share a 48-point per-tile budget per location and a 72-point global authored budget, and their roads share the eight per-chunk road slots with procedural villages. See `Docs/AuthoredLocations.md` for the authoring workflow, field reference, refresh behavior and troubleshooting.

## Terrain pack

The shipped height pack is a Copernicus GLO-30 extract of the real Gatineau valley to Lavaltrie corridor (209 x 82 km at 30 m per texel), resampled to EPSG:3979 and written with `TerrainPackReader` semantics. Water is derived from the DEM's flat water surfaces and stored in the companion `.water.bytes` file.

The forest grid is baked for the same extent from ESA WorldCover 10 m land cover: tree cover at 0.92 density, wetland 0.55, shrubland 0.35, grassland 0.12, cropland 0.03 (hedgerows and field trees), built-up and water at 0, with species weighted by elevation. It uses 60 m cells (3,485 x 1,360) anchored at the pack origin.

## Rendering and culling

- Terrain tiles are regular `MeshRenderer`s with one shared material.
- Near point meshes use `Graphics.RenderMeshInstanced`; far tiles use camera-facing billboard impostors for definitions that enable them, while definitions with mesh LODs keep drawing their cheapest mesh.
- Frustum culling runs per tile and per point spatial cell.
- Terrain-aware occlusion marches camera-to-bounds rays through the loaded height-field tiles and is refreshed on `occlusionUpdateInterval`.
- Near tiles are exempt from occlusion testing to avoid pop-in.

## Impostors

Open any `TerrainPointDefinition` and press `Generate Impostor`. The editor renders the mesh into a 96x96 alpha texture, writes a PNG next to the definition, configures the importer, and stores the texture plus world-space size.

## Far LODs

`TerrainPointDefinition` also stores `lodMeshes` plus one `lodDistances` entry per level. A distance of `0` means "any distance", so the last level covers the far band. Press `Generate Far LODs` in the inspector to bake decimated copies of the base mesh into the `LODs` folder next to the point definition (vertex clustering with averaged normals and UVs), then clear `useImpostor` for definitions that should stay geometric at every distance.

Buildings ship with three levels (base, 50%, 20%) switched at 140 m and 250 m and the baked impostor from 360 m, so their silhouettes stay correct out to the fog wall while their night lights stay cheap. Trees keep billboard impostors because there are thousands of them.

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
