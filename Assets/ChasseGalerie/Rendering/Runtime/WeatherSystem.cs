using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.Rendering
{
    public interface IWeatherNightSource
    {
        float NightFactor { get; }
    }

    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Rendering/Weather System")]
    public sealed class WeatherSystem : MonoBehaviour
    {
        static readonly List<WeatherVolume> Volumes = new List<WeatherVolume>();
        static readonly int SkyFogColorId = Shader.PropertyToID("_WeatherSkyFogColor");
        static readonly int SkyFogId = Shader.PropertyToID("_WeatherSkyFog");
        static WeatherSystem _instance;

        public static IWeatherNightSource NightSource { get; set; }

        public static WeatherSystem Instance
        {
            get
            {
                if (_instance != null) return _instance;
                if (!Application.isPlaying) return null;

                var host = new GameObject("[Weather System]");
                _instance = host.AddComponent<WeatherSystem>();
                DontDestroyOnLoad(host);
                return _instance;
            }
        }

        [SerializeField] int particleCapacity = 8192;
        [Min(0.01f)] [SerializeField] float responseSharpness = 5f;

        PrecipitationRenderer _precipitation;
        PrecipitationState _state;
        Camera _camera;
        Light _sun;
        Color _fogColor = Color.white;
        float _fogDensity;
        float _nightFactor;
        float _skyFog;
        float _sunRetryTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Volumes.Clear();
            _instance = null;
            NightSource = null;
        }

        internal static void Register(WeatherVolume volume)
        {
            if (volume == null || Volumes.Contains(volume)) return;

            Volumes.Add(volume);
            if (Application.isPlaying) _ = Instance;
        }

        internal static void Unregister(WeatherVolume volume)
        {
            Volumes.Remove(volume);
        }

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;

            _precipitation = new PrecipitationRenderer(particleCapacity);
        }

        void LateUpdate()
        {
            var camera = ResolveCamera();
            if (camera == null) return;

            var deltaTime = Mathf.Max(Time.deltaTime, 1e-4f);
            var cameraPosition = camera.transform.position;
            var nightFactor = ResolveNightFactor();

            WeatherVolume dominant = null;
            var dominantWeight = 0f;
            var fogWeight = 0f;
            var fogColor = Color.black;
            var fogDensity = 0f;

            for (var i = 0; i < Volumes.Count; i++)
            {
                var volume = Volumes[i];
                if (volume == null || !volume.isActiveAndEnabled) continue;

                var weight = volume.EvaluateWeight(cameraPosition);
                if (weight <= 0f) continue;

                if (volume.OverridesFog)
                {
                    fogWeight += weight;
                    fogColor += volume.EvaluateFogColor(nightFactor) * weight;
                    fogDensity += volume.FogDensity * weight;
                }

                if (dominant == null ||
                    volume.Priority > dominant.Priority ||
                    (volume.Priority == dominant.Priority && weight > dominantWeight))
                {
                    dominant = volume;
                    dominantWeight = weight;
                }
            }

            var smoothing = 1f - Mathf.Exp(-responseSharpness * deltaTime);
            var precipitationTarget = dominant != null
                ? dominant.BuildState(dominantWeight, particleCapacity)
                : default;

            _state = PrecipitationState.Lerp(_state, precipitationTarget, smoothing);

            var hasFog = fogWeight > 1e-4f;
            var fogColorTarget = hasFog ? fogColor / fogWeight : _fogColor;
            var fogDensityTarget = hasFog ? fogDensity / fogWeight : 0f;
            fogColorTarget.a = 1f;

            _fogColor = Color.Lerp(_fogColor, fogColorTarget, smoothing);
            _fogColor.a = 1f;
            _fogDensity = Mathf.Lerp(_fogDensity, fogDensityTarget, smoothing);
            _nightFactor = Mathf.Lerp(_nightFactor, nightFactor, smoothing);
            _skyFog = Mathf.Lerp(_skyFog, hasFog ? Mathf.Clamp01(_fogDensity * 4f) : 0f, smoothing);

            var fogTint = Color.Lerp(GradientFog.SkyColor, GradientFog.SkyOppositeColor, 0.5f) * _fogColor;
            fogTint.a = 1f;

            GradientFog.SetWeather(fogTint, 1f + _skyFog * 6f, _skyFog);
            Shader.SetGlobalColor(SkyFogColorId, GradientFog.ToShaderColor(fogTint));
            Shader.SetGlobalFloat(SkyFogId, _skyFog);

            _precipitation?.Render(_state, _nightFactor, cameraPosition);
        }

        Camera ResolveCamera()
        {
            if (_camera != null && _camera.isActiveAndEnabled) return _camera;

            _camera = Camera.main;
            if (_camera != null) return _camera;

            var cameras = Camera.allCameras;
            for (var i = 0; i < cameras.Length; i++)
            {
                if (!cameras[i].isActiveAndEnabled) continue;
                _camera = cameras[i];
                break;
            }

            return _camera;
        }

        float ResolveNightFactor()
        {
            if (NightSource != null) return Mathf.Clamp01(NightSource.NightFactor);

            var sun = ResolveSun();
            if (sun == null) return 0f;

            var elevation = -sun.transform.forward.y;
            var day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.08f, 0.25f, elevation));
            return 1f - day;
        }

        Light ResolveSun()
        {
            if (_sun != null) return _sun;
            if (Time.unscaledTime < _sunRetryTime) return null;

            _sunRetryTime = Time.unscaledTime + 2f;
            _sun = RenderSettings.sun;
            if (_sun != null) return _sun;

            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (var i = 0; i < lights.Length; i++)
            {
                var light = lights[i];
                if (light == null || !light.isActiveAndEnabled || light.type != LightType.Directional) continue;
                if (_sun == null || light.intensity > _sun.intensity) _sun = light;
            }

            return _sun;
        }

        void OnDestroy()
        {
            _precipitation?.Dispose();
            _precipitation = null;

            Shader.SetGlobalFloat(SkyFogId, 0f);
            GradientFog.ClearWeather();

            if (_instance == this) _instance = null;
        }
    }
}
