Shader "Hidden/ChasseGalerie/CloudShadowCookie"
{
    Properties
    {
        _CloudNoise ("Cloud Noise (R shape, A variation)", 2D) = "gray" {}
        _Coverage ("Coverage", Range(0, 1)) = 0.5
        _Softness ("Softness", Range(0.001, 0.5)) = 0.16
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudNoise);
            SAMPLER(sampler_CloudNoise);

            float _Coverage;
            float _Softness;
            float _ShadowStrength;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float4 noise = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, input.uv);
                float shape = saturate((noise.r - 0.5) * 1.2 + 0.5);
                float edge = shape - (1.0 - _Coverage);
                float mask = saturate(edge / max(_Softness, 0.001));
                mask = mask * mask * (3.0 - 2.0 * mask);
                float light = lerp(1.0 - _ShadowStrength, 1.0, mask);
                return half4(light, light, light, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
