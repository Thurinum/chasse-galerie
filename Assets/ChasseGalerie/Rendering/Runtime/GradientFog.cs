using UnityEngine;

namespace ChasseGalerie.Rendering
{
    public static class GradientFog
    {
        static readonly int SunColorId = Shader.PropertyToID("_GradientFogSunColor");
        static readonly int OppositeColorId = Shader.PropertyToID("_GradientFogOppositeColor");
        static readonly int WeatherColorId = Shader.PropertyToID("_GradientFogWeatherColor");
        static readonly int SunAzimuthId = Shader.PropertyToID("_GradientFogSunAzimuth");
        static readonly int DensityId = Shader.PropertyToID("_GradientFogDensity");
        static readonly int WeatherDensityId = Shader.PropertyToID("_GradientFogWeatherDensity");
        static readonly int HeightFalloffId = Shader.PropertyToID("_GradientFogHeightFalloff");
        static readonly int BaseHeightId = Shader.PropertyToID("_GradientFogBaseHeight");
        static readonly int WeatherWeightId = Shader.PropertyToID("_GradientFogWeatherWeight");

        static GradientFog()
        {
            Shader.SetGlobalColor(SunColorId, Color.white);
            Shader.SetGlobalColor(OppositeColorId, Color.white);
            Shader.SetGlobalColor(WeatherColorId, Color.white);
            Shader.SetGlobalVector(SunAzimuthId, new Vector4(0f, 1f, 0f, 0f));
            Shader.SetGlobalFloat(DensityId, 0f);
            Shader.SetGlobalFloat(WeatherDensityId, 1f);
            Shader.SetGlobalFloat(HeightFalloffId, 0.012f);
            Shader.SetGlobalFloat(BaseHeightId, 0f);
            Shader.SetGlobalFloat(WeatherWeightId, 0f);
        }

        public static Color SkyColor { get; private set; } = Color.white;
        public static Color SkyOppositeColor { get; private set; } = Color.white;

        public static Color ToShaderColor(Color color)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
        }

        public static void SetSky(Color sunSide, Color oppositeSide, Vector2 sunAzimuth, float density, float baseHeight, float heightFalloff)
        {
            SkyColor = sunSide;
            SkyOppositeColor = oppositeSide;
            Shader.SetGlobalColor(SunColorId, ToShaderColor(sunSide));
            Shader.SetGlobalColor(OppositeColorId, ToShaderColor(oppositeSide));
            Shader.SetGlobalVector(SunAzimuthId, new Vector4(sunAzimuth.x, sunAzimuth.y, 0f, 0f));
            Shader.SetGlobalFloat(DensityId, Mathf.Max(0f, density));
            Shader.SetGlobalFloat(BaseHeightId, baseHeight);
            Shader.SetGlobalFloat(HeightFalloffId, Mathf.Max(0f, heightFalloff));
        }

        public static void SetWeather(Color color, float densityScale, float weight)
        {
            Shader.SetGlobalColor(WeatherColorId, ToShaderColor(color));
            Shader.SetGlobalFloat(WeatherDensityId, Mathf.Max(0.01f, densityScale));
            Shader.SetGlobalFloat(WeatherWeightId, Mathf.Clamp01(weight));
        }

        public static void ClearWeather()
        {
            Shader.SetGlobalFloat(WeatherDensityId, 1f);
            Shader.SetGlobalFloat(WeatherWeightId, 0f);
        }
    }
}
