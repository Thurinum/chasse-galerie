using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public static class TerrainDemoMeshFactory
    {
        public static Mesh CreateTreeMesh()
        {
            var builder = new MeshBuilder("Procedural Tree");
            builder.AddCylinder(0.22f, 0.16f, 2.6f, 8, Matrix4x4.Translate(new Vector3(0f, 0f, 0f)), 0f);
            builder.AddCylinder(1.5f, 0.9f, 2.2f, 9, Matrix4x4.Translate(new Vector3(0f, 2.0f, 0f)), 0.08f);
            builder.AddCylinder(1.2f, 0.7f, 2.0f, 9, Matrix4x4.Translate(new Vector3(0f, 3.8f, 0f)), 0.08f);
            builder.AddCylinder(0.8f, 0.32f, 1.7f, 8, Matrix4x4.Translate(new Vector3(0f, 5.4f, 0f)), 0.06f);
            return builder.Build();
        }

        public static Mesh CreateRockMesh()
        {
            var builder = new MeshBuilder("Procedural Rock");
            builder.AddCylinder(
                1.5f,
                1.1f,
                1.3f,
                7,
                Matrix4x4.Translate(new Vector3(0f, 0f, 0f)),
                0.28f);
            builder.AddCylinder(
                0.65f,
                0.45f,
                0.8f,
                6,
                Matrix4x4.TRS(new Vector3(0.95f, 0f, 0.35f), Quaternion.Euler(0f, 32f, -8f), Vector3.one),
                0.3f);
            return builder.Build();
        }

        public static Mesh CreateObstacleMesh()
        {
            var builder = new MeshBuilder("Procedural Obstacle");
            builder.AddBox(new Vector3(0f, 0.5f, 0f), Vector3.one);
            return builder.Build();
        }

        public static Mesh CreateBuildingMesh(int index)
        {
            var builder = new MeshBuilder($"Procedural Building {index + 1:00}");
            var width = 4f + (index * 1.37f) % 5.2f;
            var depth = 4f + (index * 0.91f) % 4.3f;
            var height = 4.5f + (index * 1.73f) % 8.5f;

            builder.AddBox(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth));

            var roofHeight = 0.35f + (index % 3) * 0.12f;
            builder.AddBox(
                new Vector3(0f, height + roofHeight * 0.5f, 0f),
                new Vector3(width + 0.55f, roofHeight, depth + 0.55f));

            if (index % 3 == 0)
            {
                var wingWidth = width * 0.48f;
                var wingHeight = height * 0.66f;
                builder.AddBox(
                    new Vector3(width * 0.62f + wingWidth * 0.5f, wingHeight * 0.5f, -depth * 0.15f),
                    new Vector3(wingWidth, wingHeight, depth * 0.74f));
            }

            if (index % 4 == 1)
            {
                var towerHeight = height * 0.45f;
                builder.AddBox(
                    new Vector3(-width * 0.18f, height + towerHeight * 0.5f, depth * 0.1f),
                    new Vector3(width * 0.36f, towerHeight, depth * 0.38f));
            }

            if (index % 5 == 2)
            {
                builder.AddBox(
                    new Vector3(0f, 0.4f, depth * 0.55f),
                    new Vector3(width * 0.9f, 0.8f, 1.2f));
            }

            return builder.Build();
        }

        sealed class MeshBuilder
        {
            readonly string _name;
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector2> _uvs = new List<Vector2>();
            readonly List<int> _triangles = new List<int>();

            public MeshBuilder(string name)
            {
                _name = name;
            }

            public Mesh Build()
            {
                var mesh = new Mesh { name = _name };
                if (_vertices.Count > 65535)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0, true);
                mesh.RecalculateBounds();
                return mesh;
            }

            public void AddBox(Vector3 center, Vector3 size)
            {
                var half = size * 0.5f;
                var min = center - half;
                var max = center + half;

                AddQuad(
                    new Vector3(max.x, min.y, min.z),
                    new Vector3(max.x, max.y, min.z),
                    new Vector3(max.x, max.y, max.z),
                    new Vector3(max.x, min.y, max.z),
                    Vector3.right);
                AddQuad(
                    new Vector3(min.x, min.y, min.z),
                    new Vector3(min.x, min.y, max.z),
                    new Vector3(min.x, max.y, max.z),
                    new Vector3(min.x, max.y, min.z),
                    Vector3.left);
                AddQuad(
                    new Vector3(min.x, max.y, min.z),
                    new Vector3(min.x, max.y, max.z),
                    new Vector3(max.x, max.y, max.z),
                    new Vector3(max.x, max.y, min.z),
                    Vector3.up);
                AddQuad(
                    new Vector3(min.x, min.y, min.z),
                    new Vector3(max.x, min.y, min.z),
                    new Vector3(max.x, min.y, max.z),
                    new Vector3(min.x, min.y, max.z),
                    Vector3.down);
                AddQuad(
                    new Vector3(min.x, min.y, max.z),
                    new Vector3(max.x, min.y, max.z),
                    new Vector3(max.x, max.y, max.z),
                    new Vector3(min.x, max.y, max.z),
                    Vector3.forward);
                AddQuad(
                    new Vector3(min.x, min.y, min.z),
                    new Vector3(min.x, max.y, min.z),
                    new Vector3(max.x, max.y, min.z),
                    new Vector3(max.x, min.y, min.z),
                    Vector3.back);
            }

            void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 normal)
            {
                var start = _vertices.Count;
                _vertices.Add(v0);
                _vertices.Add(v1);
                _vertices.Add(v2);
                _vertices.Add(v3);
                _normals.Add(normal);
                _normals.Add(normal);
                _normals.Add(normal);
                _normals.Add(normal);
                _uvs.Add(new Vector2(0f, 0f));
                _uvs.Add(new Vector2(0f, 1f));
                _uvs.Add(new Vector2(1f, 1f));
                _uvs.Add(new Vector2(1f, 0f));
                _triangles.Add(start);
                _triangles.Add(start + 1);
                _triangles.Add(start + 2);
                _triangles.Add(start);
                _triangles.Add(start + 2);
                _triangles.Add(start + 3);
            }

            public void AddCylinder(
                float bottomRadius,
                float topRadius,
                float height,
                int segments,
                Matrix4x4 matrix,
                float radialJitter)
            {
                segments = Mathf.Max(3, segments);
                var random = new DeterministicRandom((uint)(segments * 73856093 + Mathf.RoundToInt(height * 19349663)));

                for (var i = 0; i < segments; i++)
                {
                    var t0 = i / (float)segments;
                    var t1 = (i + 1) / (float)segments;
                    var angle0 = t0 * Mathf.PI * 2f;
                    var angle1 = t1 * Mathf.PI * 2f;
                    var jitter0 = radialJitter > 0f ? 1f + random.Range(-radialJitter, radialJitter) : 1f;
                    var jitter1 = radialJitter > 0f ? 1f + random.Range(-radialJitter, radialJitter) : 1f;

                    var b0 = new Vector3(Mathf.Cos(angle0) * bottomRadius * jitter0, 0f, Mathf.Sin(angle0) * bottomRadius * jitter0);
                    var b1 = new Vector3(Mathf.Cos(angle1) * bottomRadius * jitter1, 0f, Mathf.Sin(angle1) * bottomRadius * jitter1);
                    var t0v = new Vector3(Mathf.Cos(angle0) * topRadius * jitter0, height, Mathf.Sin(angle0) * topRadius * jitter0);
                    var t1v = new Vector3(Mathf.Cos(angle1) * topRadius * jitter1, height, Mathf.Sin(angle1) * topRadius * jitter1);

                    var midAngle = (angle0 + angle1) * 0.5f;
                    var normal = new Vector3(
                        Mathf.Cos(midAngle),
                        (bottomRadius - topRadius) / Mathf.Max(0.001f, height),
                        Mathf.Sin(midAngle)).normalized;

                    AddTriangle(
                        TransformPoint(matrix, b0),
                        TransformPoint(matrix, t0v),
                        TransformPoint(matrix, t1v),
                        TransformNormal(matrix, normal),
                        new Vector2(t0, 0f),
                        new Vector2(t0, 1f),
                        new Vector2(t1, 1f));

                    AddTriangle(
                        TransformPoint(matrix, b0),
                        TransformPoint(matrix, t1v),
                        TransformPoint(matrix, b1),
                        TransformNormal(matrix, normal),
                        new Vector2(t0, 0f),
                        new Vector2(t1, 1f),
                        new Vector2(t1, 0f));
                }

                AddCap(matrix, Vector3.up, topRadius, height, segments, true, radialJitter, random);
                AddCap(matrix, Vector3.down, bottomRadius, 0f, segments, false, radialJitter, random);
            }

            void AddCap(
                Matrix4x4 matrix,
                Vector3 normal,
                float radius,
                float y,
                int segments,
                bool top,
                float radialJitter,
                DeterministicRandom random)
            {
                var center = TransformPoint(matrix, new Vector3(0f, y, 0f));
                var centerNormal = TransformNormal(matrix, normal);

                for (var i = 0; i < segments; i++)
                {
                    var angle0 = i / (float)segments * Mathf.PI * 2f;
                    var angle1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                    var jitter0 = radialJitter > 0f ? 1f + random.Range(-radialJitter, radialJitter) : 1f;
                    var jitter1 = radialJitter > 0f ? 1f + random.Range(-radialJitter, radialJitter) : 1f;
                    var p0 = TransformPoint(matrix, new Vector3(Mathf.Cos(angle0) * radius * jitter0, y, Mathf.Sin(angle0) * radius * jitter0));
                    var p1 = TransformPoint(matrix, new Vector3(Mathf.Cos(angle1) * radius * jitter1, y, Mathf.Sin(angle1) * radius * jitter1));

                    if (top)
                    {
                        AddTriangle(
                            center,
                            p1,
                            p0,
                            centerNormal,
                            new Vector2(0.5f, 0.5f),
                            ToDiscUv(angle1),
                            ToDiscUv(angle0));
                    }
                    else
                    {
                        AddTriangle(
                            center,
                            p0,
                            p1,
                            centerNormal,
                            new Vector2(0.5f, 0.5f),
                            ToDiscUv(angle0),
                            ToDiscUv(angle1));
                    }
                }
            }

            void AddTriangle(
                Vector3 p0,
                Vector3 p1,
                Vector3 p2,
                Vector3 normal,
                Vector2 uv0,
                Vector2 uv1,
                Vector2 uv2)
            {
                var start = _vertices.Count;
                _vertices.Add(p0);
                _vertices.Add(p1);
                _vertices.Add(p2);
                _normals.Add(normal);
                _normals.Add(normal);
                _normals.Add(normal);
                _uvs.Add(uv0);
                _uvs.Add(uv1);
                _uvs.Add(uv2);
                _triangles.Add(start);
                _triangles.Add(start + 1);
                _triangles.Add(start + 2);
            }

            static Vector2 ToDiscUv(float angle)
            {
                return new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);
            }

            static Vector3 TransformPoint(Matrix4x4 matrix, Vector3 point)
            {
                return matrix.MultiplyPoint3x4(point);
            }

            static Vector3 TransformNormal(Matrix4x4 matrix, Vector3 normal)
            {
                return matrix.inverse.transpose.MultiplyVector(normal).normalized;
            }
        }
    }
}
