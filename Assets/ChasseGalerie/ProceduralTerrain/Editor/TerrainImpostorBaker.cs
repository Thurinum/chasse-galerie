using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainImpostorBaker
    {
        const int Resolution = 96;
        static readonly Color BackgroundColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        static readonly Vector3 BakeViewDirection = new Vector3(0.7f, 0.42f, -1f).normalized;

        public static Texture2D BakeAndSave(TerrainPointDefinition definition)
        {
            if (definition == null || definition.BaseMesh == null)
                return null;

            var texture = BakeTextures(definition, out var normal);
            if (texture == null)
                return null;

            var sourcePath = AssetDatabase.GetAssetPath(definition);
            var folder = string.IsNullOrEmpty(sourcePath)
                ? "Assets/ChasseGalerie/ProceduralTerrain/Palette/Points/Impostors"
                : Path.Combine(Path.GetDirectoryName(sourcePath) ?? "Assets", "Impostors").Replace('\\', '/');
            EnsureFolder(folder);

            var baseName = SanitizeFileName(definition.name);
            var path = Path.Combine(folder, baseName + "_Impostor.png").Replace('\\', '/');
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ConfigureImporter(path);

            var impostor = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (impostor == null)
                return null;

            var emission = BuildEmission(definition);
            Texture2D emissionAsset = null;
            if (emission != null)
            {
                var emissionPath = Path.Combine(folder, baseName + "_Emission.png").Replace('\\', '/');
                File.WriteAllBytes(emissionPath, emission.EncodeToPNG());
                Object.DestroyImmediate(emission);
                AssetDatabase.ImportAsset(emissionPath, ImportAssetOptions.ForceUpdate);
                ConfigureImporter(emissionPath);
                emissionAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath);
            }

            Texture2D normalAsset = null;
            if (normal != null)
            {
                var normalPath = Path.Combine(folder, baseName + "_Normal.png").Replace('\\', '/');
                File.WriteAllBytes(normalPath, normal.EncodeToPNG());
                Object.DestroyImmediate(normal);
                AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);
                ConfigureNormalImporter(normalPath);
                normalAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            }

            var meshBounds = definition.BaseMesh.bounds;
            var extent = Mathf.Max(meshBounds.size.x, meshBounds.size.y, meshBounds.size.z);
            var canvasSize = Mathf.Max(0.1f, extent * 1.12f);
            definition.SetImpostor(impostor, new Vector2(canvasSize, canvasSize));
            definition.SetImpostorEmission(emissionAsset);
            definition.SetImpostorNormal(normalAsset);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            return impostor;
        }

        [MenuItem("Tools/Chasse Galerie/Terrain/Rebake All Impostors")]
        public static void RebakeAll()
        {
            var guids = AssetDatabase.FindAssets("t:TerrainPointDefinition");
            var baked = 0;
            for (var i = 0; i < guids.Length; i++)
            {
                var definition = AssetDatabase.LoadAssetAtPath<TerrainPointDefinition>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (definition == null || definition.BaseMesh == null || !definition.UseImpostor)
                    continue;

                if (BakeAndSave(definition) != null)
                    baked++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Rebaked {baked} impostors.");
        }

        public static Texture2D Bake(TerrainPointDefinition definition)
        {
            return BakeTextures(definition, out _);
        }

        public static Texture2D BakeTextures(TerrainPointDefinition definition, out Texture2D normal)
        {
            normal = null;
            var mesh = definition.BaseMesh;
            if (mesh == null)
                return null;

            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null)
                unlitShader = Shader.Find("Unlit/Color");
            if (unlitShader == null)
                return null;

            var maskMaterial = new Material(unlitShader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };
            SetBaseColor(maskMaterial, Color.white);

            var colorMaterials = BuildAlbedoMaterials(definition, mesh, unlitShader);
            var colorPixels = RenderPixels(mesh, colorMaterials, BackgroundColor, false);
            var maskPixels = RenderPixels(mesh, BuildMaskMaterials(mesh, maskMaterial), Color.black, false);

            for (var i = 0; i < colorMaterials.Length; i++)
                Object.DestroyImmediate(colorMaterials[i]);
            Object.DestroyImmediate(maskMaterial);

            if (colorPixels == null || maskPixels == null)
                return null;

            var texture = Composite(definition, colorPixels, maskPixels);
            if (texture == null)
                return null;

            normal = BakeNormals(definition, maskPixels);
            return texture;
        }

        static Material[] BuildAlbedoMaterials(TerrainPointDefinition definition, Mesh mesh, Shader unlitShader)
        {
            var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            var fallback = TerrainPointColors.GetColor(definition.Type);
            for (var i = 0; i < materials.Length; i++)
                materials[i] = BuildAlbedoMaterial(unlitShader, definition.GetMaterial(i), fallback);
            return materials;
        }

        static Material BuildAlbedoMaterial(Shader unlitShader, Material source, Color fallback)
        {
            var material = new Material(unlitShader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };

            var color = fallback;
            if (source != null)
            {
                if (source.HasProperty("_BaseColor"))
                    color = source.GetColor("_BaseColor");
                else if (source.HasProperty("_Color"))
                    color = source.GetColor("_Color");

                if (source.HasProperty("_BaseMap") && material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                    material.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                    material.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                }
            }

            SetBaseColor(material, color);
            return material;
        }

        static void SetBaseColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
        }

        static Material[] BuildMaskMaterials(Mesh mesh, Material mask)
        {
            var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (var i = 0; i < materials.Length; i++)
                materials[i] = mask;
            return materials;
        }

        static Texture2D BakeNormals(TerrainPointDefinition definition, Color32[] maskPixels)
        {
            var mesh = definition.BaseMesh;
            if (mesh == null || maskPixels == null)
                return null;

            var shader = Shader.Find("Hidden/ChasseGalerie/Impostor Normal Bake");
            if (shader == null)
                return null;

            GetImpostorBasis(out var right, out var up, out var forward);
            var material = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };
            material.SetVector("_BasisRight", right);
            material.SetVector("_BasisUp", up);
            material.SetVector("_BasisForward", forward);

            var normalPixels = RenderPixels(mesh, BuildMaskMaterials(mesh, material), Color.black, false);
            Object.DestroyImmediate(material);

            if (normalPixels == null)
                return null;

            return CompositeNormal(definition, normalPixels, maskPixels);
        }

        static void GetImpostorBasis(out Vector3 right, out Vector3 up, out Vector3 forward)
        {
            forward = new Vector3(BakeViewDirection.x, 0f, BakeViewDirection.z);
            if (forward.sqrMagnitude < 1e-6f)
                forward = Vector3.forward;
            forward.Normalize();

            up = Vector3.up;
            right = Vector3.Cross(forward, up);
            if (right.sqrMagnitude < 1e-6f)
                right = Vector3.right;
            right.Normalize();
        }

        static Texture2D CompositeNormal(TerrainPointDefinition definition, Color32[] normalPixels, Color32[] maskPixels)
        {
            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false, true);
            var pixels = new Color32[normalPixels.Length];
            var linearSource = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var anyVisible = false;

            for (var i = 0; i < pixels.Length; i++)
            {
                var alpha = maskPixels[i].g / 255f;
                if (alpha <= 0.02f)
                {
                    pixels[i] = new Color32(128, 128, 255, 0);
                    continue;
                }

                anyVisible = true;
                var x = normalPixels[i].r / 255f;
                var y = normalPixels[i].g / 255f;
                var z = normalPixels[i].b / 255f;
                if (linearSource)
                {
                    x = SRGBToLinear(x);
                    y = SRGBToLinear(y);
                    z = SRGBToLinear(z);
                }

                pixels[i] = new Color32(
                    (byte)(Mathf.Clamp01(x) * 255f),
                    (byte)(Mathf.Clamp01(y) * 255f),
                    (byte)(Mathf.Clamp01(z) * 255f),
                    (byte)(alpha * 255f));
            }

            if (!anyVisible)
            {
                Object.DestroyImmediate(texture);
                return null;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            texture.name = definition.name + "_Normal";
            return texture;
        }

        static float SRGBToLinear(float value)
        {
            return value <= 0.04045f ? value / 12.92f : Mathf.Pow((value + 0.055f) / 1.055f, 2.4f);
        }

        static Color32[] RenderPixels(Mesh mesh, Material[] materials, Color background, bool useLighting)
        {
            var util = new PreviewRenderUtility(false);
            var pixels = RenderPixels(util, mesh, materials, background, useLighting);
            util.Cleanup();
            return pixels;
        }

        static Color32[] RenderPixels(
            PreviewRenderUtility util,
            Mesh mesh,
            Material[] materials,
            Color background,
            bool useLighting)
        {
            ConfigureCamera(util, mesh, background);
            util.ambientColor = new Color(0.55f, 0.6f, 0.7f);

            if (useLighting && util.lights != null && util.lights.Length > 0)
            {
                var light = util.lights[0];
                light.intensity = 1.15f;
                light.transform.rotation = Quaternion.Euler(32f, -36f, 0f);
            }

            util.BeginStaticPreview(new Rect(0f, 0f, Resolution, Resolution));
            var subMeshCount = Mathf.Min(mesh.subMeshCount, materials.Length);
            for (var i = 0; i < subMeshCount; i++)
                util.DrawMesh(mesh, Matrix4x4.identity, materials[i], i);
            util.Render(true, true);
            var preview = util.EndStaticPreview();
            if (preview == null)
                return null;

            return preview.GetPixels32();
        }

        static void ConfigureCamera(PreviewRenderUtility util, Mesh mesh, Color background)
        {
            var bounds = mesh.bounds;
            var center = bounds.center;
            var extent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            var distance = extent * 2.2f;

            var camera = util.camera;
            camera.orthographic = true;
            camera.aspect = 1f;
            camera.orthographicSize = extent * 0.56f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = distance * 4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.transform.position = center + BakeViewDirection * distance;
            camera.transform.LookAt(center, Vector3.up);
        }

        static Texture2D BuildEmission(TerrainPointDefinition definition)
        {
            if (definition == null || definition.BaseMesh == null || definition.LightAttachments.Count == 0)
                return null;

            var util = new PreviewRenderUtility(false);
            ConfigureCamera(util, definition.BaseMesh, Color.black);
            var viewProjection = util.camera.projectionMatrix * util.camera.worldToCameraMatrix;
            util.Cleanup();

            var pixels = new Color32[Resolution * Resolution];
            var anyVisible = false;

            for (var attachmentIndex = 0; attachmentIndex < definition.LightAttachments.Count; attachmentIndex++)
            {
                var attachment = definition.LightAttachments[attachmentIndex];
                if (attachment.intensity <= 0f)
                    continue;

                var worldPosition = attachment.localPosition;
                var clip = viewProjection * new Vector4(worldPosition.x, worldPosition.y, worldPosition.z, 1f);
                if (clip.w <= 0.0001f)
                    continue;

                var normalized = new Vector3(clip.x / clip.w, clip.y / clip.w, clip.z / clip.w);
                if (normalized.x < -1.1f || normalized.x > 1.1f || normalized.y < -1.1f || normalized.y > 1.1f)
                    continue;

                var centerX = (normalized.x * 0.5f + 0.5f) * (Resolution - 1);
                var centerY = (normalized.y * 0.5f + 0.5f) * (Resolution - 1);
                var radius = Mathf.Clamp(6f + attachment.intensity * 2f, 4f, 24f);
                var minX = Mathf.Max(0, Mathf.FloorToInt(centerX - radius));
                var maxX = Mathf.Min(Resolution - 1, Mathf.CeilToInt(centerX + radius));
                var minY = Mathf.Max(0, Mathf.FloorToInt(centerY - radius));
                var maxY = Mathf.Min(Resolution - 1, Mathf.CeilToInt(centerY + radius));
                var color = attachment.color;
                var intensity = Mathf.Clamp01(attachment.intensity * 0.35f);

                for (var y = minY; y <= maxY; y++)
                {
                    for (var x = minX; x <= maxX; x++)
                    {
                        var dx = x - centerX;
                        var dy = y - centerY;
                        var distance = Mathf.Sqrt(dx * dx + dy * dy);
                        if (distance > radius)
                            continue;

                        var falloff = 1f - distance / radius;
                        falloff *= falloff;
                        var alpha = Mathf.Clamp01(falloff * intensity);
                        if (alpha <= 0.001f)
                            continue;

                        var index = y * Resolution + x;
                        var previous = pixels[index];
                        pixels[index] = new Color32(
                            (byte)(Mathf.Min(1f, previous.r / 255f + color.r * falloff) * 255f),
                            (byte)(Mathf.Min(1f, previous.g / 255f + color.g * falloff) * 255f),
                            (byte)(Mathf.Min(1f, previous.b / 255f + color.b * falloff) * 255f),
                            (byte)(Mathf.Max(previous.a / 255f, alpha) * 255f));
                        anyVisible = true;
                    }
                }
            }

            if (!anyVisible)
                return null;

            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false, false)
            {
                name = definition.name + "_Emission"
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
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

        static void ConfigureNormalImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.sRGBTexture = false;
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
