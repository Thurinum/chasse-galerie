using System.Collections.Generic;
using ChasseGalerie.ProceduralTerrain;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainPropFactory
    {
        const string Root = "Assets/_ChasseGalerie/Environment/Props";
        const string MaterialFolder = Root;

        public static void GenerateAll()
        {
            EnsureFolder(Root);
            EnsureFolder(MaterialFolder);

            var wood = CreateMaterial("M_Prop_Wood", new Color(0.38f, 0.25f, 0.15f));
            var darkWood = CreateMaterial("M_Prop_WoodDark", new Color(0.24f, 0.16f, 0.1f));
            var stone = CreateMaterial("M_Prop_Stone", new Color(0.42f, 0.42f, 0.4f));
            var metal = CreateMaterial("M_Prop_Metal", new Color(0.2f, 0.2f, 0.22f));

            var stump = SaveMesh(BuildStump(), "SM_Prop_Stump");
            var logs = SaveMesh(BuildLogPile(), "SM_Prop_LogPile");
            var crate = SaveMesh(BuildCrate(), "SM_Prop_Crate");
            var barrel = SaveMesh(BuildBarrel(), "SM_Prop_Barrel");
            var campfire = SaveMesh(BuildCampfire(), "SM_Prop_Campfire");
            var lantern = SaveMesh(BuildLantern(), "SM_Prop_Lantern");

            CreateDefinition("Prop_Stump", stump, new[] { wood }, null, 0.5f, 0.9f);
            CreateDefinition("Prop_LogPile", logs, new[] { darkWood }, null, 0.7f, 1f);
            CreateDefinition("Prop_Crate", crate, new[] { wood }, null, 0.55f, 0.75f);
            CreateDefinition("Prop_Barrel", barrel, new[] { metal }, null, 0.75f, 0.95f);
            CreateDefinition("Prop_Campfire", campfire, new[] { darkWood, stone }, new TerrainPointLightAttachment
            {
                localPosition = new Vector3(0f, 0.5f, 0f),
                color = new Color(1f, 0.62f, 0.28f),
                intensity = 3.5f,
                range = 10f,
                type = LightType.Point,
                spotAngle = 60f
            }, 0.35f, 0.5f);
            CreateDefinition("Prop_Lantern", lantern, new[] { metal }, new TerrainPointLightAttachment
            {
                localPosition = new Vector3(0f, 2.1f, 0f),
                color = new Color(1f, 0.78f, 0.46f),
                intensity = 2.2f,
                range = 13f,
                type = LightType.Point,
                spotAngle = 60f
            }, 2.2f, 2.6f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Terrain props generated under " + Root);
        }

        static string IdentityFolder(string name)
        {
            var identity = name;
            if (identity.StartsWith("SM_Prop_"))
                identity = identity.Substring("SM_Prop_".Length);
            else if (identity.StartsWith("Prop_"))
                identity = identity.Substring("Prop_".Length);

            return Root + "/" + identity;
        }

        static Material CreateMaterial(string name, Color color)
        {
            var path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.12f);
            material.SetFloat("_Metallic", 0f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            EnsureFolder(IdentityFolder(name));
            var path = IdentityFolder(name) + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.subMeshCount = mesh.subMeshCount;
            for (var i = 0; i < mesh.subMeshCount; i++)
                existing.SetTriangles(mesh.GetTriangles(i), i, false);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        static void CreateDefinition(string name, Mesh mesh, Material[] materials, TerrainPointLightAttachment? light, float minHeight, float maxHeight)
        {
            EnsureFolder(IdentityFolder(name));
            var path = IdentityFolder(name) + "/" + name + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<TerrainPointDefinition>(path);
            var created = definition == null;
            if (created)
                definition = ScriptableObject.CreateInstance<TerrainPointDefinition>();

            var serialized = new SerializedObject(definition);
            serialized.FindProperty("type").enumValueIndex = (int)TerrainPointType.Obstacle;
            serialized.FindProperty("mesh").objectReferenceValue = mesh;
            serialized.FindProperty("material").objectReferenceValue = materials[0];
            serialized.FindProperty("minHeight").floatValue = minHeight;
            serialized.FindProperty("maxHeight").floatValue = maxHeight;
            serialized.FindProperty("spawnWeight").floatValue = 1f;
            serialized.FindProperty("randomSpawn").boolValue = false;
            serialized.FindProperty("useImpostor").boolValue = false;

            var materialArray = serialized.FindProperty("materials");
            materialArray.arraySize = materials.Length;
            for (var i = 0; i < materials.Length; i++)
                materialArray.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];

            var lights = serialized.FindProperty("lightAttachments");
            lights.arraySize = light.HasValue ? 1 : 0;
            if (light.HasValue)
            {
                var element = lights.GetArrayElementAtIndex(0);
                var value = light.Value;
                element.FindPropertyRelative("localPosition").vector3Value = value.localPosition;
                element.FindPropertyRelative("localEulerAngles").vector3Value = value.localEulerAngles;
                element.FindPropertyRelative("color").colorValue = value.color;
                element.FindPropertyRelative("intensity").floatValue = value.intensity;
                element.FindPropertyRelative("range").floatValue = value.range;
                element.FindPropertyRelative("type").enumValueIndex = (int)value.type;
                element.FindPropertyRelative("spotAngle").floatValue = value.spotAngle;
                element.FindPropertyRelative("castShadows").boolValue = false;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (created)
                AssetDatabase.CreateAsset(definition, path);
            else
                EditorUtility.SetDirty(definition);
        }

        static Mesh BuildStump()
        {
            var mesh = new Mesh();
            var builder = new MeshBuilder();
            builder.Cylinder(Vector3.zero, Quaternion.identity, 0.36f, 0.28f, 0.55f, 8, true, false);
            return builder.Build(mesh);
        }

        static Mesh BuildLogPile()
        {
            var builder = new MeshBuilder();
            var direction = Quaternion.Euler(0f, 0f, 90f);
            builder.Cylinder(new Vector3(1.1f, 0.22f, -0.24f), direction, 0.22f, 0.22f, 2.2f, 6, true, true);
            builder.Cylinder(new Vector3(1.1f, 0.22f, 0.24f), direction, 0.22f, 0.22f, 2.2f, 6, true, true);
            builder.Cylinder(new Vector3(1.1f, 0.62f, 0f), direction, 0.2f, 0.2f, 2.2f, 6, true, true);
            return builder.Build(new Mesh());
        }

        static Mesh BuildCrate()
        {
            var builder = new MeshBuilder();
            builder.Box(new Vector3(0.7f, 0.58f, 0.7f), new Vector3(0f, 0.29f, 0f), Quaternion.identity);
            return builder.Build(new Mesh());
        }

        static Mesh BuildBarrel()
        {
            var builder = new MeshBuilder();
            builder.Cylinder(Vector3.zero, Quaternion.identity, 0.3f, 0.34f, 0.75f, 10, false, false);
            builder.Cylinder(Vector3.zero, Quaternion.identity, 0.34f, 0.3f, 0.75f, 10, true, false);
            return builder.Build(new Mesh());
        }

        static Mesh BuildCampfire()
        {
            var builder = new MeshBuilder();
            builder.BeginSubMesh(0);
            for (var i = 0; i < 4; i++)
            {
                var angle = i * 90f + 20f;
                var direction = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(0f, 0f, 78f);
                var axis = direction * Vector3.up;
                builder.Cylinder(-axis * 0.45f, direction, 0.08f, 0.08f, 0.9f, 4, true, true);
            }

            builder.BeginSubMesh(1);
            for (var i = 0; i < 6; i++)
            {
                var angle = i * 60f * Mathf.Deg2Rad;
                var position = new Vector3(Mathf.Cos(angle) * 0.55f, 0.09f, Mathf.Sin(angle) * 0.55f);
                builder.Octahedron(position, new Vector3(0.22f, 0.16f, 0.2f), Quaternion.Euler(0f, i * 37f, 0f));
            }

            return builder.Build(new Mesh());
        }

        static Mesh BuildLantern()
        {
            var builder = new MeshBuilder();
            builder.Box(new Vector3(0.12f, 2.2f, 0.12f), new Vector3(0f, 1.1f, 0f), Quaternion.identity);
            builder.Box(new Vector3(0.26f, 0.3f, 0.26f), new Vector3(0f, 2.05f, 0f), Quaternion.identity);
            builder.Box(new Vector3(0.34f, 0.06f, 0.34f), new Vector3(0f, 2.23f, 0f), Quaternion.identity);
            return builder.Build(new Mesh());
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector2> _uvs = new List<Vector2>();
            readonly List<List<int>> _subMeshes = new List<List<int>> { new List<int>() };

            public void BeginSubMesh(int index)
            {
                while (_subMeshes.Count <= index)
                    _subMeshes.Add(new List<int>());
            }

            List<int> Indices => _subMeshes[_subMeshes.Count - 1];

            public void Box(Vector3 size, Vector3 center, Quaternion rotation)
            {
                var half = size * 0.5f;
                var corners = new[]
                {
                    new Vector3(-half.x, -half.y, -half.z), new Vector3(half.x, -half.y, -half.z),
                    new Vector3(half.x, -half.y, half.z), new Vector3(-half.x, -half.y, half.z),
                    new Vector3(-half.x, half.y, -half.z), new Vector3(half.x, half.y, -half.z),
                    new Vector3(half.x, half.y, half.z), new Vector3(-half.x, half.y, half.z)
                };
                var faces = new[]
                {
                    new[] { 0, 1, 2, 3 }, new[] { 7, 6, 5, 4 }, new[] { 4, 5, 1, 0 },
                    new[] { 6, 7, 3, 2 }, new[] { 5, 6, 2, 1 }, new[] { 7, 4, 0, 3 }
                };
                var faceNormals = new[]
                {
                    new Vector3(0f, -1f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, -1f),
                    new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f)
                };

                for (var f = 0; f < faces.Length; f++)
                {
                    var start = _vertices.Count;
                    var face = faces[f];
                    var normal = rotation * faceNormals[f];
                    for (var i = 0; i < 4; i++)
                    {
                        var local = corners[face[i]];
                        var vertex = rotation * local + center;
                        _vertices.Add(vertex);
                        _normals.Add(normal);
                        _uvs.Add(new Vector2(local.x + local.z, local.y));
                    }

                    Indices.Add(start);
                    Indices.Add(start + 1);
                    Indices.Add(start + 2);
                    Indices.Add(start);
                    Indices.Add(start + 2);
                    Indices.Add(start + 3);
                }
            }

            public void Cylinder(
                Vector3 baseCenter,
                Quaternion rotation,
                float radiusBottom,
                float radiusTop,
                float height,
                int sides,
                bool capTop,
                bool capBottom)
            {
                var start = _vertices.Count;
                for (var i = 0; i <= sides; i++)
                {
                    var angle = i * Mathf.PI * 2f / sides;
                    var x = Mathf.Cos(angle);
                    var z = Mathf.Sin(angle);
                    _vertices.Add(baseCenter + rotation * new Vector3(x * radiusBottom, 0f, z * radiusBottom));
                    _vertices.Add(baseCenter + rotation * new Vector3(x * radiusTop, height, z * radiusTop));
                    var normal = rotation * new Vector3(x, 0f, z).normalized;
                    _normals.Add(normal);
                    _normals.Add(normal);
                    _uvs.Add(new Vector2(i / (float)sides, 0f));
                    _uvs.Add(new Vector2(i / (float)sides, 1f));
                }

                for (var i = 0; i < sides; i++)
                {
                    var a = start + i * 2;
                    var b = a + 1;
                    var c = a + 2;
                    var d = a + 3;
                    Indices.Add(a);
                    Indices.Add(b);
                    Indices.Add(d);
                    Indices.Add(a);
                    Indices.Add(d);
                    Indices.Add(c);
                }

                if (capTop)
                {
                    var centerIndex = _vertices.Count;
                    _vertices.Add(baseCenter + rotation * new Vector3(0f, height, 0f));
                    _normals.Add(rotation * Vector3.up);
                    _uvs.Add(new Vector2(0.5f, 0.5f));
                    for (var i = 0; i < sides; i++)
                    {
                        var a = start + i * 2 + 1;
                        var b = start + ((i + 1) % sides) * 2 + 1;
                        Indices.Add(centerIndex);
                        Indices.Add(b);
                        Indices.Add(a);
                    }
                }

                if (capBottom)
                {
                    var centerIndex = _vertices.Count;
                    _vertices.Add(baseCenter);
                    _normals.Add(rotation * Vector3.down);
                    _uvs.Add(new Vector2(0.5f, 0.5f));
                    for (var i = 0; i < sides; i++)
                    {
                        var a = start + i * 2;
                        var b = start + ((i + 1) % sides) * 2;
                        Indices.Add(centerIndex);
                        Indices.Add(a);
                        Indices.Add(b);
                    }
                }
            }

            public void Octahedron(Vector3 center, Vector3 size, Quaternion rotation)
            {
                var start = _vertices.Count;
                _vertices.Add(center + rotation * Vector3.Scale(new Vector3(0f, 1f, 0f), size));
                _vertices.Add(center + rotation * Vector3.Scale(new Vector3(0f, -1f, 0f), size));
                _vertices.Add(center + rotation * Vector3.Scale(new Vector3(1f, 0f, 0f), size));
                _vertices.Add(center + rotation * Vector3.Scale(new Vector3(0f, 0f, 1f), size));
                _vertices.Add(center + rotation * Vector3.Scale(new Vector3(-1f, 0f, 0f), size));
                _vertices.Add(center + rotation * Vector3.Scale(new Vector3(0f, 0f, -1f), size));
                for (var i = 0; i < 6; i++)
                    _normals.Add((_vertices[start + i] - center).normalized);
                _uvs.Add(Vector2.zero);
                _uvs.Add(Vector2.zero);
                _uvs.Add(Vector2.zero);
                _uvs.Add(Vector2.zero);
                _uvs.Add(Vector2.zero);
                _uvs.Add(Vector2.zero);

                var triangles = new[]
                {
                    0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5,
                    1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2
                };
                for (var i = 0; i < triangles.Length; i++)
                    Indices.Add(start + triangles[i]);
            }

            public Mesh Build(Mesh mesh)
            {
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = _subMeshes.Count;
                for (var i = 0; i < _subMeshes.Count; i++)
                    mesh.SetTriangles(_subMeshes[i], i, false);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}



