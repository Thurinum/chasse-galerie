using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class ProceduralTerrainWorld : MonoBehaviour
    {
        const string TileRootName = "Procedural Terrain Tiles";

        [Header("Editor")]
        [Tooltip("Stream the terrain live in the editor around the play mode camera, using the same generation as runtime.")]
        public bool streamInEditor;

        [Header("Viewer")]
        public Transform viewer;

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
        public float occlusionUpdateInterval = 0.12f;
        public float occlusionNearDistance = 96f;
        public float occlusionBias = 1.4f;

        readonly List<TerrainTile> _activeTiles = new List<TerrainTile>();
        readonly List<Vector2Int> _pendingCoordinates = new List<Vector2Int>();
        readonly List<Vector2Int> _ringOffsets = new List<Vector2Int>();
        readonly Plane[] _frustumPlanes = new Plane[6];
        readonly Stopwatch _creationStopwatch = new Stopwatch();

        TerrainHeightField _heightField;
        TerrainMeshBuilder _meshBuilder;
        TerrainPointRenderer _pointRenderer;
        TerrainOcclusionCuller _occlusionCuller;
        TerrainPointGenerator _pointGenerator;
        TerrainTile[] _slots;
        GameObject _tileRoot;
        int _diameter;
        int _centerX;
        int _centerZ;
        bool _hasCenter;
        bool _initialized;
        bool _pendingReinitialize;
        bool _hasEditorViewer;
        int _initializedSignature;
        Camera _camera;
        Vector3 _editorViewerPosition;
        float _nextOcclusionUpdate;
        float _pointCellSize;

        public Transform Viewer => viewer;
        public int ActiveTileCount => _activeTiles.Count;
        public int VisibleTileCount { get; private set; }
        public int OccludedTileCount { get; private set; }
        public int PendingTileCount => _pendingCoordinates.Count;
        public int PointCount { get; private set; }
        public int VisibleNearInstances => _pointRenderer != null ? _pointRenderer.VisibleNearInstances : 0;
        public int VisibleImpostorInstances => _pointRenderer != null ? _pointRenderer.VisibleImpostorInstances : 0;
        public int DrawBatches => _pointRenderer != null ? _pointRenderer.BatchCount : 0;
        public int MeshBuildsInFlight => _meshBuilder != null ? _meshBuilder.InFlight : 0;
        public float MaxHeight => _heightField != null ? _heightField.MaxHeight : baseHeight + heightAmplitude;

        void OnEnable()
        {
            if (Application.isPlaying)
            {
                Initialize();
                return;
            }

            _pendingReinitialize = true;
        }

        void OnValidate()
        {
            if (!Application.isPlaying)
                _pendingReinitialize = true;
        }

        void OnDisable()
        {
            Shutdown();
        }

        void OnDestroy()
        {
            Shutdown();
        }

        void Initialize()
        {
            if (_initialized)
                return;

            _activeTiles.Clear();
            _pendingCoordinates.Clear();
            PointCount = 0;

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

            _heightField = new TerrainHeightField(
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
            CleanupTileObjects();
            _tileRoot = new GameObject(TileRootName) { hideFlags = HideFlags.DontSave };
            _tileRoot.transform.SetParent(transform, false);
            _initializedSignature = ComputeSignature();
            _initialized = true;
        }

        void CleanupTileObjects()
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == null)
                    continue;

                if (child.name == TileRootName || child.name.StartsWith("Terrain Tile"))
                    DestroyObjectNow(child.gameObject);
            }
        }

        static void DestroyObjectNow(Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }

        int ComputeSignature()
        {
            unchecked
            {
                var hash = 17;
                hash = hash * 31 + seed;
                hash = hash * 31 + tileSize.GetHashCode();
                hash = hash * 31 + ringRadius;
                hash = hash * 31 + heightFrequency.GetHashCode();
                hash = hash * 31 + heightAmplitude.GetHashCode();
                hash = hash * 31 + baseHeight.GetHashCode();
                hash = hash * 31 + heightOctaves;
                hash = hash * 31 + heightLacunarity.GetHashCode();
                hash = hash * 31 + heightPersistence.GetHashCode();
                hash = hash * 31 + ridgeStrength.GetHashCode();
                hash = hash * 31 + warpStrength.GetHashCode();
                hash = hash * 31 + heightMapSegments;
                hash = hash * 31 + farHeightMapSegments;
                hash = hash * 31 + farMeshResolution;
                hash = hash * 31 + pointsPerTile;
                hash = hash * 31 + pointGenerationRadius;
                hash = hash * 31 + (clearTreesAroundBuildings ? 1 : 0);
                hash = hash * 31 + (palette != null ? palette.GetInstanceID() : 0);
                hash = hash * 31 + (tessellator != null ? tessellator.GetInstanceID() : 0);
                return hash;
            }
        }

        void Shutdown()
        {
            if (!_initialized)
                return;

            for (var i = 0; i < _activeTiles.Count; i++)
            {
                if (_activeTiles[i] != null)
                    _activeTiles[i].Dispose();
            }

            _activeTiles.Clear();
            _pendingCoordinates.Clear();
            _slots = null;

            if (_tileRoot != null)
                DestroyObjectNow(_tileRoot);

            _tileRoot = null;

            _meshBuilder?.Dispose();
            _meshBuilder = null;

            _pointRenderer?.Dispose();
            _pointRenderer = null;

            _occlusionCuller = null;
            _pointGenerator = null;
            _heightField = null;
            _camera = null;
            PointCount = 0;

            _initialized = false;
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
            if (!Application.isPlaying)
            {
                if (!streamInEditor)
                {
                    _pendingReinitialize = false;
                    Shutdown();
                    return;
                }

                if (_pendingReinitialize || !_initialized)
                {
                    _pendingReinitialize = false;

                    if (_initialized && _initializedSignature != ComputeSignature())
                        Shutdown();

                    Initialize();
                }
            }
            else if (!_initialized)
            {
                Initialize();
            }

            if (_initialized && _slots == null)
            {
                _initialized = false;
                Initialize();
            }

            if (!_initialized)
                return;

            ResolveCamera();

            var hasEditorViewer = !Application.isPlaying && _hasEditorViewer;
            if (_camera == null && !hasEditorViewer)
                return;

            var cameraTransform = _camera != null ? _camera.transform : null;
            var viewerPosition = hasEditorViewer
                ? _editorViewerPosition
                : viewer != null
                    ? viewer.position
                    : cameraTransform.position;
            var samplingPosition = hasEditorViewer ? _editorViewerPosition : cameraTransform.position;
            var centerX = Mathf.FloorToInt(viewerPosition.x / tileSize);
            var centerZ = Mathf.FloorToInt(viewerPosition.z / tileSize);

            if (!_hasCenter || centerX != _centerX || centerZ != _centerZ)
            {
                _centerX = centerX;
                _centerZ = centerZ;
                _hasCenter = true;
                RebuildRing();
            }

            ProcessPendingTiles(samplingPosition);
            UpdateHeightMapUpgrades(samplingPosition);
            UpdatePointCoverage(samplingPosition);
            UpdateLodRequests(samplingPosition);

            if (Application.isPlaying)
            {
                _meshBuilder.Update();
                GeometryUtility.CalculateFrustumPlanes(_camera, _frustumPlanes);

                if (occlusionCulling && Time.unscaledTime >= _nextOcclusionUpdate)
                {
                    _occlusionCuller.NearDistance = occlusionNearDistance;
                    _occlusionCuller.Bias = occlusionBias;
                    _occlusionCuller.Update(_activeTiles, _frustumPlanes, cameraTransform.position);
                    _nextOcclusionUpdate = Time.unscaledTime + Mathf.Max(0.02f, occlusionUpdateInterval);
                }
            }

            UpdateVisibility();

            if (Application.isPlaying)
                _pointRenderer.Render(_camera, _frustumPlanes, _activeTiles, pointMeshDistance);
        }

        void ResolveCamera()
        {
            if (_camera != null || viewer == null)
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
                RequestTileMesh(tile);
                created++;
            }

            _creationStopwatch.Stop();
        }

        TerrainTile CreateTile(Vector2Int coordinate, Vector3 cameraPosition)
        {
            var tile = TerrainTile.Create(
                coordinate,
                tileSize,
                _tileRoot != null ? _tileRoot.transform : transform,
                terrainMaterial);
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
            var grid = new TerrainPointSpatialGrid();
            grid.Build(points, tile.Origin, _pointCellSize);

            PointCount -= tile.Points.Count;
            tile.SetPoints(points, grid);
            tile.PointsGenerated = true;
            PointCount += points.Count;
        }

        void ClearPointsForTile(TerrainTile tile)
        {
            if (!tile.PointsGenerated)
                return;

            PointCount -= tile.Points.Count;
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

            PointCount = Mathf.Max(0, PointCount - tile.Points.Count);
            tile.Version++;

            var slot = SlotIndex(tile.Coordinate);
            if (_slots != null && slot >= 0 && slot < _slots.Length && _slots[slot] == tile)
                _slots[slot] = null;

            tile.Dispose();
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
                if (tile.DesiredMeshResolution == resolution)
                    continue;

                tile.DesiredMeshResolution = resolution;
                if (tile.BuildState == TerrainTileBuildState.Idle)
                    RequestTileMesh(tile);
            }
        }

        void RequestTileMesh(TerrainTile tile)
        {
            if (Application.isPlaying)
            {
                _meshBuilder.Request(tile);
                return;
            }

            if (_meshBuilder == null || tile == null || tile.HeightMap == null)
                return;

            var resolution = Mathf.Clamp(tile.DesiredMeshResolution, 4, tile.HeightMap.Segments);
            var mesh = _meshBuilder.BuildSynchronous(tile, resolution);
            if (mesh != null)
                tile.AssignMesh(mesh, resolution);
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
            VisibleTileCount = 0;
            OccludedTileCount = 0;

            for (var i = 0; i < _activeTiles.Count; i++)
            {
                var tile = _activeTiles[i];
                if (tile == null || tile.IsDisposed)
                    continue;

                if (!Application.isPlaying)
                {
                    tile.FrustumVisible = true;
                    tile.Occluded = false;
                    var editCells = tile.PointGrid.Cells;
                    for (var c = 0; c < editCells.Count; c++)
                        editCells[c].Occluded = false;

                    tile.SetVisible(true);
                    VisibleTileCount++;
                    continue;
                }

                tile.FrustumVisible = GeometryUtility.TestPlanesAABB(_frustumPlanes, tile.WorldBounds);
                var occluded = occlusionCulling && tile.Occluded;
                var visible = tile.FrustumVisible && !occluded;

                if (visible)
                    VisibleTileCount++;
                if (occluded)
                    OccludedTileCount++;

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

        bool IsInsideRing(Vector2Int coordinate)
        {
            return Mathf.Abs(coordinate.x - _centerX) <= ringRadius &&
                   Mathf.Abs(coordinate.y - _centerZ) <= ringRadius;
        }

        public bool SpawnPoint(Vector3 worldPosition, TerrainPointDefinition definition, Vector3 pointScale, float yawDegrees = 0f)
        {
            if (!_initialized || definition == null || definition.Mesh == null)
                return false;

            var coordinate = new Vector2Int(
                Mathf.FloorToInt(worldPosition.x / tileSize),
                Mathf.FloorToInt(worldPosition.z / tileSize));
            var slot = SlotIndex(coordinate);
            var tile = _slots[slot];
            if (tile == null || tile.Coordinate != coordinate || tile.HeightMap == null || tile.IsDisposed)
                return false;

            var localX = worldPosition.x - tile.Origin.x;
            var localZ = worldPosition.z - tile.Origin.z;
            if (localX < 0f || localX > tileSize || localZ < 0f || localZ > tileSize)
                return false;

            pointScale = new Vector3(
                Mathf.Max(0.001f, Mathf.Abs(pointScale.x)),
                Mathf.Max(0.001f, Mathf.Abs(pointScale.y)),
                Mathf.Max(0.001f, Mathf.Abs(pointScale.z)));

            var surfaceHeight = tile.HeightMap.SampleLocalHeight(localX, localZ);
            var point = new TerrainPoint(
                definition,
                new Vector3(worldPosition.x, surfaceHeight, worldPosition.z),
                Quaternion.Euler(0f, yawDegrees, 0f),
                pointScale);

            tile.Points.Add(point);
            tile.PointGrid.Build(tile.Points, tile.Origin, _pointCellSize);
            PointCount++;
            return true;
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
            return _heightField != null ? _heightField.SampleHeight(worldX, worldZ) : 0f;
        }

        public bool TrySampleHeight(float worldX, float worldZ, out float height)
        {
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

        public void TickEditorStreaming(Vector3 viewerPosition)
        {
            if (Application.isPlaying)
                return;

            _editorViewerPosition = viewerPosition;
            _hasEditorViewer = true;
            LateUpdate();
        }

        public void RenderEditorPoints(Camera camera)
        {
            if (Application.isPlaying || !streamInEditor || !_initialized || _pointRenderer == null || camera == null)
                return;

            GeometryUtility.CalculateFrustumPlanes(camera, _frustumPlanes);
            _pointRenderer.Render(camera, _frustumPlanes, _activeTiles, pointMeshDistance);
        }

        public void SetViewer(Transform newViewer)
        {
            viewer = newViewer;
            _camera = null;
            ResolveCamera();
        }

        void OnDrawGizmosSelected()
        {
            if (Application.isPlaying)
                return;

            var source = viewer != null ? viewer.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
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
