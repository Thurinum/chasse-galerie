using System;

namespace ChasseGalerie.Terrain
{
    public readonly struct TerrainChunkKey : IEquatable<TerrainChunkKey>
    {
        public TerrainChunkKey(int x, int z, int level)
        {
            X = x;
            Z = z;
            Level = level;
        }

        public int X { get; }
        public int Z { get; }
        public int Level { get; }

        public static TerrainChunkKey At(float x, float z, int chunkSizeMetres, int level)
        {
            return new TerrainChunkKey(
                (int)Math.Floor(x / chunkSizeMetres),
                (int)Math.Floor(z / chunkSizeMetres),
                level);
        }

        public static TerrainChunkKey At(float x, float z, int chunkSizeMetres)
        {
            return At(x, z, chunkSizeMetres, 0);
        }

        public bool Equals(TerrainChunkKey other)
        {
            return X == other.X && Z == other.Z && Level == other.Level;
        }

        public override bool Equals(object candidate)
        {
            return candidate is TerrainChunkKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = X;
                hash = (hash * 397) ^ Z;
                hash = (hash * 397) ^ Level;
                return hash;
            }
        }

        public override string ToString()
        {
            return "(" + X + ", " + Z + ") L" + Level;
        }
    }
}
