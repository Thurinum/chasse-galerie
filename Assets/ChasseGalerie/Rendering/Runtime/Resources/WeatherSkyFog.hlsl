#ifndef CHASSEGALERIE_WEATHER_SKY_FOG_INCLUDED
#define CHASSEGALERIE_WEATHER_SKY_FOG_INCLUDED

float4 _WeatherSkyFogColor;
float _WeatherSkyFog;

float3 ApplyWeatherSkyFog(float3 skyColor, float3 viewDirection)
{
    float horizon = saturate(1.0 - viewDirection.y * 1.6);
    float amount = saturate(_WeatherSkyFog * lerp(0.6, 1.0, horizon));
    return lerp(skyColor, _WeatherSkyFogColor.rgb, amount);
}

#endif
