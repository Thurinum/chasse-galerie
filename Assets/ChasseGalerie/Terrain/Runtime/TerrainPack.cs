using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChasseGalerie.Terrain
{
    [CreateAssetMenu(menuName = "Chasse Galerie/Terrain/Terrain Pack", fileName = "Terrain Pack")]
    public sealed class TerrainPack : TerrainHeightSourceAsset
    {
        [Tooltip("Pack asset produced by the geotiff importer.")]
        [SerializeField] TextAsset pack;

        [Tooltip("Per-tile water levels baked from the LiDAR DTM.")]
        [SerializeField] TextAsset waterTileData;

        [Tooltip("Offset of the pack origin inside the terrain root frame, in metres.")]
        [SerializeField] Vector2 origin;

        [Tooltip("Vertical shift applied to every sample, in metres.")]
        [SerializeField] float elevationOffset;

        [Tooltip("Height returned where the pack has no chunk.")]
        [SerializeField] float fallbackHeight;

        [Tooltip("Metres over which terrain blends to the fallback height at the pack border.")]
        [Min(0f)]
        [SerializeField] float borderFalloff = 512f;

        [Min(1)]
        [SerializeField] int residentChunks = 48;

        readonly Dictionary<TerrainChunkKey, HeightChunk> _resident = new Dictionary<TerrainChunkKey, HeightChunk>();
        readonly Queue<TerrainChunkKey> _loadOrder = new Queue<TerrainChunkKey>();

        TerrainPackReader _reader;
        MemoryStream _stream;
        TerrainWaterTiles _waterTiles;
        bool _waterTilesLoaded;
        float _minHeight;
        float _maxHeight;

        public override float MinHeight { get { return _minHeight + elevationOffset; } }
        public override float MaxHeight { get { return _maxHeight + elevationOffset; } }

        public bool IsLoaded { get { return _reader != null; } }
        public int ChunkCount { get { return _reader != null ? _reader.ChunkCount : 0; } }
        public int ChunkSizeMetres { get { return _reader != null ? _reader.ChunkSizeMetres : 0; } }
        public int ResidentChunkCount { get { return _resident.Count; } }

        public Vector2 Origin { get { return origin; } }
        public double OriginEast { get { return EnsureOpen() ? _reader.OriginEast : 0.0; } }
        public double OriginNorth { get { return EnsureOpen() ? _reader.OriginNorth : 0.0; } }
        public Vector2Int ChunkCounts { get { return _reader == null ? Vector2Int.zero : new Vector2Int(_reader.ChunksX, _reader.ChunksZ); } }
        public Vector2 SizeMetres { get { return new Vector2(ChunkCounts.x, ChunkCounts.y) * ChunkSizeMetres; } }

        public float Coverage
        {
            get
            {
                if (_reader == null) return 0f;
                var total = _reader.ChunksX * _reader.ChunksZ;
                return total <= 0 ? 0f : (float)_reader.ChunkCount / total;
            }
        }

        public TerrainWaterTiles WaterTiles
        {
            get
            {
                if (_waterTilesLoaded)
                    return _waterTiles;

                _waterTilesLoaded = true;
                if (waterTileData != null)
                    _waterTiles = TerrainWaterTiles.Parse(waterTileData.bytes);
                return _waterTiles;
            }
        }

        public void EnsureLoaded()
        {
            EnsureOpen();
        }

        public bool HasChunk(TerrainChunkKey key)
        {
            return EnsureOpen() && _reader.TryGetInfo(key, out _);
        }

        public bool HasChunkAt(float x, float z)
        {
            return HasChunk(TerrainChunkKey.At(x - origin.x, z - origin.y, ChunkSizeMetres));
        }

        public override bool HasData(float x, float z)
        {
            return HasChunkAt(x, z);
        }

        public override float SampleHeight(float x, float z)
        {
            if (!EnsureOpen()) return elevationOffset + fallbackHeight;

            var localX = x - origin.x;
            var localZ = z - origin.y;
            var spanX = _reader.ChunksX * _reader.ChunkSizeMetres;
            var spanZ = _reader.ChunksZ * _reader.ChunkSizeMetres;

            if (localX < 0f || localZ < 0f || localX > spanX || localZ > spanZ) return elevationOffset + fallbackHeight;

            var texelX = localX / _reader.MeterPerTexel;
            var texelZ = localZ / _reader.MeterPerTexel;
            var x0 = Mathf.FloorToInt(texelX);
            var z0 = Mathf.FloorToInt(texelZ);
            var fx = texelX - x0;
            var fz = texelZ - z0;

            var h00 = SampleGlobalTexel(x0, z0);
            var h10 = SampleGlobalTexel(x0 + 1, z0);
            var h01 = SampleGlobalTexel(x0, z0 + 1);
            var h11 = SampleGlobalTexel(x0 + 1, z0 + 1);

            var height = Mathf.Lerp(
                Mathf.Lerp(h00, h10, fx),
                Mathf.Lerp(h01, h11, fx),
                fz);

            if (borderFalloff > 0f)
            {
                var edge = Mathf.Min(
                    Mathf.Min(localX, localZ),
                    Mathf.Min(spanX - localX, spanZ - localZ));

                if (edge < borderFalloff)
                {
                    var blend = Mathf.SmoothStep(0f, 1f, edge / borderFalloff);
                    height = Mathf.Lerp(fallbackHeight, height, blend);
                }
            }

            return height + elevationOffset;
        }

        float SampleGlobalTexel(int texelX, int texelZ)
        {
            if (texelX < 0 || texelZ < 0)
                return fallbackHeight;

            var chunkX = texelX / _reader.TexelsPerChunk;
            var chunkZ = texelZ / _reader.TexelsPerChunk;
            if (chunkX >= _reader.ChunksX || chunkZ >= _reader.ChunksZ)
                return fallbackHeight;

            var chunk = GetChunk(chunkX, chunkZ);
            if (chunk == null)
                return fallbackHeight;

            return chunk.HeightAt(
                texelX - chunkX * _reader.TexelsPerChunk,
                texelZ - chunkZ * _reader.TexelsPerChunk);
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
            _waterTiles = null;
            _waterTilesLoaded = false;
        }

        void OnValidate()
        {
            OnDisable();
        }
    }
}
