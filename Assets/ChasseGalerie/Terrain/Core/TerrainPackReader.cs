using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ChasseGalerie.Terrain
{
    public sealed class TerrainPackReader : IDisposable
    {
        public const int HeaderSize = 64;
        public const int DirectoryEntrySize = 32;
        public const int Version = 1;
        public const string Magic = "TPAK";

        readonly Stream _stream;
        readonly BinaryReader _reader;
        readonly Dictionary<TerrainChunkKey, TerrainChunkInfo> _index;

        TerrainPackReader(Stream stream, BinaryReader reader, Dictionary<TerrainChunkKey, TerrainChunkInfo> index)
        {
            _stream = stream;
            _reader = reader;
            _index = index;
        }

        public int ChunkSizeMetres { get; private set; }
        public int TexelsPerChunk { get; private set; }
        public float MeterPerTexel { get; private set; }
        public int ChunksX { get; private set; }
        public int ChunksZ { get; private set; }
        public double OriginEast { get; private set; }
        public double OriginNorth { get; private set; }
        public float MinHeight { get; private set; }
        public float MaxHeight { get; private set; }
        public int ChunkCount { get { return _index.Count; } }

        public static TerrainPackReader Open(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (!stream.CanSeek) throw new ArgumentException("Pack stream must be seekable.", nameof(stream));

            var reader = new BinaryReader(stream, Encoding.UTF8, true);
            var magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (magic != Magic) throw new InvalidDataException("Not a terrain pack.");

            var version = reader.ReadUInt16();
            if (version != Version) throw new InvalidDataException("Unsupported pack version " + version + ".");

            reader.ReadUInt16();
            var chunkSize = (int)reader.ReadUInt32();
            var texels = (int)reader.ReadUInt32();
            var meterPerTexel = reader.ReadSingle();
            var chunksX = reader.ReadUInt16();
            var chunksZ = reader.ReadUInt16();
            var originEast = reader.ReadDouble();
            var originNorth = reader.ReadDouble();
            var directoryOffset = reader.ReadUInt32();
            var chunkCount = reader.ReadUInt32();
            reader.ReadUInt32();
            reader.ReadUInt32();

            stream.Position = directoryOffset;
            var index = new Dictionary<TerrainChunkKey, TerrainChunkInfo>((int)chunkCount);
            var min = float.PositiveInfinity;
            var max = float.NegativeInfinity;

            for (var i = 0; i < chunkCount; i++)
            {
                var x = reader.ReadUInt16();
                var z = reader.ReadUInt16();
                var level = reader.ReadUInt16();
                var flags = (TerrainChunkFlags)reader.ReadUInt16();
                var entryMin = reader.ReadSingle();
                var entryMax = reader.ReadSingle();
                var payloadOffset = (int)reader.ReadUInt32();
                var payloadLength = (int)reader.ReadUInt32();
                var uncompressed = (int)reader.ReadUInt32();
                reader.ReadUInt32();

                var info = new TerrainChunkInfo(
                    new TerrainChunkKey(x, z, level),
                    flags,
                    entryMin,
                    entryMax,
                    payloadOffset,
                    payloadLength,
                    uncompressed);

                index[info.Key] = info;
                if (entryMin < min) min = entryMin;
                if (entryMax > max) max = entryMax;
            }

            return new TerrainPackReader(stream, reader, index)
            {
                ChunkSizeMetres = chunkSize,
                TexelsPerChunk = texels,
                MeterPerTexel = meterPerTexel,
                ChunksX = chunksX,
                ChunksZ = chunksZ,
                OriginEast = originEast,
                OriginNorth = originNorth,
                MinHeight = min,
                MaxHeight = max
            };
        }

        public bool TryGetInfo(TerrainChunkKey key, out TerrainChunkInfo info)
        {
            return _index.TryGetValue(key, out info);
        }

        public byte[] ReadPayload(TerrainChunkInfo info)
        {
            _stream.Position = info.PayloadOffset;
            var compressed = _reader.ReadBytes(info.PayloadLength);
            if (compressed.Length != info.PayloadLength)
            {
                throw new InvalidDataException("Chunk payload is truncated.");
            }

            if (info.PayloadLength == info.UncompressedLength)
            {
                return compressed;
            }

            using (var input = new MemoryStream(compressed))
            using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream(info.UncompressedLength))
            {
                deflate.CopyTo(output);
                return output.ToArray();
            }
        }

        public void Dispose()
        {
            _reader.Dispose();
        }
    }
}
