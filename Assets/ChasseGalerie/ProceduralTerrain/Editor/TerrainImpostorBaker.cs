using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainImpostorBaker
    {
        const int Resolution = 96;
        static readonly Color BackgroundColor = new Color(0.5f, 0.5f, 0.5f, 1f);

        public static Texture2D BakeAndSave(TerrainPointDefinition definition)
        {
            if (definition == null || definition.Mesh == null)
                return null;

            var texture = Bake(definition);
            if (texture == null)
                return null;

            var sourcePath = AssetDatabase.GetAssetPath(definition);
            var folder = string.IsNullOrEmpty(sourcePath)
                ? "Assets/ChasseGalerie/ProceduralTerrain/Demo/Points/Impostors"
                : Path.Combine(Path.GetDirectoryName(sourcePath) ?? "Assets", "Impostors").Replace('\\', '/');
            EnsureFolder(folder);

            var fileName = SanitizeFileName(definition.name) + "_Impostor.png";
            var path = Path.Combine(folder, fileName).Replace('\\', '/');
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ConfigureImporter(path);

            var impostor = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (impostor == null)
                return null;

            var meshBounds = definition.Mesh.bounds;
            var extent = Mathf.Max(meshBounds.size.x, meshBounds.size.y, meshBounds.size.z);
            var canvasSize = Mathf.Max(0.1f, extent * 1.12f);
            definition.SetImpostor(impostor, new Vector2(canvasSize, canvasSize));
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            return impostor;
        }

        public static Texture2D Bake(TerrainPointDefinition definition)
        {
            var mesh = definition.Mesh;
            if (mesh == null)
                return null;

            var colorShader = Shader.Find("Universal Render Pipeline/Lit");
            if (colorShader == null)
                colorShader = Shader.Find("Standard");
            var maskShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (maskShader == null)
                maskShader = Shader.Find("Unlit/Color");
            if (colorShader == null || maskShader == null)
                return null;

            var colorMaterial = new Material(colorShader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };
            var maskMaterial = new Material(maskShader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };

            if (colorMaterial.HasProperty("_BaseColor"))
                colorMaterial.SetColor("_BaseColor", TerrainPointColors.GetColor(definition.Type));
            else if (colorMaterial.HasProperty("_Color"))
                colorMaterial.SetColor("_Color", TerrainPointColors.GetColor(definition.Type));

            if (maskMaterial.HasProperty("_BaseColor"))
                maskMaterial.SetColor("_BaseColor", Color.white);
            else if (maskMaterial.HasProperty("_Color"))
                maskMaterial.SetColor("_Color", Color.white);

            var colorPixels = RenderPixels(mesh, colorMaterial, BackgroundColor, true);
            var maskPixels = RenderPixels(mesh, maskMaterial, Color.black, false);

            Object.DestroyImmediate(colorMaterial);
            Object.DestroyImmediate(maskMaterial);

            if (colorPixels == null || maskPixels == null)
                return null;

            return Composite(definition, colorPixels, maskPixels);
        }

        static Color32[] RenderPixels(Mesh mesh, Material material, Color background, bool useLighting)
        {
            var util = new PreviewRenderUtility(false);
            var pixels = RenderPixels(util, mesh, material, background, useLighting);
            util.Cleanup();
            return pixels;
        }

        static Color32[] RenderPixels(
            PreviewRenderUtility util,
            Mesh mesh,
            Material material,
            Color background,
            bool useLighting)
        {
            var bounds = mesh.bounds;
            var center = bounds.center;
            var extent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            var distance = extent * 2.2f;

            var camera = util.camera;
            camera.orthographic = true;
            camera.orthographicSize = extent * 0.56f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = distance * 4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.transform.position = center + new Vector3(0.7f, 0.42f, -1f).normalized * distance;
            camera.transform.LookAt(center, Vector3.up);

            util.ambientColor = new Color(0.55f, 0.6f, 0.7f);

            if (useLighting && util.lights != null && util.lights.Length > 0)
            {
                var light = util.lights[0];
                light.intensity = 1.15f;
                light.transform.rotation = Quaternion.Euler(32f, -36f, 0f);
            }

            util.BeginStaticPreview(new Rect(0f, 0f, Resolution, Resolution));
            util.DrawMesh(mesh, Matrix4x4.identity, material, 0);
            util.Render(true, true);
            var preview = util.EndStaticPreview();
            if (preview == null)
                return null;

            return preview.GetPixels32();
        }

        static Texture2D Composite(TerrainPointDefinition definition, Color32[] colorPixels, Color32[] maskPixels)
        {
            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false, false);
            var pixels = new Color32[colorPixels.Length];
            var anyVisible = false;

            for (var i = 0; i < pixels.Length; i++)
            {
                var alpha = maskPixels[i].g / 255f;
                if (alpha <= 0.02f)
                {
                    pixels[i] = new Color32(0, 0, 0, 0);
                    continue;
                }

                anyVisible = true;
                var background = BackgroundColor * (1f - alpha);
                var red = Mathf.Clamp01((colorPixels[i].r / 255f - background.r) / alpha);
                var green = Mathf.Clamp01((colorPixels[i].g / 255f - background.g) / alpha);
                var blue = Mathf.Clamp01((colorPixels[i].b / 255f - background.b) / alpha);
                pixels[i] = new Color32(
                    (byte)(red * 255f),
                    (byte)(green * 255f),
                    (byte)(blue * 255f),
                    (byte)(alpha * 255f));
            }

            if (!anyVisible)
            {
                Object.DestroyImmediate(texture);
                return null;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            texture.name = definition.name + "_Impostor";
            return texture;
        }

        static void ConfigureImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 128;
            importer.SaveAndReimport();
        }

        static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var result = name;
            for (var i = 0; i < invalid.Length; i++)
                result = result.Replace(invalid[i], '_');
            return string.IsNullOrEmpty(result) ? "Impostor" : result;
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
