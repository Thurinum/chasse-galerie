using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainLightPool
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly Color Color;
        public readonly Vector2 Direction;

        public TerrainLightPool(Vector3 position, float radius, Color color, Vector2 direction)
        {
            Position = position;
            Radius = Mathf.Max(0.01f, radius);
            Color = color;
            Direction = direction;
        }
    }
}
