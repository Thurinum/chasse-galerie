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

        public float HeightAt(int x, int z)
        {
            var clampedX = x < 0 ? 0 : x >= Texels ? Texels - 1 : x;
            var clampedZ = z < 0 ? 0 : z >= Texels ? Texels - 1 : z;
            return _baseHeight + _step * _samples[clampedZ * Texels + clampedX];
        }
    }
}
