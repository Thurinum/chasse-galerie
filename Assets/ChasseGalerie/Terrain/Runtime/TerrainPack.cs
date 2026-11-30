using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChasseGalerie.Terrain
{
    [CreateAssetMenu(menuName = "Chasse Galerie/Terrain/Terrain Pack", fileName = "Terrain Pack")]
    public sealed class TerrainPack : TerrainHeightSourceAsset
    {
        [Tooltip("Pack asset produced by the heightmap baker.")]
        [SerializeField] TextAsset pack;

        [Tooltip("Game position of the pack's south-west corner, in metres.")]
        [SerializeField] Vector2 worldOrigin;

        [Tooltip("Vertical shift applied to every sample, in metres.")]
        [SerializeField] float elevationOffset;

        [Tooltip("Height returned where the pack has no chunk.")]
        [SerializeField] float fallbackHeight;

        [Min(1)]
        [SerializeField] int residentChunks = 48;

        readonly Dictionary<TerrainChunkKey, HeightChunk> _resident = new Dictionary<TerrainChunkKey, HeightChunk>();
        readonly Queue<TerrainChunkKey> _loadOrder = new Queue<TerrainChunkKey>();

        TerrainPackReader _reader;
        MemoryStream _stream;
        float _minHeight;
        float _maxHeight;

        public override float MinHeight { get { return _minHeight + elevationOffset; } }
        public override float MaxHeight { get { return _maxHeight + elevationOffset; } }

        public bool IsLoaded { get { return _reader != null; } }
        public int ChunkCount { get { return _reader != null ? _reader.ChunkCount : 0; } }
        public int ResidentChunkCount { get { return _resident.Count; } }
        public Vector2 WorldOrigin { get { return worldOrigin; } }
        public int ChunkSizeMetres { get { return _reader != null ? _reader.ChunkSizeMetres : 0; } }

        public float Coverage
        {
            get
            {
                if (_reader == null) return 0f;
                var total = _reader.ChunksX * _reader.ChunksZ;
                return total <= 0 ? 0f : (float)_reader.ChunkCount / total;
            }
        }

        public Vector2 WorldSizeMetres
        {
            get
            {
                if (_reader == null) return Vector2.zero;
                return new Vector2(_reader.ChunksX * _reader.ChunkSizeMetres, _reader.ChunksZ * _reader.ChunkSizeMetres);
            }
        }

        public void EnsureLoaded()
        {
            EnsureOpen();
        }

        public bool HasChunkAt(float worldX, float worldZ)
        {
            if (!EnsureOpen()) return false;

            var localX = worldX - worldOrigin.x;
            var localZ = worldZ - worldOrigin.y;
            if (localX < 0f || localZ < 0f) return false;

            var chunkX = (int)(localX / _reader.ChunkSizeMetres);
            var chunkZ = (int)(localZ / _reader.ChunkSizeMetres);
            return _reader.TryGetInfo(new TerrainChunkKey(chunkX, chunkZ, 0), out _);
        }

        public override float SampleHeight(float worldX, float worldZ)
        {
            if (!EnsureOpen()) return elevationOffset + fallbackHeight;

            var localX = worldX - worldOrigin.x;
            var localZ = worldZ - worldOrigin.y;
            var spanX = _reader.ChunksX * _reader.ChunkSizeMetres;
            var spanZ = _reader.ChunksZ * _reader.ChunkSizeMetres;

            if (localX < 0f || localZ < 0f || localX > spanX || localZ > spanZ) return elevationOffset + fallbackHeight;

            var chunkX = Mathf.Min((int)(localX / _reader.ChunkSizeMetres), _reader.ChunksX - 1);
            var chunkZ = Mathf.Min((int)(localZ / _reader.ChunkSizeMetres), _reader.ChunksZ - 1);
            var chunk = GetChunk(chunkX, chunkZ);
            if (chunk == null) return elevationOffset + fallbackHeight;

            var chunkOriginX = chunkX * _reader.ChunkSizeMetres;
            var chunkOriginZ = chunkZ * _reader.ChunkSizeMetres;
            var height = chunk.SampleHeight(localX - chunkOriginX, localZ - chunkOriginZ);

            return height + elevationOffset;
        }

        HeightChunk GetChunk(int chunkX, int chunkZ)
        {
            var key = new TerrainChunkKey(chunkX, chunkZ, 0);
            if (_resident.TryGetValue(key, out var cached)) return cached;

            if (!_reader.TryGetInfo(key, out var info)) return null;

            var payload = _reader.ReadPayload(info);
            var chunk = TerrainChunkCodec.Decode(payload, _reader.TexelsPerChunk, _reader.MeterPerTexel);

            _resident[key] = chunk;
            _loadOrder.Enqueue(key);

            while (_resident.Count > residentChunks) _resident.Remove(_loadOrder.Dequeue());

            return chunk;
        }

        bool EnsureOpen()
        {
            if (_reader != null) return true;
            if (pack == null) return false;

            _stream = new MemoryStream(pack.bytes, false);
            _reader = TerrainPackReader.Open(_stream);
            _minHeight = _reader.MinHeight;
            _maxHeight = _reader.MaxHeight;
            return true;
        }

        void OnDisable()
        {
            _reader?.Dispose();
            _reader = null;
            _stream?.Dispose();
            _stream = null;
            _resident.Clear();
            _loadOrder.Clear();
        }

        void OnValidate()
        {
            OnDisable();
        }
    }
}
