using System;

namespace ChasseGalerie.Terrain
{
    public sealed class HeightChunk
    {
        readonly ushort[] _samples;
        readonly float _baseHeight;
        readonly float _step;

        public HeightChunk(int texels, float meterPerTexel, float baseHeight, float step, ushort[] samples)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (samples.Length != texels * texels)
            {
                throw new ArgumentException("Sample count does not match the texel grid.", nameof(samples));
            }

            Texels = texels;
            MeterPerTexel = meterPerTexel;
            _baseHeight = baseHeight;
            _step = step;
            _samples = samples;
        }

        public int Texels { get; }
        public float MeterPerTexel { get; }
        public float MinHeight { get { return _baseHeight; } }
        public float MaxHeight { get { return _baseHeight + _step * ushort.MaxValue; } }

        public float HeightAt(int x, int z)
        {
            var clampedX = x < 0 ? 0 : x >= Texels ? Texels - 1 : x;
            var clampedZ = z < 0 ? 0 : z >= Texels ? Texels - 1 : z;
            return _baseHeight + _step * _samples[clampedZ * Texels + clampedX];
        }

        public float SampleHeight(float localX, float localZ)
        {
            var x = Math.Clamp(localX / MeterPerTexel, 0f, Texels - 1);
            var z = Math.Clamp(localZ / MeterPerTexel, 0f, Texels - 1);

            var x0 = (int)x;
            var z0 = (int)z;
            var x1 = Math.Min(x0 + 1, Texels - 1);
            var z1 = Math.Min(z0 + 1, Texels - 1);
            var fx = x - x0;
            var fz = z - z0;

            var bottomLeft = HeightAt(x0, z0);
            var bottom = bottomLeft + (HeightAt(x1, z0) - bottomLeft) * fx;
            var topLeft = HeightAt(x0, z1);
            var top = topLeft + (HeightAt(x1, z1) - topLeft) * fx;

            return bottom + (top - bottom) * fz;
        }
    }
}
