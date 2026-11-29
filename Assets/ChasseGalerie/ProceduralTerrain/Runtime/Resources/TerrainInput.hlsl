#ifndef CHASSE_GALERIE_TERRAIN_INPUT_INCLUDED
#define CHASSE_GALERIE_TERRAIN_INPUT_INCLUDED

TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
TEXTURE2D(_SlopeTex); SAMPLER(sampler_SlopeTex);
TEXTURE2D(_HighTex); SAMPLER(sampler_HighTex);
TEXTURE2D(_VariationTex); SAMPLER(sampler_VariationTex);
TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

CBUFFER_START(UnityPerMaterial)
    float4 _MainTiling;
    float _MainRoughness;
    float _MainNormalIntensity;
    float4 _SlopeTiling;
    float _SlopeRoughness;
    float _SlopeNormalIntensity;
    float4 _HighTiling;
    float _HighRoughness;
    float _HighNormalIntensity;
    float4 _VariationTiling;
    float _VariationRoughness;
    float _VariationNormalIntensity;
    float4 _NoiseTiling;
    float _NoiseThreshold;
    float _NoiseSmoothness;
    float _VariationStrength;
    float4 _NormalTiling;
    float _NormalStrength;
    float _SlopeStart;
    float _SlopeEnd;
    float _HighStart;
    float _HighEnd;
    float4 _Tint;
CBUFFER_END

#endif
