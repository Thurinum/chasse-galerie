using System.Collections.Generic;
using ChasseGalerie.Terrain;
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
        public Mesh WaterMesh;
        public TerrainWaterTile Water;

        public bool HasMesh => Mesh != null;
        public bool HasWater => WaterMesh != null;
        public bool PointsGenerated;
        public bool HasOcclusionExemptPoints;
        public TerrainChunkMesh Chunk;

        public static TerrainTile Create(Vector2Int coordinate, float tileSize)
        {
            return new TerrainTile
            {
                Coordinate = coordinate,
                Origin = new Vector3(coordinate.x * tileSize, 0f, coordinate.y * tileSize),
                TileSize = tileSize
            };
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

            HasOcclusionExemptPoints = false;
            for (var i = 0; i < points.Count; i++)
            {
                var definition = points[i].Definition;
                if (definition == null || !definition.IgnoresOcclusion)
                    continue;

                HasOcclusionExemptPoints = true;
                break;
            }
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

            if (previous != null)
                DestroyObject(previous);

            Chunk?.MarkDirty();
        }

        public void AssignWater(TerrainWaterTile water, Mesh mesh)
        {
            var previous = WaterMesh;
            Water = water;
            WaterMesh = mesh;

            if (previous != null)
                DestroyObject(previous);

            Chunk?.MarkDirty();
        }

        public void SetVisible(bool visible)
        {
            if (IsVisible == visible)
                return;

            IsVisible = visible;
        }

        public void SetShadowCasting(bool castsShadows)
        {
            if (CastsShadows == castsShadows)
                return;

            CastsShadows = castsShadows;
        }

        public void Dispose()
        {
            IsDisposed = true;
            Version++;
            Points.Clear();
            PointGrid.Clear();
            HasOcclusionExemptPoints = false;

            if (Mesh != null)
            {
                DestroyObject(Mesh);
                Mesh = null;
            }

            if (WaterMesh != null)
            {
                DestroyObject(WaterMesh);
                WaterMesh = null;
            }

            if (HeightMap != null)
            {
                HeightMap.Dispose();
                HeightMap = null;
            }

            Chunk = null;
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
