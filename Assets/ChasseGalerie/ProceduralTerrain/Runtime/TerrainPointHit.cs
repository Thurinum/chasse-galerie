using System;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainPointKey : IEquatable<TerrainPointKey>
    {
        public readonly int TileX;
        public readonly int TileZ;
        public readonly int PointIndex;

        public TerrainPointKey(int tileX, int tileZ, int pointIndex)
        {
            TileX = tileX;
            TileZ = tileZ;
            PointIndex = pointIndex;
        }

        public bool Equals(TerrainPointKey other)
        {
            return TileX == other.TileX && TileZ == other.TileZ && PointIndex == other.PointIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is TerrainPointKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = TileX * 73856093;
                hash ^= TileZ * 19349663;
                hash ^= PointIndex * 83492791;
                return hash;
            }
        }
    }

    public readonly struct TerrainPointHit
    {
        public readonly TerrainPoint Point;
        public readonly Vector2Int TileCoordinate;
        public readonly int PointIndex;
        public readonly Bounds WorldBounds;

        public TerrainPointHit(TerrainPoint point, Vector2Int tileCoordinate, int pointIndex, Bounds worldBounds)
        {
            Point = point;
            TileCoordinate = tileCoordinate;
            PointIndex = pointIndex;
            WorldBounds = worldBounds;
        }

        public TerrainPointDefinition Definition => Point.Definition;
        public TerrainPointType Type => Point.Definition.Type;
        public TerrainPointKey Key => new TerrainPointKey(TileCoordinate.x, TileCoordinate.y, PointIndex);
    }

    public interface ITerrainPointHitHandler
    {
        void OnTerrainPointEnter(TerrainPointHit hit);
        void OnTerrainPointExit(TerrainPointHit hit);
    }
}
