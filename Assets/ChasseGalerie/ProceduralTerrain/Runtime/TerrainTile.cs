using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    public enum TerrainTileBuildState
    {
        Idle = 0,
        Queued = 1,
        Building = 2
    }

    public sealed class TerrainTile
    {
        public Vector2Int Coordinate;
        public Vector3 Origin;
        public float TileSize;
        public TerrainHeightMap HeightMap;
        public List<TerrainPoint> Points = new List<TerrainPoint>();
        public TerrainPointSpatialGrid PointGrid = new TerrainPointSpatialGrid();
        public GameObject GameObject;
        public MeshFilter MeshFilter;
        public MeshRenderer MeshRenderer;
        public Mesh Mesh;
        public Bounds LocalBounds;
        public Bounds WorldBounds;
        public TerrainTileVisuals Visuals;
        public int DesiredMeshResolution;
        public int MeshResolution;
        public Vector4 EdgeResolutions;
        public Vector4 MeshEdgeResolutions;
        public TerrainTileBuildState BuildState;
        public bool MeshBuildFailed;
        public bool IsDisposed;
        public bool FrustumVisible;
        public bool Occluded;
        public float OcclusionStableSince;
        public bool IsVisible;
        public bool CastsShadows = true;
        public int Version;

        public bool HasMesh => Mesh != null;
        public bool PointsGenerated;

        public static TerrainTile Create(Vector2Int coordinate, float tileSize, Transform parent, Material material)
        {
            var tile = new TerrainTile
            {
                Coordinate = coordinate,
                Origin = new Vector3(coordinate.x * tileSize, 0f, coordinate.y * tileSize),
                TileSize = tileSize
            };

            tile.GameObject = new GameObject($"Terrain Tile {coordinate.x},{coordinate.y}");
            tile.GameObject.transform.SetParent(parent, false);
            tile.GameObject.transform.position = tile.Origin;
            tile.MeshFilter = tile.GameObject.AddComponent<MeshFilter>();
            tile.MeshRenderer = tile.GameObject.AddComponent<MeshRenderer>();
            tile.MeshRenderer.sharedMaterial = material;
            tile.MeshRenderer.shadowCastingMode = ShadowCastingMode.On;
            tile.MeshRenderer.receiveShadows = true;
            tile.MeshRenderer.lightProbeUsage = LightProbeUsage.Off;
            tile.MeshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            tile.MeshRenderer.enabled = false;
            return tile;
        }

        public void SetHeightMap(TerrainHeightMap heightMap, float tileSize, float skirtDepth)
        {
            HeightMap = heightMap;
            LocalBounds = heightMap.GetLocalBounds(skirtDepth);
            WorldBounds = new Bounds(
                Origin + LocalBounds.center,
                LocalBounds.size);
        }

        public void SetVisuals(TerrainTileVisuals visuals)
        {
            Visuals = visuals;
        }

        public void SetPoints(List<TerrainPoint> points, TerrainPointSpatialGrid grid)
        {
            Points = points;
            PointGrid = grid;
        }

        public void AssignMesh(Mesh mesh, int resolution, Vector4 edgeResolutions)
        {
            if (IsDisposed)
            {
                if (mesh != null)
                    DestroyObject(mesh);
                return;
            }

            var previous = Mesh;
            Mesh = mesh;
            MeshResolution = resolution;
            MeshEdgeResolutions = edgeResolutions;
            MeshFilter.sharedMesh = mesh;
            MeshRenderer.enabled = IsVisible;

            if (previous != null)
                DestroyObject(previous);
        }

        public void SetVisible(bool visible)
        {
            if (IsVisible == visible)
                return;

            IsVisible = visible;
            if (MeshRenderer != null)
                MeshRenderer.enabled = visible && Mesh != null;
        }

        public void SetShadowCasting(bool castsShadows)
        {
            if (CastsShadows == castsShadows)
                return;

            CastsShadows = castsShadows;
            if (MeshRenderer != null)
                MeshRenderer.shadowCastingMode = castsShadows
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
        }

        public void Dispose()
        {
            IsDisposed = true;
            Version++;
            Points.Clear();
            PointGrid.Clear();

            if (MeshFilter != null)
                MeshFilter.sharedMesh = null;

            if (Mesh != null)
            {
                DestroyObject(Mesh);
                Mesh = null;
            }

            if (GameObject != null)
            {
                DestroyObject(GameObject);
                GameObject = null;
            }

            if (HeightMap != null)
            {
                HeightMap.Dispose();
                HeightMap = null;
            }

            MeshFilter = null;
            MeshRenderer = null;
        }

        static void DestroyObject(Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
