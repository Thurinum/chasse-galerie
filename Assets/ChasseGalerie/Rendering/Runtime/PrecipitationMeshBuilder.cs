using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Rendering
{
    internal static class PrecipitationMeshBuilder
    {
        const int Sides = 10;

        public static Mesh Build(int particleCapacity)
        {
            var vertexCount = particleCapacity * (Sides + 1);
            var vertices = new Vector3[vertexCount];
            var seeds = new List<Vector4>(vertexCount);
            var meta = new List<Vector4>(vertexCount);
            var triangles = new int[particleCapacity * Sides * 3];

            var random = new System.Random(9176);
            var vertex = 0;
            var triangle = 0;

            for (var particle = 0; particle < particleCapacity; particle++)
            {
                var seed = new Vector4(Next(random), Next(random), Next(random), Next(random));
                var sizeScale = Mathf.Lerp(0.7f, 1.3f, Next(random));
                var speedScale = Mathf.Lerp(0.85f, 1.15f, Next(random));
                var phase = Next(random);

                var center = vertex;
                vertices[vertex] = Vector3.zero;
                seeds.Add(seed);
                meta.Add(new Vector4(0f, sizeScale, speedScale, phase));
                vertex++;

                for (var side = 0; side < Sides; side++)
                {
                    var angle = side * (Mathf.PI * 2f / Sides);
                    vertices[vertex] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    seeds.Add(seed);
                    meta.Add(new Vector4(1f, sizeScale, speedScale, phase));
                    vertex++;
                }

                for (var side = 0; side < Sides; side++)
                {
                    triangles[triangle++] = center;
                    triangles[triangle++] = center + 1 + side;
                    triangles[triangle++] = center + 1 + (side + 1) % Sides;
                }
            }

            var mesh = new Mesh
            {
                name = "Weather Precipitation",
                indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, seeds);
            mesh.SetUVs(1, meta);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            mesh.UploadMeshData(true);

            return mesh;
        }

        static float Next(System.Random random)
        {
            return (float)random.NextDouble();
        }
    }
}
