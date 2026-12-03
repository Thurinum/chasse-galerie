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
        public const int LegacyHeaderSize = 32;
        public const int HeaderSize = 48;
        public const int EntrySize = 24;
        public const ushort LegacyVersion = 1;
        public const ushort Version = 2;

        readonly byte[] _data;
        readonly int _count;
        readonly int _entryOffset;
        readonly int _maskOffset;
        readonly int _maskStride;
        readonly int _maskWidth;
        readonly int _maskHeight;
        readonly float _maskTexelSize;
        readonly float _maskOriginX;
        readonly float _maskOriginZ;

        TerrainWaterTiles(
            byte[] data,
            int count,
            float tileSize,
            float originX,
            float originZ,
            int entryOffset,
            int maskOffset,
            int maskStride,
            int maskWidth,
            int maskHeight,
            float maskTexelSize,
            float maskOriginX,
            float maskOriginZ)
        {
            _data = data;
            _count = count;
            _entryOffset = entryOffset;
            _maskOffset = maskOffset;
            _maskStride = maskStride;
            _maskWidth = maskWidth;
            _maskHeight = maskHeight;
            _maskTexelSize = maskTexelSize;
            _maskOriginX = maskOriginX;
            _maskOriginZ = maskOriginZ;
            TileSize = tileSize;
            OriginX = originX;
            OriginZ = originZ;
        }

        public float TileSize { get; }
        public float OriginX { get; }
        public float OriginZ { get; }
        public int Count => _count;
        public bool HasMask => _maskWidth > 0 && _maskHeight > 0 && _maskStride > 0;

        public static TerrainWaterTiles Parse(byte[] data)
        {
            if (data == null || data.Length < LegacyHeaderSize)
                return null;

            if (data[0] != (byte)'W' || data[1] != (byte)'A' || data[2] != (byte)'T' || data[3] != (byte)'R')
                return null;

            var version = BitConverter.ToUInt16(data, 4);
            var headerSize = BitConverter.ToUInt16(data, 6);

            var legacy = version == LegacyVersion && headerSize == LegacyHeaderSize;
            var current = version == Version && headerSize == HeaderSize;
            if (!legacy && !current)
                return null;

            if (data.Length < headerSize)
                return null;

            var tileSize = BitConverter.ToSingle(data, 8);
            var originX = BitConverter.ToSingle(data, 12);
            var originZ = BitConverter.ToSingle(data, 16);
            var count = BitConverter.ToInt32(data, 20);
            if (tileSize <= 0f || count < 0 || data.Length < headerSize + count * EntrySize)
                return null;

            if (legacy)
                return new TerrainWaterTiles(
                    data, count, tileSize, originX, originZ, headerSize,
                    0, 0, 0, 0, 0f, 0f, 0f);

            var maskOffset = BitConverter.ToInt32(data, 24);
            var maskOriginX = BitConverter.ToSingle(data, 28);
            var maskOriginZ = BitConverter.ToSingle(data, 32);
            var maskTexelSize = BitConverter.ToSingle(data, 36);
            var maskWidth = BitConverter.ToUInt16(data, 40);
            var maskHeight = BitConverter.ToUInt16(data, 42);
            var maskStride = BitConverter.ToInt32(data, 44);

            if (maskOffset < 0 ||
                maskTexelSize <= 0f ||
                maskWidth <= 0 ||
                maskHeight <= 0 ||
                maskStride < (maskWidth + 7) / 8 ||
                (long)maskOffset + (long)maskStride * maskHeight > data.Length)
                return null;

            return new TerrainWaterTiles(
                data,
                count,
                tileSize,
                originX,
                originZ,
                headerSize,
                maskOffset,
                maskStride,
                maskWidth,
                maskHeight,
                maskTexelSize,
                maskOriginX,
                maskOriginZ);
        }

        public bool TryGet(Vector2Int coordinate, out TerrainWaterTile tile)
        {
            var low = 0;
            var high = _count - 1;

            while (low <= high)
            {
                var middle = low + ((high - low) >> 1);
                var offset = _entryOffset + middle * EntrySize;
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

        public float SampleCoverage(float worldX, float worldZ)
        {
            if (!HasMask)
                return 1f;

            var fx = (worldX - _maskOriginX) / _maskTexelSize - 0.5f;
            var fz = (worldZ - _maskOriginZ) / _maskTexelSize - 0.5f;
            var x0 = Mathf.FloorToInt(fx);
            var z0 = Mathf.FloorToInt(fz);
            var tx = fx - x0;
            var tz = fz - z0;

            var c00 = SampleMask(x0, z0);
            var c10 = SampleMask(x0 + 1, z0);
            var c01 = SampleMask(x0, z0 + 1);
            var c11 = SampleMask(x0 + 1, z0 + 1);

            return Mathf.Lerp(Mathf.Lerp(c00, c10, tx), Mathf.Lerp(c01, c11, tx), tz);
        }

        float SampleMask(int x, int z)
        {
            if (x < 0 || z < 0 || x >= _maskWidth || z >= _maskHeight)
                return 0f;

            var index = _maskOffset + z * _maskStride + (x >> 3);
            return (_data[index] & (1 << (x & 7))) != 0 ? 1f : 0f;
        }
    }
}
