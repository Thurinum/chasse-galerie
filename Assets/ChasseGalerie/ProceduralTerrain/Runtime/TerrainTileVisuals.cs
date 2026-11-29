using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainTileVisuals
    {
        public readonly float RotationCos;
        public readonly float RotationSin;
        public readonly float MirrorX;
        public readonly float MirrorY;

        TerrainTileVisuals(float rotationCos, float rotationSin, float mirrorX, float mirrorY)
        {
            RotationCos = rotationCos;
            RotationSin = rotationSin;
            MirrorX = mirrorX;
            MirrorY = mirrorY;
        }

        public static TerrainTileVisuals Create(Vector2Int coordinate, int seed)
        {
            var hash = DeterministicRandom.Hash(coordinate.x, coordinate.y, (uint)seed ^ 0x7F4A7C15u);
            var angle = (hash & 0xFFFFu) * (Mathf.PI * 2f / 65536f);
            var mirrorX = (hash & 0x00010000u) != 0u ? -1f : 1f;
            var mirrorY = (hash & 0x00020000u) != 0u ? -1f : 1f;
            return new TerrainTileVisuals(Mathf.Cos(angle), Mathf.Sin(angle), mirrorX, mirrorY);
        }
    }
}
