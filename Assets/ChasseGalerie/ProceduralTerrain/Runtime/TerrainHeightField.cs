using ChasseGalerie.Terrain;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainHeightField : ITerrainHeightSource
    {
        static readonly float[] GradientsX = { 1f, -1f, 0f, 0f, 0.7071068f, -0.7071068f, 0.7071068f, -0.7071068f };
        static readonly float[] GradientsZ = { 0f, 0f, 1f, -1f, 0.7071068f, 0.7071068f, -0.7071068f, -0.7071068f };

        readonly uint _seed;
        readonly float _frequency;
        readonly float _amplitude;
        readonly float _baseHeight;
        readonly int _octaves;
        readonly float _lacunarity;
        readonly float _persistence;
        readonly float _ridgeStrength;
        readonly float _warpStrength;

        public TerrainHeightField(
            int seed,
            float frequency,
            float amplitude,
            float baseHeight,
            int octaves,
            float lacunarity,
            float persistence,
            float ridgeStrength,
            float warpStrength)
        {
            _seed = (uint)seed;
            _frequency = Mathf.Max(0.0001f, frequency);
            _amplitude = Mathf.Max(0f, amplitude);
            _baseHeight = baseHeight;
            _octaves = Mathf.Clamp(octaves, 1, 8);
            _lacunarity = Mathf.Max(1.01f, lacunarity);
            _persistence = Mathf.Clamp(persistence, 0.05f, 0.95f);
            _ridgeStrength = Mathf.Clamp01(ridgeStrength);
            _warpStrength = Mathf.Max(0f, warpStrength);
        }

        public float BaseHeight => _baseHeight;
        public float Amplitude => _amplitude;
        public float MinHeight => _baseHeight - _amplitude;
        public float MaxHeight => _baseHeight + _amplitude;

        public float SampleHeight(float worldX, float worldZ)
        {
            var x = worldX * _frequency;
            var z = worldZ * _frequency;

            var warpX = GradientNoise(x * 0.55f + 19.17f, z * 0.55f - 7.31f, _seed ^ 0x85EBCA6Bu);
            var warpZ = GradientNoise(x * 0.55f - 41.73f, z * 0.55f + 13.89f, _seed ^ 0xC2B2AE35u);

            x += warpX * _warpStrength;
            z += warpZ * _warpStrength;

            var fbm = Fbm(x, z, _octaves, _seed);
            var ridge = 1f - Mathf.Abs(Fbm(x * 0.72f + 5.3f, z * 0.72f - 9.1f, 3, _seed ^ 0x27D4EB2Fu));
            var ridgeCentered = ridge * 2f - 1f;

            var shape = fbm * (1f - _ridgeStrength * 0.45f) + ridgeCentered * _ridgeStrength;
            shape = Mathf.Clamp(shape, -1f, 1f);

            return _baseHeight + shape * _amplitude;
        }

        float Fbm(float x, float z, int octaves, uint seed)
        {
            var sum = 0f;
            var normalization = 0f;
            var amplitude = 1f;
            var frequency = 1f;

            for (var i = 0; i < octaves; i++)
            {
                sum += GradientNoise(x * frequency, z * frequency, seed + (uint)i * 0x9E3779B9u) * amplitude;
                normalization += amplitude;
                amplitude *= _persistence;
                frequency *= _lacunarity;
            }

            return normalization > 0f ? sum / normalization : 0f;
        }

        static float GradientNoise(float x, float z, uint seed)
        {
            var x0 = Mathf.FloorToInt(x);
            var z0 = Mathf.FloorToInt(z);
            var fx = x - x0;
            var fz = z - z0;

            var u = Fade(fx);
            var v = Fade(fz);

            var n00 = DotGradient(x0, z0, fx, fz, seed);
            var n10 = DotGradient(x0 + 1, z0, fx - 1f, fz, seed);
            var n01 = DotGradient(x0, z0 + 1, fx, fz - 1f, seed);
            var n11 = DotGradient(x0 + 1, z0 + 1, fx - 1f, fz - 1f, seed);

            var nx0 = Mathf.Lerp(n00, n10, u);
            var nx1 = Mathf.Lerp(n01, n11, u);
            return Mathf.Lerp(nx0, nx1, v);
        }

        static float DotGradient(int x, int z, float dx, float dz, uint seed)
        {
            var hash = DeterministicRandom.Hash(x, z, seed);
            var index = (int)(hash & 7u);
            return GradientsX[index] * dx + GradientsZ[index] * dz;
        }

        static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }
    }
}
