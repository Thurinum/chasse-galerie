using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;
using ChasseGalerie.Rendering;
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

        [Header("Forest")]
        public TerrainForestPack forest;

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

        [Header("Streaming Prediction")]
        [Tooltip("Seconds of viewer velocity to lead the ring centre by. 0 disables prediction.")]
        [Min(0f)] public float streamLeadSeconds = 1.5f;
        [Tooltip("Clamp on how far ahead the ring centre may be pushed, in metres.")]
        [Min(0f)] public float streamLeadMaxMetres = 256f;
        [Tooltip("Extra tile-creation budget granted at full streaming speed, as a multiple of the base budget.")]
        [Range(1f, 4f)] public float streamBudgetBoost = 2.5f;

        [Header("Chunks")]
        [Tooltip("Tiles per chunk edge. Chunk meshes are merged and drawn without GameObjects.")]
        [Min(1)] public int chunkTiles = 4;
        [Tooltip("Merged chunk meshes rebuilt per tick at most.")]
        [Min(1)] public int maxChunkRebuildsPerTick = 3;
        [Tooltip("Soft per-tick budget for chunk mesh merges, in milliseconds.")]
        [Min(0f)] public float chunkRebuildBudgetMs = 2f;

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

        [Header("Water")]
        public bool renderWater = true;
        [Tooltip("Lifts the baked water surface above the DTM so it is not coplanar with the lake bed.")]
        [Min(0f)] public float waterSurfaceOffset = 0.35f;
        [Tooltip("Optional material override. Leave empty to use the built-in ice water shader.")]
        public Material waterMaterial;

        [Header("Points")]
        [Range(0, 200)] public int pointsPerTile = 52;
        public bool clearTreesAroundBuildings = true;
        [Min(0f), Tooltip("Minimum tree-free radius around a building, in metres.")]
        public float buildingClearanceMin = 3.5f;
        [Min(0f), Tooltip("Extra tree-free distance beyond the building's half footprint, in metres.")]
        public float buildingClearancePadding = 2.5f;
        public float pointMeshDistance = 110f;
        [Min(0)] [Tooltip("Fallback point radius in tiles when horizon fog is not driving the draw distance.")] public int pointGenerationRadius = 6;
        [Min(1)] public int maxPointGenerationsPerFrame = 2;

        [Header("Ground Cover")]
        [Range(0, 800)] [Tooltip("Candidate grass clumps scattered per tile, before patch, slope and forest masks.")]
        public int grassPerTile = 400;
        [Min(4f)] [Tooltip("Approximate size of a grass patch in metres.")]
        public float grassPatchScale = 30f;
        [Range(0.2f, 0.9f)] [Tooltip("Perlin threshold for grass patches. Higher values keep grass in fewer, denser patches.")]
        public float grassPatchCoverage = 0.55f;

        [Header("Brush Patches")]
        [Range(0, 800)] [Tooltip("Candidate brush clumps scattered per tile, before patch, slope and forest masks.")]
        public int brushPerTile = 240;
        [Min(8f)] [Tooltip("Approximate size of a brush patch in metres.")]
        public float brushPatchScale = 120f;
        [Range(0.1f, 0.85f)] [Tooltip("Perlin threshold for brush islands. Higher values keep brush in fewer, denser islands.")]
        public float brushPatchCoverage = 0.5f;

        [Header("Monoliths")]
        [Tooltip("Scatters clusters of giant obsidian columns that read as landmarks across the valley.")]
        public bool monoliths = true;
        [Min(64f), Tooltip("Cluster candidates are seeded one per cell of this size, in metres.")]
        public float monolithCellSize = 700f;
        [Range(0f, 1f), Tooltip("Fraction of cells that hold a monolith cluster.")]
        public float monolithChance = 0.5f;
        [Min(8f), Tooltip("Smallest cluster radius, in metres.")]
        public float monolithClusterRadiusMin = 70f;
        [Min(8f), Tooltip("Largest cluster radius, in metres.")]
        public float monolithClusterRadiusMax = 140f;
        [Min(1)] public int monolithMinPerCluster = 3;
        [Min(1)] public int monolithMaxPerCluster = 7;
        [Min(0f), Tooltip("Extra gap between monolith footprints inside a cluster, in metres.")]
        public float monolithMinSpacing = 14f;

        [Header("Light Decals")]
        [Min(0f), Tooltip("Distance at which fake light decals fade out. Buildings beyond the building LOD range use baked impostor lights.")]
        public float lightDecalDistance = 360f;

        [Header("Villages")]
        [Tooltip("Gather buildings into deterministic villages laid out along a painted road network.")]
        public bool villages = true;        [Min(64f), Tooltip("Village candidates are seeded one per cell of this size, in metres.")]
        public float villageCellSize = 256f;
        [Range(0f, 1f), Tooltip("Fraction of cells that hold a village when the ground is flat enough. ~0.0015 gives one village per ~10 km across the map.")]
        public float villageChance = 0.0015f;
        [Min(16f)] public float villageRadiusMin = 90f;
        [Min(16f)] public float villageRadiusMax = 150f;
        [Range(0.02f, 0.5f), Tooltip("Allowed height variation across a village footprint, as a fraction of its radius. Lower values keep villages on valley floors.")]
        public float villageMaxReliefRatio = 0.07f;
        [Min(0.5f), Tooltip("Painted road width in metres, shared by every village road.")]
        public float villageRoadWidth = 4f;
        [Min(2f), Tooltip("Distance between house plots along a road, in metres.")]
        public float villageHouseSpacing = 14f;
        [Min(0f), Tooltip("Gap between the road edge and a house front, in metres.")]
        public float villageHouseSetback = 2.5f;
        [Range(0f, 1f), Tooltip("Fraction of empty plots left as gaps, so streets do not look machine placed.")]
        public float villageHouseSkipChance = 0.2f;
        [Range(0f, 1f), Tooltip("Fraction of villages that get one landmark building on the main street.")]
        public float villageLandmarkChance = 0.7f;
        [Min(0f), Tooltip("Trees stay this far from a painted road edge, in metres.")]
        public float villageRoadTreeClearance = 3f;
        [Min(0), Tooltip("Cap on village houses generated per tile; keeps Quest 3S instance counts bounded.")]
        public int maxVillageBuildingsPerTile = 18;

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

        [Header("Horizon Fog")]
        [Tooltip("Drive the distance fog so it is fully opaque just inside the ring of finished tiles.")]
        public bool driveHorizonFog = true;
        [Tooltip("Fog starts at this fraction of the ring radius.")]
        [Range(0.1f, 0.95f)] public float fogStartRatio = 0.55f;
        [Tooltip("Fog is fully opaque at this fraction of the nominal ring radius. Keep it below 1.")]
        [Range(0.3f, 1f)] public float fogEndRatio = 0.92f;

        readonly List<TerrainTile> _activeTiles = new List<TerrainTile>();
        readonly List<Vector2Int> _pendingCoordinates = new List<Vector2Int>();
        readonly List<Vector2Int> _ringOffsets = new List<Vector2Int>();
        readonly Plane[] _frustumPlanes = new Plane[6];
        readonly Stopwatch _creationStopwatch = new Stopwatch();
        readonly Dictionary<Vector2Int, TerrainChunkMesh> _chunks = new Dictionary<Vector2Int, TerrainChunkMesh>();
        readonly List<Vector4> _pointExclusions = new List<Vector4>();
        readonly List<TerrainVillage> _villageScratch = new List<TerrainVillage>();
        readonly List<TerrainRoadSegment> _roadScratch = new List<TerrainRoadSegment>();
        readonly List<TerrainCity> _cities = new List<TerrainCity>();
        readonly List<TerrainVillageRegion> _cityRegions = new List<TerrainVillageRegion>();

        ITerrainHeightSource _heightField;
        TerrainMeshBuilder _meshBuilder;
        TerrainPointRenderer _pointRenderer;
        TerrainOcclusionCuller _occlusionCuller;
        TerrainPointGenerator _pointGenerator;
        TerrainVillageGenerator _villageGenerator;
        TerrainAuthoredLocationRegistry _authoredRegistry;
        TerrainTile[] _slots;
        TerrainWaterTiles _waterTiles;
        Material _waterMaterialInstance;
        bool _ownsWaterMaterial;
        int _diameter;
        int _centerX;
        int _centerZ;
        bool _hasCenter;
        bool _initialized;
        Camera _camera;
        float _nextOcclusionUpdate;
        float _pointCellSize;

        static readonly int SkyHorizonDropId = Shader.PropertyToID("_SkyHorizonDrop");
        static readonly int TerrainNightFactorId = Shader.PropertyToID("_TerrainNightFactor");

        Vector3 _viewerVelocity;
        Vector3 _lastViewerPosition;
        bool _hasViewerPosition;
        float _lastTickTime;
        float _fogStart;
        float _fogEnd;
        float _skyHorizonDrop;

        public Transform Viewer => viewer;

        public int ActiveTileCount => _activeTiles.Count;

        public float FogClipRadius
        {
            get
            {
                var nominal = Mathf.Max(1, ringRadius) * tileSize;
                return driveHorizonFog ? nominal * Mathf.Clamp(fogEndRatio, 0.3f, 1f) : nominal;
            }
        }

        public ClipSphere FogClipSphere
        {
            get
            {
                var center = viewer != null ? viewer.position : transform.position;
                return new ClipSphere(center, FogClipRadius);
            }
        }

        public TerrainTile GetActiveTile(int index)
        {
            if (index < 0 || index >= _activeTiles.Count)
                return null;

            return _activeTiles[index];
        }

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

            if (forest == null)
                forest = Resources.Load<TerrainForestPack>("ChasseGalerie Forest");

            Shader.SetGlobalVector("_TerrainHeightRange", new Vector4(_heightField.MinHeight, _heightField.MaxHeight, 0f, 0f));

            var packSource = heightmapSource as TerrainPack;
            _waterTiles = packSource?.WaterTiles;
            if (_waterTiles != null && Mathf.Abs(_waterTiles.TileSize - tileSize) > 0.01f)
            {
                UnityEngine.Debug.LogWarning(
                    $"Terrain water tiles are baked at {_waterTiles.TileSize} m but the terrain tile size is {tileSize} m; water disabled.",
                    this);
                _waterTiles = null;
            }

            if (_waterTiles != null && packSource != null)
            {
                var packOrigin = packSource.Origin;
                if (Mathf.Abs(_waterTiles.OriginX - packOrigin.x) > 0.01f ||
                    Mathf.Abs(_waterTiles.OriginZ - packOrigin.y) > 0.01f)
                {
                    UnityEngine.Debug.LogWarning(
                        $"Terrain water tiles were baked at origin ({_waterTiles.OriginX}, {_waterTiles.OriginZ}) but the pack origin is {packOrigin}; water disabled.",
                        this);
                    _waterTiles = null;
                }
            }

            _meshBuilder = new TerrainMeshBuilder(tessellator, maxMeshBuildsInFlight);
            PrepareAuthoredLocations();
            PrepareCities();
            _villageGenerator = villages
                ? new TerrainVillageGenerator(
                    _heightField,
                    _waterTiles,
                    palette,
                    BuildVillageSettings(),
                    BlocksVillageSite,
                    _cityRegions)
                : null;
            _pointGenerator = new TerrainPointGenerator(
                palette,
                forest,
                pointsPerTile,
                tileSize,
                seed,
                clearTreesAroundBuildings,
                2f,
                buildingClearanceMin,
                buildingClearancePadding,
                _villageGenerator,
                _authoredRegistry,
                maxVillageBuildingsPerTile,
                grassPerTile,
                1f / Mathf.Max(4f, grassPatchScale),
                grassPatchCoverage,
                brushPerTile,
                1f / Mathf.Max(8f, brushPatchScale),
                brushPatchCoverage,
                _heightField,
                new TerrainMonolithSettings
                {
                    seed = seed,
                    cellSize = monolithCellSize,
                    chance = monoliths ? monolithChance : 0f,
                    clusterRadiusMin = monolithClusterRadiusMin,
                    clusterRadiusMax = monolithClusterRadiusMax,
                    minPerCluster = monolithMinPerCluster,
                    maxPerCluster = monolithMaxPerCluster,
                    minSpacing = monolithMinSpacing
                });

            var impostorShader = Resources.Load<Shader>("TerrainImpostor");

            _pointRenderer = new TerrainPointRenderer(
                impostorShader,
                gameObject.layer,
                lightDecalDistance);
            _occlusionCuller = new TerrainOcclusionCuller(this)
            {
                NearDistance = occlusionNearDistance,
                Bias = occlusionBias
            };

            ResolveCamera();
            _pointCellSize = Mathf.Max(8f, tileSize * 0.25f);
            RenderSettings.fog = false;

            var staleWater = transform.Find("Terrain Water");
            if (staleWater != null)
                DestroyEditorObject(staleWater.gameObject);

            if (renderWater && _waterTiles != null)
                CreateWaterMaterial();

            _initialized = true;
        }

        void PrepareAuthoredLocations()
        {
            if (_authoredRegistry == null)
                _authoredRegistry = new TerrainAuthoredLocationRegistry();

            var locations = FindObjectsByType<TerrainAuthoredLocation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            _authoredRegistry.Build(locations, transform, tileSize);

            for (var i = 0; i < locations.Length; i++)
            {
                var location = locations[i];
                if (location == null)
                    continue;

                var anchor = location.BoundsMin + (location.BoundsMax - location.BoundsMin) * 0.5f;
                if (!_heightField.HasData(anchor.x, anchor.y))
                {
                    UnityEngine.Debug.LogWarning(
                        $"Authored location '{location.name}' sits outside the terrain pack at {anchor}.",
                        location);
                }
            }
        }

        void PrepareCities()
        {
            _cities.Clear();
            _cityRegions.Clear();

            var cities = FindObjectsByType<TerrainCity>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (var i = 0; i < cities.Length; i++)
            {
                var city = cities[i];
                if (city == null)
                    continue;

                city.Prepare(transform, Mathf.Max(0.5f, villageRoadWidth) * 0.5f);
                if (!city.IsPrepared || city.Regions.Count == 0)
                {
                    UnityEngine.Debug.LogWarning(
                        $"City '{city.name}' has no closed spline with at least three knots.",
                        city);
                    continue;
                }

                _cities.Add(city);
                for (var regionIndex = 0; regionIndex < city.Regions.Count; regionIndex++)
                    _cityRegions.Add(city.Regions[regionIndex]);
            }
        }

        bool BlocksVillageSite(Vector2 center, float radius)
        {
            if (_authoredRegistry != null && _authoredRegistry.BlocksVillageSite(center, radius))
                return true;

            for (var i = 0; i < _cities.Count; i++)
            {
                if (_cities[i] != null && _cities[i].ContainsPoint(center))
                    return true;
            }

            return false;
        }

        public void RefreshAuthoredLocations()
        {
            if (!EnsureInitialized())
                return;

            PrepareAuthoredLocations();
            PrepareCities();
            _villageGenerator?.SetRegions(_cityRegions);

            for (var i = 0; i < _activeTiles.Count; i++)
            {
                var tile = _activeTiles[i];
                if (tile != null && !tile.IsDisposed && tile.PointsGenerated)
                    GeneratePointsForTile(tile);
            }

            foreach (var chunk in _chunks.Values)
                ConfigureChunkRoads(chunk);
        }

        TerrainVillageSettings BuildVillageSettings()
        {            var minRadius = Mathf.Max(16f, Mathf.Min(villageRadiusMin, villageRadiusMax));
            var maxRadius = Mathf.Max(minRadius, villageRadiusMax);

            return new TerrainVillageSettings
            {
                seed = seed,
                cellSize = Mathf.Max(64f, villageCellSize),
                chance = Mathf.Clamp01(villageChance),
                minRadius = minRadius,
                maxRadius = maxRadius,
                roadWidth = Mathf.Max(0.5f, villageRoadWidth),
                houseSpacing = Mathf.Max(2f, villageHouseSpacing),
                houseSetback = Mathf.Max(0f, villageHouseSetback),
                houseSkipChance = Mathf.Clamp01(villageHouseSkipChance),
                landmarkChance = Mathf.Clamp01(villageLandmarkChance),
                maxReliefRatio = villageMaxReliefRatio,
                roadTreeClearance = Mathf.Max(0f, villageRoadTreeClearance),
                maxRoadSegments = TerrainVillage.MaxRoads
            };
        }

        void Shutdown()
        {
            var hadState = _initialized ||
                           _meshBuilder != null ||
                           _pointRenderer != null ||
                           (_activeTiles != null && _activeTiles.Count > 0) ||
                           _slots != null;

            DestroyWaterMaterial();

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

            ReleaseChunks();

            _pointRenderer?.Dispose();
            _pointRenderer = null;

            _occlusionCuller = null;
            _pointGenerator = null;
            _villageGenerator = null;
            _heightField = null;
            _waterTiles = null;
            _camera = null;

            _initialized = false;
            _hasViewerPosition = false;
            _viewerVelocity = Vector3.zero;
            _fogStart = 0f;
            _fogEnd = 0f;
            GradientFog.SetDistance(0f, 0f);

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
                if (child != null && (child.name.StartsWith("Terrain Tile ") || child.name == "Terrain Water"))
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

        void CreateWaterMaterial()
        {
            if (_waterMaterialInstance != null)
                return;

            if (waterMaterial != null)
            {
                _waterMaterialInstance = waterMaterial;
                _ownsWaterMaterial = false;
                return;
            }

            var shader = Resources.Load<Shader>("IceWater");
            if (shader == null)
                return;

            _waterMaterialInstance = new Material(shader) { name = "Terrain Water (Runtime)" };
            _ownsWaterMaterial = true;
        }

        void DestroyWaterMaterial()
        {
            if (_ownsWaterMaterial && _waterMaterialInstance != null)
                DestroyEditorObject(_waterMaterialInstance);

            _waterMaterialInstance = null;
            _ownsWaterMaterial = false;
        }

        Mesh BuildTileWaterMesh(TerrainWaterTile water, Vector2Int coordinate)
        {
            const int segments = 16;
            var stride = segments + 1;
            var vertices = new Vector3[stride * stride];
            var colors = new Color[stride * stride];

            var originX = coordinate.x * tileSize;
            var originZ = coordinate.y * tileSize;
            var minY = float.PositiveInfinity;
            var maxY = float.NegativeInfinity;

            for (var z = 0; z < stride; z++)
            {
                var v = (float)z / segments;
                for (var x = 0; x < stride; x++)
                {
                    var u = (float)x / segments;
                    var worldX = originX + u * tileSize;
                    var worldZ = originZ + v * tileSize;
                    var coverage = _waterTiles != null ? _waterTiles.SampleCoverage(worldX, worldZ) : 1f;
                    var level = water.Sample(u, v) + waterSurfaceOffset;

                    var index = z * stride + x;
                    vertices[index] = new Vector3(u * tileSize, level, v * tileSize);
                    colors[index] = new Color(1f, 1f, 1f, coverage);

                    if (level < minY) minY = level;
                    if (level > maxY) maxY = level;
                }
            }

            var triangles = new List<int>(segments * segments * 6);
            for (var z = 0; z < segments; z++)
            {
                for (var x = 0; x < segments; x++)
                {
                    var a = z * stride + x;
                    var b = a + 1;
                    var c = a + stride;
                    var d = c + 1;

                    var coverage = Mathf.Max(
                        Mathf.Max(colors[a].a, colors[b].a),
                        Mathf.Max(colors[c].a, colors[d].a));
                    if (coverage <= 0.02f)
                        continue;

                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(d);
                    triangles.Add(a);
                    triangles.Add(d);
                    triangles.Add(c);
                }
            }

            var mesh = new Mesh
            {
                name = "Terrain Water Tile",
                hideFlags = HideFlags.DontSave
            };
            var normals = new Vector3[vertices.Length];
            for (var i = 0; i < normals.Length; i++)
                normals[i] = Vector3.up;

            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0, true);
            mesh.bounds = new Bounds(
                new Vector3(tileSize * 0.5f, (minY + maxY) * 0.5f, tileSize * 0.5f),
                new Vector3(tileSize, Mathf.Max(0.1f, maxY - minY), tileSize));
            return mesh;
        }

        static float ResolveNightFactor()
        {
            var sun = RenderSettings.sun;
            if (sun == null)
                return 0f;

            var elevation = -sun.transform.forward.y;
            var day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.08f, 0.25f, elevation));
            return 1f - day;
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

            Shader.SetGlobalFloat(TerrainNightFactorId, ResolveNightFactor());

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

            var viewerWorld = Application.isPlaying && viewer != null ? viewer.position : cameraTransform.position;
            var viewerPosition = transform.InverseTransformPoint(viewerWorld);
            var tickTime = Time.realtimeSinceStartup;
            var tickDelta = _lastTickTime > 0f ? Mathf.Clamp(tickTime - _lastTickTime, 0.001f, 0.25f) : 0.05f;
            _lastTickTime = tickTime;

            if (!_hasViewerPosition)
            {
                _lastViewerPosition = viewerPosition;
                _hasViewerPosition = true;
            }

            var instantVelocity = (viewerPosition - _lastViewerPosition) / tickDelta;
            _lastViewerPosition = viewerPosition;
            _viewerVelocity = Vector3.Lerp(_viewerVelocity, instantVelocity, 1f - Mathf.Exp(-8f * tickDelta));

            var lead = streamLeadSeconds > 0f
                ? Vector3.ClampMagnitude(_viewerVelocity * streamLeadSeconds, Mathf.Max(0f, streamLeadMaxMetres))
                : Vector3.zero;
            var predicted = viewerPosition + lead;
            var centerX = Mathf.FloorToInt(predicted.x / tileSize);
            var centerZ = Mathf.FloorToInt(predicted.z / tileSize);

            if (!_hasCenter || centerX != _centerX || centerZ != _centerZ)
            {
                _centerX = centerX;
                _centerZ = centerZ;
                _hasCenter = true;
                RebuildRing();
            }

            var speed01 = Mathf.Clamp01(_viewerVelocity.magnitude / Mathf.Max(1f, tileSize * 4f));
            var creationBudget = tileCreationBudgetMs * Mathf.Lerp(1f, Mathf.Max(1f, streamBudgetBoost), speed01);
            var creationLimit = Mathf.RoundToInt(maxTileCreationsPerFrame * Mathf.Lerp(1f, Mathf.Max(1f, streamBudgetBoost), speed01));

            ProcessPendingTiles(cameraTransform.position, creationBudget, creationLimit);
            UpdateHeightMapUpgrades(cameraTransform.position);
            UpdatePointCoverage(cameraTransform.position);
            UpdateLodRequests(cameraTransform.position);
            _meshBuilder.Update();
            UpdateHorizonFog();
            UpdateSkyHorizonDrop(viewerPosition, cameraTransform.position);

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
            UpdateChunks();

            if (Application.isPlaying)
                RenderCamera(_camera);
        }

        public void RenderCamera(Camera camera)
        {
            RenderCamera(camera, false);
        }

        public void RenderEditorPoints(Camera camera)
        {
            if (camera == null || !IsRuntimeReady())
                return;

            RenderCamera(camera, Application.isPlaying);
        }

        void RenderCamera(Camera camera, bool ignoreGameCameraVisibility)
        {
            if (camera == null || !IsRuntimeReady())
                return;

            GeometryUtility.CalculateFrustumPlanes(camera, _frustumPlanes);
            _pointRenderer.Render(
                camera,
                _frustumPlanes,
                _activeTiles,
                pointMeshDistance,
                ignoreGameCameraVisibility);
            DrawChunkMeshes(camera, ignoreGameCameraVisibility);
        }

        void DrawChunkMeshes(Camera camera, bool ignoreVisibility)
        {
            var material = terrainMaterial;
            if (material == null)
                return;

            var layer = gameObject.layer;
            var toWorld = transform.localToWorldMatrix;

            foreach (var chunk in _chunks.Values)
            {
                if (!chunk.HasGeometry || chunk.Mesh == null)
                    continue;

                if (!ignoreVisibility && !chunk.Visible)
                    continue;

                chunk.SetLightPools(_pointRenderer.LightPools);

                Graphics.DrawMesh(
                    chunk.Mesh,
                    toWorld * chunk.Matrix,
                    material,
                    layer,
                    camera,
                    0,
                    chunk.RoadProperties,
                    chunk.CastsShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    true,
                    null,
                    LightProbeUsage.Off);

                if (chunk.WaterMesh != null && _waterMaterialInstance != null)
                {
                    Graphics.DrawMesh(
                        chunk.WaterMesh,
                        toWorld * chunk.Matrix,
                        _waterMaterialInstance,
                        layer,
                        camera,
                        0,
                        null,
                        ShadowCastingMode.Off,
                        false,
                        null,
                        LightProbeUsage.Off);
                }
            }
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

        void ProcessPendingTiles(Vector3 cameraPosition, float budgetMs, int limit)
        {
            _creationStopwatch.Reset();
            _creationStopwatch.Start();
            var created = 0;

            while (created < limit &&
                   _pendingCoordinates.Count > 0 &&
                   (created == 0 || _creationStopwatch.Elapsed.TotalMilliseconds < budgetMs))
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
                RegisterTile(tile);
                tile.EdgeResolutions = GetEdgeResolutions(coordinate);
                _meshBuilder.Request(tile);
                created++;
                TileRevision++;
            }

            _creationStopwatch.Stop();
        }

        TerrainTile CreateTile(Vector2Int coordinate, Vector3 cameraPosition)
        {
            var tile = TerrainTile.Create(coordinate, tileSize);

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

            if (renderWater &&
                _waterTiles != null &&
                _waterMaterialInstance != null &&
                _waterTiles.TryGet(coordinate, out var water))
            {
                tile.AssignWater(water, BuildTileWaterMesh(water, coordinate));
            }

            if (ShouldGeneratePoints(distance))
                GeneratePointsForTile(tile);

            return tile;
        }

        void GeneratePointsForTile(TerrainTile tile)
        {
            if (_pointGenerator == null || tile.HeightMap == null)
                return;

            _authoredRegistry?.PrepareDirty(transform);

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

            if (renderWater && tile.HasWater)
            {
                for (var i = points.Count - 1; i >= 0; i--)
                {
                    var point = points[i];
                    var position = point.Position;
                    if (_waterTiles != null && _waterTiles.SampleCoverage(position.x, position.z) <= 0.5f)
                        continue;

                    var fx = Mathf.Clamp01((position.x - tile.Origin.x) / tileSize);
                    var fz = Mathf.Clamp01((position.z - tile.Origin.z) / tileSize);
                    var waterLevel = tile.Water.Sample(fx, fz) + waterSurfaceOffset;
                    if (point.GetWorldBounds().min.y <= waterLevel + 0.5f)
                        points.RemoveAt(i);
                }
            }

            if (clearTreesAroundBuildings)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0)
                        {
                            continue;
                        }

                        TerrainTile neighbor = GetTile(new Vector2Int(tile.Coordinate.x + dx, tile.Coordinate.y + dz));
                        if (neighbor == null || !neighbor.PointsGenerated)
                        {
                            continue;
                        }

                        _pointGenerator.RemoveTreesNearBuildings(points, neighbor.Points);

                        // Indices shift after removal, so the neighbour's grid must be rebuilt
                        if (_pointGenerator.RemoveTreesNearBuildings(neighbor.Points, points))
                        {
                            neighbor.PointGrid.Clear();
                            neighbor.PointGrid.Build(neighbor.Points, neighbor.Origin, _pointCellSize);
                        }
                    }
                }
            }
            RemovePointsInExclusions(points);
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
            tile.HasOcclusionExemptPoints = false;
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

        float PointRenderDistance
        {
            get
            {
                if (driveHorizonFog)
                {
                    var fogEnd = FogClipRadius;
                    if (fogEnd > 0f)
                        return fogEnd;
                }

                return Mathf.Max(1, pointGenerationRadius) * tileSize;
            }
        }

        void UpdatePointCoverage(Vector3 cameraPosition)
        {
            var generationDistance = PointRenderDistance;
            if (generationDistance <= 0f)
                return;

            var removalDistance = generationDistance + tileSize * 0.5f;
            var speed01 = Mathf.Clamp01(_viewerVelocity.magnitude / Mathf.Max(1f, tileSize * 4f));
            var budget = Mathf.Max(1, Mathf.RoundToInt(maxPointGenerationsPerFrame * Mathf.Lerp(1f, Mathf.Max(1f, streamBudgetBoost), speed01)));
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

                if (distance > generationDistance || generated >= budget)
                    continue;

                GeneratePointsForTile(tile);
                generated++;
            }
        }

        bool ShouldGeneratePoints(float distance)
        {
            return distance <= PointRenderDistance;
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

            UnregisterTile(tile);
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

        void UpdateChunks()
        {
            var budget = Mathf.Max(1, maxChunkRebuildsPerTick);
            var rebuildBudgetMs = Mathf.Max(0f, chunkRebuildBudgetMs);
            var rebuilt = 0;
            var stopwatch = Stopwatch.StartNew();

            foreach (var chunk in _chunks.Values)
            {
                chunk.RefreshState();

                if (!chunk.Dirty || !chunk.Visible || rebuilt >= budget)
                    continue;

                chunk.Rebuild();
                rebuilt++;

                if (rebuildBudgetMs > 0f && stopwatch.Elapsed.TotalMilliseconds >= rebuildBudgetMs)
                    return;
            }

            foreach (var chunk in _chunks.Values)
            {
                if (!chunk.Dirty || rebuilt >= budget * 2)
                    continue;

                chunk.Rebuild();
                rebuilt++;

                if (rebuildBudgetMs > 0f && stopwatch.Elapsed.TotalMilliseconds >= rebuildBudgetMs)
                    return;
            }
        }

        void RegisterTile(TerrainTile tile)
        {
            var coordinate = ChunkCoordinate(tile.Coordinate);

            if (!_chunks.TryGetValue(coordinate, out var chunk))
            {
                chunk = new TerrainChunkMesh(coordinate, chunkTiles, tileSize);
                _chunks.Add(coordinate, chunk);
                ConfigureChunkRoads(chunk);
            }

            chunk.Add(tile);
        }

        void ConfigureChunkRoads(TerrainChunkMesh chunk)
        {
            if (_villageGenerator == null && _authoredRegistry == null)
                return;

            _authoredRegistry?.PrepareDirty(transform);

            var span = Mathf.Max(1, chunkTiles) * tileSize;
            var padding = Mathf.Max(
                _villageGenerator != null ? _villageGenerator.RoadHalfWidth + _villageGenerator.RoadTreeClearance : 0f,
                12f) + 2f;
            var min = new Vector2(
                chunk.Coordinate.x * span - padding,
                chunk.Coordinate.y * span - padding);
            var max = new Vector2(
                chunk.Coordinate.x * span + span + padding,
                chunk.Coordinate.y * span + span + padding);

            _roadScratch.Clear();

            if (_villageGenerator != null)
            {
                _villageScratch.Clear();
                _villageGenerator.GetVillages(min.x, min.y, max.x, max.y, _villageScratch);
                for (var i = 0; i < _villageScratch.Count; i++)
                    _villageScratch[i].CollectRoads(min, max, padding, _roadScratch);
            }

            if (_authoredRegistry != null)
            {
                var locations = _authoredRegistry.All;
                for (var i = 0; i < locations.Count; i++)
                    locations[i].CollectRoads(min, max, padding, _roadScratch);
            }

            if (_roadScratch.Count == 0)
                return;

            var center = (min + max) * 0.5f;
            _roadScratch.Sort((a, b) =>
                ((a.Start + a.End) * 0.5f - center).sqrMagnitude
                .CompareTo(((b.Start + b.End) * 0.5f - center).sqrMagnitude));

            var matrix = transform.localToWorldMatrix;
            var count = Mathf.Min(_roadScratch.Count, TerrainChunkMesh.MaxRoadsPerChunk);
            var worldRoads = new TerrainRoadSegment[count];

            for (var i = 0; i < count; i++)
            {
                var road = _roadScratch[i];
                var start = matrix.MultiplyPoint3x4(new Vector3(road.Start.x, 0f, road.Start.y));
                var end = matrix.MultiplyPoint3x4(new Vector3(road.End.x, 0f, road.End.y));
                worldRoads[i] = new TerrainRoadSegment(
                    new Vector2(start.x, start.z),
                    new Vector2(end.x, end.z),
                    road.HalfWidth);
            }

            chunk.SetRoads(worldRoads);
        }

        void UnregisterTile(TerrainTile tile)
        {
            if (tile == null)
                return;

            var coordinate = ChunkCoordinate(tile.Coordinate);
            if (!_chunks.TryGetValue(coordinate, out var chunk))
                return;

            chunk.Remove(tile);

            if (!chunk.IsEmpty)
                return;

            chunk.ReleaseMesh();
            _chunks.Remove(coordinate);
        }

        void ReleaseChunks()
        {
            foreach (var chunk in _chunks.Values)
                chunk.ReleaseMesh();

            _chunks.Clear();
        }

        Vector2Int ChunkCoordinate(Vector2Int tile)
        {
            var size = Mathf.Max(1, chunkTiles);
            return new Vector2Int(FloorDiv(tile.x, size), FloorDiv(tile.y, size));
        }

        static int FloorDiv(int value, int divisor)
        {
            return value >= 0 ? value / divisor : (value + 1) / divisor - 1;
        }

        void UpdateHorizonFog()
        {
            if (!driveHorizonFog)
                return;

            var end = FogClipRadius;
            var start = end * Mathf.Clamp01(fogStartRatio);

            if (Mathf.Approximately(end, _fogEnd) && Mathf.Approximately(start, _fogStart))
                return;

            _fogStart = start;
            _fogEnd = end;
            GradientFog.SetDistance(_fogStart, _fogEnd);
        }

        void UpdateSkyHorizonDrop(Vector3 viewerPosition, Vector3 cameraWorldPosition)
        {
            var drop = 0f;

            if (driveHorizonFog && _heightField != null)
            {
                var groundHeight = SampleHeight(cameraWorldPosition.x, cameraWorldPosition.z);
                var heightAboveGround = Mathf.Max(0f, viewerPosition.y - groundHeight);
                var horizonDistance = Mathf.Max(1f, FogClipRadius);
                horizonDistance *= 1.4142f;
                drop = Mathf.Clamp(Mathf.Atan2(heightAboveGround, horizonDistance), 0f, 1.2f);
            }

            if (Mathf.Abs(drop - _skyHorizonDrop) < 0.0005f)
                return;

            _skyHorizonDrop = drop;
            Shader.SetGlobalFloat(SkyHorizonDropId, drop);
        }

        public void AddPointExclusion(Vector3 worldPosition, float treeRadius, float buildingRadius)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            _pointExclusions.Add(new Vector4(local.x, local.z, treeRadius, buildingRadius));

            // Tiles already generated must be regenerated for the zone to apply
            float radius = Mathf.Max(treeRadius, buildingRadius);
            Bounds zone = new Bounds(worldPosition, new Vector3(radius * 2f, 100000f, radius * 2f));
            for (int i = 0; i < _activeTiles.Count; i++)
            {
                TerrainTile tile = _activeTiles[i];
                if (tile != null && !tile.IsDisposed && tile.PointsGenerated && tile.WorldBounds.Intersects(zone))
                {
                    GeneratePointsForTile(tile);
                }
            }
        }

        void RemovePointsInExclusions(List<TerrainPoint> points)
        {
            for (int e = 0; e < _pointExclusions.Count; e++)
            {
                Vector4 zone = _pointExclusions[e];
                int removed = 0;

                for (int i = points.Count - 1; i >= 0; i--)
                {
                    // Everything that is not a tree or a rock uses the building radius
                    float radius = points[i].Definition.Type == TerrainPointType.Tree || points[i].Definition.Type == TerrainPointType.Rock ? zone.z : zone.w;
                    if (radius <= 0f)
                    {
                        continue;
                    }

                    float dx = points[i].Position.x - zone.x;
                    float dz = points[i].Position.z - zone.y;
                    if (dx * dx + dz * dz < radius * radius)
                    {
                        points.RemoveAt(i);
                        removed++;
                    }
                }
            }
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

        public void GetVillages(Vector2 min, Vector2 max, List<TerrainVillage> results)
        {
            if (_villageGenerator == null)
            {
                results?.Clear();
                return;
            }

            _villageGenerator.GetVillages(min.x, min.y, max.x, max.y, results);
        }

        public float SampleHeight(float worldX, float worldZ)
        {
            var local = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            return _heightField != null ? _heightField.SampleHeight(local.x, local.z) : 0f;
        }

        public float SampleWorldHeight(float worldX, float worldZ)
        {
            if (_heightField == null)
                return transform.position.y;

            var local = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            var localHeight = _heightField.SampleHeight(local.x, local.z);
            return transform.TransformPoint(new Vector3(local.x, localHeight, local.z)).y;
        }

        public bool HasData(float worldX, float worldZ)
        {
            Vector3 local = transform.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
            return _heightField != null && _heightField.HasData(local.x, local.z);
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

            var matrix = transform.localToWorldMatrix;
            DrawAuthoredGizmos(matrix);

            if (_villageGenerator == null)
                return;

            var minX = centerX * tileSize - ringRadius * tileSize;
            var minZ = centerZ * tileSize - ringRadius * tileSize;
            _villageScratch.Clear();
            _villageGenerator.GetVillages(minX, minZ, minX + size, minZ + size, _villageScratch);

            Gizmos.color = new Color(1f, 0.8f, 0.4f, 0.9f);

            for (var i = 0; i < _villageScratch.Count; i++)
            {
                var roads = _villageScratch[i].Roads;
                for (var r = 0; r < roads.Length; r++)
                {
                    Gizmos.DrawLine(
                        matrix.MultiplyPoint3x4(VillagePoint(roads[r].Start)),
                        matrix.MultiplyPoint3x4(VillagePoint(roads[r].End)));
                }
            }
        }

        void DrawAuthoredGizmos(Matrix4x4 matrix)
        {
            if (_authoredRegistry == null)
                return;

            var locations = _authoredRegistry.All;
            for (var i = 0; i < locations.Count; i++)
            {
                var location = locations[i];
                if (location == null || !location.IsPrepared)
                    continue;

                Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.9f);
                var container = location.GetComponent<SplineContainer>();
                if (container != null)
                {
                    var splines = container.Splines;
                    for (var s = 0; s < splines.Count; s++)
                    {
                        var spline = splines[s];
                        if (spline == null || spline.Count < 3)
                            continue;

                        const int samples = 64;
                        var previous = Vector3.zero;
                        for (var k = 0; k <= samples; k++)
                        {
                            spline.Evaluate(k / (float)samples, out var position, out _, out _);
                            var world = location.transform.TransformPoint(new Vector3(position.x, 0f, position.z));
                            var local = transform.InverseTransformPoint(world);
                            var current = VillagePoint(new Vector2(local.x, local.z));
                            if (k > 0)
                                Gizmos.DrawLine(matrix.MultiplyPoint3x4(previous), matrix.MultiplyPoint3x4(current));
                            previous = current;
                        }
                    }
                }

                Gizmos.color = new Color(1f, 0.65f, 0.2f, 0.9f);
                var placements = location.Placements;
                for (var p = 0; p < placements.Length; p++)
                {
                    var world = location.transform.TransformPoint(new Vector3(placements[p].offset.x, 0f, placements[p].offset.y));
                    var local = transform.InverseTransformPoint(world);
                    var center = matrix.MultiplyPoint3x4(VillagePoint(new Vector2(local.x, local.z)));
                    Gizmos.DrawWireSphere(center, 1.5f);
                }
            }
        }

        Vector3 VillagePoint(Vector2 point)
        {
            var height = _heightField != null ? _heightField.SampleHeight(point.x, point.y) : 0f;
            return new Vector3(point.x, height + 0.5f, point.y);
        }
    }
}

