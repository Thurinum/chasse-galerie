using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainMeshLodBaker
    {
        const int MinResolution = 2;
        const int MaxResolution = 64;

        public static Mesh[] BakeAndAssign(
            TerrainPointDefinition definition,
            float[] triangleRatios,
            float[] lodDistances)
        {
            if (definition == null || definition.BaseMesh == null || triangleRatios == null || triangleRatios.Length == 0)
                return null;

            if (lodDistances == null || lodDistances.Length != triangleRatios.Length + 1)
            {
                Debug.LogError("Terrain mesh LODs: one distance per LOD (base included) is required.", definition);
                return null;
            }

            var source = definition.BaseMesh;
            var folder = LodFolder(definition);
            EnsureFolder(folder);

            var meshes = new Mesh[triangleRatios.Length + 1];
            for (var i = 0; i < triangleRatios.Length; i++)
            {
                var level = i + 1;
                var built = Build(source, triangleRatios[i], level);
                if (built == null)
                    return null;

                var path = Path.Combine(folder, SanitizeFileName(source.name) + "_LOD" + level + ".asset").Replace('\\', '/');
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                    AssetDatabase.DeleteAsset(path);

                AssetDatabase.CreateAsset(built, path);
                meshes[level] = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            }

            definition.SetLods(meshes, lodDistances);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            return meshes;
        }

        public static Mesh Build(Mesh source, float triangleRatio, int level)
        {
            if (source == null)
                return null;

            var subMeshCount = Mathf.Max(1, source.subMeshCount);
            var subMeshTriangles = new int[subMeshCount][];
            var triangleCount = 0;

            for (var i = 0; i < subMeshCount; i++)
            {
                subMeshTriangles[i] = source.GetTriangles(i);
                triangleCount += subMeshTriangles[i].Length / 3;
            }

            var target = Mathf.Clamp(
                Mathf.RoundToInt(triangleCount * Mathf.Clamp(triangleRatio, 0.02f, 0.95f)),
                8,
                triangleCount);

            var resolution = ChooseResolution(source, subMeshTriangles, target);
            return BuildMesh(source, subMeshTriangles, resolution, level);
        }

        static int ChooseResolution(Mesh source, int[][] subMeshTriangles, int target)
        {
            var low = MinResolution;
            var high = MaxResolution;
            var best = MinResolution;

            while (low <= high)
            {
                var middle = (low + high) / 2;
                var map = BuildVertexMap(source.vertices, source.bounds, middle, out _);
                var count = 0;

                for (var subMesh = 0; subMesh < subMeshTriangles.Length; subMesh++)
                {
                    var triangles = subMeshTriangles[subMesh];
                    for (var i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        var a = map[triangles[i]];
                        var b = map[triangles[i + 1]];
                        var c = map[triangles[i + 2]];
                        if (a == b || b == c || a == c)
                            continue;

                        count++;
                    }
                }

                if (count <= target)
                {
                    best = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return best;
        }

        static Mesh BuildMesh(Mesh source, int[][] subMeshTriangles, int resolution, int level)
        {
            var vertices = source.vertices;
            var normals = source.normals;
            var uvs = source.uv;
            var colors = source.colors;
            var map = BuildVertexMap(vertices, source.bounds, resolution, out var vertexCount);

            var positionSums = new Vector3[vertexCount];
            var normalSums = new Vector3[vertexCount];
            var uvSums = new Vector2[vertexCount];
            var colorSums = new Vector4[vertexCount];
            var counts = new int[vertexCount];
            var hasNormals = normals.Length == vertices.Length;
            var hasUvs = uvs.Length == vertices.Length;
            var hasColors = colors.Length == vertices.Length;

            for (var i = 0; i < vertices.Length; i++)
            {
                var cluster = map[i];
                positionSums[cluster] += vertices[i];
                if (hasNormals)
                    normalSums[cluster] += normals[i];
                if (hasUvs)
                    uvSums[cluster] += uvs[i];
                if (hasColors)
                    colorSums[cluster] += (Vector4)colors[i];
                counts[cluster]++;
            }

            var meshVertices = new Vector3[vertexCount];
            var meshNormals = new Vector3[vertexCount];
            var meshUvs = new Vector2[vertexCount];
            var meshColors = new Color[vertexCount];

            for (var i = 0; i < vertexCount; i++)
            {
                var inverse = 1f / Mathf.Max(1, counts[i]);
                meshVertices[i] = positionSums[i] * inverse;
                meshNormals[i] = normalSums[i].sqrMagnitude > 0.0001f
                    ? normalSums[i].normalized
                    : Vector3.up;
                meshUvs[i] = uvSums[i] * inverse;
                meshColors[i] = (Color)(colorSums[i] * inverse);
            }

            var mesh = new Mesh
            {
                name = source.name + "_LOD" + level
            };

            if (vertexCount > 65000)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(meshVertices);
            if (hasNormals)
                mesh.SetNormals(meshNormals);
            if (hasUvs)
                mesh.SetUVs(0, meshUvs);
            if (hasColors)
                mesh.SetColors(meshColors);

            mesh.subMeshCount = subMeshTriangles.Length;

            for (var subMesh = 0; subMesh < subMeshTriangles.Length; subMesh++)
            {
                var triangles = subMeshTriangles[subMesh];
                var indices = new List<int>(triangles.Length);

                for (var i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var a = map[triangles[i]];
                    var b = map[triangles[i + 1]];
                    var c = map[triangles[i + 2]];
                    if (a == b || b == c || a == c)
                        continue;

                    indices.Add(a);
                    indices.Add(b);
                    indices.Add(c);
                }

                mesh.SetTriangles(indices, subMesh, false);
            }

            if (hasNormals && hasUvs)
                mesh.RecalculateTangents();

            mesh.RecalculateBounds();
            return mesh;
        }

        static int[] BuildVertexMap(Vector3[] vertices, Bounds bounds, int resolution, out int clusterCount)
        {
            var size = Vector3.Max(bounds.size, Vector3.one * 0.0001f);
            var cell = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) / resolution;
            var min = bounds.min;
            var lookup = new Dictionary<int, int>(vertices.Length);
            var map = new int[vertices.Length];
            clusterCount = 0;

            for (var i = 0; i < vertices.Length; i++)
            {
                var x = Mathf.Clamp(Mathf.FloorToInt((vertices[i].x - min.x) / cell), 0, resolution - 1);
                var y = Mathf.Clamp(Mathf.FloorToInt((vertices[i].y - min.y) / cell), 0, resolution - 1);
                var z = Mathf.Clamp(Mathf.FloorToInt((vertices[i].z - min.z) / cell), 0, resolution - 1);
                var key = (x * resolution + y) * resolution + z;

                if (!lookup.TryGetValue(key, out var cluster))
                {
                    cluster = clusterCount++;
                    lookup.Add(key, cluster);
                }

                map[i] = cluster;
            }

            return map;
        }

        static string LodFolder(TerrainPointDefinition definition)
        {
            var sourcePath = AssetDatabase.GetAssetPath(definition);
            var sourceFolder = string.IsNullOrEmpty(sourcePath)
                ? "Assets/ChasseGalerie/ProceduralTerrain/Palette/Points"
                : Path.GetDirectoryName(sourcePath) ?? "Assets";

            var paletteRoot = Path.GetDirectoryName(sourceFolder) ?? "Assets";
            return Path.Combine(paletteRoot, "Meshes", "LODs").Replace('\\', '/');
        }

        static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var result = string.IsNullOrEmpty(name) ? "Mesh" : name;

            for (var i = 0; i < invalid.Length; i++)
                result = result.Replace(invalid[i], '_');

            return result;
        }

        static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
