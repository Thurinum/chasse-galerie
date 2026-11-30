using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ChasseGalerie.Terrain
{
    public sealed class TerrainPackDescription
    {
        public TerrainPackDescription(int chunkSizeMetres, int texelsPerChunk, float meterPerTexel, int chunksX, int chunksZ, double originEast, double originNorth)
        {
            ChunkSizeMetres = chunkSizeMetres;
            TexelsPerChunk = texelsPerChunk;
            MeterPerTexel = meterPerTexel;
            ChunksX = chunksX;
            ChunksZ = chunksZ;
            OriginEast = originEast;
            OriginNorth = originNorth;
        }

        public int ChunkSizeMetres { get; }
        public int TexelsPerChunk { get; }
        public float MeterPerTexel { get; }
        public int ChunksX { get; }
        public int ChunksZ { get; }
        public double OriginEast { get; }
        public double OriginNorth { get; }
    }

    public sealed class TerrainPackWriter : IDisposable
    {
        readonly Stream _stream;
        readonly BinaryWriter _writer;
        readonly TerrainPackDescription _description;
        readonly List<TerrainChunkInfo> _directory = new List<TerrainChunkInfo>();
        bool _completed;

        public TerrainPackWriter(Stream stream, TerrainPackDescription description)
        {
            _stream = stream ?? throw new ArgumentNullException(nameof(stream));
            _description = description ?? throw new ArgumentNullException(nameof(description));
            _writer = new BinaryWriter(stream, Encoding.UTF8, true);
            _writer.Write(new byte[TerrainPackReader.HeaderSize]);
        }

        public void AddChunk(TerrainChunkKey key, float minHeight, float maxHeight, TerrainChunkFlags flags, byte[] payload)
        {
            if (_completed) throw new InvalidOperationException("The pack is already completed.");
            if (payload == null) throw new ArgumentNullException(nameof(payload));

            var compressed = Compress(payload);
            var store = compressed.Length < payload.Length ? compressed : payload;
            var offset = (int)_stream.Position;
            if ((uint)offset > 0xFFFFFFFE) throw new System.InvalidOperationException("Terrain pack exceeds 4 GB.");

            _writer.Write(store);
            _directory.Add(new TerrainChunkInfo(key, flags, minHeight, maxHeight, offset, store.Length, payload.Length));
        }

        public void Complete()
        {
            if (_completed) throw new InvalidOperationException("The pack is already completed.");

            var directoryOffset = (int)_stream.Position;
            foreach (var entry in _directory)
            {
                _writer.Write((ushort)entry.Key.X);
                _writer.Write((ushort)entry.Key.Z);
                _writer.Write((ushort)entry.Key.Level);
                _writer.Write((ushort)entry.Flags);
                _writer.Write(entry.MinHeight);
                _writer.Write(entry.MaxHeight);
                _writer.Write((uint)entry.PayloadOffset);
                _writer.Write((uint)entry.PayloadLength);
                _writer.Write((uint)entry.UncompressedLength);
                _writer.Write(0u);
            }

            _stream.Position = 0;
            _writer.Write(Encoding.ASCII.GetBytes(TerrainPackReader.Magic));
            _writer.Write((ushort)TerrainPackReader.Version);
            _writer.Write((ushort)0);
            _writer.Write((uint)_description.ChunkSizeMetres);
            _writer.Write((uint)_description.TexelsPerChunk);
            _writer.Write(_description.MeterPerTexel);
            _writer.Write((ushort)_description.ChunksX);
            _writer.Write((ushort)_description.ChunksZ);
            _writer.Write(_description.OriginEast);
            _writer.Write(_description.OriginNorth);
            _writer.Write((uint)directoryOffset);
            _writer.Write((uint)_directory.Count);
            _writer.Write((uint)TerrainPackReader.HeaderSize);
            _writer.Write(0u);
            _writer.Flush();

            _stream.Position = directoryOffset;
            _completed = true;
        }

        static byte[] Compress(byte[] payload)
        {
            using (var output = new MemoryStream())
            {
                using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, true))
                {
                    deflate.Write(payload, 0, payload.Length);
                }

                return output.ToArray();
            }
        }

        public void Dispose()
        {
            _writer.Dispose();
        }
    }
}
