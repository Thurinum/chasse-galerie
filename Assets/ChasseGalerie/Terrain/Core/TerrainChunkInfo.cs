using System;

namespace ChasseGalerie.Terrain
{
    [Flags]
    public enum TerrainChunkFlags
    {
        None = 0,
        Water = 1
    }

    public readonly struct TerrainChunkInfo
    {
        public TerrainChunkInfo(
            TerrainChunkKey key,
            TerrainChunkFlags flags,
            float minHeight,
            float maxHeight,
            int payloadOffset,
            int payloadLength,
            int uncompressedLength)
        {
            Key = key;
            Flags = flags;
            MinHeight = minHeight;
            MaxHeight = maxHeight;
            PayloadOffset = payloadOffset;
            PayloadLength = payloadLength;
            UncompressedLength = uncompressedLength;
        }

        public TerrainChunkKey Key { get; }
        public TerrainChunkFlags Flags { get; }
        public float MinHeight { get; }
        public float MaxHeight { get; }
        public int PayloadOffset { get; }
        public int PayloadLength { get; }
        public int UncompressedLength { get; }

        public bool HasWater
        {
            get { return (Flags & TerrainChunkFlags.Water) != 0; }
        }
    }
}
