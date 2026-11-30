using ChasseGalerie.Terrain;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainHeightMap
    {
        public const int Padding = 1;

        float[] _samples;
        int _segments;
        int _width;
        float _tileSize;
        Texture2D _texture;

        public int Segments => _segments;
        public float TileSize => _tileSize;
        public float MinHeight { get; private set; }
        public float MaxHeight { get; private set; }
        public Texture2D Texture => _texture;

        public static TerrainHeightMap Build(ITerrainHeightSource field, Vector2Int coordinate, float tileSize, int segments)
        {
            segments = Mathf.Clamp(segments, 8, 256);
            var map = new TerrainHeightMap();
            map._segments = segments;
            map._tileSize = tileSize;
            map._width = segments + Padding * 2 + 1;
            map._samples = new float[map._width * map._width];

            var originX = coordinate.x * tileSize;
            var originZ = coordinate.y * tileSize;
            var step = tileSize / segments;
            var min = float.PositiveInfinity;
            var max = float.NegativeInfinity;

            for (var z = -Padding; z <= segments + Padding; z++)
            {
                var worldZ = originZ + z * step;
                for (var x = -Padding; x <= segments + Padding; x++)
                {
                    var worldX = originX + x * step;
                    var height = field.SampleHeight(worldX, worldZ);
                    map._samples[map.Index(x + Padding, z + Padding)] = height;

                    if (x >= 0 && x <= segments && z >= 0 && z <= segments)
                    {
                        min = Mathf.Min(min, height);
                        max = Mathf.Max(max, height);
                    }
                }
            }

            map.MinHeight = min;
            map.MaxHeight = max;
            map.UploadTexture();
            return map;
        }

        void UploadTexture()
        {
            _texture = new Texture2D(_width, _width, TextureFormat.RFloat, false, true)
            {
                name = "Terrain Height Map",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            _texture.SetPixelData(_samples, 0);
            _texture.Apply(false, true);
        }

        int Index(int x, int z)
        {
            return z * _width + x;
        }

        float SamplePadded(float x, float z)
        {
            x = Mathf.Clamp(x, 0f, _width - 1.001f);
            z = Mathf.Clamp(z, 0f, _width - 1.001f);

            var x0 = Mathf.FloorToInt(x);
            var z0 = Mathf.FloorToInt(z);
            var x1 = Mathf.Min(x0 + 1, _width - 1);
            var z1 = Mathf.Min(z0 + 1, _width - 1);
            var fx = x - x0;
            var fz = z - z0;

            var h00 = _samples[Index(x0, z0)];
            var h10 = _samples[Index(x1, z0)];
            var h01 = _samples[Index(x0, z1)];
            var h11 = _samples[Index(x1, z1)];

            return Mathf.Lerp(Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fz);
        }

        public float SampleLocalHeight(float localX, float localZ)
        {
            var px = Mathf.Clamp(localX / _tileSize, 0f, 1f) * _segments + Padding;
            var pz = Mathf.Clamp(localZ / _tileSize, 0f, 1f) * _segments + Padding;
            return SamplePadded(px, pz);
        }

        public Vector3 SampleLocalNormal(float localX, float localZ)
        {
            var px = Mathf.Clamp(localX / _tileSize, 0f, 1f) * _segments + Padding;
            var pz = Mathf.Clamp(localZ / _tileSize, 0f, 1f) * _segments + Padding;
            var step = _tileSize / _segments;

            var left = SamplePadded(px - 1f, pz);
            var right = SamplePadded(px + 1f, pz);
            var down = SamplePadded(px, pz - 1f);
            var up = SamplePadded(px, pz + 1f);

            return new Vector3(left - right, step * 2f, down - up).normalized;
        }

        public Bounds GetLocalBounds(float skirtDepth)
        {
            return new Bounds(
                new Vector3(_tileSize * 0.5f, (MinHeight + MaxHeight) * 0.5f, _tileSize * 0.5f),
                new Vector3(_tileSize, MaxHeight - MinHeight + skirtDepth * 2f, _tileSize));
        }

        public void Dispose()
        {
            if (_texture == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(_texture);
            else
                Object.DestroyImmediate(_texture);

            _texture = null;
            _samples = null;
        }
    }
}
