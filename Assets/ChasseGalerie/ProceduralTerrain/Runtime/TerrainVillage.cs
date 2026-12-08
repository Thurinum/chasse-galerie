using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainRoadSegment
    {
        public readonly Vector2 Start;
        public readonly Vector2 End;
        public readonly float HalfWidth;

        public TerrainRoadSegment(Vector2 start, Vector2 end, float halfWidth)
        {
            Start = start;
            End = end;
            HalfWidth = Mathf.Max(0.05f, halfWidth);
        }

        public float Length => (End - Start).magnitude;

        public Vector2 Direction
        {
            get
            {
                var delta = End - Start;
                var length = delta.magnitude;
                return length > 0.0001f ? delta / length : Vector2.up;
            }
        }

        public float DistanceTo(Vector2 point)
        {
            return Mathf.Sqrt(SquaredDistanceTo(point));
        }

        public float SquaredDistanceTo(Vector2 point)
        {
            var delta = End - Start;
            var lengthSquared = delta.sqrMagnitude;
            var t = lengthSquared > 0.0001f
                ? Mathf.Clamp01(Vector2.Dot(point - Start, delta) / lengthSquared)
                : 0f;
            var offset = Start + delta * t - point;
            return offset.sqrMagnitude;
        }

        public bool OverlapsRect(Vector2 min, Vector2 max, float padding)
        {
            var low = new Vector2(min.x - padding, min.y - padding);
            var high = new Vector2(max.x + padding, max.y + padding);

            if (Mathf.Max(Start.x, End.x) < low.x || Mathf.Min(Start.x, End.x) > high.x ||
                Mathf.Max(Start.y, End.y) < low.y || Mathf.Min(Start.y, End.y) > high.y)
                return false;

            if (Contains(low, high, Start) || Contains(low, high, End))
                return true;

            var bottomLeft = new Vector2(low.x, low.y);
            var bottomRight = new Vector2(high.x, low.y);
            var topRight = new Vector2(high.x, high.y);
            var topLeft = new Vector2(low.x, high.y);

            return Intersects(Start, End, bottomLeft, bottomRight) ||
                   Intersects(Start, End, bottomRight, topRight) ||
                   Intersects(Start, End, topRight, topLeft) ||
                   Intersects(Start, End, topLeft, bottomLeft);
        }

        static bool Contains(Vector2 min, Vector2 max, Vector2 point)
        {
            return point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y;
        }

        static bool Intersects(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var denominator = (b.x - a.x) * (d.y - c.y) - (b.y - a.y) * (d.x - c.x);
            if (Mathf.Abs(denominator) < 0.000001f)
                return false;

            var ua = ((d.x - c.x) * (a.y - c.y) - (d.y - c.y) * (a.x - c.x)) / denominator;
            var ub = ((b.x - a.x) * (a.y - c.y) - (b.y - a.y) * (a.x - c.x)) / denominator;
            return ua >= 0f && ua <= 1f && ub >= 0f && ub <= 1f;
        }
    }

    public readonly struct TerrainVillagePlot
    {
        public readonly Vector2 Position;
        public readonly float RotationY;
        public readonly Vector3 Scale;
        public readonly TerrainPointDefinition Definition;
        public readonly float FootprintRadius;
        public readonly bool Landmark;

        public TerrainVillagePlot(
            Vector2 position,
            float rotationY,
            Vector3 scale,
            TerrainPointDefinition definition,
            float footprintRadius,
            bool landmark)
        {
            Position = position;
            RotationY = rotationY;
            Scale = scale;
            Definition = definition;
            FootprintRadius = Mathf.Max(0f, footprintRadius);
            Landmark = landmark;
        }
    }

    public sealed class TerrainVillage
    {
        public const int MaxRoads = 8;

        public readonly Vector2 Center;
        public readonly float Radius;
        public readonly TerrainRoadSegment[] Roads;
        public readonly TerrainVillagePlot[] Plots;
        public readonly Vector2 Min;
        public readonly Vector2 Max;

        public TerrainVillage(Vector2 center, float radius, TerrainRoadSegment[] roads, TerrainVillagePlot[] plots)
        {
            Center = center;
            Radius = Mathf.Max(1f, radius);
            Roads = roads ?? new TerrainRoadSegment[0];
            Plots = plots ?? new TerrainVillagePlot[0];

            var extent = Radius;
            for (var i = 0; i < Plots.Length; i++)
                extent = Mathf.Max(extent, (Plots[i].Position - Center).magnitude + Plots[i].FootprintRadius);

            Min = Center - new Vector2(extent, extent);
            Max = Center + new Vector2(extent, extent);
        }

        public bool OverlapsRect(Vector2 min, Vector2 max)
        {
            return Min.x <= max.x && Max.x >= min.x && Min.y <= max.y && Max.y >= min.y;
        }

        public float DistanceToRoad(Vector2 point)
        {
            var distance = float.PositiveInfinity;
            for (var i = 0; i < Roads.Length; i++)
                distance = Mathf.Min(distance, Roads[i].DistanceTo(point));

            return distance;
        }

        public void CollectRoads(Vector2 min, Vector2 max, float padding, List<TerrainRoadSegment> results)
        {
            for (var i = 0; i < Roads.Length; i++)
            {
                if (Roads[i].OverlapsRect(min, max, padding))
                    results.Add(Roads[i]);
            }
        }
    }
}
