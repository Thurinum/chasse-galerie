using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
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
        [SerializeField] private Color sunsetSun = new(1f, 0.52f, 0.22f);
        [SerializeField] private Color daySun = new(1f, 0.96f, 0.88f);
        [SerializeField] private Color moonTint = new(0.55f, 0.65f, 0.95f);

        [Header("Lighting")]
        [SerializeField] private float maxSunIntensity = 1.35f;
        [SerializeField] private float maxMoonIntensity = 0.12f;
        [SerializeField] private float sunDiscIntensity = 1.3f;
        [SerializeField] private float moonDiscIntensity = 0.9f;
        [SerializeField] private float maxStarIntensity = 1f;

        [Header("Fog")]
        [SerializeField] private bool driveFog = true;
        [SerializeField] private float fogDensity = 0.0022f;

        [Header("Clouds")]
        [SerializeField] private Color nightCloudShadow = new(0.02f, 0.025f, 0.04f);
        [SerializeField] private Color nightCloudLit = new(0.16f, 0.19f, 0.3f);
        [SerializeField] private Color dayCloudShadow = new(0.42f, 0.46f, 0.54f);
        [SerializeField] private Color dayCloudLit = new(1f, 0.98f, 0.94f);
        [SerializeField] private Color sunsetCloudShadow = new(0.28f, 0.16f, 0.2f);
        [SerializeField] private Color sunsetCloudLit = new(1f, 0.55f, 0.32f);
        [Range(0f, 1f)]
        [SerializeField] private float cloudCoverage = 0.45f;
        [Range(0f, 2f)]
        [SerializeField] private float cloudScatter = 1f;
        [SerializeField] private Vector2 windDirection = new(1f, 0.35f);
        [SerializeField] private float windSpeed = 0.02f;

        [SerializeField] private float timeOfDay;

        private Vector2 _cloudOffset;

        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");
        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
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
        private static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");

        public float TimeOfDay => timeOfDay;

        private void Awake()
        {
            Apply(timeOfDay);
        }

        private void Update()
        {
            if (windSpeed <= 0f || windDirection.sqrMagnitude <= 0.0001f)
                return;

            var drift = windDirection.normalized * (windSpeed * Time.deltaTime);
            _cloudOffset = new Vector2(Mathf.Repeat(_cloudOffset.x + drift.x, 1000f), Mathf.Repeat(_cloudOffset.y + drift.y, 1000f));
            skyMaterial.SetVector(CloudOffsetId, _cloudOffset);
        }

        public void SetTimeOfDay(float hours)
        {
            var next = Mathf.Repeat(hours, 24f);

            if (Mathf.Abs(next - timeOfDay) < 0.01f)
                return;

            timeOfDay = next;
            Apply(timeOfDay);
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
            var dusk = 1f - Mathf.Clamp01(Mathf.Abs(altitude) / 0.24f);
            var night = 1f - Mathf.InverseLerp(-0.16f, 0.02f, altitude);

            var zenith = Color.Lerp(Color.Lerp(nightZenith, dayZenith, day), sunsetZenith, dusk * 0.75f);
            var horizon = Color.Lerp(Color.Lerp(nightHorizon, dayHorizon, day), sunsetHorizon, dusk);
            var ground = Color.Lerp(Color.Lerp(nightGround, dayGround, day), horizon, 0.7f);
            var sunColor = Color.Lerp(sunsetSun, daySun, Mathf.Clamp01(altitude * 3f));

            skyMaterial.SetVector(SunDirectionId, sunDirection);
            skyMaterial.SetVector(MoonDirectionId, moonDirection);
            skyMaterial.SetColor(ZenithId, zenith);
            skyMaterial.SetColor(HorizonId, horizon);
            skyMaterial.SetColor(GroundId, ground);
            skyMaterial.SetColor(SunColorId, sunColor);
            skyMaterial.SetColor(MoonColorId, moonTint);
            skyMaterial.SetFloat(StarIntensityId, night * maxStarIntensity);
            skyMaterial.SetVector(StarPoleDirectionId, starPole);
            skyMaterial.SetFloat(StarRotationId, starRotation);
            skyMaterial.SetFloat(SunDiscId, sunDiscIntensity);
            skyMaterial.SetFloat(MoonDiscId, moonDiscIntensity * (1f - day));

            var cloudShadow = Color.Lerp(Color.Lerp(nightCloudShadow, dayCloudShadow, day), sunsetCloudShadow, dusk * 0.8f);
            var cloudLit = Color.Lerp(Color.Lerp(nightCloudLit, dayCloudLit, day), sunsetCloudLit, dusk * 0.9f);

            skyMaterial.SetColor(CloudShadowColorId, cloudShadow);
            skyMaterial.SetColor(CloudLitColorId, cloudLit);
            skyMaterial.SetFloat(CloudCoverageId, cloudCoverage);
            skyMaterial.SetFloat(CloudScatterId, cloudScatter);
            skyMaterial.SetVector(CloudLightDirectionId, altitude > 0f ? sunDirection : moonDirection);
            skyMaterial.SetVector(CloudOffsetId, _cloudOffset);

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

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zenith;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.reflectionIntensity = 0f;

            if (!driveFog)
                return;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizon;
            RenderSettings.fogDensity = fogDensity;
        }
    }
}
