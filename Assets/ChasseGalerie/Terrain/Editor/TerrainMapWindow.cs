using System.Globalization;
using ChasseGalerie.ProceduralTerrain;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.Terrain.EditorTools
{
    public sealed class TerrainMapWindow : EditorWindow
    {
        const float MinScale = 0.002f;
        const float MaxScale = 20f;
        const float TeleportClearanceMetres = 120f;
        const double RepaintInterval = 0.05;
        const double WorldScanInterval = 1.0;
        const double GoogleMapsWidth = 1900.0;
        const double GoogleMapsHeight = 1000.0;
        const float SelectionMarkerRadius = 7f;
        const float SelectionGrabRadius = 13f;
        const float SelectionSurfaceMaxOffset = 50f;
        static readonly int DragControlHint = "TerrainMapWindow.Drag".GetHashCode();

        [SerializeField] TerrainPack pack;
        [SerializeField] ProceduralTerrainWorld world;
        [SerializeField] int pixelsPerChunk = 8;
        [SerializeField] bool _showTiles = true;
        [SerializeField] bool _showVillages = true;
        [SerializeField] bool _showSites = true;
        [SerializeField] bool _followViewer = true;

        Texture2D _map;
        bool _ownsMap;
        TerrainPack _mapSource;
        int _mapPixelsPerChunk;

        Texture2D _water;
        TerrainPack _waterSource;

        readonly System.Collections.Generic.List<TerrainVillage> _villages = new System.Collections.Generic.List<TerrainVillage>();
        readonly System.Collections.Generic.List<Transform> _sites = new System.Collections.Generic.List<Transform>();

        const float MaxVillageOverlaySpan = 12000f;
        const float VillagePlotSpan = 3000f;
        const int MaxVillageMarkers = 800;

        Vector2 _villageMin;
        Vector2 _villageMax;
        bool _villageQueryValid;

        float _scale = 0.05f;
        Vector2 _centre;
        bool _hasView;
        bool _showGrid = true;

        Rect _viewArea;

        bool _mouseDown;
        bool _dragging;
        Vector2 _dragStart;
        Vector2 _lastPanMouse;

        bool _movingSelection;
        bool _selectionUndoRecorded;
        Transform _selectionTarget;
        Vector2 _selectionStartMap;
        Vector3 _selectionStartLocal;
        Vector2 _selectionGrabOffset;
        float _selectionHeightOffset;
        bool _selectionFollowsSurface;

        Transform _canoeSource;
        float _canoeLengthMetres = 6f;
        float _canoeWidthMetres = 1.4f;

        double _nextRepaint;
        double _nextWorldScan;
        double _nextSiteScan;

        [MenuItem("Chasse Galerie/Terrain/World Map")]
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
            EditorApplication.update += OnEditorUpdate;
        }

        void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            ReleaseMap();
        }

        void OnEditorUpdate()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            var now = EditorApplication.timeSinceStartup;
            if (now < _nextRepaint) return;
            _nextRepaint = now + RepaintInterval;

            if (world == null && now >= _nextWorldScan)
            {
                _nextWorldScan = now + WorldScanInterval;
                world = FindWorld();
            }

            if (now >= _nextSiteScan)
            {
                _nextSiteScan = now + WorldScanInterval;
                CollectSites();
            }

            if (pack != null)
            {
                pack.EnsureLoaded();
                EnsureView();
                EnsureMap();
                EnsureWater();
            }

            Repaint();
        }

        void OnGUI()
        {
            DrawToolbar();

            var area = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            _viewArea = area;
            if (Event.current.type == EventType.Repaint) DrawMap(area);
            HandleInput(area);
            UpdateSelectionCursor(area);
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
                if (EditorGUI.EndChangeCheck())
                {
                    ResetMap();
                    _hasView = false;
                    _villageQueryValid = false;
                }

                if (GUILayout.Button("Fit", EditorStyles.toolbarButton, GUILayout.Width(40f))) FitToCoverage();
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60f))) ResetMap();

                using (new EditorGUI.DisabledScope(pack == null || !pack.IsLoaded))
                {
                    if (GUILayout.Button(new GUIContent("Google Maps", "Open the visible area in Google Maps"), EditorStyles.toolbarButton, GUILayout.Width(84f)))
                        OpenGoogleMaps();
                }

                _showGrid = GUILayout.Toggle(_showGrid, "Grid", EditorStyles.toolbarButton, GUILayout.Width(40f));
                _showTiles = GUILayout.Toggle(_showTiles, "Tiles", EditorStyles.toolbarButton, GUILayout.Width(44f));
                _showVillages = GUILayout.Toggle(_showVillages, "Villages", EditorStyles.toolbarButton, GUILayout.Width(60f));
                _showSites = GUILayout.Toggle(_showSites, "Sites", EditorStyles.toolbarButton, GUILayout.Width(44f));
                _followViewer = GUILayout.Toggle(_followViewer, "Follow", EditorStyles.toolbarButton, GUILayout.Width(52f));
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

            EnsureView();
            EnsureMap();
            if (_map == null) return;

            EnsureWater();

            if (_followViewer && world != null && world.viewer != null)
            {
                var viewer = ViewerMapPosition();
                _centre = viewer;
            }

            var rect = MapRect(area);
            GUI.DrawTexture(rect, _map, ScaleMode.StretchToFill, false);

            if (_water != null)
            {
                var previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.95f);
                GUI.DrawTexture(rect, _water, ScaleMode.StretchToFill, true);
                GUI.color = previous;
            }

            if (_showGrid) DrawChunkGrid(rect);
            if (_showTiles) DrawActiveTiles(area);
            if (_showVillages) DrawVillages(area);
            if (_showSites) DrawSites(area);
            DrawViewerMarker(area);
            DrawSelectionMarker(area);
        }

        void DrawVillages(Rect area)
        {
            if (world == null) return;

            var first = ScreenToWorld(new Vector2(area.xMin, area.yMax), area);
            var second = ScreenToWorld(new Vector2(area.xMax, area.yMin), area);
            var min = Vector2.Min(first, second);
            var max = Vector2.Max(first, second);
            var span = Mathf.Max(max.x - min.x, max.y - min.y);

            if (span > MaxVillageOverlaySpan)
            {
                _villages.Clear();
                _villageQueryValid = false;
                return;
            }

            if (!_villageQueryValid ||
                (min - _villageMin).sqrMagnitude > 400f ||
                (max - _villageMax).sqrMagnitude > 400f)
            {
                world.GetVillages(min, max, _villages);
                _villageMin = min;
                _villageMax = max;
                _villageQueryValid = true;
            }

            if (_villages.Count == 0) return;

            var drawPlots = span <= VillagePlotSpan && _villages.Count <= MaxVillageMarkers;
            var drawRoads = span <= 6000f;
            var markers = Mathf.Min(_villages.Count, MaxVillageMarkers);

            Handles.BeginGUI();
            var previous = Handles.color;

            for (var i = 0; i < markers; i++)
            {
                var village = _villages[i];
                var centre = WorldToScreen(village.Center, area);
                var radius = Mathf.Max(3f, village.Radius * _scale);

                Handles.color = new Color(1f, 0.78f, 0.35f, 0.35f);
                DrawCircle(centre, radius, 32);

                Handles.color = new Color(1f, 0.86f, 0.5f, 0.95f);
                if (drawRoads)
                {
                    for (var r = 0; r < village.Roads.Length; r++)
                    {
                        var road = village.Roads[r];
                        var a = WorldToScreen(road.Start, area);
                        var b = WorldToScreen(road.End, area);
                        Handles.DrawAAPolyLine(2f, (Vector3)a, (Vector3)b);
                    }
                }

                if (!drawPlots)
                    continue;

                for (var p = 0; p < village.Plots.Length; p++)
                {
                    var plot = village.Plots[p];
                    var size = Mathf.Max(1.5f, plot.FootprintRadius * _scale * 0.6f);
                    var point = WorldToScreen(plot.Position, area);
                    Handles.color = plot.Landmark
                        ? new Color(1f, 0.55f, 0.2f, 0.95f)
                        : new Color(0.95f, 0.95f, 0.9f, 0.8f);
                    Handles.DrawSolidDisc(point, Vector3.forward, size);
                }
            }

            Handles.color = previous;
            Handles.EndGUI();
        }

        void DrawSites(Rect area)
        {
            if (world == null || _sites.Count == 0)
                return;

            var style = EditorStyles.whiteMiniLabel;
            Handles.BeginGUI();
            var previousColor = Handles.color;

            for (var i = 0; i < _sites.Count; i++)
            {
                var site = _sites[i];
                if (site == null) continue;

                var local = world.transform.InverseTransformPoint(site.position);
                var screen = WorldToScreen(new Vector2(local.x, local.z), area);
                if (!area.Contains(screen)) continue;

                Handles.color = new Color(1f, 0.9f, 0.45f, 0.9f);
                Handles.DrawSolidDisc(screen, Vector3.forward, 2.5f);

                var label = new GUIContent(site.name);
                var size = style.CalcSize(label);
                var rect = new Rect(screen.x - size.x * 0.5f, screen.y - size.y - 4f, size.x, size.y);
                EditorGUI.DropShadowLabel(rect, label, style);
            }

            Handles.color = previousColor;
            Handles.EndGUI();
        }

        void DrawSelectionMarker(Rect area)
        {
            if (Application.isPlaying || world == null)
                return;

            var target = Selection.activeTransform;
            if (!IsMapSelection(target))
                return;

            var screen = SelectionScreenPosition(target, area);
            if (!area.Contains(screen))
                return;

            Handles.BeginGUI();
            var previous = Handles.color;

            Handles.color = new Color(0.25f, 0.85f, 1f, _movingSelection ? 0.35f : 0.18f);
            Handles.DrawSolidDisc(screen, Vector3.forward, SelectionMarkerRadius + 6f);

            Handles.color = _movingSelection ? Color.white : new Color(0.35f, 0.9f, 1f, 0.95f);
            DrawCircle(screen, SelectionMarkerRadius, 40);

            var tick = SelectionMarkerRadius + 4f;
            Handles.DrawLine(
                new Vector3(screen.x - tick, screen.y),
                new Vector3(screen.x - SelectionMarkerRadius, screen.y));
            Handles.DrawLine(
                new Vector3(screen.x + SelectionMarkerRadius, screen.y),
                new Vector3(screen.x + tick, screen.y));
            Handles.DrawLine(
                new Vector3(screen.x, screen.y - tick),
                new Vector3(screen.x, screen.y - SelectionMarkerRadius));
            Handles.DrawLine(
                new Vector3(screen.x, screen.y + SelectionMarkerRadius),
                new Vector3(screen.x, screen.y + tick));

            Handles.color = new Color(1f, 1f, 1f, 0.95f);
            Handles.DrawSolidDisc(screen, Vector3.forward, 2.5f);

            Handles.color = previous;
            Handles.EndGUI();

            var label = new GUIContent(target.name);
            var style = EditorStyles.whiteMiniLabel;
            var size = style.CalcSize(label);
            var labelRect = new Rect(
                screen.x - size.x * 0.5f,
                screen.y + SelectionMarkerRadius + 5f,
                size.x,
                size.y);
            EditorGUI.DropShadowLabel(labelRect, label, style);
        }

        Vector2 SelectionScreenPosition(Transform target, Rect area)
        {
            var local = world.transform.InverseTransformPoint(target.position);
            return WorldToScreen(new Vector2(local.x, local.z), area);
        }

        static bool IsMapSelection(Transform target)
        {
            if (target == null)
                return false;

            var scene = target.gameObject.scene;
            return scene.IsValid();
        }

        void UpdateSelectionCursor(Rect area)
        {
            if (_movingSelection)
            {
                EditorGUIUtility.AddCursorRect(area, MouseCursor.MoveArrow);
                return;
            }

            if (Application.isPlaying || world == null)
                return;

            var target = Selection.activeTransform;
            if (!IsMapSelection(target))
                return;

            var screen = SelectionScreenPosition(target, area);
            var rect = new Rect(
                screen.x - SelectionGrabRadius,
                screen.y - SelectionGrabRadius,
                SelectionGrabRadius * 2f,
                SelectionGrabRadius * 2f);
            if (!rect.Contains(Event.current.mousePosition))
                return;

            EditorGUIUtility.AddCursorRect(rect, MouseCursor.MoveArrow);
        }

        bool BeginSelectionMove(Rect area, Vector2 mousePosition)
        {
            if (Application.isPlaying || world == null)
                return false;

            var target = Selection.activeTransform;
            if (!IsMapSelection(target) || target == world.transform)
                return false;

            var local = world.transform.InverseTransformPoint(target.position);
            var mapPosition = new Vector2(local.x, local.z);
            if ((mousePosition - WorldToScreen(mapPosition, area)).sqrMagnitude >
                SelectionGrabRadius * SelectionGrabRadius)
                return false;

            _movingSelection = true;
            _selectionUndoRecorded = false;
            _selectionTarget = target;
            _selectionStartMap = mapPosition;
            _selectionStartLocal = local;
            _selectionGrabOffset = ScreenToWorld(mousePosition, area) - mapPosition;
            _selectionFollowsSurface = TrySurfaceWorldHeight(mapPosition, out var surface) &&
                                       Mathf.Abs(target.position.y - surface) <= SelectionSurfaceMaxOffset;
            _selectionHeightOffset = _selectionFollowsSurface ? target.position.y - surface : 0f;

            return true;
        }

        void MoveSelection(Vector2 mapPosition)
        {
            var target = _selectionTarget;
            if (target == null)
            {
                _movingSelection = false;
                return;
            }

            var local = _selectionStartLocal + new Vector3(
                mapPosition.x - _selectionGrabOffset.x - _selectionStartMap.x,
                0f,
                mapPosition.y - _selectionGrabOffset.y - _selectionStartMap.y);

            var position = world.transform.TransformPoint(local);
            if (_selectionFollowsSurface &&
                TrySurfaceWorldHeight(new Vector2(local.x, local.z), out var surface))
                position.y = surface + _selectionHeightOffset;

            if (!_selectionUndoRecorded)
            {
                Undo.RecordObject(target, "Move selected object");
                _selectionUndoRecorded = true;
            }

            target.position = position;
            EditorUtility.SetDirty(target);
        }

        void EndSelectionMove()
        {
            _movingSelection = false;
            _selectionUndoRecorded = false;
            _selectionTarget = null;
        }

        bool TrySurfaceWorldHeight(Vector2 mapPosition, out float worldHeight)
        {
            worldHeight = 0f;
            if (pack == null || world == null)
                return false;

            pack.EnsureLoaded();
            if (!pack.IsLoaded)
                return false;

            var local = new Vector3(mapPosition.x, SurfaceHeight(mapPosition), mapPosition.y);
            worldHeight = world.transform.TransformPoint(local).y;
            return true;
        }

        static void DrawCircle(Vector2 centre, float radius, int segments)
        {
            for (var i = 0; i < segments; i++)
            {
                var a = i * Mathf.PI * 2f / segments;
                var b = (i + 1) * Mathf.PI * 2f / segments;
                Handles.DrawLine(
                    centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    centre + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius);
            }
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

        void DrawActiveTiles(Rect area)
        {
            if (world == null) return;

            var count = world.ActiveTileCount;
            if (count == 0) return;

            var tileSize = world.tileSize;
            Handles.BeginGUI();
            var previous = Handles.color;

            for (var i = 0; i < count; i++)
            {
                var tile = world.GetActiveTile(i);
                if (tile == null || tile.IsDisposed) continue;

                var min = new Vector2(tile.Coordinate.x * tileSize, tile.Coordinate.y * tileSize);
                var max = new Vector2(min.x + tileSize, min.y + tileSize);
                var bottomLeft = WorldToScreen(min, area);
                var topRight = WorldToScreen(max, area);

                var left = Mathf.Min(bottomLeft.x, topRight.x);
                var top = Mathf.Min(bottomLeft.y, topRight.y);
                var width = Mathf.Max(1.5f, Mathf.Abs(topRight.x - bottomLeft.x));
                var height = Mathf.Max(1.5f, Mathf.Abs(topRight.y - bottomLeft.y));
                var rect = new Rect(left, top, width, height);
                if (!rect.Overlaps(area)) continue;

                if (tile.HasMesh)
                {
                    Handles.DrawSolidRectangleWithOutline(
                        rect,
                        new Color(0.35f, 1f, 0.65f, 0.10f),
                        new Color(0.35f, 1f, 0.65f, 0.55f));
                }
                else
                {
                    Handles.DrawSolidRectangleWithOutline(
                        rect,
                        new Color(1f, 0.7f, 0.2f, 0.14f),
                        new Color(1f, 0.7f, 0.2f, 0.7f));
                }
            }

            Handles.color = previous;
            Handles.EndGUI();
        }

        void DrawViewerMarker(Rect area)
        {
            if (world == null || world.viewer == null) return;

            var mapPosition = ViewerMapPosition();
            var screen = WorldToScreen(mapPosition, area);
            if (!area.Contains(screen)) return;

            EnsureCanoeFootprint();

            var forward3 = world.transform.InverseTransformDirection(world.viewer.forward);
            var forward = new Vector2(forward3.x, -forward3.z);
            if (forward.sqrMagnitude < 0.0001f) forward = new Vector2(0f, -1f);
            forward.Normalize();
            var side = new Vector2(-forward.y, forward.x);

            var lengthPx = Mathf.Max(9f, _canoeLengthMetres * _scale);
            var widthPx = Mathf.Max(3f, _canoeWidthMetres * _scale);
            var halfLength = lengthPx * 0.5f;
            var halfWidth = widthPx * 0.5f;

            var bow = screen + forward * halfLength;
            var stern = screen - forward * halfLength;
            var starboardFore = screen + forward * (halfLength * 0.18f) + side * halfWidth;
            var starboardAft = screen - forward * (halfLength * 0.28f) + side * (halfWidth * 0.9f);
            var portAft = screen - forward * (halfLength * 0.28f) - side * (halfWidth * 0.9f);
            var portFore = screen + forward * (halfLength * 0.18f) - side * halfWidth;

            Handles.BeginGUI();
            var previous = Handles.color;

            Handles.color = new Color(0.02f, 0.02f, 0.04f, 0.95f);
            Handles.DrawAAConvexPolygon(
                ScaleAround(bow, screen, 1.18f),
                ScaleAround(starboardFore, screen, 1.18f),
                ScaleAround(starboardAft, screen, 1.18f),
                ScaleAround(stern, screen, 1.18f),
                ScaleAround(portAft, screen, 1.18f),
                ScaleAround(portFore, screen, 1.18f));

            Handles.color = new Color(1f, 0.5f, 0.12f, 0.95f);
            Handles.DrawAAConvexPolygon(bow, starboardFore, starboardAft, stern, portAft, portFore);

            Handles.color = new Color(1f, 1f, 1f, 0.9f);
            Handles.DrawSolidDisc(screen + forward * (halfLength * 0.55f), Vector3.forward, Mathf.Max(1.2f, widthPx * 0.16f));

            Handles.color = previous;
            Handles.EndGUI();
        }

        static Vector2 ScaleAround(Vector2 point, Vector2 centre, float scale)
        {
            return centre + (point - centre) * scale;
        }

        void EnsureCanoeFootprint()
        {
            if (world == null || world.viewer == null || world.viewer == _canoeSource) return;

            _canoeSource = world.viewer;
            _canoeLengthMetres = 6f;
            _canoeWidthMetres = 1.4f;

            var body = world.viewer.GetComponentInParent<Rigidbody>();
            var root = body != null ? body.transform : world.viewer.root;
            var renderers = root.GetComponentsInChildren<Renderer>();
            var bestArea = 0f;

            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;

                var size = renderer.bounds.size;
                var area = size.x * size.z;
                if (area <= bestArea) continue;

                bestArea = area;
                _canoeLengthMetres = Mathf.Max(size.x, size.z);
                _canoeWidthMetres = Mathf.Max(0.2f, Mathf.Min(size.x, size.z));
            }
        }

        void HandleInput(Rect area)
        {
            var current = Event.current;
            var controlId = GUIUtility.GetControlID(DragControlHint, FocusType.Passive);

            if (_movingSelection)
            {
                if (current.type == EventType.MouseDrag && current.button == 0)
                {
                    MoveSelection(ScreenToWorld(current.mousePosition, area));
                    current.Use();
                    Repaint();
                    return;
                }

                if (current.type == EventType.MouseUp && current.button == 0)
                {
                    EndSelectionMove();
                    if (GUIUtility.hotControl == controlId) GUIUtility.hotControl = 0;
                    current.Use();
                    return;
                }

                if (current.type == EventType.MouseLeaveWindow || current.type == EventType.Ignore)
                {
                    EndSelectionMove();
                    return;
                }
            }

            if (current.type == EventType.MouseUp && current.button == 0)
            {
                _mouseDown = false;
                _dragging = false;
                if (GUIUtility.hotControl == controlId) GUIUtility.hotControl = 0;
                return;
            }

            if (current.type == EventType.MouseDrag && current.button == 0 && _mouseDown)
            {
                if (!_dragging)
                {
                    if ((current.mousePosition - _dragStart).sqrMagnitude < 9f) return;
                    _dragging = true;
                    _followViewer = false;
                }

                var delta = current.mousePosition - _lastPanMouse;
                _lastPanMouse = current.mousePosition;
                _centre -= new Vector2(delta.x, -delta.y) / _scale;
                current.Use();
                Repaint();
                return;
            }

            if (current.type == EventType.MouseMove && _mouseDown)
            {
                var delta = current.mousePosition - _lastPanMouse;
                _lastPanMouse = current.mousePosition;

                if (!_dragging)
                {
                    if ((current.mousePosition - _dragStart).sqrMagnitude < 9f) return;
                    _dragging = true;
                    _followViewer = false;
                }

                _centre -= new Vector2(delta.x, -delta.y) / _scale;
                Repaint();
                return;
            }

            if (!area.Contains(current.mousePosition)) return;

            if (current.type == EventType.ScrollWheel)
            {
                var before = ScreenToWorld(current.mousePosition, area);
                var factor = current.delta.y > 0f ? 1f / 1.15f : 1.15f;
                _scale = Mathf.Clamp(_scale * factor, MinScale, MaxScale);
                var after = ScreenToWorld(current.mousePosition, area);
                _centre += before - after;
                current.Use();
                Repaint();
                return;
            }

            if (current.type == EventType.MouseDown && current.button == 2)
            {
                Teleport(ScreenToWorld(current.mousePosition, area));
                current.Use();
                return;
            }

            if (current.type == EventType.MouseDown && current.button == 0)
            {
                if (BeginSelectionMove(area, current.mousePosition))
                {
                    _mouseDown = false;
                    _dragging = false;
                    GUIUtility.hotControl = controlId;
                    current.Use();
                    return;
                }

                if (current.clickCount >= 2)
                {
                    _mouseDown = false;
                    _dragging = false;
                    Teleport(ScreenToWorld(current.mousePosition, area));
                    current.Use();
                    return;
                }

                _mouseDown = true;
                _dragging = false;
                _dragStart = current.mousePosition;
                _lastPanMouse = current.mousePosition;
                GUIUtility.hotControl = controlId;
            }
        }

        void Teleport(Vector2 mapPosition)
        {
            if (world == null || world.viewer == null || pack == null)
            {
                Debug.LogWarning("Assign a terrain world with a viewer before teleporting.");
                return;
            }

            pack.EnsureLoaded();
            var height = SurfaceHeight(mapPosition);
            var local = new Vector3(mapPosition.x, height + TeleportClearanceMetres, mapPosition.y);
            var target = world.transform.TransformPoint(local);

            _followViewer = false;

            if (Application.isPlaying)
                TeleportCanoe(target);
            else
                TeleportEditorViewer(target);

            var sceneView = SceneView.lastActiveSceneView;
            if (sceneView != null)
            {
                sceneView.LookAt(target + Vector3.up * 20f);
                sceneView.Repaint();
            }

            Repaint();
        }

        float SurfaceHeight(Vector2 mapPosition)
        {
            var height = pack.SampleHeight(mapPosition.x, mapPosition.y);
            var water = pack.WaterTiles;

            if (water != null && water.TrySample(mapPosition.x, mapPosition.y, out var level))
            {
                var surface = level + (world != null ? world.waterSurfaceOffset : 0.35f);
                height = Mathf.Max(height, surface);
            }

            return height;
        }

        void TeleportCanoe(Vector3 target)
        {
            var body = world.viewer.GetComponentInParent<Rigidbody>();

            if (body == null)
            {
                world.viewer.position = target;
                return;
            }

            body.position = target;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;

            Physics.SyncTransforms();
        }

        void TeleportEditorViewer(Vector3 target)
        {
            Undo.RecordObject(world.viewer, "Teleport terrain viewer");
            world.viewer.position = target;
            EditorUtility.SetDirty(world.viewer);
        }

        void FitToCoverage(bool keepFollow = false)
        {
            if (pack == null || !pack.IsLoaded) return;

            if (!keepFollow) _followViewer = false;
            _hasView = true;

            var size = pack.SizeMetres;
            var origin = pack.Origin;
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
            var spanX = Mathf.Max(1f, max.x - min.x);
            var spanY = Mathf.Max(1f, max.y - min.y);
            _scale = Mathf.Clamp(
                Mathf.Min(position.width / spanX, position.height / spanY) * 0.85f,
                MinScale,
                MaxScale);
        }

        void OpenGoogleMaps()
        {
            if (pack == null)
            {
                Debug.LogWarning("Assign a terrain pack before opening Google Maps.");
                return;
            }

            pack.EnsureLoaded();
            if (!pack.IsLoaded)
            {
                Debug.LogWarning("The terrain pack could not be opened, so its geography is unknown.");
                return;
            }

            EnsureView();

            var viewport = _viewArea.width > 1f && _viewArea.height > 1f
                ? _viewArea
                : new Rect(0f, 22f, Mathf.Max(1f, position.width), Mathf.Max(1f, position.height - 44f));

            var first = ScreenToWorld(new Vector2(viewport.xMin, viewport.yMax), viewport);
            var second = ScreenToWorld(new Vector2(viewport.xMax, viewport.yMin), viewport);
            var origin = pack.Origin;
            var min = Vector2.Max(Vector2.Min(first, second), origin);
            var max = Vector2.Min(Vector2.Max(first, second), origin + pack.SizeMetres);

            if (max.x - min.x > 1f && max.y - min.y > 1f && TryAreaUrl(min, max, out var url))
            {
                Application.OpenURL(url);
                return;
            }

            var corner = new Vector2(min.x, max.y);
            if (!TryLatLon(corner, out var latitude, out var longitude))
            {
                corner = new Vector2(origin.x, origin.y + pack.SizeMetres.y);
                if (!TryLatLon(corner, out latitude, out longitude))
                {
                    Debug.LogWarning("The terrain pack has no geographic origin, so Google Maps cannot be opened.");
                    return;
                }
            }

            Application.OpenURL(MapUrl(latitude, longitude, 13));
        }

        bool TryAreaUrl(Vector2 min, Vector2 max, out string url)
        {
            url = null;

            var minLat = double.PositiveInfinity;
            var minLon = double.PositiveInfinity;
            var maxLat = double.NegativeInfinity;
            var maxLon = double.NegativeInfinity;
            var found = false;

            for (var y = 0; y < 3; y++)
            {
                for (var x = 0; x < 3; x++)
                {
                    var point = new Vector2(
                        Mathf.Lerp(min.x, max.x, x * 0.5f),
                        Mathf.Lerp(min.y, max.y, y * 0.5f));

                    if (!TryLatLon(point, out var latitude, out var longitude))
                        continue;

                    found = true;
                    minLat = System.Math.Min(minLat, latitude);
                    minLon = System.Math.Min(minLon, longitude);
                    maxLat = System.Math.Max(maxLat, latitude);
                    maxLon = System.Math.Max(maxLon, longitude);
                }
            }

            if (!found) return false;

            var spanLon = maxLon - minLon;
            var spanLat = maxLat - minLat;
            if (spanLon <= 1e-6 || spanLat <= 1e-6) return false;

            var centreLat = (minLat + maxLat) * 0.5;
            var centreLon = (minLon + maxLon) * 0.5;
            var cosLat = System.Math.Cos(centreLat * System.Math.PI / 180.0);
            if (cosLat <= 1e-3) return false;

            var zoomLon = Mathf.Log((float)(360.0 * GoogleMapsWidth / (256.0 * spanLon)), 2f);
            var zoomLat = Mathf.Log((float)(360.0 * GoogleMapsHeight * cosLat / (256.0 * spanLat)), 2f);
            var zoom = Mathf.Min(zoomLon, zoomLat);
            if (float.IsNaN(zoom) || float.IsInfinity(zoom)) return false;

            url = MapUrl(centreLat, centreLon, Mathf.Clamp(Mathf.RoundToInt(zoom), 3, 19));
            return true;
        }

        bool TryLatLon(Vector2 mapPosition, out double latitude, out double longitude)
        {
            latitude = 0.0;
            longitude = 0.0;

            var east = pack.OriginEast + (mapPosition.x - pack.Origin.x);
            var north = pack.OriginNorth + (mapPosition.y - pack.Origin.y);
            if (System.Math.Abs(east) < 1.0 && System.Math.Abs(north) < 1.0)
                return false;

            TerrainGeoProjection.Unproject(east, north, out latitude, out longitude);
            return !double.IsNaN(latitude) && !double.IsInfinity(latitude) &&
                   !double.IsNaN(longitude) && !double.IsInfinity(longitude) &&
                   System.Math.Abs(latitude) <= 85.0;
        }

        static string MapUrl(double latitude, double longitude, int zoom)
        {
            return "https://www.google.com/maps/@?api=1&map_action=map&center=" +
                   latitude.ToString("0.######", CultureInfo.InvariantCulture) + "," +
                   longitude.ToString("0.######", CultureInfo.InvariantCulture) + "&zoom=" + zoom;
        }

        void DrawHud(Rect area)
        {
            var text = "Scroll to zoom  ·  Drag to pan  ·  Double-click or middle-click to teleport";
            if (!Application.isPlaying && Selection.activeTransform != null)
                text += "  ·  Drag the marker to move the selection";
            if (world != null && _showTiles)
                text += "  ·  " + world.ActiveTileCount + " tiles";

            GUI.Label(new Rect(area.x + 6f, area.yMax - 20f, area.width - 12f, 18f), text, EditorStyles.miniLabel);
        }

        void EnsureView()
        {
            if (_hasView || pack == null) return;
            FitToCoverage(true);
        }

        Rect MapRect(Rect area)
        {
            var size = pack.SizeMetres;
            var origin = pack.Origin;
            var topLeft = WorldToScreen(new Vector2(origin.x, origin.y + size.y), area);
            return new Rect(topLeft.x, topLeft.y, size.x * _scale, size.y * _scale);
        }

        Vector2 ViewerMapPosition()
        {
            var position = world.viewer.position;
            var local = world.transform.InverseTransformPoint(position);
            return new Vector2(local.x, local.z);
        }

        Vector2 WorldToScreen(Vector2 mapPosition, Rect area)
        {
            return new Vector2(
                area.center.x + (mapPosition.x - _centre.x) * _scale,
                area.center.y - (mapPosition.y - _centre.y) * _scale);
        }

        Vector2 ScreenToWorld(Vector2 screenPosition, Rect area)
        {
            return new Vector2(
                _centre.x + (screenPosition.x - area.center.x) / _scale,
                _centre.y - (screenPosition.y - area.center.y) / _scale);
        }

        void EnsureMap()
        {
            if (_map != null && _mapSource == pack && _mapPixelsPerChunk == pixelsPerChunk) return;
            ResetMap();

            var baked = TerrainMapBaker.TryLoad();
            if (baked != null)
            {
                _map = baked;
                _ownsMap = false;
            }
            else
            {
                _map = BuildMap(pack, Mathf.Clamp(pixelsPerChunk, 2, 32));
                _ownsMap = true;
            }

            _mapSource = pack;
            _mapPixelsPerChunk = pixelsPerChunk;
        }

        void EnsureWater()
        {
            if (_map == null) return;
            if (_water != null && _waterSource == pack && _water.width == _map.width && _water.height == _map.height) return;

            if (_water != null) DestroyImmediate(_water);
            _water = BuildWaterOverlay(pack, _map.width, _map.height);
            _waterSource = pack;
        }

        Texture2D BuildWaterOverlay(TerrainPack source, int width, int height)
        {
            source.EnsureLoaded();

            var waterTiles = source.WaterTiles;
            if (waterTiles == null || width <= 0 || height <= 0) return null;

            var origin = source.Origin;
            var size = source.SizeMetres;
            var stepX = size.x / width;
            var stepZ = size.y / height;
            var surfaceOffset = world != null ? world.waterSurfaceOffset : 0.35f;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Terrain Water Overlay",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[width * height];
            var clear = new Color32(0, 0, 0, 0);
            var shallow = new Color32(84, 150, 196, 110);
            var deep = new Color32(28, 78, 128, 190);

            try
            {
                for (var y = 0; y < height; y++)
                {
                    if ((y & 31) == 0)
                        EditorUtility.DisplayProgressBar("World map water", "Resolving water", (float)y / height);

                    var worldZ = origin.y + (y + 0.5f) * stepZ;

                    for (var x = 0; x < width; x++)
                    {
                        var index = y * width + x;
                        pixels[index] = clear;

                        var worldX = origin.x + (x + 0.5f) * stepX;
                        if (!waterTiles.TrySample(worldX, worldZ, out var level)) continue;

                        var coverage = waterTiles.SampleCoverage(worldX, worldZ);
                        if (coverage <= 0.01f) continue;

                        if (!source.HasChunkAt(worldX, worldZ)) continue;

                        var ground = source.SampleHeight(worldX, worldZ);
                        var depth = level + surfaceOffset - ground;
                        if (depth <= 0f) continue;

                        var color = Color32.Lerp(shallow, deep, Mathf.Clamp01(depth / 6f));
                        color.a = (byte)Mathf.RoundToInt(color.a * coverage);
                        pixels[index] = color;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        void ResetMap()
        {
            ReleaseMap();
            _mapSource = null;
            _mapPixelsPerChunk = 0;
            _waterSource = null;
        }

        void ReleaseMap()
        {
            if (_ownsMap && _map != null) DestroyImmediate(_map);
            _map = null;
            _ownsMap = false;

            if (_water != null) DestroyImmediate(_water);
            _water = null;
        }

        public static Texture2D BuildMap(TerrainPack source, int pixelsPerChunk)
        {
            source.EnsureLoaded();

            var chunkSize = source.ChunkSizeMetres;
            var size = source.SizeMetres;
            var origin = source.Origin;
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

        void CollectSites()
        {
            _sites.Clear();

            var cities = Object.FindObjectsByType<TerrainCity>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (var i = 0; i < cities.Length; i++)
            {
                if (cities[i] != null)
                    _sites.Add(cities[i].transform);
            }

            var authored = Object.FindObjectsByType<TerrainAuthoredLocation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (var i = 0; i < authored.Length; i++)
            {
                if (authored[i] != null)
                    _sites.Add(authored[i].transform);
            }
        }
    }
}
