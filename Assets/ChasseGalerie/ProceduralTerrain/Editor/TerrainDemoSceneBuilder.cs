using ChasseGalerie.ProceduralTerrain.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainDemoSceneBuilder
    {
        [MenuItem("Tools/Procedural Terrain/Create Or Open Demo Scene")]
        public static void CreateOrOpenDemoScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TerrainDemoAssetBuilder.DemoScenePath) != null)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;

                EditorSceneManager.OpenScene(TerrainDemoAssetBuilder.DemoScenePath, OpenSceneMode.Single);
                return;
            }

            BuildDemoScene();
        }

        [MenuItem("Tools/Procedural Terrain/Rebuild Demo Scene")]
        public static void RebuildDemoScene()
        {
            BuildDemoScene();
        }

        static void BuildDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var palette = TerrainDemoAssetBuilder.LoadPalette();
            var material = TerrainDemoAssetBuilder.LoadTerrainMaterial();
            if (palette == null || material == null)
            {
                TerrainDemoAssetBuilder.EnsureFolders();
                TerrainDemoAssetBuilder.RebuildDemoAssets();
                palette = TerrainDemoAssetBuilder.LoadPalette();
                material = TerrainDemoAssetBuilder.LoadTerrainMaterial();
            }

            if (palette == null || material == null)
            {
                Debug.LogError("Procedural terrain: demo assets could not be created.");
                return;
            }

            var previousScene = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            ConfigureEnvironment();

            var lightObject = new GameObject("Sun");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.94f, 0.84f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

            var cameraObject = new GameObject("Demo Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.58f, 0.7f, 0.8f);
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 1200f;
            cameraObject.transform.position = new Vector3(0f, 58f, -150f);
            cameraObject.transform.LookAt(new Vector3(0f, 16f, 0f));
            var fly = cameraObject.AddComponent<TerrainFlyCamera>();

            var orbit = cameraObject.AddComponent<TerrainDemoOrbitViewer>();
            orbit.radius = 170f;
            orbit.height = 34f;

            var worldObject = new GameObject("Procedural Terrain");
            var world = worldObject.AddComponent<ProceduralTerrainWorld>();
            world.viewer = cameraObject.transform;
            world.palette = palette;
            world.terrainMaterial = material;
            world.tessellator = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/ChasseGalerie/ProceduralTerrain/Runtime/Resources/TerrainTessellator.compute");

            fly.world = world;
            orbit.world = world;
            orbit.enabled = false;

            var statsObject = new GameObject("Terrain Stats");
            var stats = statsObject.AddComponent<TerrainStatsOverlay>();
            stats.world = world;

            EditorSceneManager.SaveScene(scene, TerrainDemoAssetBuilder.DemoScenePath);
            EditorSceneManager.CloseScene(scene, true);

            if (previousScene.IsValid() && previousScene.isLoaded)
                SceneManager.SetActiveScene(previousScene);

            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(TerrainDemoAssetBuilder.DemoScenePath, OpenSceneMode.Single);
            Debug.Log($"Procedural terrain demo scene saved to {TerrainDemoAssetBuilder.DemoScenePath}.");
        }

        static void ConfigureEnvironment()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.58f, 0.7f, 0.8f);
            RenderSettings.fogStartDistance = 220f;
            RenderSettings.fogEndDistance = 760f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.62f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.4f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.11f);
            RenderSettings.ambientIntensity = 1f;
        }
    }
}
