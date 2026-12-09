using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainChunkMesh
    {
        public const int MaxRoadsPerChunk = 8;
        const float UnusedRoadHalfWidth = -100000f;

        static readonly int[] RoadSegmentIds = CreateRoadIds("_RoadSeg");
        static readonly int[] RoadWidthIds = CreateRoadIds("_RoadWidth");
        static readonly int RoadCountId = Shader.PropertyToID("_RoadCount");
        static readonly int TintId = Shader.PropertyToID("_Tint");

        public readonly Vector2Int Coordinate;
        public readonly List<TerrainTile> Tiles = new List<TerrainTile>();
        public Mesh Mesh;
        public Mesh WaterMesh;
        public Bounds Bounds;
        public bool Visible;
        public bool CastsShadows = true;
        public bool Dirty = true;
        public bool HasGeometry;
        public bool HasRoads;
        public MaterialPropertyBlock RoadProperties { get; private set; }

        readonly int _tilesPerChunk;
        readonly float _tileSize;
        readonly Vector3 _origin;
        readonly Matrix4x4 _matrix;

        public TerrainChunkMesh(Vector2Int coordinate, int tilesPerChunk, float tileSize)
        {
            Coordinate = coordinate;
            _tilesPerChunk = Mathf.Max(1, tilesPerChunk);
            _tileSize = tileSize;
            var span = _tilesPerChunk * tileSize;
            _origin = new Vector3(coordinate.x * span, 0f, coordinate.y * span);
            _matrix = Matrix4x4.Translate(_origin);
            Bounds = new Bounds(
                _origin + new Vector3(span * 0.5f, 0f, span * 0.5f),
                new Vector3(span, 1f, span));

            RoadProperties = new MaterialPropertyBlock();
            ApplyTint();
        }

        public Matrix4x4 Matrix => _matrix;
        public bool IsEmpty => Tiles.Count == 0;

        static int[] CreateRoadIds(string prefix)
        {
            var ids = new int[MaxRoadsPerChunk];
            for (var i = 0; i < ids.Length; i++)
                ids[i] = Shader.PropertyToID(prefix + i);

            return ids;
        }

        public void SetRoads(TerrainRoadSegment[] roads)
        {
            if (roads == null || roads.Length == 0)
            {
                HasRoads = false;
                return;
            }

            if (RoadProperties == null)
                RoadProperties = new MaterialPropertyBlock();

            RoadProperties.Clear();
            ApplyTint();
            var count = Mathf.Min(roads.Length, MaxRoadsPerChunk);
            for (var i = 0; i < MaxRoadsPerChunk; i++)
            {
                if (i >= count)
                {
                    RoadProperties.SetVector(RoadWidthIds[i], new Vector4(UnusedRoadHalfWidth, 0f, 0f, 0f));
                    continue;
                }

                var road = roads[i];
                RoadProperties.SetVector(
                    RoadSegmentIds[i],
                    new Vector4(road.Start.x, road.Start.y, road.End.x, road.End.y));
                RoadProperties.SetVector(RoadWidthIds[i], new Vector4(road.HalfWidth, 0f, 0f, 0f));
            }

            RoadProperties.SetFloat(RoadCountId, count);
            HasRoads = true;
        }

        void ApplyTint()
        {
            var hash = DeterministicRandom.Hash(Coordinate.x, Coordinate.y, 0x2C1B3C6Du);
            var warm = ((hash & 0xFFu) / 255f) * 2f - 1f;
            var green = (((hash >> 8) & 0xFFu) / 255f) * 2f - 1f;
            var value = (((hash >> 16) & 0xFFu) / 255f) * 2f - 1f;
            var tint = new Color(
                1f + warm * 0.055f + value * 0.02f,
                1f + green * 0.035f + value * 0.02f,
                1f - warm * 0.05f + value * 0.02f,
                1f);
            RoadProperties.SetVector(TintId, tint);
        }

        public void Add(TerrainTile tile)
        {
            if (tile == null || Tiles.Contains(tile))
                return;

            Tiles.Add(tile);
            tile.Chunk = this;
            Dirty = true;
        }

        public void Remove(TerrainTile tile)
        {
            if (tile == null || !Tiles.Remove(tile))
                return;

            if (tile.Chunk == this)
                tile.Chunk = null;

            Dirty = true;
        }

        public void MarkDirty()
        {
            Dirty = true;
        }

        public void RefreshState()
        {
            var visible = false;
            var shadows = false;
            var hasBounds = false;
            var bounds = Bounds;

            for (var i = 0; i < Tiles.Count; i++)
            {
                var tile = Tiles[i];
                if (tile == null || !tile.HasMesh)
                    continue;

                if (tile.IsVisible)
                    visible = true;

                if (tile.CastsShadows)
                    shadows = true;

                if (!hasBounds)
                {
                    bounds = tile.WorldBounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(tile.WorldBounds);
                }
            }

            Visible = visible;
            CastsShadows = shadows;

            if (hasBounds)
                Bounds = bounds;
        }

        public bool Rebuild()
        {
            Dirty = false;

            var count = 0;
            var waterCount = 0;
            for (var i = 0; i < Tiles.Count; i++)
            {
                var tile = Tiles[i];
                if (tile == null)
                    continue;

                if (tile.HasMesh)
                    count++;
                if (tile.HasWater)
                    waterCount++;
            }

            if (count == 0)
            {
                ReleaseMesh();
                return false;
            }

            var combines = new CombineInstance[count];
            var meshBounds = new Bounds();
            var hasBounds = false;
            var index = 0;

            for (var i = 0; i < Tiles.Count; i++)
            {
                var tile = Tiles[i];
                if (tile == null || !tile.HasMesh)
                    continue;

                var local = Matrix4x4.Translate(tile.Origin - _origin);
                combines[index].mesh = tile.Mesh;
                combines[index].transform = local;
                index++;

                var tileBounds = tile.LocalBounds;
                tileBounds.center += tile.Origin - _origin;

                if (!hasBounds)
                {
                    meshBounds = tileBounds;
                    hasBounds = true;
                }
                else
                {
                    meshBounds.Encapsulate(tileBounds);
                }
            }

            if (Mesh == null)
            {
                Mesh = new Mesh
                {
                    name = $"Terrain Chunk {Coordinate.x},{Coordinate.y}",
                    hideFlags = HideFlags.DontSave
                };
            }

            Mesh.Clear();
            Mesh.indexFormat = IndexFormat.UInt32;
            Mesh.CombineMeshes(combines, true, true);
            Mesh.bounds = hasBounds ? meshBounds : new Bounds(Vector3.zero, Vector3.one);
            HasGeometry = true;

            RebuildWater(waterCount);
            return true;
        }

        void RebuildWater(int waterCount)
        {
            if (waterCount == 0)
            {
                ReleaseWaterMesh();
                return;
            }

            var combines = new CombineInstance[waterCount];
            var bounds = new Bounds();
            var hasBounds = false;
            var index = 0;

            for (var i = 0; i < Tiles.Count; i++)
            {
                var tile = Tiles[i];
                if (tile == null || !tile.HasWater)
                    continue;

                var local = Matrix4x4.Translate(tile.Origin - _origin);
                combines[index].mesh = tile.WaterMesh;
                combines[index].transform = local;
                index++;

                var tileBounds = tile.WaterMesh.bounds;
                tileBounds.center += tile.Origin - _origin;

                if (!hasBounds)
                {
                    bounds = tileBounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(tileBounds);
                }
            }

            if (WaterMesh == null)
            {
                WaterMesh = new Mesh
                {
                    name = $"Terrain Water {Coordinate.x},{Coordinate.y}",
                    hideFlags = HideFlags.DontSave
                };
            }

            WaterMesh.Clear();
            WaterMesh.indexFormat = IndexFormat.UInt32;
            WaterMesh.CombineMeshes(combines, true, true);
            WaterMesh.bounds = hasBounds ? bounds : new Bounds(Vector3.zero, Vector3.one);
        }

        public void ReleaseMesh()
        {
            HasGeometry = false;
            ReleaseWaterMesh();

            if (Mesh == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(Mesh);
            else
                Object.DestroyImmediate(Mesh);

            Mesh = null;
        }

        void ReleaseWaterMesh()
        {
            if (WaterMesh == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(WaterMesh);
            else
                Object.DestroyImmediate(WaterMesh);

            WaterMesh = null;
        }
    }
}
