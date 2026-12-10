#ifndef CHASSEGALERIE_FAKE_LIGHTS_INCLUDED
#define CHASSEGALERIE_FAKE_LIGHTS_INCLUDED

#define MAX_FAKE_LIGHTS 32

float _FakeLightCount;
float4 _FakeLightPositionRadius[MAX_FAKE_LIGHTS];
float4 _FakeLightColor[MAX_FAKE_LIGHTS];
float4 _FakeLightDirection[MAX_FAKE_LIGHTS];
float _TerrainNightFactor;

half3 EvaluateFakeLights(float3 positionWS, float3 normalWS)
{
    half3 result = 0.0h;

    [loop]
    for (int i = 0; i < MAX_FAKE_LIGHTS; i++)
    {
        if (i >= (int)_FakeLightCount)
            break;

        float4 positionRadius = _FakeLightPositionRadius[i];
        float3 delta = positionRadius.xyz - positionWS;
        float distance = length(delta);
        float t = saturate(1.0 - distance / max(positionRadius.w, 0.001));
        half falloff = t * t * t;

        half diffuse = saturate(dot(normalWS, delta / max(distance, 0.001)));
        falloff *= diffuse;

        result += _FakeLightColor[i].rgb * falloff;
    }

    return result * saturate(_TerrainNightFactor);
}

#endif
