#ifndef CHASSEGALERIE_GRADIENT_FOG_INCLUDED
#define CHASSEGALERIE_GRADIENT_FOG_INCLUDED

float4 _GradientFogSunColor;
float4 _GradientFogOppositeColor;
float4 _GradientFogWeatherColor;
float4 _GradientFogSunAzimuth;
float _GradientFogDensity;
float _GradientFogWeatherDensity;
float _GradientFogHeightFalloff;
float _GradientFogBaseHeight;
float _GradientFogWeatherWeight;

float GradientSunSide(float3 viewDirection)
{
    float2 azimuth = normalize(_GradientFogSunAzimuth.xy + 1e-5);
    float sunSide = dot(viewDirection.xz, azimuth) * 0.5 + 0.5;
    return smoothstep(0.0, 0.5, sunSide);
}

float3 GradientHorizonColor(float3 viewDirection)
{
    return lerp(_GradientFogOppositeColor.rgb, _GradientFogSunColor.rgb, GradientSunSide(viewDirection));
}

float3 GradientFogColor(float3 directionToCamera)
{
    float3 color = GradientHorizonColor(-directionToCamera);
    return lerp(color, _GradientFogWeatherColor.rgb, _GradientFogWeatherWeight);
}

float3 ApplyGradientFog(float3 color, float3 worldPosition, float3 viewDirection, float viewDepth)
{
    float height = max(worldPosition.y - _GradientFogBaseHeight, 0.0);
    float density = _GradientFogDensity * _GradientFogWeatherDensity * exp(-height * _GradientFogHeightFalloff);
    float opacity = saturate(1.0 - exp(-density * viewDepth));

    return lerp(color, GradientFogColor(viewDirection), opacity);
}

#endif
