using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainVillageRegion
    {
        public string Name;
        public Vector2[] Polygon;
        public float BlockSize = 220f;
        public float HouseSpacing = 14f;
        public float HouseSkipChance = 0.18f;
        public float LandmarkChance = 0.03f;
        public float BlockInset = 10f;
        public float MaxReliefRatio = 0.28f;
        public float RoadHalfWidth = 4f;
        public int Seed = 1973;
        public Vector2 Min;
        public Vector2 Max;

        public bool IsValid => Polygon != null && Polygon.Length >= 3;

        public void RebuildBounds()
        {
            if (!IsValid)
            {
                Min = Vector2.zero;
                Max = Vector2.zero;
                return;
            }

            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (var i = 0; i < Polygon.Length; i++)
            {
                min = Vector2.Min(min, Polygon[i]);
                max = Vector2.Max(max, Polygon[i]);
            }

            Min = min;
            Max = max;
        }

        public bool Contains(Vector2 point)
        {
            if (!IsValid)
                return false;

            var inside = false;
            for (int i = 0, j = Polygon.Length - 1; i < Polygon.Length; j = i++)
            {
                var a = Polygon[i];
                var b = Polygon[j];
                if ((a.y > point.y) == (b.y > point.y))
                    continue;
                if (point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }

            return inside;
        }

        public float DistanceToBoundary(Vector2 point)
        {
            if (!IsValid)
                return 0f;

            var best = float.PositiveInfinity;
            for (var i = 0; i < Polygon.Length; i++)
            {
                var a = Polygon[i];
                var b = Polygon[(i + 1) % Polygon.Length];
                var delta = b - a;
                var lengthSquared = delta.sqrMagnitude;
                var t = lengthSquared > 0.0001f
                    ? Mathf.Clamp01(Vector2.Dot(point - a, delta) / lengthSquared)
                    : 0f;
                var offset = a + delta * t - point;
                best = Mathf.Min(best, offset.sqrMagnitude);
            }

            return Mathf.Sqrt(best);
        }
    }
}
