using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainSurfaceSample
    {
        public readonly float Height;
        public readonly Vector3 Normal;
        public readonly Vector2Int TileCoordinate;
        public readonly bool FromResidentTile;

        public TerrainSurfaceSample(float height, Vector3 normal, Vector2Int tileCoordinate, bool fromResidentTile)
        {
            Height = height;
            Normal = normal;
            TileCoordinate = tileCoordinate;
            FromResidentTile = fromResidentTile;
        }

        public bool IsBelow(float worldY)
        {
            return worldY <= Height;
        }
    }

    public struct TerrainSurfaceSampler
    {
        readonly ProceduralTerrainWorld _world;
        TerrainTile _cachedTile;

        public TerrainSurfaceSampler(ProceduralTerrainWorld world)
        {
            _world = world;
            _cachedTile = null;
        }

        public bool TrySampleHeight(float worldX, float worldZ, out float height, out Vector2Int tileCoordinate)
        {
            if (_world == null)
            {
                height = 0f;
                tileCoordinate = default;
                return false;
            }

            return _world.SampleTerrainHeight(worldX, worldZ, ref _cachedTile, out height, out tileCoordinate);
        }

        public float SampleHeight(float worldX, float worldZ)
        {
            return TrySampleHeight(worldX, worldZ, out var height, out _) ? height : 0f;
        }

        public bool TrySampleSurface(float worldX, float worldZ, out TerrainSurfaceSample sample)
        {
            if (_world == null)
            {
                sample = default;
                return false;
            }

            return _world.SampleTerrainSurface(worldX, worldZ, ref _cachedTile, out sample);
        }

        public TerrainSurfaceSample SampleSurface(float worldX, float worldZ)
        {
            return TrySampleSurface(worldX, worldZ, out var sample) ? sample : default;
        }
    }
}
