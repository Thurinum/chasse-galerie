using ChasseGalerie.ProceduralTerrain;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.Terrain.EditorTools
{
    public sealed class TerrainMapWindow : EditorWindow
    {
        const float MinScale = 0.01f;
        const float MaxScale = 8f;

        [SerializeField] TerrainPack pack;
        [SerializeField] ProceduralTerrainWorld world;
        [SerializeField] int pixelsPerChunk = 8;

        Texture2D _map;
        TerrainPack _mapSource;
        int _mapPixelsPerChunk;
        float _scale = 0.05f;
        Vector2 _centre;
        bool _showGrid = true;

        [MenuItem("Tools/Chasse Galerie/Terrain/World Map")]
        public static void Open()
        {
            var window = GetWindow<TerrainMapWindow>("Chasse Galerie Map");
            window.minSize = new Vector2(420f, 260f);
            window.Show();
        }

        void OnEnable()
        {
            if (pack == null) pack = FindPack();
            if (world == null) world = FindWorld();
            wantsMouseMove = true;
        }

        void OnGUI()
        {
            DrawToolbar();

            var area = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint) DrawMap(area);
            HandleInput(area);
            DrawHud(area);
        }

        void DrawToolbar()
        {
            if (pack != null) pack.EnsureLoaded();

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                pack = (TerrainPack)EditorGUILayout.ObjectField(pack, typeof(TerrainPack), false, GUILayout.Width(200f));
                world = (ProceduralTerrainWorld)EditorGUILayout.ObjectField(world, typeof(ProceduralTerrainWorld), true, GUILayout.Width(200f));
                if (EditorGUI.EndChangeCheck()) ResetMap();

                if (GUILayout.Button("Fit", EditorStyles.toolbarButton, GUILayout.Width(40f))) FitToCoverage();
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60f))) ResetMap();

                _showGrid = GUILayout.Toggle(_showGrid, "Grid", EditorStyles.toolbarButton, GUILayout.Width(40f));
                GUILayout.FlexibleSpace();

                if (pack != null && pack.IsLoaded)
                {
                    GUILayout.Label(pack.ChunkCount + " chunks (" + (pack.Coverage * 100f).ToString("0.0") + "%)", EditorStyles.miniLabel);
                }
            }
        }

        void DrawMap(Rect area)
        {
            EditorGUI.DrawRect(area, new Color(0.1f, 0.1f, 0.12f));

            if (pack == null)
            {
                GUI.Label(area, "Assign a Terrain Pack.", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            EnsureMap();
            if (_map == null) return;

            var worldSize = pack.WorldSizeMetres;
            var rect = new Rect(
                area.center.x - worldSize.x * _scale * 0.5f,
                area.center.y - worldSize.y * _scale * 0.5f,
                worldSize.x * _scale,
                worldSize.y * _scale);

            GUI.DrawTexture(rect, _map, ScaleMode.StretchToFill, false);

            if (_showGrid) DrawChunkGrid(rect);
            DrawViewerMarker(rect, area);
        }

        void DrawChunkGrid(Rect mapRect)
        {
            var step = 16f * pack.ChunkSizeMetres * _scale;
            if (step < 12f) return;

            Handles.BeginGUI();
            var previous = Handles.color;
            Handles.color = new Color(1f, 1f, 1f, 0.12f);

            for (var x = mapRect.x; x < mapRect.xMax; x += step)
            {
                Handles.DrawLine(new Vector3(x, mapRect.y), new Vector3(x, mapRect.yMax));
            }

            for (var y = mapRect.y; y < mapRect.yMax; y += step)
            {
                Handles.DrawLine(new Vector3(mapRect.x, y), new Vector3(mapRect.xMax, y));
            }

            Handles.color = previous;
            Handles.EndGUI();
        }

        void DrawViewerMarker(Rect mapRect, Rect area)
        {
            if (world == null || world.viewer == null) return;

            var position = world.viewer.position;
            var screen = WorldToScreen(new Vector2(position.x, position.z), mapRect);
            if (!area.Contains(screen)) return;

            Handles.BeginGUI();
            var previous = Handles.color;
            Handles.color = new Color(1f, 0.45f, 0.1f, 1f);
            Handles.DrawSolidDisc(screen, Vector3.forward, 5f);
            Handles.DrawWireDisc(screen, Vector3.forward, 9f);
            Handles.color = previous;
            Handles.EndGUI();
        }

        void HandleInput(Rect area)
        {
            var current = Event.current;
            if (!area.Contains(current.mousePosition)) return;

            if (current.type == EventType.ScrollWheel)
            {
                var anchor = ScreenToWorld(current.mousePosition);
                _scale = Mathf.Clamp(_scale * (current.delta.y > 0f ? 0.9f : 1.1f), MinScale, MaxScale);
                _centre += anchor - ScreenToWorld(current.mousePosition);
                current.Use();
                Repaint();
                return;
            }

            if (current.type == EventType.MouseDrag && current.button == 0)
            {
                _centre -= new Vector2(current.delta.x, -current.delta.y) / _scale;
                current.Use();
                Repaint();
                return;
            }

            if (current.type == EventType.MouseDown && (current.clickCount == 2 || current.button == 2))
            {
                Teleport(ScreenToWorld(current.mousePosition));
                current.Use();
            }
        }

        void Teleport(Vector2 worldPosition)
        {
            if (world == null || world.viewer == null || pack == null)
            {
                Debug.LogWarning("Assign a terrain world with a viewer before teleporting.");
                return;
            }

            var height = pack.SampleHeight(worldPosition.x, worldPosition.y);
            var target = new Vector3(worldPosition.x, height, worldPosition.y);

            Undo.RecordObject(world.viewer, "Teleport terrain viewer");
            world.viewer.position = target;

            var sceneView = SceneView.lastActiveSceneView;
            if (sceneView != null)
            {
                sceneView.LookAt(target + Vector3.up * 20f);
                sceneView.Repaint();
            }

            EditorUtility.SetDirty(world.viewer);
            Repaint();
        }

        void FitToCoverage()
        {
            if (pack == null || !pack.IsLoaded) return;

            var size = pack.WorldSizeMetres;
            var origin = pack.WorldOrigin;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var found = false;
            var chunkSize = pack.ChunkSizeMetres;

            for (var x = 0; x < size.x; x += chunkSize)
            {
                for (var y = 0; y < size.y; y += chunkSize)
                {
                    if (!pack.HasChunkAt(origin.x + x + chunkSize * 0.5f, origin.y + y + chunkSize * 0.5f)) continue;
                    found = true;
                    min = Vector2.Min(min, new Vector2(x, y));
                    max = Vector2.Max(max, new Vector2(x + chunkSize, y + chunkSize));
                }
            }

            if (!found)
            {
                _centre = origin + size * 0.5f;
                _scale = 0.05f;
                return;
            }

            min += origin;
            max += origin;
            _centre = (min + max) * 0.5f;
            _scale = Mathf.Clamp(Mathf.Min(position.width / Mathf.Max(1f, max.x - min.x), position.height / Mathf.Max(1f, max.y - min.y)) * 0.85f, MinScale, MaxScale);
        }

        void DrawHud(Rect area)
        {
            GUI.Label(new Rect(area.x + 6f, area.yMax - 20f, area.width - 12f, 18f),
                "Scroll to zoom, drag to pan, double-click or middle-click to teleport", EditorStyles.miniLabel);
        }

        Vector2 WorldToScreen(Vector2 worldPosition, Rect mapRect)
        {
            var size = pack.WorldSizeMetres;
            var origin = pack.WorldOrigin;
            var u = (worldPosition.x - origin.x) / size.x;
            var v = (worldPosition.y - origin.y) / size.y;
            return new Vector2(mapRect.x + u * mapRect.width, mapRect.yMax - v * mapRect.height);
        }

        Vector2 ScreenToWorld(Vector2 screenPosition)
        {
            var area = position;
            var topLeft = _centre + new Vector2(-area.width * 0.5f, area.height * 0.5f) / _scale;
            return new Vector2(topLeft.x + screenPosition.x / _scale, topLeft.y - screenPosition.y / _scale);
        }

        void EnsureMap()
        {
            if (_map != null && _mapSource == pack && _mapPixelsPerChunk == pixelsPerChunk) return;
            ResetMap();
            _map = BuildMap(pack, Mathf.Clamp(pixelsPerChunk, 2, 32));
            _mapSource = pack;
            _mapPixelsPerChunk = pixelsPerChunk;
        }

        void ResetMap()
        {
            if (_map != null) DestroyImmediate(_map);
            _map = null;
            _mapSource = null;
        }

        public static Texture2D BuildMap(TerrainPack source, int pixelsPerChunk)
        {
            source.EnsureLoaded();

            var chunkSize = source.ChunkSizeMetres;
            var size = source.WorldSizeMetres;
            var origin = source.WorldOrigin;
            var width = Mathf.Max(2, Mathf.RoundToInt(size.x / chunkSize * pixelsPerChunk));
            var height = Mathf.Max(2, Mathf.RoundToInt(size.y / chunkSize * pixelsPerChunk));
            var step = size.x / width;
            var relief = 0.5f / Mathf.Max(1f, step);

            var heights = new float[width * height];
            var covered = new bool[width * height];

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var worldX = origin.x + (x + 0.5f) * step;
                    var worldZ = origin.y + (y + 0.5f) * step;
                    covered[y * width + x] = source.HasChunkAt(worldX, worldZ);
                    heights[y * width + x] = covered[y * width + x] ? source.SampleHeight(worldX, worldZ) : 0f;
                }
            }

            var map = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Terrain Map",
                hideFlags = HideFlags.HideAndDontSave,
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
                    var left = Covered(covered, width, height, x - 1, y) ? heights[y * width + x - 1] : centre;
                    var right = Covered(covered, width, height, x + 1, y) ? heights[y * width + x + 1] : centre;
                    var down = Covered(covered, width, height, x, y - 1) ? heights[(y - 1) * width + x] : centre;
                    var up = Covered(covered, width, height, x, y + 1) ? heights[(y + 1) * width + x] : centre;

                    var shade = Mathf.Clamp01(0.55f + (left - right) * relief + (down - up) * relief);
                    var band = Mathf.InverseLerp(source.MinHeight, source.MaxHeight, heights[index]);
                    var tint = Color.Lerp(new Color(0.32f, 0.42f, 0.28f), new Color(0.62f, 0.62f, 0.58f), band);

                    pixels[index] = tint * shade;
                }
            }

            map.SetPixels32(pixels);
            map.Apply(false, false);
            return map;
        }

        static bool Covered(bool[] covered, int width, int height, int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return false;
            return covered[y * width + x];
        }

        static TerrainPack FindPack()
        {
            var guids = AssetDatabase.FindAssets("t:TerrainPack");
            return guids.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<TerrainPack>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        static ProceduralTerrainWorld FindWorld()
        {
            return Object.FindFirstObjectByType<ProceduralTerrainWorld>();
        }
    }
}
