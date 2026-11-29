using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class ProceduralTerrainWorld : MonoBehaviour
    {
        [Header("Viewer")]
        public Transform viewer;

        [Header("Assets")]
        public TerrainPointPalette palette;
        public Material terrainMaterial;
        public ComputeShader tessellator;

        [Header("Streaming")]
        public int seed = 20261128;
        public float tileSize = 64f;
        [Range(1, 8)] public int ringRadius = 4;
        [Range(1, 4)] public int tileCreationsPerFrame = 1;
        [Range(1, 4)] public int maxMeshBuildsInFlight = 3;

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

        [Header("Mesh LOD")]
        public int nearMeshResolution = 64;
        public int midMeshResolution = 32;
        public int farMeshResolution = 16;
        public int horizonMeshResolution = 8;
        public float lodNearDistance = 92f;
        public float lodMidDistance = 150f;
        public float lodFarDistance = 224f;

        [Header("Points")]
        [Range(0, 200)] public int pointsPerTile = 52;
        public bool clearTreesAroundBuildings = true;
        public float pointMeshDistance = 110f;

        [Header("Culling")]
        public bool occlusionCulling = true;
        public float occlusionUpdateInterval = 0.12f;
        public float occlusionNearDistance = 96f;
        public float occlusionBias = 1.4f;

        [Header("Editor Preview")]
        [Range(1, 6)] public int editorPreviewRadius = 2;
        [Range(8, 64)] public int editorPreviewResolution = 32;
        public bool editorPreviewPoints = true;

        [Header("Runtime Fallback")]
        public bool createDemoPaletteWhenMissing = true;

        readonly List<TerrainTile> _activeTiles = new List<TerrainTile>();
        readonly List<Vector2Int> _pendingCoordinates = new List<Vector2Int>();
        readonly Plane[] _frustumPlanes = new Plane[6];

        TerrainHeightField _heightField;
        TerrainMeshBuilder _meshBuilder;
        TerrainPointRenderer _pointRenderer;
        TerrainOcclusionCuller _occlusionCuller;
        TerrainPointGenerator _pointGenerator;
        TerrainDemoRuntimeData _runtimeDemo;
        Material _runtimeTerrainMaterial;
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
            Initialize();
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

            tileSize = Mathf.Max(8f, tileSize);
            ringRadius = Mathf.Max(1, ringRadius);
            heightMapSegments = Mathf.Clamp(heightMapSegments, 16, 256);
            _diameter = ringRadius * 2 + 1;
            _slots = new TerrainTile[_diameter * _diameter];
            _pointCellSize = Mathf.Max(8f, tileSize * 0.25f);
            _hasCenter = false;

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

            if (tessellator == null)
                tessellator = Resources.Load<ComputeShader>("TerrainTessellator");

            if (palette == null && createDemoPaletteWhenMissing)
            {
                _runtimeDemo = TerrainDemoRuntimeData.Create();
                palette = _runtimeDemo.Palette;
            }

            if (terrainMaterial == null)
            {
                var shader = Shader.Find("ChasseGalerie/Procedural/Terrain");
                if (shader != null)
                {
                    _runtimeTerrainMaterial = new Material(shader)
                    {
                        name = "Runtime Procedural Terrain",
                        hideFlags = HideFlags.DontSave
                    };
                    terrainMaterial = _runtimeTerrainMaterial;
                }
            }

            _meshBuilder = new TerrainMeshBuilder(tessellator, maxMeshBuildsInFlight);
            _pointGenerator = new TerrainPointGenerator(
                palette,
                pointsPerTile,
                tileSize,
                seed,
                clearTreesAroundBuildings,
                2f);

            var impostorShader = Resources.Load<Shader>("TerrainImpostor");
            if (impostorShader == null)
                impostorShader = Shader.Find("ChasseGalerie/Procedural/Terrain Impostor");

            _pointRenderer = new TerrainPointRenderer(impostorShader, gameObject.layer);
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

            _meshBuilder?.Dispose();
            _meshBuilder = null;

            _pointRenderer?.Dispose();
            _pointRenderer = null;

            _occlusionCuller = null;
            _pointGenerator = null;
            _heightField = null;
            _camera = null;

            if (_runtimeTerrainMaterial != null)
            {
                Destroy(_runtimeTerrainMaterial);
                _runtimeTerrainMaterial = null;
            }

            if (_runtimeDemo != null)
            {
                _runtimeDemo.Dispose();
                _runtimeDemo = null;
            }

            _initialized = false;
        }

        void LateUpdate()
        {
            if (!_initialized)
                return;

            ResolveCamera();
            if (_camera == null)
                return;

            var cameraTransform = _camera.transform;
            var viewerPosition = viewer != null ? viewer.position : cameraTransform.position;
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
            UpdateLodRequests(cameraTransform.position);
            _meshBuilder.Update();

            GeometryUtility.CalculateFrustumPlanes(_camera, _frustumPlanes);

            if (occlusionCulling && Time.unscaledTime >= _nextOcclusionUpdate)
            {
                _occlusionCuller.NearDistance = occlusionNearDistance;
                _occlusionCuller.Bias = occlusionBias;
                _occlusionCuller.Update(_activeTiles, _frustumPlanes, cameraTransform.position);
                _nextOcclusionUpdate = Time.unscaledTime + Mathf.Max(0.02f, occlusionUpdateInterval);
            }

            UpdateVisibility();
            _pointRenderer.Render(_camera, _frustumPlanes, _activeTiles, pointMeshDistance);
        }

        void ResolveCamera()
        {
            if (_camera != null)
                return;

            if (viewer != null)
            {
                _camera = viewer.GetComponent<Camera>();
                if (_camera == null)
                    _camera = viewer.GetComponentInChildren<Camera>();
            }

            if (_camera == null)
                _camera = Camera.main;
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
            for (var z = -ringRadius; z <= ringRadius; z++)
            {
                for (var x = -ringRadius; x <= ringRadius; x++)
                {
                    var coordinate = new Vector2Int(_centerX + x, _centerZ + z);
                    var slot = SlotIndex(coordinate);
                    var existing = _slots[slot];
                    if (existing != null && existing.Coordinate == coordinate)
                        continue;

                    _pendingCoordinates.Add(coordinate);
                }
            }

            var cameraPosition = _camera != null ? _camera.transform.position : Vector3.zero;
            _pendingCoordinates.Sort((a, b) =>
            {
                var aPosition = new Vector3(a.x * tileSize + tileSize * 0.5f, 0f, a.y * tileSize + tileSize * 0.5f);
                var bPosition = new Vector3(b.x * tileSize + tileSize * 0.5f, 0f, b.y * tileSize + tileSize * 0.5f);
                return (aPosition - cameraPosition).sqrMagnitude.CompareTo((bPosition - cameraPosition).sqrMagnitude);
            });
        }

        void ProcessPendingTiles(Vector3 cameraPosition)
        {
            var created = 0;
            while (created < tileCreationsPerFrame && _pendingCoordinates.Count > 0)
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

                var tile = CreateTile(coordinate);
                if (tile == null)
                    continue;

                _slots[slot] = tile;
                _activeTiles.Add(tile);
                tile.DesiredMeshResolution = GetResolutionForDistance(Vector3.Distance(cameraPosition, tile.WorldBounds.center));
                _meshBuilder.Request(tile);
                created++;
            }
        }

        TerrainTile CreateTile(Vector2Int coordinate)
        {
            var tile = TerrainTile.Create(coordinate, tileSize, transform, terrainMaterial);
            tile.GameObject.layer = gameObject.layer;

            var heightMap = TerrainHeightMap.Build(_heightField, coordinate, tileSize, heightMapSegments);
            tile.SetHeightMap(heightMap, tileSize, Mathf.Max(0.5f, tileSize * 0.025f));
            tile.SetVisuals(TerrainTileVisuals.Create(coordinate, seed));

            var points = _pointGenerator.Generate(coordinate, heightMap, Mathf.Max(0.5f, tileSize * 0.025f));
            var grid = new TerrainPointSpatialGrid();
            grid.Build(points, tile.Origin, _pointCellSize);
            tile.SetPoints(points, grid);

            PointCount += points.Count;
            return tile;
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

                var resolution = GetResolutionForDistance(Vector3.Distance(cameraPosition, tile.WorldBounds.center));
                if (tile.DesiredMeshResolution == resolution)
                    continue;

                tile.DesiredMeshResolution = resolution;
                if (tile.BuildState == TerrainTileBuildState.Idle)
                    _meshBuilder.Request(tile);
            }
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

                tile.FrustumVisible = GeometryUtility.TestPlanesAABB(_frustumPlanes, tile.WorldBounds);
                var occluded = occlusionCulling && tile.Occluded;
                tile.IsVisible = tile.FrustumVisible && !occluded;

                if (tile.IsVisible)
                    VisibleTileCount++;
                if (occluded)
                    OccludedTileCount++;

                if (!occlusionCulling)
                {
                    var cells = tile.PointGrid.Cells;
                    for (var c = 0; c < cells.Count; c++)
                        cells[c].Occluded = false;
                }

                tile.SetVisible(tile.IsVisible && tile.HasMesh);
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
