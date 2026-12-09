using UnityEngine;

namespace ChasseGalerie.Rendering
{
    [DisallowMultipleComponent]
    public sealed class SpaceEnvironment : MonoBehaviour
    {
        [Tooltip("Extra stars added to the sky once the player is in space.")]
        [Range(0f, 1f)] [SerializeField] private float starDensity = 1f;

        [SerializeField] private Color atmosphereColor = new(0.36f, 0.62f, 1f, 1f);

        [Tooltip("Brightness of the atmospheric limb around the planet.")]
        [Range(0f, 2f)] [SerializeField] private float atmosphereIntensity = 0.8f;

        [Tooltip("Sharpness of the atmospheric limb. Higher values make a tighter ring.")]
        [Range(1f, 16f)] [SerializeField] private float atmosphereSharpness = 4f;

        [Tooltip("Height above the highest cloud layer where the limb reaches full strength, in metres.")]
        [Min(1f)] [SerializeField] private float atmosphereRiseHeight = 900f;

        [Tooltip("Seconds the space sky takes to fade in when enabled directly.")]
        [Min(0f)] [SerializeField] private float fadeSeconds = 2.5f;

        private static readonly int StarDensityId = Shader.PropertyToID("_StarDensity");
        private static readonly int AtmosphereColorId = Shader.PropertyToID("_AtmosphereColor");
        private static readonly int AtmosphereIntensityId = Shader.PropertyToID("_AtmosphereIntensity");
        private static readonly int AtmosphereSharpnessId = Shader.PropertyToID("_AtmosphereSharpness");

        private Material _sky;
        private Camera _camera;
        private float _cloudCeiling;
        private float _blend;
        private float _duration = -1f;

        public void Begin(float seconds)
        {
            _duration = Mathf.Max(0.01f, seconds);
            _blend = 0f;

            if (!isActiveAndEnabled)
                enabled = true;
            else
                Apply();
        }

        private void OnEnable()
        {
            _blend = 0f;

            if (_duration <= 0f)
                _duration = Mathf.Max(0.01f, fadeSeconds);

            _sky = RenderSettings.skybox;
            _camera = ResolveCamera();
            _cloudCeiling = ResolveCloudCeiling();
            Apply();
        }

        private void OnDisable()
        {
            if (_sky == null)
                return;

            _sky.SetFloat(StarDensityId, 0f);
            _sky.SetFloat(AtmosphereIntensityId, 0f);
        }

        private void LateUpdate()
        {
            if (_sky == null)
                return;

            if (_camera == null)
                _camera = ResolveCamera();

            if (_blend < 1f)
                _blend = Mathf.Clamp01(_blend + Time.deltaTime / _duration);

            Apply();
        }

        private void Apply()
        {
            if (_sky == null)
                return;

            var starBlend = Mathf.SmoothStep(0f, 1f, _blend);
            var altitude = _camera != null ? _camera.transform.position.y : transform.position.y;
            var atmosphereCeiling = _cloudCeiling + Mathf.Max(1f, atmosphereRiseHeight);
            var atmosphereBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_cloudCeiling, atmosphereCeiling, altitude));

            _sky.SetFloat(StarDensityId, starBlend * starDensity);
            _sky.SetFloat(AtmosphereIntensityId, starBlend * atmosphereBlend * atmosphereIntensity);
            _sky.SetFloat(AtmosphereSharpnessId, Mathf.Lerp(1f, atmosphereSharpness, starBlend));
            _sky.SetColor(AtmosphereColorId, atmosphereColor);
        }

        private static Camera ResolveCamera()
        {
            var main = Camera.main;

            if (main != null)
                return main;

            var cameras = Camera.allCameras;
            return cameras.Length > 0 ? cameras[0] : null;
        }

        private static float ResolveCloudCeiling()
        {
            var layers = FindObjectsByType<CloudLayer>(FindObjectsSortMode.None);
            var ceiling = 0f;

            foreach (var layer in layers)
            {
                if (layer != null)
                    ceiling = Mathf.Max(ceiling, layer.LayerHeight);
            }

            return ceiling;
        }
    }
}
