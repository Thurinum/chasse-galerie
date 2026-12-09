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
        Color _fogGroundColor = Color.white;
        float _fogDensity;
        float _fogHaze;
        float _nightFactor;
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

            for (var i = 0; i < Volumes.Count; i++)
            {
                var volume = Volumes[i];
                if (volume == null || !volume.isActiveAndEnabled) continue;

                var weight = volume.EvaluateWeight(cameraPosition);
                if (weight <= 0f) continue;

                if (dominant == null ||
                    volume.Priority > dominant.Priority ||
                    (volume.Priority == dominant.Priority && weight > dominantWeight))
                {
                    dominant = volume;
                    dominantWeight = weight;
                }
            }

            var fogWeight = 0f;
            var fogColor = Color.black;
            var fogGround = Color.black;
            var fogDensity = 0f;
            var fogHaze = 0f;
            var absoluteFog = false;

            if (dominant != null && dominant.ExclusiveFog)
            {
                if (dominant.OverridesFog && dominantWeight > 0f)
                {
                    var ramp = Mathf.Pow(dominantWeight, dominant.FogRampPower);
                    fogWeight = dominantWeight;
                    fogColor = dominant.EvaluateFogColor(nightFactor) * dominantWeight;
                    fogGround = dominant.FogGroundColor * dominantWeight;
                    fogDensity = dominant.FogDensity * ramp;
                    fogHaze = dominant.FogHaze * ramp;
                    absoluteFog = dominant.AbsoluteFogColor;
                }
            }
            else
            {
                for (var i = 0; i < Volumes.Count; i++)
                {
                    var volume = Volumes[i];
                    if (volume == null || !volume.isActiveAndEnabled || !volume.OverridesFog) continue;

                    var weight = volume.EvaluateWeight(cameraPosition);
                    if (weight <= 0f) continue;

                    var ramp = Mathf.Pow(weight, volume.FogRampPower);
                    fogWeight += weight;
                    fogColor += volume.EvaluateFogColor(nightFactor) * weight;
                    fogGround += volume.EvaluateFogColor(nightFactor) * weight;
                    fogDensity += volume.FogDensity * ramp;
                    fogHaze += volume.FogHaze * ramp;
                }
            }

            var smoothing = 1f - Mathf.Exp(-responseSharpness * deltaTime);
            var precipitationTarget = dominant != null
                ? dominant.BuildState(dominantWeight, particleCapacity)
                : default;

            _state = PrecipitationState.Lerp(_state, precipitationTarget, smoothing);

            var hasFog = fogWeight > 1e-4f;
            var fogColorTarget = hasFog ? fogColor / fogWeight : _fogColor;
            var fogGroundTarget = hasFog ? fogGround / fogWeight : _fogColor;
            var fogDensityTarget = hasFog ? fogDensity : 0f;
            var fogHazeTarget = hasFog ? Mathf.Clamp01(fogHaze) : 0f;
            fogColorTarget.a = 1f;
            fogGroundTarget.a = 1f;

            _fogColor = Color.Lerp(_fogColor, fogColorTarget, smoothing);
            _fogColor.a = 1f;
            _fogGroundColor = Color.Lerp(_fogGroundColor, fogGroundTarget, smoothing);
            _fogGroundColor.a = 1f;
            _fogDensity = Mathf.Lerp(_fogDensity, fogDensityTarget, smoothing);
            _fogHaze = Mathf.Lerp(_fogHaze, fogHazeTarget, smoothing);
            _nightFactor = Mathf.Lerp(_nightFactor, nightFactor, smoothing);

            var fogTint = absoluteFog
                ? _fogColor
                : Color.Lerp(GradientFog.SkyColor, GradientFog.SkyOppositeColor, 0.5f) * _fogColor;
            fogTint.a = 1f;

            var fogZenith = absoluteFog ? fogTint * 0.75f : fogTint;
            fogZenith.a = 1f;

            var fogGroundTint = absoluteFog ? _fogGroundColor : fogTint;
            fogGroundTint.a = 1f;

            GradientFog.SetWeather(fogTint, fogZenith, fogGroundTint, _fogDensity, _fogHaze, absoluteFog);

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

            GradientFog.ClearWeather();

            if (_instance == this) _instance = null;
        }
    }
}
