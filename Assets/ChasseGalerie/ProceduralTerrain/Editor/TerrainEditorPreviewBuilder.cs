using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [InitializeOnLoad]
    public static class TerrainEditorPreviewBuilder
    {
        public const string PreviewRootName = "[Procedural Terrain Preview]";

        static readonly List<TerrainTile> Tiles = new List<TerrainTile>();
        static readonly List<UnityEngine.Object> OwnedObjects = new List<UnityEngine.Object>();
        static readonly Plane[] FrustumPlanes = new Plane[6];
        static GameObject _root;
        static TerrainPointRenderer _pointRenderer;
        static IReadOnlyList<TerrainTile> _pointTiles;
        static float _pointMeshDistance;

        static TerrainEditorPreviewBuilder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Procedural Terrain/Generate Editor Preview")]
        public static void GenerateFromSelection()
        {
            var world = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<ProceduralTerrainWorld>()
                : null;

            if (world == null)
                world = UnityEngine.Object.FindFirstObjectByType<ProceduralTerrainWorld>();

            if (world == null)
            {
                Debug.LogWarning("Procedural terrain: no ProceduralTerrainWorld found in the open scene.");
                return;
            }

            Generate(world);
        }

        [MenuItem("Tools/Procedural Terrain/Clear Editor Preview")]
        public static void ClearAll()
        {
            if (_pointRenderer != null)
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
                _pointRenderer.Dispose();
                _pointRenderer = null;
            }

            _pointTiles = null;

            for (var i = 0; i < Tiles.Count; i++)
            {
                if (Tiles[i] != null)
                    Tiles[i].Dispose();
            }

            Tiles.Clear();

            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);

            _root = null;

            for (var i = 0; i < OwnedObjects.Count; i++)
            {
                if (OwnedObjects[i] != null)
                    UnityEngine.Object.DestroyImmediate(OwnedObjects[i]);
            }

            OwnedObjects.Clear();

            var objects = Resources.FindObjectsOfTypeAll<GameObject>();
            for (var i = 0; i < objects.Length; i++)
            {
                var candidate = objects[i];
                if (candidate == null || candidate.name != PreviewRootName || EditorUtility.IsPersistent(candidate))
                    continue;

                UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        public static void Generate(ProceduralTerrainWorld world)
        {
            if (world == null)
                return;

            if (EditorApplication.isPlaying || Application.isPlaying)
            {
                Debug.LogWarning("Procedural terrain: editor preview can only be generated outside Play Mode.");
                return;
            }

            ClearAll();

            var camera = ResolveCamera(world);
            if (camera == null)
            {
                Debug.LogWarning("Procedural terrain: editor preview needs the play mode camera (world viewer or Main Camera).");
                return;
            }

            var material = world.terrainMaterial;
            if (material == null)
            {
                var shader = Shader.Find("ChasseGalerie/Procedural/Terrain");
                if (shader != null)
                {
                    material = new Material(shader)
                    {
                        name = "Procedural Terrain Preview Material",
                        hideFlags = HideFlags.DontSave
                    };
                    OwnedObjects.Add(material);
                }
            }

            if (material == null)
            {
                Debug.LogError("Procedural terrain: editor preview needs a terrain material.");
                return;
            }

            List<TerrainTile> tiles;
            try
            {
                tiles = world.BuildEditorPreview(camera, material);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return;
            }

            if (tiles.Count == 0)
            {
                Debug.LogWarning("Procedural terrain: editor preview generated no tiles.");
                return;
            }

            _root = new GameObject(PreviewRootName) { hideFlags = HideFlags.DontSave };
            _root.layer = world.gameObject.layer;

            for (var i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                tile.GameObject.hideFlags = HideFlags.DontSave;
                tile.GameObject.transform.SetParent(_root.transform, true);
            }

            _pointTiles = tiles;
            _pointMeshDistance = world.pointMeshDistance;
            _pointRenderer = new TerrainPointRenderer(
                Resources.Load<Shader>("TerrainImpostor"),
                world.gameObject.layer,
                0,
                0f);
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;

            Tiles.AddRange(tiles);
            SceneView.RepaintAll();
            Debug.Log($"Procedural terrain: editor preview generated around {camera.position} with {tiles.Count} tiles.");
        }

        static Transform ResolveCamera(ProceduralTerrainWorld world)
        {
            if (world.viewer != null)
                return world.viewer;

            var camera = Camera.main;
            return camera != null ? camera.transform : null;
        }

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (_pointRenderer == null || _pointTiles == null || _pointTiles.Count == 0)
                return;

            GeometryUtility.CalculateFrustumPlanes(camera, FrustumPlanes);
            _pointRenderer.Render(camera, FrustumPlanes, _pointTiles, _pointMeshDistance);
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode)
                ClearAll();
        }
    }
}
