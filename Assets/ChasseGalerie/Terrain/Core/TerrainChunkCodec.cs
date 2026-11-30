using System;

namespace ChasseGalerie.Terrain
{
    public static class TerrainChunkCodec
    {
        public const int PayloadHeaderSize = 24;

        public static HeightChunk Decode(ReadOnlySpan<byte> payload, int texels, float meterPerTexel)
        {
            var sampleBytes = texels * texels * sizeof(ushort);
            if (payload.Length < PayloadHeaderSize + sampleBytes)
            {
                throw new InvalidOperationException("Chunk payload is truncated.");
            }

            var header = payload.Slice(0, PayloadHeaderSize).ToArray();
            var baseHeight = BitConverter.ToSingle(header, 0);
            var step = BitConverter.ToSingle(header, 4);
            var samples = new ushort[texels * texels];
            var source = payload.Slice(PayloadHeaderSize);

            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] = (ushort)(source[i * sizeof(ushort)] | (source[i * sizeof(ushort) + 1] << 8));
            }

            return new HeightChunk(texels, meterPerTexel, baseHeight, step, samples);
        }

        public static byte[] Encode(float baseHeight, float step, ReadOnlySpan<ushort> samples)
        {
            var payload = new byte[PayloadHeaderSize + samples.Length * sizeof(ushort)];

            BitConverter.GetBytes(baseHeight).CopyTo(payload, 0);
            BitConverter.GetBytes(step).CopyTo(payload, 4);

            for (var i = 0; i < samples.Length; i++)
            {
                var value = samples[i];
                payload[PayloadHeaderSize + i * sizeof(ushort)] = (byte)value;
                payload[PayloadHeaderSize + i * sizeof(ushort) + 1] = (byte)(value >> 8);
            }

            return payload;
        }

        public static ushort Quantise(float height, float baseHeight, float step)
        {
            if (step <= 0f) return 0;
            var value = MathF.Round((height - baseHeight) / step);
            return (ushort)Math.Clamp(value, 0f, ushort.MaxValue);
        }
    }
}
