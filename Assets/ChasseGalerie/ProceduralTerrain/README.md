# Procedural Terrain

Runtime, streaming, GPU-tessellated terrain with deterministic decoration and impostor LODs.

## Quick start (PC, no VR)

1. Run `Tools > Procedural Terrain > Rebuild Demo Assets` once. This creates placeholder meshes, point definitions, textures, materials, and bakes billboard impostors.
2. Run `Tools > Procedural Terrain > Create Or Open Demo Scene`.
3. Enter Play Mode. `Terrain Stats` in the top-left shows streaming, instance, and culling counters.

The demo scene uses a normal Camera and the new Input System, so no headset or XR rig is required.

### Fly controls

- `WASD`: move forward, left, back, right
- `Q` / `E`: move down / up
- `Space` / `Left Ctrl`: move up / down
- `Left Shift`: sprint
- Mouse: look
- `Esc`: release the cursor
- Left click: recapture the cursor

`TerrainFlyCamera` disables `TerrainDemoOrbitViewer` at runtime. To use the cinematic orbit instead, disable `TerrainFlyCamera` and enable `TerrainDemoOrbitViewer` on the Demo Camera.

To reuse the demo with your own PC camera, add `TerrainFlyCamera` to the camera and assign it to `ProceduralTerrainWorld.viewer`. For XR, leave the fly camera disabled and assign the head camera transform to `viewer` instead; nothing in the terrain system depends on XR.

The demo scene contains the PC fly camera and a directional light. The terrain demo data lives in `Assets/ChasseGalerie/ProceduralTerrain/Demo`.

## Runtime overview

`ProceduralTerrainWorld` owns a fixed ring-buffer of tiles around the viewer:

- Ring size is `(2 * ringRadius + 1)^2`. Coordinates map directly into ring slots, so leaving tiles are released and their slots reused without a per-frame allocation.
- New tiles are generated at a budget of `tileCreationsPerFrame`; their meshes are built asynchronously with a small number of GPU jobs in flight.
- Tiles outside the ring are disposed immediately.

Each tile has:

- A deterministic height map sampled from one global continuous height field. Neighbouring tiles share exact edge samples, so borders match without any stitching logic. The tile RNG seed is a hash of its world-space coordinates.
- A compute-shader tessellated mesh. The compute pass writes positions, normals, tangents, and indices into GPU buffers, with the grid density selected from four distance LODs. The index/vertex data is read back asynchronously and committed to a `Mesh`.
- Downward side skirts that hide T-junction cracks between neighbouring tiles with different LODs.
- A set of point instances generated from a uniform distribution and clustered by a deterministic Markov-type sampler.
- A per-tile spatial grid (`TerrainPointSpatialGrid`) used for point culling and cluster queries.

## Terrain material

`ChasseGalerie/Procedural/Terrain` is a URP lit shader with these material-editor slots:

| Slot | Tiling | Roughness | Normal intensity |
| --- | --- | --- | --- |
| Main terrain | yes | yes | yes |
| Slope / rock | yes | yes | yes |
| High elevation | yes | yes | yes |
| Main variation | yes | yes | yes |
| Perlin noise mask | yes | - | - |
| Shared normal map | yes | - | shared scale |

The noise mask blends main and variation. Slope and elevation weights blend their layers on top. The single normal map is sampled once and its strength is the blend of the four surface layers' normal intensities. There are no per-layer PBR textures.

The compute pass bakes a hash-derived rotation and mirror into each tile's UVs. The hash comes from the tile's world-space coordinates, so the result is stable across streaming and breaks texture repetition between tiles. The terrain material is shared and SRP-batched; the UV transform is geometry data, not a per-renderer property.

## Point generation and probabilities

`TerrainPointPalette` contains the point definitions and the type rules. `TerrainPointDefinition` stores:

- Type (`Tree`, `Rock`, `Building`)
- Mesh
- Material (optional)
- Minimum and maximum uniform scale
- Spawn weight
- Baked impostor texture and world size

For each tile, points are placed with a uniform distribution. A deterministic Markov sampler chooses each point's type:

- Each type has a base probability. The palette normalizes them when sampling; the inspector shows the sum and provides a normalize button.
- The type of the previous point gets a large persistence boost. The boost decays as more points of that type are chosen in the tile, so patches eventually end.
- Building clusters have a strong, slow-decaying boost and a cooldown, producing occasional hamlets. A clearing removes trees around buildings.
- Each type can spatially cluster its consecutive points (`clusterRadius`). Trees use zero radius (uniform forest), buildings use a wider radius (tight hamlets).

The default data uses one tree, one rock, and ten buildings, with tree/rock/building base probabilities of 0.93/0.05/0.02.

## Rendering and batching

- Terrain tiles are regular `MeshRenderer`s with one shared material, so the SRP Batcher batches their draws.
- Near point meshes are drawn with `Graphics.RenderMeshInstanced` (ISM) per definition, grouped into visible instance lists.
- Far tiles draw camera-facing billboard impostors with the `ChasseGalerie/Procedural/Terrain Impostor` shader, also instanced.
- If a definition has no baked impostor, its points fall back to mesh instancing at all distances.

## Culling

- Frustum culling is performed per terrain tile and per point spatial cell with `GeometryUtility.TestPlanesAABB`.
- Occlusion is terrain-aware: camera-to-bounds rays are marched through the loaded height-field tiles. A tile or point cell is culled only when all of its top samples are behind terrain. This catches the dominant occluder in a heightfield world (hills) and is refreshed on a throttle (`occlusionUpdateInterval`).
- Near tiles are exempt from occlusion testing to avoid pop-in. `occlusionCulling` toggles the whole path.
- Tile and cell bounds include the actual mesh extents, so the culling uses conservative boxes.

## Impostors

Open any `TerrainPointDefinition` and press `Generate Impostor`. The editor renders the mesh into a 96x96 alpha texture with a preview camera, writes a PNG next to the definition, configures the importer, and stores the texture plus the world-space size. The button is only enabled when a mesh is assigned.

`Tools > Procedural Terrain > Bake All Impostors` bakes every definition in the demo palette.

## Tuning

The main knobs are on `ProceduralTerrainWorld`:

- Streaming: `seed`, `tileSize`, `ringRadius`, `tileCreationsPerFrame`, `maxMeshBuildsInFlight`.
- Shape: frequency, amplitude, octaves, ridge strength, warp.
- LOD: four mesh resolutions and three distance thresholds.
- Points: `pointsPerTile`, `pointMeshDistance`, clearing and margin behavior.
- Culling: occlusion toggle, refresh interval, near distance, ray bias.

`TerrainPointPalette` controls type probabilities and clustering. `TerrainPointDefinition` controls per-mesh scale ranges.

## Notes / limitations

- "Compute tessellation" here means a compute shader generates the adaptive mesh topology and vertex data (SRPs do not expose hardware hull/domain tessellation stages). This keeps the LOD path portable.
- Occlusion is height-field occlusion, not a general-purpose Hi-Z occluder test against arbitrary meshes. Buildings and trees do not occlude other point batches.
- The demo scene uses the project's active URP pipeline. The current performance pipeline has a very short shadow distance, so the demo's shadows are only visible extremely close to the camera.
