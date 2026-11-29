using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public readonly struct TerrainPoint
    {
        public readonly TerrainPointDefinition Definition;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly float UniformScale;

        public TerrainPoint(TerrainPointDefinition definition, Vector3 position, Quaternion rotation, float uniformScale)
        {
            Definition = definition;
            Position = position;
            Rotation = rotation;
            UniformScale = uniformScale;
        }

        public Bounds GetWorldBounds()
        {
            var mesh = Definition != null ? Definition.Mesh : null;
            if (mesh == null)
                return new Bounds(Position, Vector3.one * 0.1f);

            var meshBounds = mesh.bounds;
            var center = Position + Rotation * (meshBounds.center * UniformScale);
            var size = meshBounds.size * UniformScale;

            return new Bounds(center, new Vector3(Mathf.Max(size.x, size.z), size.y, Mathf.Max(size.x, size.z)));
        }

        public Bounds GetImpostorBounds()
        {
            var size = Definition != null ? Definition.ImpostorSize : Vector2.one;
            var width = size.x * UniformScale;
            var height = size.y * UniformScale;
            return new Bounds(
                Position + new Vector3(0f, height * 0.5f, 0f),
                new Vector3(Mathf.Max(width, 0.1f), Mathf.Max(height, 0.1f), Mathf.Max(width, 0.1f)));
        }

        public Matrix4x4 GetMatrix()
        {
            return Matrix4x4.TRS(Position, Rotation, Vector3.one * UniformScale);
        }
    }
}
