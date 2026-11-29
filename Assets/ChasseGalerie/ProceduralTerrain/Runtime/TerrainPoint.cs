using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainPoint
    {
        public readonly TerrainPointDefinition Definition;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly Vector3 Scale;

        public TerrainPoint(TerrainPointDefinition definition, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Definition = definition;
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }

        public Bounds GetWorldBounds()
        {
            var mesh = Definition != null ? Definition.Mesh : null;
            if (mesh == null)
                return new Bounds(Position, Vector3.one * 0.1f);

            var meshBounds = mesh.bounds;
            var scaledCenter = Vector3.Scale(meshBounds.center, Scale);
            var scaledSize = Vector3.Scale(meshBounds.size, Scale);
            var center = Position + Rotation * scaledCenter;
            var horizontal = Mathf.Max(Mathf.Abs(scaledSize.x), Mathf.Abs(scaledSize.z));

            return new Bounds(center, new Vector3(horizontal, Mathf.Abs(scaledSize.y), horizontal));
        }

        public Bounds GetImpostorBounds()
        {
            var size = Definition != null ? Definition.ImpostorSize : Vector2.one;
            var horizontalScale = Mathf.Max(Mathf.Abs(Scale.x), Mathf.Abs(Scale.z));
            var width = size.x * horizontalScale;
            var height = size.y * Mathf.Abs(Scale.y);
            return new Bounds(
                Position + new Vector3(0f, height * 0.5f, 0f),
                new Vector3(Mathf.Max(width, 0.1f), Mathf.Max(height, 0.1f), Mathf.Max(width, 0.1f)));
        }

        public Matrix4x4 GetMatrix()
        {
            return Matrix4x4.TRS(Position, Rotation, Scale);
        }
    }
}
