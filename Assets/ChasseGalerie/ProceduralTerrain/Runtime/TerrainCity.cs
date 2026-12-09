using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

namespace ChasseGalerie.ProceduralTerrain
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SplineContainer))]
    public sealed class TerrainCity : MonoBehaviour
    {
        public const int PolygonSamples = 512;

        [Tooltip("Street grid pitch in metres; one north-south and one east-west street per block.")]
        [Min(64f)] [SerializeField] float blockSize = 220f;
        [Tooltip("Distance between house plots along a street, in metres.")]
        [Min(4f)] [SerializeField] float houseSpacing = 14f;
        [Range(0f, 1f)] [SerializeField] float houseSkipChance = 0.18f;
        [Range(0f, 1f)] [SerializeField] float landmarkChance = 0.03f;
        [Tooltip("How far streets stop short of a block edge, in metres.")]
        [Min(0f)] [SerializeField] float blockInset = 10f;
        [Range(0.02f, 0.6f)] [SerializeField] float maxReliefRatio = 0.28f;
        [SerializeField] int seed = 1973;
        [Tooltip("Real world centre of the city; the inspector button moves this object there.")]
        [SerializeField] double latitude;
        [SerializeField] double longitude;

        [System.NonSerialized] readonly List<TerrainVillageRegion> _regions = new List<TerrainVillageRegion>();
        [System.NonSerialized] Vector2 _boundsMin;
        [System.NonSerialized] Vector2 _boundsMax;
        [System.NonSerialized] bool _prepared;

        public float BlockSize => Mathf.Max(64f, blockSize);
        public float HouseSpacing => Mathf.Max(4f, houseSpacing);
        public float HouseSkipChance => Mathf.Clamp01(houseSkipChance);
        public float LandmarkChance => Mathf.Clamp01(landmarkChance);
        public float BlockInset => Mathf.Max(0f, blockInset);
        public float MaxReliefRatio => Mathf.Clamp(maxReliefRatio, 0.02f, 0.6f);
        public int Seed => seed;
        public double Latitude => latitude;
        public double Longitude => longitude;
        public bool IsPrepared => _prepared;
        public Vector2 BoundsMin => _boundsMin;
        public Vector2 BoundsMax => _boundsMax;
        public IReadOnlyList<TerrainVillageRegion> Regions => _regions;

        public void SetGeographic(double newLatitude, double newLongitude)
        {
            latitude = newLatitude;
            longitude = newLongitude;
        }

        public void SetLayout(float newBlockSize, float newHouseSpacing, int newSeed)
        {
            blockSize = Mathf.Max(64f, newBlockSize);
            houseSpacing = Mathf.Max(4f, newHouseSpacing);
            seed = newSeed;
        }

        public void Prepare(Transform terrainRoot, float roadHalfWidth)
        {
            _regions.Clear();

            var container = GetComponent<SplineContainer>();
            if (container != null)
            {
                var splines = container.Splines;
                for (var i = 0; i < splines.Count; i++)
                {
                    var spline = splines[i];
                    if (spline == null || spline.Count < 3)
                        continue;

                    var polygon = new Vector2[PolygonSamples];
                    for (var s = 0; s < PolygonSamples; s++)
                    {
                        spline.Evaluate(s / (float)PolygonSamples, out var position, out _, out _);
                        var world = transform.TransformPoint(new Vector3(position.x, 0f, position.z));
                        var local = terrainRoot != null ? terrainRoot.InverseTransformPoint(world) : world;
                        polygon[s] = new Vector2(local.x, local.z);
                    }

                    var region = new TerrainVillageRegion
                    {
                        Name = name,
                        Polygon = polygon,
                        BlockSize = BlockSize,
                        HouseSpacing = HouseSpacing,
                        HouseSkipChance = HouseSkipChance,
                        LandmarkChance = LandmarkChance,
                        BlockInset = BlockInset,
                        MaxReliefRatio = MaxReliefRatio,
                        RoadHalfWidth = Mathf.Max(0.5f, roadHalfWidth),
                        Seed = seed + i * 7919
                    };
                    region.RebuildBounds();
                    _regions.Add(region);
                }
            }

            if (_regions.Count == 0)
            {
                _boundsMin = Vector2.zero;
                _boundsMax = Vector2.zero;
            }
            else
            {
                var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (var i = 0; i < _regions.Count; i++)
                {
                    min = Vector2.Min(min, _regions[i].Min);
                    max = Vector2.Max(max, _regions[i].Max);
                }

                _boundsMin = min;
                _boundsMax = max;
            }

            _prepared = true;
        }

        public bool ContainsPoint(Vector2 local)
        {
            if (!_prepared)
                return false;

            for (var i = 0; i < _regions.Count; i++)
            {
                if (_regions[i].Contains(local))
                    return true;
            }

            return false;
        }

        public bool OverlapsRect(Vector2 min, Vector2 max)
        {
            if (!_prepared || _regions.Count == 0)
                return false;

            return _boundsMin.x <= max.x && _boundsMax.x >= min.x &&
                   _boundsMin.y <= max.y && _boundsMax.y >= min.y;
        }
    }
}
