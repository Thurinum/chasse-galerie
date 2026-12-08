using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public struct TerrainForestSample
    {
        public float Density;
        public float Height;
        public TerrainTreeSpecies Species0;
        public TerrainTreeSpecies Species1;
        public TerrainTreeSpecies Species2;
        public TerrainTreeSpecies Species3;
        public float Weight0;
        public float Weight1;
        public float Weight2;
        public float Weight3;

        public TerrainTreeSpecies PickSpecies(float roll)
        {
            var total = Weight0 + Weight1 + Weight2 + Weight3;
            if (total <= 0.0001f)
                return TerrainTreeSpecies.None;

            var value = Mathf.Clamp01(roll) * total;
            if (value <= Weight0)
                return Species0;
            value -= Weight0;
            if (value <= Weight1)
                return Species1;
            value -= Weight1;
            if (value <= Weight2)
                return Species2;
            return Species3;
        }

        public bool HasSpecies
        {
            get { return Species0 != TerrainTreeSpecies.None; }
        }
    }

    [CreateAssetMenu(menuName = "Chasse Galerie/Terrain/Forest Pack", fileName = "Forest Pack")]
    public sealed class TerrainForestPack : ScriptableObject
    {
        const int HeaderSize = 40;
        const int CellSize = 10;

        [Tooltip("Binary forest grid produced by the ecoforest baker.")]
        [SerializeField] TextAsset pack;

        byte[] _bytes;
        int _cellOffset;
        int _width;
        int _height;
        float _cellSize;
        float _originX;
        float _originZ;
        bool _loaded;
        bool _loadFailed;

        public bool IsLoaded => _loaded;
        public int Width => _width;
        public int Height => _height;
        public float CellSizeMetres => _cellSize;
        public Vector2 Origin => new Vector2(_originX, _originZ);

        public bool Sample(float x, float z, out TerrainForestSample sample)
        {
            sample = default;
            if (!EnsureLoaded())
                return false;

            var localX = x - _originX;
            var localZ = z - _originZ;
            var cellX = Mathf.FloorToInt(localX / _cellSize);
            var cellZ = Mathf.FloorToInt(localZ / _cellSize);

            if (cellX < 0 || cellZ < 0 || cellX >= _width || cellZ >= _height)
                return false;

            var index = _cellOffset + (cellZ * _width + cellX) * CellSize;
            var density = _bytes[index + 8];
            if (density == 0)
                return false;

            sample.Density = density / 255f;
            sample.Height = _bytes[index + 9];
            sample.Species0 = (TerrainTreeSpecies)_bytes[index];
            sample.Species1 = (TerrainTreeSpecies)_bytes[index + 1];
            sample.Species2 = (TerrainTreeSpecies)_bytes[index + 2];
            sample.Species3 = (TerrainTreeSpecies)_bytes[index + 3];
            sample.Weight0 = _bytes[index + 4];
            sample.Weight1 = _bytes[index + 5];
            sample.Weight2 = _bytes[index + 6];
            sample.Weight3 = _bytes[index + 7];
            return sample.HasSpecies;
        }

        public bool HasData(float x, float z)
        {
            return Sample(x, z, out _);
        }

        bool EnsureLoaded()
        {
            if (_loaded)
                return true;
            if (_loadFailed)
                return false;

            var bytes = pack != null ? pack.bytes : null;
            if (bytes == null || bytes.Length < HeaderSize)
            {
                _loadFailed = true;
                return false;
            }

            if (bytes[0] != 'C' || bytes[1] != 'G' || bytes[2] != 'F' || bytes[3] != 'O' ||
                bytes[4] != 'R' || bytes[5] != 'E' || bytes[6] != 'S' || bytes[7] != 'T')
            {
                _loadFailed = true;
                return false;
            }

            _cellSize = System.BitConverter.ToSingle(bytes, 12);
            _originX = System.BitConverter.ToSingle(bytes, 16);
            _originZ = System.BitConverter.ToSingle(bytes, 20);
            _width = System.BitConverter.ToInt32(bytes, 24);
            _height = System.BitConverter.ToInt32(bytes, 28);
            var speciesCount = System.BitConverter.ToInt32(bytes, 32);

            if (_width <= 0 || _height <= 0 || _cellSize <= 0f)
            {
                _loadFailed = true;
                return false;
            }

            _cellOffset = HeaderSize + speciesCount;
            var required = _cellOffset + _width * _height * CellSize;
            if (bytes.Length < required)
            {
                _loadFailed = true;
                return false;
            }

            _bytes = bytes;
            _loaded = true;
            return true;
        }

        void OnDisable()
        {
            _bytes = null;
            _cellOffset = 0;
            _loaded = false;
            _loadFailed = false;
        }
    }
}
