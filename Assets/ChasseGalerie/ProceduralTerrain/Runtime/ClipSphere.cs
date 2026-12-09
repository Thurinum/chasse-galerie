using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct ClipSphere
    {
        public readonly Vector3 Center;
        public readonly float Radius;

        public ClipSphere(Vector3 center, float radius)
        {
            Center = center;
            Radius = Mathf.Max(0f, radius);
        }

        public bool Contains(Vector3 point)
        {
            return (point - Center).sqrMagnitude <= Radius * Radius;
        }

        public bool ContainsXZ(Vector3 point)
        {
            var dx = point.x - Center.x;
            var dz = point.z - Center.z;
            return dx * dx + dz * dz <= Radius * Radius;
        }
    }
}
