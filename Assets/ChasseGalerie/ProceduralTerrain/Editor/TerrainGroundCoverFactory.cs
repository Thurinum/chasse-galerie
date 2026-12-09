using System.Collections.Generic;
using System.IO;
using ChasseGalerie.ProceduralTerrain;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainGroundCoverFactory
    {
        const string TextureFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Textures";
        const string MeshFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Meshes";
        const string MaterialFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Materials";
        const string PointFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Points";
        const string PalettePath = "Assets/ChasseGalerie/ProceduralTerrain/Palette/TerrainPointPalette.asset";
        const string TerrainMaterialPath = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Materials/M_Terrain.asset";

        [MenuItem("Tools/Chasse Galerie/Terrain/Generate Ground Cover")]
        public static void Generate()
        {
            EnsureFolder(TextureFolder);
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(PointFolder);

            var stubble = CreateTexture("T_Stubble", BuildStubbleTexture(512), TextureWrapMode.Repeat);
            var dune = CreateNormalTexture("T_DuneNormal", BuildDuneNormal(512));

            var tuftMesh = SaveMesh(BuildTuftMesh(), "SM_Grass_Tuft");
            var brushMesh = SaveMesh(BuildBrushMesh(), "SM_Brush_Patch");

            var grassShader = Shader.Find("ChasseGalerie/Grass");
            var tuftMaterial = CreateGrassMaterial("M_Grass_Tuft", grassShader, new Color(0.78f, 0.7f, 0.52f, 1f));
            var brushMaterial = CreateBrushMaterial("M_Points_Brush");

            var grass = CreateCoverDefinition(
                "Grass_Tuft",
                tuftMesh,
                new[] { tuftMaterial },
                TerrainPointType.Grass,
                1.4f,
                2.8f,
                0f,
                20f,
                80f,
                300f,
                0.2f);

            var brush = CreateCoverDefinition(
                "Brush_Patch",
                brushMesh,
                new[] { brushMaterial },
                TerrainPointType.Brush,
                1.4f,
                3f,
                0.12f,
                28f,
                120f,
                420f,
                0.2f);

            ConfigureTerrainMaterial(stubble, dune);
            RegisterDefinition(grass, TerrainPointType.Grass);
            RegisterDefinition(brush, TerrainPointType.Brush);

            RemoveObsolete(TextureFolder + "/T_GrassTuft.png");
            RemoveObsolete(MaterialFolder + "/M_Grass_Patch.mat");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Ground cover generated under " + PointFolder);
        }

        static void RemoveObsolete(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
                AssetDatabase.DeleteAsset(path);
        }

        static Texture2D CreateTexture(string name, Texture2D source, TextureWrapMode wrap)
        {
            var path = TextureFolder + "/" + name + ".png";
            File.WriteAllBytes(path, source.EncodeToPNG());
            Object.DestroyImmediate(source);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = wrap;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.sRGBTexture = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D CreateNormalTexture(string name, Texture2D source)
        {
            var path = TextureFolder + "/" + name + ".png";
            File.WriteAllBytes(path, source.EncodeToPNG());
            Object.DestroyImmediate(source);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.sRGBTexture = false;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D BuildStubbleTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "T_Stubble"
            };
            var pixels = new Color[size * size];
            var random = new System.Random(9173);

            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(0f, 0f, 0f, 0f);

            var clumps = 64;
            for (var c = 0; c < clumps; c++)
            {
                var centerX = NextFloat(random) * size;
                var centerY = NextFloat(random) * size;
                var blades = 18 + random.Next(18);
                var scale = 0.7f + NextFloat(random) * 0.8f;
                var sweepAngle = 1.1f;

                for (var b = 0; b < blades; b++)
                {
                    var angle = sweepAngle + (NextFloat(random) - 0.5f) * 2.1f;
                    var length = (8f + NextFloat(random) * 20f) * scale;
                    var curve = (NextFloat(random) - 0.5f) * 0.7f;
                    var lightness = 0.6f + NextFloat(random) * 0.4f;
                    var stem = new Color(0.55f * lightness + 0.2f, 0.44f * lightness + 0.15f, 0.24f * lightness + 0.07f, 1f);

                    var steps = Mathf.Max(2, Mathf.RoundToInt(length));
                    for (var s = 0; s <= steps; s++)
                    {
                        var t = s / (float)steps;
                        var bend = curve * t * t;
                        var x = centerX + Mathf.Cos(angle + bend) * length * t;
                        var y = centerY + Mathf.Sin(angle + bend) * length * t;
                        var alpha = 0.55f + 0.45f * (1f - t * 0.2f);
                        Paint(pixels, size, size, Mathf.RoundToInt(x), Mathf.RoundToInt(y), stem, alpha);
                        Paint(pixels, size, size, Mathf.RoundToInt(x) + 1, Mathf.RoundToInt(y), stem, alpha * 0.85f);
                    }

                    Paint(
                        pixels,
                        size,
                        size,
                        Mathf.RoundToInt(centerX + Mathf.Cos(angle + curve) * length),
                        Mathf.RoundToInt(centerY + Mathf.Sin(angle + curve) * length),
                        new Color(0.85f, 0.76f, 0.54f, 1f),
                        0.9f);
                }
            }

            for (var i = 0; i < size * 6; i++)
            {
                var x = random.Next(size);
                var y = random.Next(size);
                Paint(pixels, size, size, x, y, new Color(0.58f, 0.48f, 0.28f, 1f), 0.2f);
            }

            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        static Texture2D BuildDuneNormal(int size)
        {
            var heights = new float[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                    heights[y * size + x] = Fbm(x / (float)size, y / (float)size);
            }

            var pixels = new Color[size * size];
            const float slope = 42f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var left = heights[y * size + Wrap(x - 1, size)];
                    var right = heights[y * size + Wrap(x + 1, size)];
                    var down = heights[Wrap(y - 1, size) * size + x];
                    var up = heights[Wrap(y + 1, size) * size + x];
                    var normal = new Vector3(-(right - left) * slope, 1f, -(up - down) * slope).normalized;
                    pixels[y * size + x] = new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f,
                        1f);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "T_DuneNormal"
            };
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        static float Fbm(float u, float v)
        {
            var sum = 0f;
            var amplitude = 0.5f;
            var normalization = 0f;
            var period = 6;
            for (var octave = 0; octave < 5; octave++)
            {
                sum += amplitude * PeriodicNoise(u * period, v * period, period, (uint)(octave * 7919 + 13));
                normalization += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }

            return sum / normalization;
        }

        static float PeriodicNoise(float x, float y, int period, uint seed)
        {
            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            var fx = x - x0;
            var fy = y - y0;
            var sx = fx * fx * (3f - 2f * fx);
            var sy = fy * fy * (3f - 2f * fy);

            var n00 = Lattice(x0, y0, period, seed);
            var n10 = Lattice(x0 + 1, y0, period, seed);
            var n01 = Lattice(x0, y0 + 1, period, seed);
            var n11 = Lattice(x0 + 1, y0 + 1, period, seed);
            var top = Mathf.Lerp(n00, n10, sx);
            var bottom = Mathf.Lerp(n01, n11, sx);
            return Mathf.Lerp(top, bottom, sy);
        }

        static float Lattice(int x, int y, int period, uint seed)
        {
            var wrapX = ((x % period) + period) % period;
            var wrapY = ((y % period) + period) % period;
            var hash = (uint)(wrapX * 374761393 + wrapY * 668265263) ^ seed;
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            hash ^= hash >> 16;
            return (hash & 0xFFFFFFu) / 16777215f;
        }

        static int Wrap(int value, int size)
        {
            return ((value % size) + size) % size;
        }

        static void Paint(Color[] pixels, int width, int height, int x, int y, Color color, float alpha)
        {
            x = Wrap(x, width);
            y = Wrap(y, height);
            var index = y * width + x;
            var destination = pixels[index];
            var source = Mathf.Clamp01(alpha);
            var resultAlpha = source + destination.a * (1f - source);
            if (resultAlpha <= 0.0001f)
                return;

            var rgb = (new Vector3(color.r, color.g, color.b) * source +
                       new Vector3(destination.r, destination.g, destination.b) * destination.a * (1f - source)) /
                      resultAlpha;
            pixels[index] = new Color(rgb.x, rgb.y, rgb.z, resultAlpha);
        }

        static float NextFloat(System.Random random)
        {
            return (float)random.NextDouble();
        }

        static Mesh BuildTuftMesh()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var random = new System.Random(4421);

            const int bladeCount = 14;
            for (var i = 0; i < bladeCount; i++)
            {
                var angle = NextFloat(random) * Mathf.PI * 2f;
                var radial = 0.04f + NextFloat(random) * 0.34f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var baseCenter = direction * radial + new Vector3(0f, 0.01f + NextFloat(random) * 0.03f, 0f);
                var widthAxis = new Vector3(-direction.z, 0f, direction.x);
                var halfWidth = 0.05f + NextFloat(random) * 0.045f;
                var height = 0.6f + NextFloat(random) * 0.4f;
                var lean = direction * (0.22f + NextFloat(random) * 0.48f);
                var mid = baseCenter + Vector3.up * (height * 0.55f) + lean * 0.35f;
                var tip = baseCenter + Vector3.up * height + lean;
                var midHalf = halfWidth * 0.55f;
                var normal = Vector3.Cross(widthAxis, Vector3.up).normalized;

                var start = vertices.Count;
                vertices.Add(baseCenter - widthAxis * halfWidth);
                vertices.Add(baseCenter + widthAxis * halfWidth);
                vertices.Add(mid - widthAxis * midHalf);
                vertices.Add(mid + widthAxis * midHalf);
                vertices.Add(tip - widthAxis * midHalf * 0.4f);
                vertices.Add(tip + widthAxis * midHalf * 0.4f);

                for (var n = 0; n < 6; n++)
                    normals.Add(normal);

                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 0.55f));
                uvs.Add(new Vector2(1f, 0.55f));
                uvs.Add(new Vector2(0.15f, 1f));
                uvs.Add(new Vector2(0.85f, 1f));

                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 3);
                triangles.Add(start);
                triangles.Add(start + 3);
                triangles.Add(start + 2);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
                triangles.Add(start + 5);
                triangles.Add(start + 2);
                triangles.Add(start + 5);
                triangles.Add(start + 4);
            }

            var mesh = new Mesh { name = "SM_Grass_Tuft" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildBrushMesh()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var random = new System.Random(3319);

            var mounds = 3;
            for (var m = 0; m < mounds; m++)
            {
                var center = new Vector3(
                    (NextFloat(random) - 0.5f) * 1.1f,
                    0.06f + NextFloat(random) * 0.1f,
                    (NextFloat(random) - 0.5f) * 1.1f);
                var size = new Vector3(
                    0.62f + NextFloat(random) * 0.3f,
                    0.22f + NextFloat(random) * 0.14f,
                    0.56f + NextFloat(random) * 0.28f);
                AddIcosahedron(vertices, normals, uvs, triangles, center, size, Quaternion.Euler(0f, NextFloat(random) * 360f, 0f));
            }

            var twigs = 44;
            for (var t = 0; t < twigs; t++)
            {
                var angle = NextFloat(random) * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var radial = 0.06f + NextFloat(random) * 0.78f;
                var baseCenter = direction * radial + new Vector3(0f, 0.04f + NextFloat(random) * 0.22f, 0f);
                var height = 0.36f + NextFloat(random) * 0.5f;
                var lean = direction * (0.18f + NextFloat(random) * 0.36f);
                var halfWidth = 0.008f + NextFloat(random) * 0.01f;
                var widthAxis = new Vector3(-direction.z, 0f, direction.x);
                var mid = baseCenter + Vector3.up * (height * 0.55f) + lean * 0.35f;
                var tip = baseCenter + Vector3.up * height + lean;
                var normal = Vector3.Cross(widthAxis, Vector3.up).normalized;

                var start = vertices.Count;
                vertices.Add(baseCenter - widthAxis * halfWidth);
                vertices.Add(baseCenter + widthAxis * halfWidth);
                vertices.Add(mid - widthAxis * halfWidth * 0.6f);
                vertices.Add(mid + widthAxis * halfWidth * 0.6f);
                vertices.Add(tip);

                for (var n = 0; n < 5; n++)
                    normals.Add(normal);

                for (var n = 0; n < 5; n++)
                    uvs.Add(Vector2.zero);

                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 3);
                triangles.Add(start);
                triangles.Add(start + 3);
                triangles.Add(start + 2);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
                triangles.Add(start + 4);
            }

            var mesh = new Mesh { name = "SM_Brush_Patch" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddIcosahedron(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 center,
            Vector3 size,
            Quaternion rotation)
        {
            var start = vertices.Count;
            var phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var local = new[]
            {
                new Vector3(-1f, phi, 0f), new Vector3(1f, phi, 0f),
                new Vector3(-1f, -phi, 0f), new Vector3(1f, -phi, 0f),
                new Vector3(0f, -1f, phi), new Vector3(0f, 1f, phi),
                new Vector3(0f, -1f, -phi), new Vector3(0f, 1f, -phi),
                new Vector3(phi, 0f, -1f), new Vector3(phi, 0f, 1f),
                new Vector3(-phi, 0f, -1f), new Vector3(-phi, 0f, 1f)
            };

            var radius = Mathf.Sqrt(1f + phi * phi);
            for (var i = 0; i < local.Length; i++)
            {
                var direction = local[i] / radius;
                vertices.Add(center + rotation * Vector3.Scale(direction, size));
                normals.Add((rotation * direction).normalized);
                uvs.Add(Vector2.zero);
            }

            var faces = new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            for (var i = 0; i < faces.Length; i++)
                triangles.Add(start + faces[i]);
        }

        static Material CreateGrassMaterial(string name, Shader shader, Color color)
        {
            var path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_GradientStrength", 0.4f);
            material.SetFloat("_Cull", 0f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material CreateBrushMaterial(string name)
        {
            var path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("ChasseGalerie/Lit");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", new Color(0.55f, 0.42f, 0.36f, 1f));
            material.SetFloat("_Smoothness", 0.06f);
            material.SetFloat("_Metallic", 0f);
            material.SetColor("_SnowColor", new Color(0.9f, 0.92f, 0.96f, 1f));
            material.SetFloat("_SnowStrength", 0.6f);
            material.SetFloat("_SnowStart", 0.1f);
            material.SetFloat("_SnowEnd", 0.95f);
            material.SetFloat("_Cull", 0f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static TerrainPointDefinition CreateCoverDefinition(
            string name,
            Mesh mesh,
            Material[] materials,
            TerrainPointType type,
            float minHeight,
            float maxHeight,
            float sink,
            float viewerClearRadius,
            float falloffStart,
            float falloffEnd,
            float falloffMin)
        {
            var path = PointFolder + "/" + name + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<TerrainPointDefinition>(path);
            var created = definition == null;
            if (created)
                definition = ScriptableObject.CreateInstance<TerrainPointDefinition>();

            var serialized = new SerializedObject(definition);
            serialized.FindProperty("type").enumValueIndex = (int)type;
            serialized.FindProperty("mesh").objectReferenceValue = mesh;
            serialized.FindProperty("minHeight").floatValue = minHeight;
            serialized.FindProperty("maxHeight").floatValue = maxHeight;
            serialized.FindProperty("spawnWeight").floatValue = 1f;
            serialized.FindProperty("randomSpawn").boolValue = true;
            serialized.FindProperty("useImpostor").boolValue = false;
            serialized.FindProperty("groundSink").floatValue = sink;
            serialized.FindProperty("maxRenderDistance").floatValue = 0f;
            serialized.FindProperty("viewerClearRadius").floatValue = viewerClearRadius;
            serialized.FindProperty("distanceFalloffStart").floatValue = falloffStart;
            serialized.FindProperty("distanceFalloffEnd").floatValue = falloffEnd;
            serialized.FindProperty("distanceFalloffMin").floatValue = falloffMin;
            serialized.FindProperty("castsShadows").boolValue = false;

            var materialArray = serialized.FindProperty("materials");
            materialArray.arraySize = materials.Length;
            for (var i = 0; i < materials.Length; i++)
                materialArray.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
            serialized.FindProperty("material").objectReferenceValue = materials[0];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (created)
                AssetDatabase.CreateAsset(definition, path);
            else
                EditorUtility.SetDirty(definition);

            return definition;
        }

        static void ConfigureTerrainMaterial(Texture2D stubble, Texture2D dune)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(TerrainMaterialPath);
            if (material == null)
                return;

            material.SetTexture("_CoverTex", stubble);
            material.SetVector("_CoverTiling", new Vector4(0.09f, 0.09f, 0f, 0f));
            material.SetColor("_CoverColor", new Color(0.74f, 0.62f, 0.42f, 1f));
            material.SetFloat("_CoverStrength", 0.75f);
            material.SetVector("_CoverPatchTiling", new Vector4(0.012f, 0.012f, 0f, 0f));
            material.SetFloat("_CoverPatchThreshold", 0.42f);
            material.SetFloat("_CoverPatchSoftness", 0.1f);

            material.SetTexture("_DuneTex", dune);
            material.SetVector("_DuneTiling", new Vector4(0.016f, 0.032f, 0f, 0f));
            material.SetFloat("_DuneStrength", 0.5f);
            material.SetVector("_DuneTiling2", new Vector4(0.05f, 0.09f, 0f, 0f));
            material.SetFloat("_DuneStrength2", 0.18f);

            material.SetVector("_MainTiling", new Vector4(7f, 7f, 0f, 0f));
            material.SetVector("_VariationTiling", new Vector4(8f, 8f, 0f, 0f));
            material.SetVector("_NormalTiling", new Vector4(10f, 10f, 0f, 0f));
            material.SetVector("_SlopeTiling", new Vector4(6f, 6f, 0f, 0f));
            material.SetVector("_HighTiling", new Vector4(7f, 7f, 0f, 0f));
            EditorUtility.SetDirty(material);
        }

        static void RegisterDefinition(TerrainPointDefinition definition, TerrainPointType type)
        {
            var palette = AssetDatabase.LoadAssetAtPath<TerrainPointPalette>(PalettePath);
            if (palette == null)
                return;

            var serialized = new SerializedObject(palette);
            var definitions = serialized.FindProperty("definitions");
            var found = false;
            for (var i = 0; i < definitions.arraySize; i++)
            {
                if (definitions.GetArrayElementAtIndex(i).objectReferenceValue != definition)
                    continue;

                found = true;
                break;
            }

            if (!found)
            {
                definitions.arraySize++;
                definitions.GetArrayElementAtIndex(definitions.arraySize - 1).objectReferenceValue = definition;
            }

            var rules = serialized.FindProperty("typeRules");
            var hasRule = false;
            for (var i = 0; i < rules.arraySize; i++)
            {
                var element = rules.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative("type").enumValueIndex != (int)type)
                    continue;

                hasRule = true;
                element.FindPropertyRelative("baseProbability").floatValue = 0f;
                break;
            }

            if (!hasRule)
            {
                rules.arraySize++;
                var element = rules.GetArrayElementAtIndex(rules.arraySize - 1);
                element.FindPropertyRelative("type").enumValueIndex = (int)type;
                element.FindPropertyRelative("baseProbability").floatValue = 0f;
                element.FindPropertyRelative("clusterStrength").floatValue = 0f;
                element.FindPropertyRelative("clusterDecay").floatValue = 1f;
                element.FindPropertyRelative("clusterRadius").floatValue = 0f;
                element.FindPropertyRelative("cooldownPoints").intValue = 0;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(palette);
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            var path = MeshFolder + "/" + name + ".asset";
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

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
