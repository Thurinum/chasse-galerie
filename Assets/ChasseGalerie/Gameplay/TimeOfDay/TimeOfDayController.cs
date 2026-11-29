using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
    public sealed class TimeOfDayController : MonoBehaviour
    {
        [SerializeField] Material skyMaterial;
        [SerializeField] Light sunLight;
        [SerializeField] Light moonLight;

        [Header("Orbit")]
        [SerializeField] float sunAzimuth = 35f;

        [Header("Night")]
        [SerializeField] Color nightZenith = new(0.008f, 0.012f, 0.035f);
        [SerializeField] Color nightHorizon = new(0.03f, 0.045f, 0.085f);
        [SerializeField] Color nightGround = new(0.012f, 0.012f, 0.018f);

        [Header("Day")]
        [SerializeField] Color dayZenith = new(0.1f, 0.24f, 0.55f);
        [SerializeField] Color dayHorizon = new(0.62f, 0.74f, 0.88f);
        [SerializeField] Color dayGround = new(0.16f, 0.15f, 0.12f);

        [Header("Sunset")]
        [SerializeField] Color sunsetZenith = new(0.18f, 0.12f, 0.26f);
        [SerializeField] Color sunsetHorizon = new(0.98f, 0.42f, 0.16f);
        [SerializeField] Color sunsetSun = new(1f, 0.52f, 0.22f);
        [SerializeField] Color daySun = new(1f, 0.96f, 0.88f);
        [SerializeField] Color moonTint = new(0.55f, 0.65f, 0.95f);

        [Header("Lighting")]
        [SerializeField] float maxSunIntensity = 1.35f;
        [SerializeField] float maxMoonIntensity = 0.12f;
        [SerializeField] float sunDiscIntensity = 1.3f;
        [SerializeField] float moonDiscIntensity = 0.9f;
        [SerializeField] float maxStarIntensity = 1f;

        [Header("Fog")]
        [SerializeField] bool driveFog = true;
        [SerializeField] float fogDensity = 0.0022f;

        [SerializeField] float timeOfDay;

        static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");
        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        static readonly int StarIntensityId = Shader.PropertyToID("_StarIntensity");
        static readonly int SunDiscId = Shader.PropertyToID("_SunDiscIntensity");
        static readonly int MoonDiscId = Shader.PropertyToID("_MoonDiscIntensity");

        public float TimeOfDay => timeOfDay;
        public Vector3 SunDirection { get; private set; } = Vector3.down;

        void Awake()
        {
            Apply(timeOfDay);
        }

        public void SetTimeOfDay(float hours)
        {
            timeOfDay = Mathf.Repeat(hours, 24f);
            Apply(timeOfDay);
        }

        void Apply(float hours)
        {
            var angle = hours / 24f * 360f - 90f;
            var elevation = angle * Mathf.Deg2Rad;
            var orbit = Quaternion.Euler(0f, sunAzimuth, 0f);
            var sunDirection = orbit * new Vector3(Mathf.Cos(elevation), Mathf.Sin(elevation), 0f);
            var moonDirection = orbit * new Vector3(-Mathf.Cos(elevation), -Mathf.Sin(elevation), 0f);

            SunDirection = sunDirection;

            var altitude = sunDirection.y;
            var day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.22f, altitude));
            var dusk = 1f - Mathf.Clamp01(Mathf.Abs(altitude) / 0.24f);
            var night = 1f - Mathf.InverseLerp(-0.16f, 0.02f, altitude);

            var zenith = Color.Lerp(Color.Lerp(nightZenith, dayZenith, day), sunsetZenith, dusk * 0.75f);
            var horizon = Color.Lerp(Color.Lerp(nightHorizon, dayHorizon, day), sunsetHorizon, dusk);
            var ground = Color.Lerp(Color.Lerp(nightGround, dayGround, day), horizon, 0.7f);
            var sunColor = Color.Lerp(sunsetSun, daySun, Mathf.Clamp01(altitude * 3f));

            var material = skyMaterial != null ? skyMaterial : RenderSettings.skybox;

            if (material != null)
            {
                material.SetVector(SunDirectionId, sunDirection);
                material.SetVector(MoonDirectionId, moonDirection);
                material.SetColor(ZenithId, zenith);
                material.SetColor(HorizonId, horizon);
                material.SetColor(GroundId, ground);
                material.SetColor(SunColorId, sunColor);
                material.SetColor(MoonColorId, moonTint);
                material.SetFloat(StarIntensityId, night * maxStarIntensity);
                material.SetFloat(SunDiscId, sunDiscIntensity);
                material.SetFloat(MoonDiscId, moonDiscIntensity * (1f - day));
            }

            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.LookRotation(-sunDirection, Vector3.up);
                sunLight.color = sunColor;
                sunLight.intensity = Mathf.Clamp01(altitude * 6f + 0.05f) * maxSunIntensity;

                if (Application.isPlaying)
                    sunLight.enabled = sunLight.intensity > 0.002f;
            }

            if (moonLight != null)
            {
                moonLight.transform.rotation = Quaternion.LookRotation(-moonDirection, Vector3.up);
                moonLight.color = moonTint;
                moonLight.intensity = Mathf.Clamp01(-altitude * 3f) * maxMoonIntensity;

                if (Application.isPlaying)
                    moonLight.enabled = moonLight.intensity > 0.002f;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zenith;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.reflectionIntensity = 0f;

            if (driveFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = horizon;
                RenderSettings.fogDensity = fogDensity;
            }
        }
    }
}
