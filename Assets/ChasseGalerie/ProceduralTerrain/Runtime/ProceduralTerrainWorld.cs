using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using ChasseGalerie.Terrain;

namespace ChasseGalerie.ProceduralTerrain
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class ProceduralTerrainWorld : MonoBehaviour
    {
        [Header("Viewer")]
        public Transform viewer;

        [Header("Editor")]
        [Tooltip("Stream the same tiles in the editor around the Scene view camera.")]
        public bool streamInEditor = true;

        public static System.Func<Transform> EditorViewerProvider;

        [Header("Height Source")]
        public TerrainHeightSourceAsset heightmapSource;

        [Header("Assets")]
        public TerrainPointPalette palette;
        public Material terrainMaterial;
        public ComputeShader tessellator;

        [Header("Streaming")]
        public int seed = 20261128;
        public float tileSize = 64f;
        [Min(1)] public int ringRadius = 4;
        [Min(1)] public int maxTileCreationsPerFrame = 8;
        [Min(0f)] public float tileCreationBudgetMs = 2f;
        [Range(1, 8)] public int maxMeshBuildsInFlight = 3;

        [Header("Terrain Shape")]
        public float heightFrequency = 0.011f;
        public float heightAmplitude = 32f;
        public float baseHeight = 8f;
        [Range(1, 8)] public int heightOctaves = 4;
        public float heightLacunarity = 2.03f;
        [Range(0.05f, 0.95f)] public float heightPersistence = 0.48f;
        [Range(0f, 1f)] public float ridgeStrength = 0.42f;
        public float warpStrength = 1.6f;

        [Header("Height Maps")]
        [Range(32, 128)] public int heightMapSegments = 64;
        [Min(8), Tooltip("Clamped to farMeshResolution so a far height map is never finer than its mesh.")]
        public int farHeightMapSegments = 16;
        [Min(1)] public int maxHeightMapUpgradesPerFrame = 2;

        [Header("Mesh LOD")]
        public int nearMeshResolution = 64;
        public int midMeshResolution = 32;
        public int farMeshResolution = 16;
        public int horizonMeshResolution = 8;
        public float lodNearDistance = 92f;
        public float lodMidDistance = 150f;
        public float lodFarDistance = 224f;
        [Tooltip("Tiles farther than this stop casting shadows. Defaults to the mid LOD edge.")]
        public float shadowDistance = 150f;

        [Header("Points")]
        [Range(0, 200)] public int pointsPerTile = 52;
        public bool clearTreesAroundBuildings = true;
        public float pointMeshDistance = 110f;
        [Min(0)] public int pointGenerationRadius = 6;
        [Min(1)] public int maxPointGenerationsPerFrame = 2;

        [Header("Point Lights")]
        [Range(0, 64)] public int maxPointLights = 32;
        public float pointLightDistance = 120f;

        [Header("Culling")]
        public bool occlusionCulling = true;
        [Tooltip("Precomputed builds per-tile visibility masks from the heightfield and culls with lookups. RayMarched is the legacy per-update ray march.")]
        public TerrainOcclusionMode occlusionMode = TerrainOcclusionMode.Precomputed;
        public float occlusionUpdateInterval = 0.12f;
        public float occlusionNearDistance = 96f;
        public float occlusionBias = 1.4f;
        [Tooltip("Deadband in metres around a tile's visibility threshold, so small camera moves do not flip it.")]
        [Min(0f)] public float occlusionHysteresis = 8f;
        [Tooltip("Tiles farther than this are never occlusion-culled. 0 means no limit.")]
        [Min(0f)] public float occlusionMaxDistance = 440f;

        readonly List<TerrainTile> _activeTiles = new List<TerrainTile>();
        readonly List<Vector2Int> _pendingCoordinates = new List<Vector2Int>();
        readonly List<Vector2Int> _ringOffsets = new List<Vector2Int>();
        readonly Plane[] _frustumPlanes = new Plane[6];
        readonly Stopwatch _creationStopwatch = new Stopwatch();

        ITerrainHeightSource _heightField;
        TerrainMeshBuilder _meshBuilder;
        TerrainPointRenderer _pointRenderer;
        TerrainOcclusionCuller _occlusionCuller;
        TerrainPointGenerator _pointGenerator;
        TerrainTile[] _slots;
        int _diameter;
        int _centerX;
        int _centerZ;
        bool _hasCenter;
        bool _initialized;
        Camera _camera;
        float _nextOcclusionUpdate;
        float _pointCellSize;

        public Transform Viewer => viewer;

        void OnEnable()
        {
            if (Application.isPlaying || streamInEditor) Initialize();
        }

        void OnDisable()
        {
            Shutdown();
        }

        void OnDestroy()
        {
            Shutdown();
        }

        bool IsRuntimeReady()
        {
            return _initialized &&
                   _meshBuilder != null &&
                   _pointRenderer != null &&
                   _pointGenerator != null &&
                   _occlusionCuller != null &&
                   _heightField != null &&
                   _slots != null &&
                   _slots.Length == _diameter * _diameter &&
                   _ringOffsets.Count > 0;
        }

        bool EnsureInitialized()
        {
            if (IsRuntimeReady())
                return true;

            Shutdown();
            Initialize();
            return IsRuntimeReady();
        }

        void Initialize()
        {
            if (_initialized)
                return;

            tileSize = Mathf.Max(8f, tileSize);
            ringRadius = Mathf.Max(1, ringRadius);
            heightMapSegments = Mathf.Clamp(heightMapSegments, 16, 256);
            _diameter = ringRadius * 2 + 1;
            _slots = new TerrainTile[_diameter * _diameter];
            _pointCellSize = Mathf.Max(8f, tileSize * 0.25f);
            _hasCenter = false;
            farHeightMapSegments = Mathf.Clamp(farHeightMapSegments, 8, heightMapSegments);
            var farHeightMapLimit = Mathf.Clamp(farMeshResolution, 8, heightMapSegments);
            farHeightMapSegments = Mathf.Clamp(farHeightMapSegments, 8, farHeightMapLimit);
            shadowDistance = Mathf.Max(0f, shadowDistance);
            BuildRingOffsets();

            _heightField = heightmapSource != null ? (ITerrainHeightSource)heightmapSource : new TerrainHeightField(
                seed,
                heightFrequency,
                heightAmplitude,
                baseHeight,
                heightOctaves,
                heightLacunarity,
                heightPersistence,
                ridgeStrength,
                warpStrength);

            Shader.SetGlobalVector("_TerrainHeightRange", new Vector4(_heightField.MinHeight, _heightField.MaxHeight, 0f, 0f));

            _meshBuilder = new TerrainMeshBuilder(tessellator, maxMeshBuildsInFlight);
            _pointGenerator = new TerrainPointGenerator(
                palette,
                pointsPerTile,
                tileSize,
                seed,
                clearTreesAroundBuildings,
                2f);

            var impostorShader = Resources.Load<Shader>("TerrainImpostor");

            _pointRenderer = new TerrainPointRenderer(
                impostorShader,
                gameObject.layer,
                maxPointLights,
                pointLightDistance);
            _occlusionCuller = new TerrainOcclusionCuller(this)
            {
                NearDistance = occlusionNearDistance,
                Bias = occlusionBias
            };

            ResolveCamera();
            _pointCellSize = Mathf.Max(8f, tileSize * 0.25f);
            _initialized = true;
        }

        void Shutdown()
        {
            var hadState = _initialized ||
                           _meshBuilder != null ||
                           _pointRenderer != null ||
                           (_activeTiles != null && _activeTiles.Count > 0) ||
                           _slots != null;

            if (_activeTiles != null)
            {
                for (var i = 0; i < _activeTiles.Count; i++)
                {
                    if (_activeTiles[i] != null)
                        _activeTiles[i].Dispose();
                }

                _activeTiles.Clear();
            }

            _pendingCoordinates?.Clear();
            _slots = null;

            _meshBuilder?.Dispose();
            _meshBuilder = null;

            _pointRenderer?.Dispose();
            _pointRenderer = null;

            _occlusionCuller = null;
            _pointGenerator = null;
            _heightField = null;
            _camera = null;

            _initialized = false;

            if (hadState || (gameObject && transform.childCount > 0))
                DestroyOrphanedObjects();
        }

        void DestroyOrphanedObjects()
        {
            if (!gameObject)
                return;

            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child != null && child.name.StartsWith("Terrain Tile "))
                    DestroyEditorObject(child.gameObject);
            }

            if (Application.isPlaying)
                return;

            var orphanLights = GameObject.Find("Procedural Terrain Point Lights");
            if (orphanLights != null)
                DestroyEditorObject(orphanLights);
        }

        static void DestroyEditorObject(Object target)
        {
            if (target == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }

        void BuildRingOffsets()
        {
            _ringOffsets.Clear();
            for (var z = -ringRadius; z <= ringRadius; z++)
            {
                for (var x = -ringRadius; x <= ringRadius; x++)
                    _ringOffsets.Add(new Vector2Int(x, z));
            }

            _ringOffsets.Sort((a, b) => (a.x * a.x + a.y * a.y).CompareTo(b.x * b.x + b.y * b.y));
        }

        void LateUpdate()
        {
            Tick();
        }

        public void EditorTick()
        {
            Tick();
        }

        public void EditorShutdown()
        {
            if (!Application.isPlaying)
                Shutdown();
        }

        void Tick()
        {
            if (!EnsureInitialized())
                return;

            Transform cameraTransform;

            if (Application.isPlaying)
            {
                ResolveCamera();
                if (_camera == null)
                    return;

                cameraTransform = _camera.transform;
            }
            else
            {
                var editorViewer = EditorViewerProvider != null ? EditorViewerProvider() : null;
                if (editorViewer == null)
                    return;

                cameraTransform = editorViewer;
                _camera = cameraTransform.GetComponent<Camera>();
            }

            var viewerPosition = transform.InverseTransformPoint(Application.isPlaying && viewer != null ? viewer.position : cameraTransform.position);
            var centerX = Mathf.FloorToInt(viewerPosition.x / tileSize);
            var centerZ = Mathf.FloorToInt(viewerPosition.z / tileSize);

            if (!_hasCenter || centerX != _centerX || centerZ != _centerZ)
            {
                _centerX = centerX;
                _centerZ = centerZ;
                _hasCenter = true;
                RebuildRing();
            }

            ProcessPendingTiles(cameraTransform.position);
            UpdateHeightMapUpgrades(cameraTransform.position);
            UpdatePointCoverage(cameraTransform.position);
            UpdateLodRequests(cameraTransform.position);
            _meshBuilder.Update();

            if (_camera != null)
                GeometryUtility.CalculateFrustumPlanes(_camera, _frustumPlanes);

            if (occlusionCulling)
            {
                _occlusionCuller.NearDistance = occlusionNearDistance;
                _occlusionCuller.Bias = occlusionBias;
                _occlusionCuller.Hysteresis = occlusionHysteresis;
                _occlusionCuller.MaxDistance = occlusionMaxDistance;
                _occlusionCuller.Mode = occlusionMode;

                if (occlusionMode == TerrainOcclusionMode.Precomputed)
                {
                    _occlusionCuller.Update(_activeTiles, _frustumPlanes, cameraTransform.position);
                }
                else if (Time.unscaledTime >= _nextOcclusionUpdate)
                {
                    _occlusionCuller.Update(_activeTiles, _frustumPlanes, cameraTransform.position);
                    _nextOcclusionUpdate = Time.unscaledTime + Mathf.Max(0.02f, occlusionUpdateInterval);
                }
            }

            UpdateVisibility();

            if (Application.isPlaying)
                _pointRenderer.Render(_camera, _frustumPlanes, _activeTiles, pointMeshDistance);
        }

        public void RenderEditorPoints(Camera camera)
        {
            if (Application.isPlaying || camera == null || !IsRuntimeReady())
                return;

            GeometryUtility.CalculateFrustumPlanes(camera, _frustumPlanes);
            _pointRenderer.Render(camera, _frustumPlanes, _activeTiles, pointMeshDistance);
        }

        void ResolveCamera()
        {
            if (viewer == null)
                return;

            if (_camera != null && _camera.transform.IsChildOf(viewer))
                return;

            _camera = viewer.GetComponent<Camera>();

            if (_camera == null)
                _camera = viewer.GetComponentInChildren<Camera>();
        }

        void RebuildRing()
        {
            for (var i = _activeTiles.Count - 1; i >= 0; i--)
            {
                var tile = _activeTiles[i];
                if (tile == null)
                {
                    _activeTiles.RemoveAt(i);
                    continue;
                }

                if (IsInsideRing(tile.Coordinate))
                    continue;

                DisposeTile(tile);
                _activeTiles.RemoveAt(i);
            }

            _pendingCoordinates.Clear();
            for (var i = 0; i < _ringOffsets.Count; i++)
            {
                var offset = _ringOffsets[i];
                var coordinate = new Vector2Int(_centerX + offset.x, _centerZ + offset.y);
                var slot = SlotIndex(coordinate);
                var existing = _slots[slot];
                if (existing != null && existing.Coordinate == coordinate)
                    continue;

                _pendingCoordinates.Add(coordinate);
            }

            TileRevision++;
        }

        void ProcessPendingTiles(Vector3 cameraPosition)
        {
            _creationStopwatch.Reset();
            _creationStopwatch.Start();
            var created = 0;

            while (created < maxTileCreationsPerFrame &&
                   _pendingCoordinates.Count > 0 &&
                   (created == 0 || _creationStopwatch.Elapsed.TotalMilliseconds < tileCreationBudgetMs))
            {
                var coordinate = _pendingCoordinates[0];
                _pendingCoordinates.RemoveAt(0);

                if (!IsInsideRing(coordinate))
                    continue;

                var slot = SlotIndex(coordinate);
                var existing = _slots[slot];
                if (existing != null && existing.Coordinate == coordinate)
                    continue;

                if (existing != null)
                {
                    DisposeTile(existing);
                    _activeTiles.Remove(existing);
                }

                var tile = CreateTile(coordinate, cameraPosition);
                if (tile == null)
                    continue;

                _slots[slot] = tile;
                _activeTiles.Add(tile);
                tile.EdgeResolutions = GetEdgeResolutions(coordinate);
                _meshBuilder.Request(tile);
                created++;
                TileRevision++;
            }

            _creationStopwatch.Stop();
        }

        TerrainTile CreateTile(Vector2Int coordinate, Vector3 cameraPosition, Material material = null)
        {
            var tile = TerrainTile.Create(coordinate, tileSize, transform, material != null ? material : terrainMaterial);
            tile.GameObject.layer = gameObject.layer;

            var distance = HorizontalDistanceToTile(
                cameraPosition,
                (coordinate.x + 0.5f) * tileSize,
                (coordinate.y + 0.5f) * tileSize);
            var heightSegments = GetHeightMapSegmentsForDistance(distance);
            var heightMap = TerrainHeightMap.Build(_heightField, coordinate, tileSize, heightSegments);
            var skirtDepth = Mathf.Max(0.5f, tileSize * 0.025f);
            tile.SetHeightMap(heightMap, tileSize, skirtDepth);
            tile.SetVisuals(TerrainTileVisuals.Create(coordinate, seed));
            tile.DesiredMeshResolution = GetResolutionForDistance(distance);

            if (ShouldGeneratePoints(distance))
                GeneratePointsForTile(tile);

            return tile;
        }

        void GeneratePointsForTile(TerrainTile tile)
        {
            if (_pointGenerator == null || tile.HeightMap == null)
                return;

            var skirtDepth = Mathf.Max(0.5f, tileSize * 0.025f);
            var points = _pointGenerator.Generate(tile.Coordinate, tile.HeightMap, skirtDepth);

            if (_heightField != null)
            {
                for (var i = points.Count - 1; i >= 0; i--)
                {
                    var position = points[i].Position;
                    if (!_heightField.HasData(position.x, position.z))
                        points.RemoveAt(i);
                }
            }

            var grid = new TerrainPointSpatialGrid();
            grid.Build(points, tile.Origin, _pointCellSize);

            tile.SetPoints(points, grid);
            tile.PointsGenerated = true;
        }

        void ClearPointsForTile(TerrainTile tile)
        {
            if (!tile.PointsGenerated)
                return;

            tile.Points.Clear();
            tile.PointGrid.Clear();
            tile.PointsGenerated = false;
        }

        void UpdateHeightMapUpgrades(Vector3 cameraPosition)
        {
            var upgrades = 0;
            for (var i = 0; i < _activeTiles.Count; i++)
            {
                var tile = _activeTiles[i];
                if (tile == null || tile.IsDisposed || tile.HeightMap == null)
                    continue;

                var distance = HorizontalDistanceToTile(cameraPosition, tile);
                if (distance > lodMidDistance ||
                    tile.HeightMap.Segments >= heightMapSegments ||
                    tile.BuildState != TerrainTileBuildState.Idle)
                    continue;

                UpgradeHeightMap(tile, heightMapSegments);

                upgrades++;
                if (upgrades >= maxHeightMapUpgradesPerFrame)
                    break;
            }
        }

        void UpgradeHeightMap(TerrainTile tile, int segments)
        {
            var skirtDepth = Mathf.Max(0.5f, tileSize * 0.025f);
            var heightMap = TerrainHeightMap.Build(_heightField, tile.Coordinate, tileSize, segments);
            tile.HeightMap.Dispose();
            tile.SetHeightMap(heightMap, tileSize, skirtDepth);
            tile.DesiredMeshResolution = 0;

            if (tile.PointsGenerated)
                GeneratePointsForTile(tile);
        }

        void UpdatePointCoverage(Vector3 cameraPosition)
        {
            if (pointGenerationRadius <= 0)
                return;

            var generationDistance = pointGenerationRadius * tileSize;
            var removalDistance = (pointGenerationRadius + 1f) * tileSize;
            var generated = 0;

            for (var i = 0; i < _activeTiles.Count; i++)
            {
                var tile = _activeTiles[i];
                if (tile == null || tile.IsDisposed)
                    continue;

                var distance = HorizontalDistanceToTile(cameraPosition, tile);
                if (tile.PointsGenerated)
                {
                    if (distance > removalDistance)
                        ClearPointsForTile(tile);
                    continue;
                }

                if (distance > generationDistance || generated >= maxPointGenerationsPerFrame)
                    continue;

                GeneratePointsForTile(tile);
                generated++;
            }
        }

        bool ShouldGeneratePoints(float distance)
        {
            return pointGenerationRadius > 0 && distance <= pointGenerationRadius * tileSize;
        }

        int GetHeightMapSegmentsForDistance(float distance)
        {
            return distance <= lodMidDistance
                ? heightMapSegments
                : Mathf.Clamp(farHeightMapSegments, 8, heightMapSegments);
        }

        static float HorizontalDistanceToTile(Vector3 position, TerrainTile tile)
        {
            var center = tile.WorldBounds.center;
            return HorizontalDistanceToTile(position, center.x, center.z);
        }

        static float HorizontalDistanceToTile(Vector3 position, float centerX, float centerZ)
        {
            var dx = position.x - centerX;
            var dz = position.z - centerZ;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void DisposeTile(TerrainTile tile)
        {
            if (tile == null)
                return;

            tile.Version++;

            var slot = SlotIndex(tile.Coordinate);
            if (_slots != null && slot >= 0 && slot < _slots.Length && _slots[slot] == tile)
                _slots[slot] = null;

            tile.Dispose();
            TileRevision++;
        }

        void UpdateLodRequests(Vector3 cameraPosition)
        {
            for (var i = 0; i < _activeTiles.Count; i++)
            {
                var tile = _activeTiles[i];
                if (tile == null || tile.IsDisposed)
                    continue;

                var distance = HorizontalDistanceToTile(cameraPosition, tile);
                tile.SetShadowCasting(distance <= shadowDistance);

                var resolution = GetResolutionForDistance(distance);
                var edgeResolutions = GetEdgeResolutions(tile.Coordinate);
                var edgesChanged = tile.EdgeResolutions != edgeResolutions;
                tile.EdgeResolutions = edgeResolutions;

                if (tile.DesiredMeshResolution == resolution && !edgesChanged)
                    continue;

                tile.DesiredMeshResolution = resolution;
                if (tile.BuildState == TerrainTileBuildState.Idle)
                    _meshBuilder.Request(tile);
            }
        }

        Vector4 GetEdgeResolutions(Vector2Int coordinate)
        {
            return new Vector4(
                NeighborResolution(new Vector2Int(coordinate.x - 1, coordinate.y)),
                NeighborResolution(new Vector2Int(coordinate.x + 1, coordinate.y)),
                NeighborResolution(new Vector2Int(coordinate.x, coordinate.y - 1)),
                NeighborResolution(new Vector2Int(coordinate.x, coordinate.y + 1)));
        }

        int NeighborResolution(Vector2Int coordinate)
        {
            if (_slots == null || !IsInsideRing(coordinate))
                return 0;

            var neighbor = _slots[SlotIndex(coordinate)];
            if (neighbor == null || neighbor.IsDisposed || neighbor.Coordinate != coordinate)
                return 0;

            return neighbor.MeshResolution > 0 ? neighbor.MeshResolution : neighbor.DesiredMeshResolution;
        }

        int GetResolutionForDistance(float distance)
        {
            var resolution = distance <= lodNearDistance
                ? nearMeshResolution
                : distance <= lodMidDistance
                    ? midMeshResolution
                    : distance <= lodFarDistance
                        ? farMeshResolution
                        : horizonMeshResolution;

            return Mathf.Clamp(resolution, 4, heightMapSegments);
        }

        void UpdateVisibility()
        {
            for (var i = 0; i < _activeTiles.Count; i++)
            {
                var tile = _activeTiles[i];
                if (tile == null || tile.IsDisposed)
                    continue;

                tile.FrustumVisible = GeometryUtility.TestPlanesAABB(_frustumPlanes, tile.WorldBounds);
                var occluded = occlusionCulling && tile.Occluded;
                var visible = tile.FrustumVisible && !occluded;

                if (!occlusionCulling)
                {
                    var cells = tile.PointGrid.Cells;
                    for (var c = 0; c < cells.Count; c++)
                        cells[c].Occluded = false;
                }

                tile.SetVisible(visible);
            }
        }

        int SlotIndex(Vector2Int coordinate)
        {
            var x = ((coordinate.x % _diameter) + _diameter) % _diameter;
            var z = ((coordinate.y % _diameter) + _diameter) % _diameter;
            return z * _diameter + x;
        }

        internal int TileRevision { get; private set; }

        internal TerrainTile GetTile(Vector2Int coordinate)
        {
            if (_slots == null || _diameter <= 0)
                return null;

            var slot = SlotIndex(coordinate);
            if (slot < 0 || slot >= _slots.Length)
                return null;

            var tile = _slots[slot];
            if (tile == null || tile.IsDisposed || tile.Coordinate != coordinate)
                return null;

            return tile;
        }

        bool IsInsideRing(Vector2Int coordinate)
        {
            return Mathf.Abs(coordinate.x - _centerX) <= ringRadius &&
                   Mathf.Abs(coordinate.y - _centerZ) <= ringRadius;
        }

        public void QueryPoints(Bounds bounds, List<TerrainPointHit> results)
        {
            if (results == null)
                return;

            results.Clear();

            for (var tileIndex = 0; tileIndex < _activeTiles.Count; tileIndex++)
            {
                var tile = _activeTiles[tileIndex];
                if (tile == null || tile.IsDisposed)
                    continue;

                var cells = tile.PointGrid.Cells;
                for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
                {
                    var cell = cells[cellIndex];
                    if (!cell.HasBounds || !cell.WorldBounds.Intersects(bounds))
                        continue;

                    var indices = cell.PointIndices;
                    for (var pointIndex = 0; pointIndex < indices.Count; pointIndex++)
                    {
                        var index = indices[pointIndex];
                        var point = tile.Points[index];
                        var pointBounds = point.GetWorldBounds();
                        if (!pointBounds.Intersects(bounds))
                            continue;

                        results.Add(new TerrainPointHit(point, tile.Coordinate, index, pointBounds));
                    }
                }
            }
        }

        public float SampleHeight(float worldX, float worldZ)
        {
            var local = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            return _heightField != null ? _heightField.SampleHeight(local.x, local.z) : 0f;
        }

        public bool TrySampleHeight(float worldX, float worldZ, out float height)
        {
            var frame = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            worldX = frame.x;
            worldZ = frame.z;
            height = 0f;
            if (_slots == null)
                return false;

            var coordinate = new Vector2Int(
                Mathf.FloorToInt(worldX / tileSize),
                Mathf.FloorToInt(worldZ / tileSize));
            var slot = SlotIndex(coordinate);
            var tile = _slots[slot];
            if (tile == null || tile.Coordinate != coordinate || tile.HeightMap == null)
                return false;

            var localX = worldX - tile.Origin.x;
            var localZ = worldZ - tile.Origin.z;
            if (localX < 0f || localX > tileSize || localZ < 0f || localZ > tileSize)
                return false;

            height = tile.HeightMap.SampleLocalHeight(localX, localZ);
            return true;
        }

        public TerrainSurfaceSampler CreateSurfaceSampler()
        {
            return new TerrainSurfaceSampler(this);
        }

        internal bool SampleTerrainHeight(
            float worldX,
            float worldZ,
            ref TerrainTile cachedTile,
            out float height,
            out Vector2Int tileCoordinate)
        {
            var frame = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            worldX = frame.x;
            worldZ = frame.z;
            height = 0f;
            tileCoordinate = new Vector2Int(
                Mathf.FloorToInt(worldX / tileSize),
                Mathf.FloorToInt(worldZ / tileSize));

            if (!_initialized || _heightField == null)
                return false;

            var tile = ResolveSamplingTile(cachedTile, tileCoordinate, worldX, worldZ);
            if (tile != null)
            {
                cachedTile = tile;
                height = tile.HeightMap.SampleLocalHeight(worldX - tile.Origin.x, worldZ - tile.Origin.z);
                return true;
            }

            cachedTile = null;
            height = _heightField.SampleHeight(worldX, worldZ);
            return true;
        }

        internal bool SampleTerrainSurface(
            float worldX,
            float worldZ,
            ref TerrainTile cachedTile,
            out TerrainSurfaceSample sample)
        {
            var frame = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            worldX = frame.x;
            worldZ = frame.z;
            sample = default;

            var coordinate = new Vector2Int(
                Mathf.FloorToInt(worldX / tileSize),
                Mathf.FloorToInt(worldZ / tileSize));

            if (!_initialized || _heightField == null)
                return false;

            var tile = ResolveSamplingTile(cachedTile, coordinate, worldX, worldZ);
            if (tile != null)
            {
                cachedTile = tile;
                var localX = worldX - tile.Origin.x;
                var localZ = worldZ - tile.Origin.z;
                sample = new TerrainSurfaceSample(
                    tile.HeightMap.SampleLocalHeight(localX, localZ),
                    tile.HeightMap.SampleLocalNormal(localX, localZ),
                    coordinate,
                    true);
                return true;
            }

            cachedTile = null;
            var height = _heightField.SampleHeight(worldX, worldZ);
            const float epsilon = 0.5f;
            var dx = _heightField.SampleHeight(worldX + epsilon, worldZ) -
                     _heightField.SampleHeight(worldX - epsilon, worldZ);
            var dz = _heightField.SampleHeight(worldX, worldZ + epsilon) -
                     _heightField.SampleHeight(worldX, worldZ - epsilon);
            var normal = new Vector3(-dx, epsilon * 2f, -dz).normalized;
            sample = new TerrainSurfaceSample(height, normal, coordinate, false);
            return true;
        }

        TerrainTile ResolveSamplingTile(TerrainTile cachedTile, Vector2Int coordinate, float worldX, float worldZ)
        {
            if (cachedTile != null &&
                !cachedTile.IsDisposed &&
                cachedTile.HeightMap != null &&
                TileContains(cachedTile, worldX, worldZ))
                return cachedTile;

            if (_slots == null)
                return null;

            var slot = SlotIndex(coordinate);
            var tile = _slots[slot];
            if (tile == null || tile.IsDisposed || tile.HeightMap == null || tile.Coordinate != coordinate)
                return null;

            return tile;
        }

        bool TileContains(TerrainTile tile, float worldX, float worldZ)
        {
            var localX = worldX - tile.Origin.x;
            var localZ = worldZ - tile.Origin.z;
            return localX >= 0f && localX <= tileSize && localZ >= 0f && localZ <= tileSize;
        }

        void OnDrawGizmosSelected()
        {
            if (Application.isPlaying)
                return;

            var source = transform.InverseTransformPoint(viewer != null ? viewer.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            Gizmos.color = new Color(0.2f, 0.9f, 0.5f, 0.35f);
            var centerX = Mathf.FloorToInt(source.x / tileSize);
            var centerZ = Mathf.FloorToInt(source.z / tileSize);
            var size = (ringRadius * 2 + 1) * tileSize;
            Gizmos.DrawWireCube(
                new Vector3(centerX * tileSize + size * 0.5f, source.y, centerZ * tileSize + size * 0.5f),
                new Vector3(size, 1f, size));
        }
    }
}
