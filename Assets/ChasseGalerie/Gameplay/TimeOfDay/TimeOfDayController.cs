using System;
using UnityEngine;
using UnityEngine.Rendering;
using ChasseGalerie.Rendering;

namespace ChasseGalerie.Gameplay
{
    [ExecuteAlways]
    public sealed class TimeOfDayController : MonoBehaviour
    {
        [SerializeField] private Material skyMaterial;
        [SerializeField] private Light sunLight;
        [SerializeField] private Light moonLight;

        [Header("Orbit")]
        [SerializeField] private float sunAzimuth = 35f;

        [Header("Stars")]
        [Range(0f, 89f)]
        [SerializeField] private float starPoleElevation = 47f;
        [SerializeField] private float starPoleAzimuth;
        [SerializeField] private float starRotationDegreesPerHour = 15f;

        [Header("Night")]
        [SerializeField] private Color nightZenith = new(0.008f, 0.012f, 0.035f);
        [SerializeField] private Color nightHorizon = new(0.03f, 0.045f, 0.085f);
        [SerializeField] private Color nightGround = new(0.012f, 0.012f, 0.018f);

        [Header("Day")]
        [SerializeField] private Color dayZenith = new(0.1f, 0.24f, 0.55f);
        [SerializeField] private Color dayHorizon = new(0.62f, 0.74f, 0.88f);
        [SerializeField] private Color dayGround = new(0.16f, 0.15f, 0.12f);

        [Header("Sunset")]
        [SerializeField] private Color sunsetZenith = new(0.18f, 0.12f, 0.26f);
        [SerializeField] private Color sunsetHorizon = new(0.98f, 0.42f, 0.16f);
        [SerializeField] private Color sunsetHorizonOpposite = new(0.16f, 0.19f, 0.42f);
        [SerializeField] private Color sunsetSun = new(1f, 0.52f, 0.22f);
        [SerializeField] private Color daySun = new(1f, 0.96f, 0.88f);
        [SerializeField] private Color moonTint = new(0.55f, 0.65f, 0.95f);

        [Header("Lighting")]
        [SerializeField] private float maxSunIntensity = 1.35f;
        [SerializeField] private float maxMoonIntensity = 0.12f;
        [SerializeField] private float sunDiscIntensity = 1.3f;
        [SerializeField] private float moonDiscIntensity = 0.9f;
        [SerializeField] private float maxStarIntensity = 1f;

        [Header("Clouds")]
        [SerializeField] private Color nightCloudShadow = new(0.02f, 0.025f, 0.04f);
        [SerializeField] private Color nightCloudLit = new(0.16f, 0.19f, 0.3f);
        [SerializeField] private Color dayCloudShadow = new(0.42f, 0.46f, 0.54f);
        [SerializeField] private Color dayCloudLit = new(1f, 0.98f, 0.94f);
        [SerializeField] private Color sunsetCloudShadow = new(0.28f, 0.16f, 0.2f);
        [SerializeField] private Color sunsetCloudLit = new(1f, 0.55f, 0.32f);
        [Range(0f, 1f)]
        [SerializeField] private float cloudCoverage = 0.7f;
        [SerializeField] private float skyAmbientStrength = 1f;
        [Range(0f, 2f)] [SerializeField] private float groundBounceStrength = 0.35f;
        [Range(0f, 1f)] [SerializeField] private float sunShadowStrength = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float sunShadowStrengthLow = 0.45f;
        [Range(0f, 1f)] [SerializeField] private float moonShadowStrength = 0.4f;
        [Range(0f, 2f)]
        [SerializeField] private float cloudScatter = 1f;
        [SerializeField] private Vector2 windDirection = new(1f, 0.35f);
        [SerializeField] private float windSpeedPerHour = 0.6f;
        [SerializeField] private float windRotationDegreesPerHour = 6f;

        [SerializeField] private float timeOfDay;

        [Header("Editor Preview")]
        [SerializeField] private bool previewInEditor = true;
        [SerializeField] private float previewHoursPerSecond = 0.5f;

        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");
        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int HorizonOppositeId = Shader.PropertyToID("_HorizonOppositeColor");
        private static readonly int SunAzimuthId = Shader.PropertyToID("_SunAzimuth");
        private static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int StarIntensityId = Shader.PropertyToID("_StarIntensity");
        private static readonly int StarPoleDirectionId = Shader.PropertyToID("_StarPoleDirection");
        private static readonly int StarRotationId = Shader.PropertyToID("_StarRotation");
        private static readonly int SunDiscId = Shader.PropertyToID("_SunDiscIntensity");
        private static readonly int MoonDiscId = Shader.PropertyToID("_MoonDiscIntensity");
        private static readonly int CloudLitColorId = Shader.PropertyToID("_CloudLitColor");
        private static readonly int CloudShadowColorId = Shader.PropertyToID("_CloudShadowColor");
        private static readonly int CloudLightDirectionId = Shader.PropertyToID("_CloudLightDirection");
        private static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");
        private static readonly int CloudScatterId = Shader.PropertyToID("_CloudScatter");
        private static readonly int CloudDriftId = Shader.PropertyToID("_CloudDrift");
        private static readonly int CloudRotationId = Shader.PropertyToID("_CloudRotation");

        private float _cloudPhase;

        public event Action<float> TimeSeeked;

        public float Hour => timeOfDay;

        private void Awake()
        {
            _cloudPhase = timeOfDay;
        }

        private void OnEnable()
        {
            if (skyMaterial == null || sunLight == null || moonLight == null)
                return;

            Apply(timeOfDay);
        }

        public void SetTimeOfDay(float hours)
        {
            ApplyHours(hours);
        }

        public void SetPreviewTime(float hours)
        {
            ApplyHours(hours);
            TimeSeeked?.Invoke(timeOfDay);
        }

        private void ApplyHours(float hours)
        {
            var next = Mathf.Repeat(hours, 24f);

            if (!Application.isPlaying && Mathf.Abs(next - timeOfDay) < 0.0001f)
                return;

            var delta = Mathf.Repeat(next - timeOfDay + 12f, 24f) - 12f;
            _cloudPhase = Mathf.Abs(delta) > 6f ? next : _cloudPhase + delta;
            timeOfDay = next;
            Apply(timeOfDay);
        }

        private void Update()
        {
            if (Application.isPlaying || !previewInEditor)
                return;

            var delta = Mathf.Min(Time.deltaTime, 0.1f);

            if (delta <= 0f)
                return;

            SetTimeOfDay(timeOfDay + delta * previewHoursPerSecond);

#if UNITY_EDITOR
            UnityEditor.SceneView.RepaintAll();
#endif
        }

        private void Apply(float hours)
        {
            var angle = hours / 24f * 360f - 90f;
            var elevation = angle * Mathf.Deg2Rad;
            var orbit = Quaternion.Euler(0f, sunAzimuth, 0f);
            var sunDirection = orbit * new Vector3(Mathf.Cos(elevation), Mathf.Sin(elevation), 0f);
            var moonDirection = orbit * new Vector3(-Mathf.Cos(elevation), -Mathf.Sin(elevation), 0f);

            var poleElevation = starPoleElevation * Mathf.Deg2Rad;
            var starPole = Quaternion.Euler(0f, starPoleAzimuth, 0f) * new Vector3(0f, Mathf.Sin(poleElevation), Mathf.Cos(poleElevation));
            var starRotation = hours * starRotationDegreesPerHour * Mathf.Deg2Rad;

            var altitude = sunDirection.y;
            var day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.22f, altitude));
            var dusk = Mathf.Clamp01(1f - (Mathf.Abs(altitude) - 0.02f) / 0.12f);
            var night = 1f - Mathf.InverseLerp(-0.16f, 0.02f, altitude);

            var zenith = Color.Lerp(Color.Lerp(nightZenith, dayZenith, day), sunsetZenith, dusk * 0.75f);
            var horizon = Color.Lerp(Color.Lerp(nightHorizon, dayHorizon, day), sunsetHorizon, dusk);
            var horizonOpposite = Color.Lerp(Color.Lerp(nightHorizon, dayHorizon, day), sunsetHorizonOpposite, dusk);
            var ground = Color.Lerp(Color.Lerp(nightGround, dayGround, day), horizon, 0.7f);
            var sunColor = Color.Lerp(sunsetSun, daySun, Mathf.Clamp01(altitude * 3f));
            var flatSun = new Vector2(sunDirection.x, sunDirection.z);
            var sunAzimuthDirection = flatSun.sqrMagnitude > 0.0001f
                ? new Vector4(flatSun.normalized.x, flatSun.normalized.y, 0f, 0f)
                : new Vector4(0f, 1f, 0f, 0f);

            skyMaterial.SetVector(SunDirectionId, sunDirection);
            skyMaterial.SetVector(MoonDirectionId, moonDirection);
            skyMaterial.SetColor(ZenithId, zenith);
            skyMaterial.SetColor(HorizonId, horizon);
            skyMaterial.SetColor(HorizonOppositeId, horizonOpposite);
            skyMaterial.SetVector(SunAzimuthId, sunAzimuthDirection);
            skyMaterial.SetColor(GroundId, ground);
            skyMaterial.SetColor(SunColorId, sunColor);
            var moonLow = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.3f, Mathf.Abs(moonDirection.y)));
            var moonDiscColor = Color.Lerp(moonTint, sunsetHorizon * 0.9f, moonLow * 0.7f);

            skyMaterial.SetColor(MoonColorId, moonDiscColor);
            skyMaterial.SetFloat(StarIntensityId, night * maxStarIntensity);
            skyMaterial.SetVector(StarPoleDirectionId, starPole);
            skyMaterial.SetFloat(StarRotationId, starRotation);
            skyMaterial.SetFloat(SunDiscId, sunDiscIntensity);
            skyMaterial.SetFloat(MoonDiscId, moonDiscIntensity * (1f - day));

            var cloudShadow = Color.Lerp(Color.Lerp(nightCloudShadow, dayCloudShadow, day), sunsetCloudShadow, dusk * 0.8f);
            var cloudLit = Color.Lerp(Color.Lerp(nightCloudLit, dayCloudLit, day), sunsetCloudLit, dusk * 0.9f);

            var wind = windDirection.sqrMagnitude > 0.0001f ? windDirection.normalized : Vector2.right;
            var driftA = wind * (_cloudPhase * windSpeedPerHour);
            var driftB = new Vector2(-wind.y, wind.x) * (_cloudPhase * windSpeedPerHour * 1.7f);
            var spin = _cloudPhase * windRotationDegreesPerHour * Mathf.Deg2Rad;
            var crossover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.18f, Mathf.Abs(altitude)));

            skyMaterial.SetColor(CloudShadowColorId, cloudShadow);
            skyMaterial.SetColor(CloudLitColorId, cloudLit);
            skyMaterial.SetFloat(CloudCoverageId, cloudCoverage);
            skyMaterial.SetFloat(CloudScatterId, cloudScatter * crossover);
            skyMaterial.SetVector(CloudLightDirectionId, altitude > 0f ? sunDirection : moonDirection);
            skyMaterial.SetVector(CloudDriftId, new Vector4(driftA.x, driftA.y, driftB.x, driftB.y));
            skyMaterial.SetVector(CloudRotationId, new Vector4(Mathf.Cos(spin), Mathf.Sin(spin), 0f, 0f));

            CloudState.Set(
                cloudLit,
                cloudShadow,
                cloudCoverage,
                skyMaterial.GetFloat("_CloudDensity"),
                skyMaterial.GetFloat("_CloudOpacity"),
                altitude > 0f ? sunDirection : moonDirection,
                driftA,
                driftB,
                spin * Mathf.Rad2Deg);

            sunLight.transform.rotation = Quaternion.LookRotation(-sunDirection, Vector3.up);
            sunLight.color = sunColor;
            sunLight.intensity = Mathf.Clamp01(altitude * 6f + 0.05f) * maxSunIntensity;

            if (Application.isPlaying)
                sunLight.enabled = sunLight.intensity > 0.002f;

            moonLight.transform.rotation = Quaternion.LookRotation(-moonDirection, Vector3.up);
            moonLight.color = moonTint;
            moonLight.intensity = Mathf.Clamp01(-altitude * 3f) * maxMoonIntensity;

            if (Application.isPlaying)
                moonLight.enabled = moonLight.intensity > 0.002f;

            sunLight.shadowStrength = Mathf.Lerp(sunShadowStrengthLow, sunShadowStrength, Mathf.Clamp01(altitude * 5f));
            moonLight.shadowStrength = moonShadowStrength;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zenith;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.reflectionIntensity = 0f;

            GradientFog.SetSky(horizon, horizonOpposite, sunDirection);
            GradientFog.SetSkyGradient(zenith, skyMaterial.GetFloat("_GradientPower"));
            GradientFog.SetSkyAmbient(skyMaterial.GetFloat("_Exposure") * skyAmbientStrength * RenderSettings.ambientIntensity);
            GradientFog.SetGroundBounce(ground, groundBounceStrength);
        }
    }
}
