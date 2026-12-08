using ChasseGalerie.ProceduralTerrain;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain.EditorTools
{
    [InitializeOnLoad]
    static class TerrainEditorStreaming
    {
        const double Interval = 0.05;

        static double _next;
        static ProceduralTerrainWorld _world;
        static ProceduralTerrainWorld _playWorld;

        static TerrainEditorStreaming()
        {
            ProceduralTerrainWorld.EditorViewerProvider = ResolveViewer;
            EditorApplication.update += Update;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        static Transform ResolveViewer()
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null) return null;
            return view.camera.transform;
        }

        static void Update()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                _world = null;
                return;
            }

            _playWorld = null;

            if (ProceduralTerrainWorld.EditorViewerProvider == null)
                ProceduralTerrainWorld.EditorViewerProvider = ResolveViewer;

            if (EditorApplication.timeSinceStartup < _next)
                return;

            _next = EditorApplication.timeSinceStartup + Interval;

            if (_world == null)
                _world = Object.FindFirstObjectByType<ProceduralTerrainWorld>();

            if (_world == null || !_world.isActiveAndEnabled)
                return;

            if (_world.streamInEditor)
                _world.EditorTick();
            else
                _world.EditorShutdown();
        }

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.SceneView)
                return;

            if (EditorApplication.isPlaying)
            {
                RenderPlayModeSceneView(camera);
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var world = _world;
            if (world == null || !world.isActiveAndEnabled || !world.streamInEditor)
                return;

            world.RenderEditorPoints(camera);
        }

        static void RenderPlayModeSceneView(Camera camera)
        {
            if (_playWorld == null)
                _playWorld = Object.FindFirstObjectByType<ProceduralTerrainWorld>();

            if (_playWorld == null || !_playWorld.isActiveAndEnabled)
                return;

            _playWorld.RenderEditorPoints(camera);
        }
    }
}
