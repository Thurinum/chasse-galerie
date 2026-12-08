using UnityEngine;

namespace ChasseGalerie.Rendering
{
    public static class GradientFog
    {
        static readonly int SunColorId = Shader.PropertyToID("_GradientFogSunColor");
        static readonly int OppositeColorId = Shader.PropertyToID("_GradientFogOppositeColor");
        static readonly int WeatherColorId = Shader.PropertyToID("_GradientFogWeatherColor");
        static readonly int WeatherZenithColorId = Shader.PropertyToID("_GradientFogWeatherZenithColor");
        static readonly int WeatherGroundColorId = Shader.PropertyToID("_GradientFogWeatherGroundColor");
        static readonly int WeatherAbsoluteId = Shader.PropertyToID("_GradientFogWeatherAbsolute");
        static readonly int SunAzimuthId = Shader.PropertyToID("_GradientFogSunAzimuth");
        static readonly int SunDirectionId = Shader.PropertyToID("_GradientFogSunDirection");
        static readonly int ScatterTintId = Shader.PropertyToID("_GradientFogScatterTint");
        static readonly int ScatterStrengthId = Shader.PropertyToID("_GradientFogScatterStrength");
        static readonly int ScatterPowerId = Shader.PropertyToID("_GradientFogScatterPower");
        static readonly int DensityId = Shader.PropertyToID("_GradientFogDensity");
        static readonly int WeatherDensityId = Shader.PropertyToID("_GradientFogWeatherDensity");
        static readonly int HeightFalloffId = Shader.PropertyToID("_GradientFogHeightFalloff");
        static readonly int BaseHeightId = Shader.PropertyToID("_GradientFogBaseHeight");
        static readonly int WeatherWeightId = Shader.PropertyToID("_GradientFogWeatherWeight");
        static readonly int DistanceStartId = Shader.PropertyToID("_GradientFogDistanceStart");
        static readonly int DistanceEndId = Shader.PropertyToID("_GradientFogDistanceEnd");
        static readonly int ZenithColorId = Shader.PropertyToID("_GradientFogZenithColor");
        static readonly int GradientPowerId = Shader.PropertyToID("_GradientFogGradientPower");
        static readonly int SkyAmbientId = Shader.PropertyToID("_GradientSkyAmbientIntensity");
        static readonly int GroundBounceColorId = Shader.PropertyToID("_GradientGroundBounceColor");
        static readonly int GroundBounceStrengthId = Shader.PropertyToID("_GradientGroundBounceStrength");

        static GradientFog()
        {
            Shader.SetGlobalColor(SunColorId, Color.white);
            Shader.SetGlobalColor(OppositeColorId, Color.white);
            Shader.SetGlobalColor(WeatherColorId, Color.white);
            Shader.SetGlobalColor(WeatherZenithColorId, Color.white);
            Shader.SetGlobalColor(WeatherGroundColorId, Color.white);
            Shader.SetGlobalFloat(WeatherAbsoluteId, 0f);
            Shader.SetGlobalColor(ScatterTintId, new Color(1f, 0.92f, 0.8f, 1f));
            Shader.SetGlobalVector(SunAzimuthId, new Vector4(0f, 1f, 0f, 0f));
            Shader.SetGlobalVector(SunDirectionId, new Vector4(0f, 1f, 0f, 0f));
            Shader.SetGlobalFloat(ScatterStrengthId, 0.45f);
            Shader.SetGlobalFloat(ScatterPowerId, 6f);
            Shader.SetGlobalFloat(DensityId, 0.0022f);
            Shader.SetGlobalFloat(WeatherDensityId, 0f);
            Shader.SetGlobalFloat(HeightFalloffId, 0.012f);
            Shader.SetGlobalFloat(BaseHeightId, 0f);
            Shader.SetGlobalFloat(WeatherWeightId, 0f);
            Shader.SetGlobalFloat(DistanceStartId, 0f);
            Shader.SetGlobalFloat(DistanceEndId, 0f);
            Shader.SetGlobalColor(ZenithColorId, Color.white);
            Shader.SetGlobalFloat(GradientPowerId, 1000f);
            Shader.SetGlobalFloat(SkyAmbientId, 1f);
            Shader.SetGlobalColor(GroundBounceColorId, new Color(0.35f, 0.33f, 0.3f, 1f));
            Shader.SetGlobalFloat(GroundBounceStrengthId, 0.35f);
        }

        public static Color SkyColor { get; private set; } = Color.white;
        public static Color SkyOppositeColor { get; private set; } = Color.white;

        public static Color ToShaderColor(Color color)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
        }

        public static void SetSky(Color sunSide, Color oppositeSide, Vector3 sunDirection)
        {
            SkyColor = sunSide;
            SkyOppositeColor = oppositeSide;

            var direction = sunDirection.sqrMagnitude > 1e-6f ? sunDirection.normalized : Vector3.up;
            var flat = new Vector2(direction.x, direction.z);
            var azimuth = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;

            Shader.SetGlobalColor(SunColorId, ToShaderColor(sunSide));
            Shader.SetGlobalColor(OppositeColorId, ToShaderColor(oppositeSide));
            Shader.SetGlobalVector(SunAzimuthId, new Vector4(azimuth.x, azimuth.y, 0f, 0f));
            Shader.SetGlobalVector(SunDirectionId, direction);
            Shader.SetGlobalColor(ZenithColorId, ToShaderColor(sunSide));
            Shader.SetGlobalFloat(GradientPowerId, 1000f);
        }

        public static void SetSkyGradient(Color zenith, float gradientPower)
        {
            Shader.SetGlobalColor(ZenithColorId, ToShaderColor(zenith));
            Shader.SetGlobalFloat(GradientPowerId, Mathf.Clamp(gradientPower, 0.05f, 32f));
        }

        public static void SetSkyAmbient(float intensity)
        {
            Shader.SetGlobalFloat(SkyAmbientId, Mathf.Max(0f, intensity));
        }

        public static void SetGroundBounce(Color color, float strength)
        {
            Shader.SetGlobalColor(GroundBounceColorId, ToShaderColor(color));
            Shader.SetGlobalFloat(GroundBounceStrengthId, Mathf.Max(0f, strength));
        }

        public static void SetFog(float density, float baseHeight, float heightFalloff, float scatterStrength,
            float scatterPower, Color scatterTint)
        {
            Shader.SetGlobalFloat(DensityId, Mathf.Max(0f, density));
            Shader.SetGlobalFloat(BaseHeightId, baseHeight);
            Shader.SetGlobalFloat(HeightFalloffId, Mathf.Max(0f, heightFalloff));
            Shader.SetGlobalFloat(ScatterStrengthId, Mathf.Clamp(scatterStrength, 0f, 2f));
            Shader.SetGlobalFloat(ScatterPowerId, Mathf.Clamp(scatterPower, 1f, 32f));
            Shader.SetGlobalColor(ScatterTintId, ToShaderColor(scatterTint));
        }

        public static void SetWeather(Color color, Color zenithColor, Color groundColor, float addedDensity, float weight,
            bool absolute)
        {
            Shader.SetGlobalColor(WeatherColorId, ToShaderColor(color));
            Shader.SetGlobalColor(WeatherZenithColorId, ToShaderColor(zenithColor));
            Shader.SetGlobalColor(WeatherGroundColorId, ToShaderColor(groundColor));
            Shader.SetGlobalFloat(WeatherDensityId, Mathf.Max(0f, addedDensity));
            Shader.SetGlobalFloat(WeatherWeightId, Mathf.Clamp01(weight));
            Shader.SetGlobalFloat(WeatherAbsoluteId, absolute ? 1f : 0f);
        }

        public static void ClearWeather()
        {
            Shader.SetGlobalFloat(WeatherDensityId, 0f);
            Shader.SetGlobalFloat(WeatherWeightId, 0f);
            Shader.SetGlobalFloat(WeatherAbsoluteId, 0f);
        }

        public static void SetDistance(float start, float end)
        {
            Shader.SetGlobalFloat(DistanceStartId, Mathf.Max(0f, start));
            Shader.SetGlobalFloat(DistanceEndId, end > 0f ? Mathf.Max(start + 1f, end) : 0f);
        }
    }
}
