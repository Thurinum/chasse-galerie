using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainDemoTextureFactory
    {
        public const int Size = 256;

        public static void CreateAll(string folderPath)
        {
            var grass = CreateGrass();
            var rock = CreateRock();
            var snow = CreateSnow();
            var variation = CreateVariation();
            var noise = CreateNoise();
            var normal = CreateNormal();

            Save(grass, Path.Combine(folderPath, "T_Grass.png"), false);
            Save(rock, Path.Combine(folderPath, "T_Rock.png"), false);
            Save(snow, Path.Combine(folderPath, "T_Snow.png"), false);
            Save(variation, Path.Combine(folderPath, "T_Variation.png"), false);
            Save(noise, Path.Combine(folderPath, "T_Noise.png"), true);
            SaveNormal(normal, Path.Combine(folderPath, "T_Normal.png"));

            Destroy(grass);
            Destroy(rock);
            Destroy(snow);
            Destroy(variation);
            Destroy(noise);
            Destroy(normal);
        }

        static Texture2D CreateGrass()
        {
            var field = new TerrainHeightField(91, 0.045f, 1f, 0f, 5, 2.01f, 0.5f, 0f, 0.8f);
            var patchField = new TerrainHeightField(177, 0.012f, 1f, 0f, 3, 2f, 0.55f, 0f, 0.5f);
            var texture = NewTexture("T_Grass");
            var pixels = new Color32[Size * Size];
            var dark = new Color(0.17f, 0.25f, 0.1f);
            var mid = new Color(0.27f, 0.39f, 0.15f);
            var light = new Color(0.4f, 0.47f, 0.22f);
            var dirt = new Color(0.28f, 0.23f, 0.15f);

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var n = field.SampleHeight(x, y) * 0.5f + 0.5f;
                    var patch = patchField.SampleHeight(x + 31, y - 17) * 0.5f + 0.5f;
                    var color = Color.Lerp(dark, light, n);
                    if (patch < 0.28f)
                        color = Color.Lerp(color, dirt, (0.28f - patch) * 3.2f);
                    else
                        color = Color.Lerp(color, mid, (patch - 0.28f) * 0.45f);

                    var variation = 0.92f + Mathf.PerlinNoise(x * 0.21f, y * 0.21f) * 0.16f;
                    pixels[y * Size + x] = color * variation;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateRock()
        {
            var field = new TerrainHeightField(303, 0.07f, 1f, 0f, 4, 2.05f, 0.52f, 0.25f, 1.1f);
            var texture = NewTexture("T_Rock");
            var pixels = new Color32[Size * Size];
            var dark = new Color(0.24f, 0.23f, 0.21f);
            var light = new Color(0.47f, 0.45f, 0.41f);

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var n = field.SampleHeight(x, y) * 0.5f + 0.5f;
                    var grain = Mathf.PerlinNoise(x * 0.6f, y * 0.6f) * 0.18f;
                    var color = Color.Lerp(dark, light, n) * (0.9f + grain);
                    pixels[y * Size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateSnow()
        {
            var field = new TerrainHeightField(404, 0.05f, 1f, 0f, 4, 2.02f, 0.5f, 0f, 0.6f);
            var texture = NewTexture("T_Snow");
            var pixels = new Color32[Size * Size];
            var shadow = new Color(0.58f, 0.65f, 0.72f);
            var bright = new Color(0.92f, 0.95f, 0.97f);

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var n = field.SampleHeight(x, y) * 0.5f + 0.5f;
                    var grain = Mathf.PerlinNoise(x * 0.32f + 5f, y * 0.32f - 4f) * 0.12f;
                    pixels[y * Size + x] = Color.Lerp(shadow, bright, n) * (0.96f + grain);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateVariation()
        {
            var field = new TerrainHeightField(505, 0.055f, 1f, 0f, 5, 2.03f, 0.56f, 0f, 0.9f);
            var texture = NewTexture("T_Variation");
            var pixels = new Color32[Size * Size];
            var moss = new Color(0.12f, 0.2f, 0.08f);
            var dry = new Color(0.32f, 0.32f, 0.14f);
            var leaf = new Color(0.22f, 0.32f, 0.1f);

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var n = field.SampleHeight(x, y) * 0.5f + 0.5f;
                    var color = Color.Lerp(moss, leaf, n);
                    if (n > 0.7f)
                        color = Color.Lerp(color, dry, (n - 0.7f) * 2.4f);
                    pixels[y * Size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateNoise()
        {
            var field = new TerrainHeightField(606, 0.028f, 1f, 0f, 5, 2.01f, 0.52f, 0.15f, 0.8f);
            var texture = NewTexture("T_Noise");
            var pixels = new Color32[Size * Size];

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var n = Mathf.Clamp01(field.SampleHeight(x, y) * 0.5f + 0.5f);
                    var value = (byte)(n * 255f);
                    pixels[y * Size + x] = new Color32(value, value, value, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateNormal()
        {
            var field = new TerrainHeightField(707, 0.09f, 1f, 0f, 4, 2.03f, 0.52f, 0f, 0.5f);
            var heights = new float[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                    heights[y * Size + x] = field.SampleHeight(x, y);
            }

            var texture = NewTexture("T_Normal");
            var pixels = new Color32[Size * Size];
            const float strength = 2.2f;

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var left = heights[y * Size + Wrap(x - 1)];
                    var right = heights[y * Size + Wrap(x + 1)];
                    var down = heights[Wrap(y - 1) * Size + x];
                    var up = heights[Wrap(y + 1) * Size + x];
                    var normal = new Vector3((left - right) * strength, (down - up) * strength, 1f).normalized;
                    pixels[y * Size + x] = new Color32(
                        (byte)((normal.x * 0.5f + 0.5f) * 255f),
                        (byte)((normal.y * 0.5f + 0.5f) * 255f),
                        (byte)((normal.z * 0.5f + 0.5f) * 255f),
                        255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static int Wrap(int value)
        {
            return (value + Size) % Size;
        }

        static Texture2D NewTexture(string name)
        {
            return new Texture2D(Size, Size, TextureFormat.RGBA32, true, false) { name = name };
        }

        static void Save(Texture2D texture, string path, bool linear)
        {
            var bytes = texture.EncodeToPNG();
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !linear;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = Size;
            importer.SaveAndReimport();
        }

        static void SaveNormal(Texture2D texture, string path)
        {
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            importer.textureType = TextureImporterType.NormalMap;
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = Size;
            importer.SaveAndReimport();
        }

        static void Destroy(Object texture)
        {
            if (texture != null)
                Object.DestroyImmediate(texture);
        }
    }
}
