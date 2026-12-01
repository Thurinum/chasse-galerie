using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Rendering
{
    [ExecuteAlways]
    public sealed class CloudSystem : MonoBehaviour
    {
        [Serializable]
        public sealed class LayerSettings
        {
            public string layerName = "Clouds";
            public float height = 320f;
            public float scale = 1.1f;
            [Range(0f, 1f)] public float opacity = 1f;
            public float driftScale = 1f;
            [Range(0f, 8f)] public float thickness = 1.2f;
            [Range(0f, 8f)] public float depth = 2f;
            [Range(0.01f, 1f)] public float softness = 0.35f;
            public float fadeNear = 40f;
            public float fadeFar = 160f;
            [Range(0.005f, 0.5f)] public float horizonFade = 0.12f;
        }

        public Material cloudMaterial;

        public bool castShadows = true;
        [Range(0f, 1f)] public float shadowStrength = 0.5f;

        public LayerSettings[] layers =
        {
            new LayerSettings
            {
                layerName = "Clouds Low",
                height = 1200f,
                scale = 500f,
                opacity = 1f,
                driftScale = 1f,
                thickness = 1.2f,
                depth = 2.2f,
                softness = 0.4f,
                fadeNear = 60f,
                fadeFar = 260f
            },
            new LayerSettings
            {
                layerName = "Clouds High",
                height = 1800f,
                scale = 900f,
                opacity = 0.8f,
                driftScale = 0.6f,
                thickness = 2.4f,
                depth = 1.4f,
                softness = 0.5f,
                fadeNear = 120f,
                fadeFar = 400f
            }
        };

        void OnEnable()
        {
            EnsureLayers();

#if UNITY_EDITOR
            _lastTickTime = (float)UnityEditor.EditorApplication.timeSinceStartup;
            UnityEditor.EditorApplication.update -= EditorTick;
            UnityEditor.EditorApplication.update += EditorTick;
#endif
        }

        void OnDisable()
        {
            CloudShadows.Disable();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
#endif
        }

#if UNITY_EDITOR
        void EditorTick()
        {
            if (Application.isPlaying)
                return;

            TickLayers((float)(UnityEditor.EditorApplication.timeSinceStartup - _lastTickTime));
        }
#endif

        void Update()
        {
            if (Application.isPlaying)
                TickLayers(Time.deltaTime);
        }

        float _lastTickTime;

        void TickLayers(float deltaTime)
        {
#if UNITY_EDITOR
            _lastTickTime = (float)UnityEditor.EditorApplication.timeSinceStartup;
#endif

            if (deltaTime > 0f)
            {
                for (var i = 0; i < transform.childCount; i++)
                {
                    var layer = transform.GetChild(i).GetComponent<CloudLayer>();
                    if (layer != null)
                        layer.Tick(deltaTime);
                }
            }

            PublishShadows();
        }

        void PublishShadows()
        {
            if (!castShadows)
            {
                CloudShadows.Disable();
                return;
            }

            CloudLayer shadowLayer = null;
            for (var i = 0; i < transform.childCount; i++)
            {
                var layer = transform.GetChild(i).GetComponent<CloudLayer>();
                if (layer == null) continue;
                if (shadowLayer == null || layer.LayerHeight < shadowLayer.LayerHeight)
                    shadowLayer = layer;
            }

            if (shadowLayer == null)
            {
                CloudShadows.Disable();
                return;
            }

            CloudShadows.Publish(shadowLayer.NoiseTexture, shadowLayer.LayerScale, shadowLayer.LayerDrift,
                shadowLayer.LayerRotation, CloudState.Coverage, CloudState.Density,
                CloudState.Opacity * shadowLayer.LayerOpacity, shadowStrength);
        }

        void OnValidate()
        {
            if (cloudMaterial == null)
                ResolveMaterial();
        }

        void EnsureLayers()
        {
            if (transform.childCount > 0)
                return;

            var material = ResolveMaterial();
            if (material == null)
                return;

            if (layers == null)
                return;

            for (var i = 0; i < layers.Length; i++)
            {
                var settings = layers[i];
                if (settings == null)
                    continue;

                var layerObject = new GameObject(settings.layerName);
                layerObject.transform.SetParent(transform, false);
                layerObject.layer = gameObject.layer;

                var filter = layerObject.AddComponent<MeshFilter>();
                var renderer = layerObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                var layer = layerObject.AddComponent<CloudLayer>();
                layer.Configure(settings.height, settings.scale, settings.driftScale, settings.thickness,
                    settings.fadeNear, settings.fadeFar, settings.opacity, settings.depth, settings.horizonFade);
            }
        }

        Material ResolveMaterial()
        {
            if (cloudMaterial != null)
                return cloudMaterial;

            cloudMaterial = Resources.Load<Material>("CloudPlane");
            if (cloudMaterial != null)
                return cloudMaterial;

            var shader = Shader.Find("ChasseGalerie/CloudPlane");
            if (shader == null)
                return null;

            cloudMaterial = new Material(shader)
            {
                name = "Cloud Plane",
                hideFlags = HideFlags.DontSave
            };

            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_CloudNoise"))
                    cloudMaterial.SetTexture("_CloudNoise", sky.GetTexture("_CloudNoise"));

            return cloudMaterial;
        }
    }
}
