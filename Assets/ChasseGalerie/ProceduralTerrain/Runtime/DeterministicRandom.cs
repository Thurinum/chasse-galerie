using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public struct DeterministicRandom
    {
        ulong _state;
        readonly ulong _increment;

        public DeterministicRandom(uint seed)
        {
            _state = 0UL;
            _increment = ((ulong)seed << 1) | 1UL;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        public uint NextUInt()
        {
            var previous = _state;
            _state = previous * 6364136223846793005UL + _increment;
            var xorshifted = (uint)(((previous >> 18) ^ previous) >> 27);
            var rotation = (int)(previous >> 59);
            return (xorshifted >> rotation) | (xorshifted << ((-rotation) & 31));
        }

        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min)
                return min;

            var span = (uint)(maxExclusive - min);
            return min + (int)(NextUInt() % span);
        }

        public Vector2 InsideCircle()
        {
            var angle = NextFloat() * Mathf.PI * 2f;
            var radius = Mathf.Sqrt(NextFloat());
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        public static uint Hash(int x, int z, uint seed)
        {
            unchecked
            {
                var h = seed + (uint)x * 374761393u + (uint)z * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
    }
}
