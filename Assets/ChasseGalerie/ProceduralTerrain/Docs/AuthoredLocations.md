# Authored Locations

Hand-authored places (villages, camps, landmarks) that replace procedural scatter with a spline area, explicit placements and scatter rules. The data is streamed with the terrain, drawn through the same instanced point batches and painted roads as procedural villages, and it suppresses procedural content inside its footprint.

## Mental model

One authored location is a scene GameObject with:

- a `SplineContainer` whose **closed** splines define the area polygon (all splines are unioned);
- a `TerrainAuthoredLocation` component holding placements, scatter rules, flags and the geographic anchor;
- the object's transform as the local origin.

Everything except the geographic anchor is stored in the object's local space, so moving, rotating or scaling the object moves the whole site.

## Quick start

1. Open a scene with a `ProceduralTerrainWorld` whose `heightmapSource` is a `TerrainPack`.
2. Create a GameObject under `Authored Locations` (or call `TerrainAuthoredLocationFactory.BuildAll` to generate the shipped Lumber Camp and Lavaltrie examples).
3. Add a `SplineContainer`; draw a closed spline with at least three knots. Multiple closed splines are allowed and merged into one area.
4. Add `TerrainAuthoredLocation`.
5. Set `latitude` / `longitude` to the real site, then press **Snap To Geographic Anchor**. Snapping uses those fields, not the current transform.
6. Add placements (definition, offset, rotation, height) and scatter rules.
7. Press **Refresh Terrain**, or just edit and let the debounced auto-refresh run. Points regenerate in the Scene view immediately.

## Area

- Each closed spline is sampled at 96 points and stored as a polygon in terrain-local XZ.
- Spline knot **Y is ignored**; the transform's **Y is ignored** too. All heights are sampled from the terrain height map.
- `ContainsPoint` uses even-odd ray casting across all polygons.
- `DistanceToBoundary` is the shortest distance to any polygon edge, in metres.
- Locations with fewer than three knots are ignored.

The area drives three things: blocking default scatter, blocking procedural village sites, and the auto street.

## Placements

`TerrainAuthoredPlacement`:

| Field | Meaning |
| --- | --- |
| `definition` | `TerrainPointDefinition` to instantiate |
| `offset` | XZ offset from the location transform |
| `rotationY` | Yaw in degrees, added to the transform's yaw |
| `height` | World height in metres; the mesh scales uniformly to it. `0` falls back to the definition's `MinHeight` |

Placements are resolved in `Prepare` once per refresh:

- Transform position and yaw are applied; the transform's scale multiplies the definition scale.
- Footprint radius comes from the definition mesh's X extent, used for overlap bounds.
- A building is rejected on slopes where `normal.y < 0.9`.
- A placement is emitted only into the tile containing its centre.

The custom inspector draws scene-view handles for every placement; click a handle to select it, then move/rotate it. Handle edits invalidate the location automatically.

## Scatter rules

`TerrainAuthoredScatterRule`:

| Field | Meaning |
| --- | --- |
| `definition` | Point definition to scatter |
| `minDistance` | Minimum distance from the area boundary |
| `maxDistance` | Maximum distance from the boundary; `0` means unbounded |
| `density` | Points per 100 m²; grid cell size is `clamp(sqrt(100 / density), 1.5, 64)` |

- `insideScatter` requires the sample to be inside the area.
- `surroundingScatter` requires the sample to be outside the area.
- Scatter is deterministic from the cell coordinates and `seed`.
- Samples within `placementRadius + 1.5 m` of a placement are skipped.

## Flags and budgets

| Field | Default | Effect |
| --- | --- | --- |
| `blockDefaultScatter` | on | Removes all normal points inside the area |
| `blockVillages` | on | Rejects procedural village sites within `24 m` of the boundary |
| `maxPointsPerTile` | 48 | Per-location point budget for one terrain tile |
| `seed` | 8675309 | Scatter hash seed |

`TerrainPointGenerator` also caps all authored output for a tile at 72 points; whichever budget is hit first wins. Authored points are appended after procedural village points.

## Street / road painting

An authored location paints **one straight street**, not a road network:

- `paintStreet` (on by default) enables it.
- The street is the polygon's principal component axis through the centroid, clipped by `streetInset` at both ends.
- `streetWidth` is the full width in metres; the collected segment uses half of it (minimum half width `0.5 m`).
- If the polygon's extent along that axis is not longer than `2 * streetInset + 2`, no street is produced.
- The street is purely visual: it is drawn by `Terrain.shader` per pixel and has no mesh or collider.

To steer the street, rotate the object or make the polygon longer along the desired direction. There is no bend, junction or branch support.

## Streaming and rendering pipeline

1. `ProceduralTerrainWorld.Initialize` calls `PrepareAuthoredLocations`, which builds `TerrainAuthoredLocationRegistry` once and reuses that instance for every later refresh.
2. The registry calls `Prepare` on every active location and buckets it into every terrain tile its bounds touch.
3. `TerrainPointGenerator.Generate` for a tile:
   - collects the locations registered for that tile;
   - removes default points inside `blockDefaultScatter` areas;
   - appends procedural village points;
   - removes trees near procedural roads;
   - appends authored placements and scatter, then applies building tree clearance.
4. Points outside the height pack are dropped.
5. `ConfigureChunkRoads` collects road segments from procedural villages and every authored location, sorts them by distance to the chunk centre and uploads at most `TerrainChunkMesh.MaxRoadsPerChunk` (8) to `Terrain.shader`.
6. `TerrainPointRenderer` draws placements through per-definition instanced batches with the same mesh LODs, impostors and point lights as procedural points.

## Refresh lifecycle

A location is invalidated when:

- serialized fields change (`OnValidate`);
- a spline changes;
- the transform moves, rotates or scales **in edit mode**;
- a placement handle is moved or rotated;
- the component is enabled;
- `TerrainAuthoredLocation.Invalidate()` is called.

Invalidation sets `_prepared = false` and schedules a refresh 0.35 s later. The refresh rebuilds the registry in place and regenerates points for every active tile that already has points; chunk roads are re-collected too. Tiles that are not streamed yet generate correct content when they load.

`ProceduralTerrainWorld.RefreshAuthoredLocations` initializes the world if needed, so the inspector button works even before the editor streaming tick has run. The inspector also repaints the Scene view after a manual refresh.

If a tile regenerates while a location is invalidated (for example mid-drag), `TerrainAuthoredLocationRegistry.PrepareDirty` re-prepares it first, so the location cannot silently disappear from that tile.

## Extending to manually authored roads

Multiple hand-drawn roads are not supported yet. A minimal extension:

1. Add a second `SplineContainer` reference (a child object) for open road splines with per-spline half width.
2. In `Prepare`, sample each road spline at a fixed spacing (8–16 m), convert to terrain-local XZ and build `TerrainRoadSegment` per consecutive pair; expand `BoundsMin/BoundsMax` to cover them.
3. Replace the single `_streetStart`/`_streetEnd` in `CollectRoads` with those cached segments.
4. Merge collinear samples so a straight road stays one segment. The 8-segment chunk budget is shared with procedural villages; either cap segments per location or raise `TerrainChunkMesh.MaxRoadsPerChunk` and the eight `_RoadSeg`/`_RoadWidth` slots in `Terrain.shader` together.
5. Optionally reuse the plot loop in `TerrainVillageGenerator.BuildVillage` to place houses along the manual segments.

Store the road segments in the prepared data rather than resampling per tile, or the per-tile cost grows with spline length.

## Troubleshooting

| Symptom | Likely cause |
| --- | --- |
| Nothing appears in edit mode | Location object inactive (`FindObjectsInactive.Exclude`), area has fewer than three knots, or all points were culled for being outside the height pack |
| Buildings missing after moving the object | Scene view has not streamed the new area yet, or the placement is on a slope steeper than `normal.y = 0.9` |
| Snap jumps somewhere unexpected | Snap uses `latitude`/`longitude`; the transform position is not used |
| Some placements missing | Tile budget (`maxPointsPerTile`, global 72) exhausted, or the building failed the slope test |
| Street missing | `paintStreet` off, polygon too short along its long axis for `streetInset`, or more than 8 road segments reach the chunk |
| Trees inside the area | `blockDefaultScatter` off and no `insideScatter` rule |
| Refreshing had no visible effect | Tiles in that area were not active yet; move the Scene view to the site and refresh |

## API

`TerrainAuthoredLocation` public members:

- Data: `Placements`, `InsideScatter`, `SurroundingScatter`, `BlocksDefaultScatter`, `BlocksVillages`, `MaxPointsPerTile`, `Latitude`, `Longitude`, `IsPrepared`, `BoundsMin`, `BoundsMax`.
- Authoring: `SetContent`, `SetSeed`, `SetGeographic`, `Invalidate`, `Prepare`.
- Queries: `OverlapsTile`, `ContainsPoint`, `DistanceToBoundary`, `BlocksPoint`, `BlocksVillageSite`, `CollectPoints`, `CollectRoads`.

`TerrainAuthoredLocationRegistry`:

- `Build(locations, terrainRoot, tileSize)` rebuilds the tile buckets in place.
- `PrepareDirty(terrainRoot)` re-prepares invalidated locations.
- `GetLocations(tile)` returns the per-tile list.
- `BlocksVillageSite(center, radius)`.

## Key files

| File | Purpose |
| --- | --- |
| `Runtime/TerrainAuthoredLocation.cs` | Area, placements, scatter, street, invalidation |
| `Runtime/TerrainAuthoredLocationRegistry.cs` | Tile bucketing and lazy preparation |
| `Runtime/ProceduralTerrainWorld.cs` | Init, refresh, point generation, chunk roads |
| `Runtime/TerrainPointGenerator.cs` | Per-tile point assembly and culling |
| `Runtime/TerrainVillage.cs` | `TerrainRoadSegment`, procedural village data |
| `Runtime/TerrainChunkMesh.cs` | Eight-slot road upload |
| `Assets/_ChasseGalerie/Rendering/Resources/Terrain.shader` | Per-pixel road painting |
| `Editor/TerrainAuthoredLocationFactory.cs` | Generates the shipped locations |
| `Editor/TerrainAuthoredLocationEditor.cs` | Inspector buttons and placement handles |

## Related docs

- `Assets/ChasseGalerie/ProceduralTerrain/README.md` — streaming, points, villages, terrain pack.
- `Assets/ChasseGalerie/Terrain/README.md` — baked height/water pack.
- `Assets/ChasseGalerie/Terrain/Docs/ChunkFormat.md` — chunk binary format.
- `Docs/Config.md` — config registry used by gameplay systems.
