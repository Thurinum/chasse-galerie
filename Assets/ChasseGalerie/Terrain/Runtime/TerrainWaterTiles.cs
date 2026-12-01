using System;
using UnityEngine;

namespace ChasseGalerie.Terrain
{
    public readonly struct TerrainWaterTile
    {
        public readonly Vector2Int Coordinate;
        public readonly float H00;
        public readonly float H10;
        public readonly float H01;
        public readonly float H11;
        public readonly bool HasWater;

        public TerrainWaterTile(Vector2Int coordinate, float h00, float h10, float h01, float h11)
        {
            Coordinate = coordinate;
            H00 = h00;
            H10 = h10;
            H01 = h01;
            H11 = h11;
            HasWater = true;
        }

        public float MinLevel => Mathf.Min(Mathf.Min(H00, H10), Mathf.Min(H01, H11));
        public float MaxLevel => Mathf.Max(Mathf.Max(H00, H10), Mathf.Max(H01, H11));

        public float Sample(float x, float z)
        {
            return Mathf.Lerp(
                Mathf.Lerp(H00, H10, x),
                Mathf.Lerp(H01, H11, x),
                z);
        }
    }

    public sealed class TerrainWaterTiles
    {
        public const int HeaderSize = 32;
        public const int EntrySize = 24;
        public const ushort Version = 1;

        readonly byte[] _data;
        readonly int _count;

        TerrainWaterTiles(byte[] data, int count, float tileSize, float originX, float originZ)
        {
            _data = data;
            _count = count;
            TileSize = tileSize;
            OriginX = originX;
            OriginZ = originZ;
        }

        public float TileSize { get; }
        public float OriginX { get; }
        public float OriginZ { get; }
        public int Count => _count;

        public static TerrainWaterTiles Parse(byte[] data)
        {
            if (data == null || data.Length < HeaderSize)
                return null;

            if (data[0] != (byte)'W' || data[1] != (byte)'A' || data[2] != (byte)'T' || data[3] != (byte)'R')
                return null;

            var version = BitConverter.ToUInt16(data, 4);
            var headerSize = BitConverter.ToUInt16(data, 6);
            if (version != Version || headerSize != HeaderSize)
                return null;

            var tileSize = BitConverter.ToSingle(data, 8);
            var originX = BitConverter.ToSingle(data, 12);
            var originZ = BitConverter.ToSingle(data, 16);
            var count = BitConverter.ToInt32(data, 20);
            if (tileSize <= 0f || count < 0 || data.Length < HeaderSize + count * EntrySize)
                return null;

            return new TerrainWaterTiles(data, count, tileSize, originX, originZ);
        }

        public bool TryGet(Vector2Int coordinate, out TerrainWaterTile tile)
        {
            var low = 0;
            var high = _count - 1;

            while (low <= high)
            {
                var middle = low + ((high - low) >> 1);
                var offset = HeaderSize + middle * EntrySize;
                var x = BitConverter.ToInt32(_data, offset);
                var z = BitConverter.ToInt32(_data, offset + 4);

                if (x < coordinate.x || (x == coordinate.x && z < coordinate.y))
                {
                    low = middle + 1;
                    continue;
                }

                if (x > coordinate.x || (x == coordinate.x && z > coordinate.y))
                {
                    high = middle - 1;
                    continue;
                }

                tile = new TerrainWaterTile(
                    coordinate,
                    BitConverter.ToSingle(_data, offset + 8),
                    BitConverter.ToSingle(_data, offset + 12),
                    BitConverter.ToSingle(_data, offset + 16),
                    BitConverter.ToSingle(_data, offset + 20));
                return true;
            }

            tile = default;
            return false;
        }

        public bool TrySample(float worldX, float worldZ, out float level)
        {
            if (TileSize <= 0f)
            {
                level = 0f;
                return false;
            }

            var coordinate = new Vector2Int(
                Mathf.FloorToInt(worldX / TileSize),
                Mathf.FloorToInt(worldZ / TileSize));

            if (!TryGet(coordinate, out var tile))
            {
                level = 0f;
                return false;
            }

            level = tile.Sample(
                worldX / TileSize - coordinate.x,
                worldZ / TileSize - coordinate.y);
            return true;
        }
    }
}
