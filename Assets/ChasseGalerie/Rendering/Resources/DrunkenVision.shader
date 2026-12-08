Shader "ChasseGalerie/DrunkenVision"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "DrunkenVision"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            SAMPLER(sampler_BlitTexture);

            float _DrunkenBlur;
            float _DrunkenDiplopia;
            float _DrunkenSwirl;
            float _DrunkenWarp;

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;

                float amount = _DrunkenBlur + _DrunkenWarp + _DrunkenSwirl + _DrunkenDiplopia;

                if (amount <= 0.0001)
                    return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_BlitTexture, uv);

                #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                float eyeSign = unity_StereoEyeIndex == 0 ? -1.0 : 1.0;
                uv.x += eyeSign * _DrunkenDiplopia;
                #endif

                uv = (uv - 0.5) * (1.0 + _DrunkenDiplopia * 3.0) + 0.5;

                float2 wave = float2(
                    sin(uv.y * 9.0 + _Time.y * 1.7),
                    cos(uv.x * 7.0 + _Time.y * 1.3)) * _DrunkenWarp;
                uv += wave;

                float2 dir = uv - 0.5;

                const int SAMPLES = 6;
                half3 color = 0;

                [unroll]
                for (int i = 0; i < SAMPLES; i++)
                {
                    float t = (float)i / (SAMPLES - 1);
                    float2 sampleUv = uv - dir * (t * _DrunkenBlur);
                    sampleUv += float2(-dir.y, dir.x) * (t * _DrunkenSwirl);

                    color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_BlitTexture, saturate(sampleUv)).rgb;
                }

                return half4(color / SAMPLES, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
