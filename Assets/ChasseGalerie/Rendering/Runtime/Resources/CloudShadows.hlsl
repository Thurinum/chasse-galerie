#ifndef CHASSE_GALERIE_CLOUD_SHADOWS_INCLUDED
#define CHASSE_GALERIE_CLOUD_SHADOWS_INCLUDED

TEXTURE2D(_CloudShadowNoise);
SAMPLER(sampler_CloudShadowNoise);

float _CloudShadowEnabled;
float _CloudShadowScale;
float _CloudShadowCoverage;
float _CloudShadowDensity;
float _CloudShadowOpacity;
float _CloudShadowStrength;
float2 _CloudShadowDrift;
float2 _CloudShadowRotation;

float CloudShadowAttenuation(float3 positionWS)
{
    if (_CloudShadowEnabled <= 0.0)
        return 1.0;

    float2 uv = positionWS.xz;
    uv = float2(uv.x * _CloudShadowRotation.x - uv.y * _CloudShadowRotation.y,
                uv.x * _CloudShadowRotation.y + uv.y * _CloudShadowRotation.x);
    uv = uv / max(_CloudShadowScale, 0.001) + _CloudShadowDrift;

    float noise = SAMPLE_TEXTURE2D(_CloudShadowNoise, sampler_CloudShadowNoise, uv).r;
    float shape = saturate((noise - (1.0 - _CloudShadowCoverage)) * 2.4);
    shape = shape * shape * (3.0 - 2.0 * shape);
    float density = saturate(shape * (_CloudShadowDensity * 0.45)) * _CloudShadowOpacity;

    return 1.0 - density * _CloudShadowStrength;
}

#endif
