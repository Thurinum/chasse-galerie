using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainContact
    {
        public readonly int PointIndex;
        public readonly Vector3 LocalPoint;
        public readonly Vector3 WorldPosition;
        public readonly float TerrainHeight;
        public readonly float Penetration;
        public readonly Vector3 TerrainNormal;
        public readonly Vector2Int TileCoordinate;

        public TerrainContact(
            int pointIndex,
            Vector3 localPoint,
            Vector3 worldPosition,
            float terrainHeight,
            float penetration,
            Vector3 terrainNormal,
            Vector2Int tileCoordinate)
        {
            PointIndex = pointIndex;
            LocalPoint = localPoint;
            WorldPosition = worldPosition;
            TerrainHeight = terrainHeight;
            Penetration = penetration;
            TerrainNormal = terrainNormal;
            TileCoordinate = tileCoordinate;
        }

        public bool IsPenetrating => Penetration > 0f;
    }

    public interface ITerrainContactHandler
    {
        void OnTerrainContact(in TerrainContact contact);
    }
}
