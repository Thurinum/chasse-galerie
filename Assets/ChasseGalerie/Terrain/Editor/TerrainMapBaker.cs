using ChasseGalerie.Terrain;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.Terrain.EditorTools
{
    public static class TerrainMapBaker
    {
        public const string AssetPath = "Assets/ChasseGalerie/ProceduralTerrain/Heightmaps/ChasseGalerie.map.asset";
        const string PackPath = "Assets/ChasseGalerie/ProceduralTerrain/Heightmaps/ChasseGalerie Pack.asset";

        [MenuItem("Tools/Chasse Galerie/Terrain/Bake World Map")]
        public static void Bake()
        {
            var pack = AssetDatabase.LoadAssetAtPath<TerrainPack>(PackPath);
            if (pack == null)
            {
                Debug.LogError("Terrain pack not found.");
                return;
            }

            pack.EnsureLoaded();
            var texture = Build(pack, 8);
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetPath);

            if (existing == null)
            {
                AssetDatabase.CreateAsset(texture, AssetPath);
            }
            else
            {
                EditorUtility.CopySerialized(texture, existing);
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("World map baked to " + AssetPath);
        }

        public static Texture2D TryLoad()
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetPath);
        }

        public static Texture2D Build(TerrainPack pack, int pixelsPerChunk)
        {
            var chunkSize = pack.ChunkSizeMetres;
            var size = pack.SizeMetres;
            var origin = pack.Origin;
            var width = Mathf.Max(2, Mathf.RoundToInt(size.x / chunkSize * pixelsPerChunk));
            var height = Mathf.Max(2, Mathf.RoundToInt(size.y / chunkSize * pixelsPerChunk));
            var step = size.x / width;
            var relief = 0.5f / Mathf.Max(1f, step);

            var heights = new float[width * height];
            var covered = new bool[width * height];

            try
            {
                for (var y = 0; y < height; y++)
                {
                    if (y % 16 == 0)
                    {
                        var cancelled = EditorUtility.DisplayCancelableProgressBar("Baking world map", y + " / " + height + " rows", (float)y / height);
                        if (cancelled) throw new System.OperationCanceledException();
                    }

                    for (var x = 0; x < width; x++)
                    {
                        var worldX = origin.x + (x + 0.5f) * step;
                        var worldZ = origin.y + (y + 0.5f) * step;
                        var index = y * width + x;
                        covered[index] = pack.HasChunkAt(worldX, worldZ);
                        heights[index] = covered[index] ? pack.SampleHeight(worldX, worldZ) : 0f;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            var map = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "ChasseGalerie Map",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[width * height];

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var index = y * width + x;
                    if (!covered[index])
                    {
                        pixels[index] = new Color32(26, 26, 32, 255);
                        continue;
                    }

                    var centre = heights[index];
                    var left = Neighbour(covered, heights, width, height, x - 1, y, centre);
                    var right = Neighbour(covered, heights, width, height, x + 1, y, centre);
                    var down = Neighbour(covered, heights, width, height, x, y - 1, centre);
                    var up = Neighbour(covered, heights, width, height, x, y + 1, centre);

                    var shade = Mathf.Clamp01(0.55f + (left - right) * relief + (down - up) * relief);
                    var band = Mathf.InverseLerp(pack.MinHeight, pack.MaxHeight, centre);
                    var tint = Color.Lerp(new Color(0.32f, 0.42f, 0.28f), new Color(0.62f, 0.62f, 0.58f), band);

                    pixels[index] = tint * shade;
                }
            }

            map.SetPixels32(pixels);
            map.Apply(false, false);
            return map;
        }

        static float Neighbour(bool[] covered, float[] heights, int width, int height, int x, int y, float fallback)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return fallback;
            var index = y * width + x;
            return covered[index] ? heights[index] : fallback;
        }
    }
}
