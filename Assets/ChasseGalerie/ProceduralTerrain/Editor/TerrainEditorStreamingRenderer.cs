using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [InitializeOnLoad]
    public static class TerrainEditorStreamingRenderer
    {
        static ProceduralTerrainWorld _world;
        static int _searchCooldown;

        static TerrainEditorStreamingRenderer()
        {
            EditorApplication.update += OnEditorUpdate;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        static void OnEditorUpdate()
        {
            if (Application.isPlaying)
                return;

            if (_world == null)
            {
                if (_searchCooldown-- > 0)
                    return;

                _searchCooldown = 30;
                _world = Object.FindFirstObjectByType<ProceduralTerrainWorld>();

                if (_world == null)
                    return;
            }

            if (!_world.isActiveAndEnabled)
                return;

            var sceneView = SceneView.lastActiveSceneView;
            var camera = sceneView != null ? sceneView.camera : null;
            if (camera == null)
                return;

            _world.TickEditorStreaming(camera.transform.position);
        }

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (Application.isPlaying)
                return;

            if (_world == null)
                return;

            _world.RenderEditorPoints(camera);
        }
    }
}
