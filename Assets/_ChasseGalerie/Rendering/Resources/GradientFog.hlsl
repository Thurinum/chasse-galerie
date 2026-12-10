#ifndef CHASSEGALERIE_GRADIENT_FOG_INCLUDED
#define CHASSEGALERIE_GRADIENT_FOG_INCLUDED

float4 _GradientFogSunColor;
float4 _GradientFogOppositeColor;
float4 _GradientFogWeatherColor;
float4 _GradientFogWeatherZenithColor;
float4 _GradientFogWeatherGroundColor;
float _GradientFogWeatherAbsolute;
float4 _GradientFogSunDirection;
float4 _GradientFogSunAzimuth;
float4 _GradientFogScatterTint;
float _GradientFogDensity;
float _GradientFogWeatherDensity;
float _GradientFogHeightFalloff;
float _GradientFogBaseHeight;
float _GradientFogWeatherWeight;
float _GradientFogScatterStrength;
float _GradientFogScatterPower;
float _GradientFogDistanceStart;
float _GradientFogDistanceEnd;
float4 _GradientFogZenithColor;
float _GradientFogGradientPower;
float _GradientSkyAmbientIntensity;
float3 _GradientGroundBounceColor;
float _GradientGroundBounceStrength;

float GradientDistanceFade(float viewDepth)
{
    if (_GradientFogDistanceEnd <= 0.0)
        return 0.0;

    float span = max(_GradientFogDistanceEnd - _GradientFogDistanceStart, 1e-3);
    return saturate((viewDepth - _GradientFogDistanceStart) / span);
}

float GradientSunSide(float3 viewDirection)
{
    float2 azimuth = normalize(_GradientFogSunAzimuth.xy + 1e-5);
    float sunSide = dot(viewDirection.xz, azimuth) * 0.5 + 0.5;
    return smoothstep(-0.5, 1.5, sunSide);
}

float3 GradientHorizonColor(float3 viewDirection)
{
    return lerp(_GradientFogOppositeColor.rgb, _GradientFogSunColor.rgb, GradientSunSide(viewDirection));
}

float3 GradientInscatter(float3 viewDirection)
{
    float3 sunDirection = normalize(_GradientFogSunDirection.xyz);
    float cosAngle = saturate(dot(viewDirection, sunDirection) * 0.5 + 0.5);
    float forward = pow(cosAngle, _GradientFogScatterPower);
    float grazing = 1.0 - saturate(viewDirection.y);
    float sunAboveHorizon = saturate(sunDirection.y * 6.0 + 0.15);
    return _GradientFogScatterTint.rgb * _GradientFogSunColor.rgb
        * (forward * grazing * sunAboveHorizon * _GradientFogScatterStrength);
}

float3 GradientSkyColor(float3 viewDirection)
{
    float3 direction = normalize(viewDirection);
    float up = saturate(direction.y);
    float sunSide = GradientSunSide(direction);
    float power = max(lerp(_GradientFogGradientPower * 2.5, _GradientFogGradientPower, sunSide), 1e-3);
    return lerp(GradientHorizonColor(direction), _GradientFogZenithColor.rgb, pow(up, power));
}

float GradientWeatherHaze(float3 lookDirection)
{
    float horizon = saturate(1.0 - lookDirection.y * 1.6);
    return saturate(_GradientFogWeatherWeight * lerp(0.55, 1.0, horizon));
}

float3 GradientApplyWeather(float3 color, float3 lookDirection)
{
    return lerp(color, _GradientFogWeatherColor.rgb, GradientWeatherHaze(lookDirection));
}

float3 GradientFogColor(float3 viewDirection)
{
    float3 direction = -viewDirection;
    return GradientSkyColor(direction) + GradientInscatter(direction);
}

float3 GradientWeatherFogColor(float3 viewDirection)
{
    float3 direction = -viewDirection;
    float up = saturate(direction.y);
    float down = saturate(-direction.y);
    float3 weatherGradient = lerp(_GradientFogWeatherColor.rgb, _GradientFogWeatherZenithColor.rgb, pow(up, 1.6));
    weatherGradient = lerp(weatherGradient, _GradientFogWeatherGroundColor.rgb, pow(down, 1.4));

    if (_GradientFogWeatherAbsolute > 0.5)
        return weatherGradient;

    return GradientApplyWeather(GradientFogColor(viewDirection), direction);
}

float3 GradientSkyAmbient(float3 normalWS)
{
    float3 sky = GradientSkyColor(normalWS);
    float3 ground = _GradientGroundBounceColor * _GradientGroundBounceStrength;
    float blend = saturate(normalWS.y * 0.5 + 0.5);
    return lerp(ground, sky, blend) * _GradientSkyAmbientIntensity;
}

float GradientFogOpticalDepth(float viewDistance, float3 viewDirection)
{
    float falloff = max(_GradientFogHeightFalloff, 1e-4);
    float height = max(GetCameraPositionWS().y - _GradientFogBaseHeight, 0.0);
    float extinction = (_GradientFogDensity + _GradientFogWeatherDensity) * exp(-height * falloff);

    float slope = falloff * viewDirection.y;
    float integral = abs(slope) < 1e-4
        ? viewDistance
        : (1.0 - exp(-slope * viewDistance)) / slope;

    return extinction * max(integral, 0.0);
}

float3 ApplyGradientFog(float3 color, float3 worldPosition, float3 viewDirection, float viewDepth)
{
    float distance = max(viewDepth, 0.0);
    float opacity = saturate(1.0 - exp(-GradientFogOpticalDepth(distance, viewDirection)));
    return lerp(color, GradientWeatherFogColor(viewDirection), opacity);
}

float3 ApplyGradientFogDistance(float3 color, float3 worldPosition, float3 viewDirection, float viewDepth)
{
    float3 fogColor = GradientWeatherFogColor(viewDirection);
    float opacity = saturate(1.0 - exp(-GradientFogOpticalDepth(max(viewDepth, 0.0), viewDirection)));
    color = lerp(color, fogColor, opacity);
    return lerp(color, fogColor, GradientDistanceFade(viewDepth));
}

#endif
