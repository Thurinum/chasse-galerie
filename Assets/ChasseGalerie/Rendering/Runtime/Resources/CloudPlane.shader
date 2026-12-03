Shader "ChasseGalerie/CloudPlane"
{
    Properties
    {
        _CloudNoise ("Cloud Noise (R shape, G/B erosion, A variation)", 2D) = "gray" {}
        _CloudScale ("Cloud Scale", Float) = 1.1
        _Coverage ("Coverage", Range(0, 1)) = 0.7
        _Density ("Density", Range(0.1, 8)) = 2.5
        _Opacity ("Opacity", Range(0, 1)) = 1
        _LitColor ("Lit Color", Color) = (1, 1, 1, 1)
        _ShadowColor ("Shadow Color", Color) = (0.4, 0.45, 0.55, 1)
        _SilverLining ("Silver Lining", Range(0, 2)) = 0.6
        _Scatter ("Scatter", Range(0, 2)) = 1
        _LightDirection ("Light Direction", Vector) = (0, 1, 0, 0)
        _DetailScale ("Detail Scale", Float) = 6
        _Erosion ("Erosion", Range(0, 1)) = 0.35
        _BumpStrength ("Depth Strength", Range(0, 8)) = 2
        _Thickness ("Layer Thickness", Range(0, 8)) = 1.2
        _Softness ("Edge Softness", Range(0.01, 1)) = 0.35
        _HorizonFade ("Horizon Fade", Range(0.005, 0.5)) = 0.12
        _FadeNear ("Enter Fade Start", Float) = 20
        _FadeFar ("Enter Fade End", Float) = 120
        _EdgeFadeStart ("Plane Edge Fade Start", Float) = 12000
        _EdgeFadeEnd ("Plane Edge Fade End", Float) = 19000
        _EdgeJitter ("Plane Edge Jitter", Float) = 4000
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Clouds"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CloudVertex
            #pragma fragment CloudFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudNoise);
            SAMPLER(sampler_CloudNoise);
            float4 _CloudNoise_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudNoise_ST;
                float _CloudScale;
                half _Coverage;
                half _Density;
                half _Opacity;
                half4 _LitColor;
                half4 _ShadowColor;
                half _SilverLining;
                half _Scatter;
                float4 _LightDirection;
                float _DetailScale;
                half _Erosion;
                half _BumpStrength;
                half _Thickness;
                half _Softness;
                half _HorizonFade;
                float _FadeNear;
                float _FadeFar;
                float _EdgeFadeStart;
                float _EdgeFadeEnd;
                float _EdgeJitter;
                float4 _CloudDrift;
                float4 _CloudRotation;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings CloudVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 positionCS = TransformWorldToHClip(output.positionWS);
                positionCS.z = positionCS.w * UNITY_RAW_FAR_CLIP_VALUE;
                output.positionCS = positionCS;
                output.uv = input.uv;
                return output;
            }

            static const int CloudSliceCount = 6;

            float SampleShape(float2 uv)
            {
                float4 noise = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv);
                float shape = saturate((noise.r - (1.0 - _Coverage)) * 2.4);
                return shape * shape * (3.0 - 2.0 * shape);
            }

            half4 CloudFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 cameraPosition = _WorldSpaceCameraPos.xyz;
                float3 toCamera = cameraPosition - input.positionWS;
                float distanceToCamera = length(toCamera);
                float3 viewDir = toCamera / max(distanceToCamera, 1e-4);

                float2 rotation = _CloudRotation.xy;
                float2 uv = input.positionWS.xz;
                uv = float2(uv.x * rotation.x - uv.y * rotation.y,
                            uv.x * rotation.y + uv.y * rotation.x);
                uv = uv / max(_CloudScale, 0.001) + _CloudDrift.xy;

                float2 parallax = viewDir.xz * _Thickness * 0.05;
                float4 noise = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv);

                float coverage = 0.0;
                [unroll]
                for (int slice = 0; slice < CloudSliceCount; slice++)
                {
                    float sliceDepth = (slice + 0.5) / (float)CloudSliceCount * 0.75;
                    coverage += SampleShape(uv - parallax * sliceDepth);
                }
                coverage /= (float)CloudSliceCount;

                float erosion = saturate(noise.g * 1.2) * saturate(noise.b * 1.2);
                erosion = lerp(erosion, 1.0, _Erosion);
                float density = saturate(coverage * (_Density * 0.45)) * _Opacity;

                float texel = _CloudNoise_TexelSize.x * _DetailScale;
                float slopeX = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv + float2(texel, 0.0)).r;
                float slopeY = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv + float2(0.0, texel)).r;
                float3 normal = normalize(float3(-(noise.r - slopeX) * _BumpStrength,
                                                 1.0,
                                                 -(noise.r - slopeY) * _BumpStrength));

                float3 planeLight = normalize(float3(_LightDirection.x, _LightDirection.z, _LightDirection.y));
                float facing = saturate(dot(normal, planeLight) * 0.5 + 0.5);
                float thin = 1.0 - saturate(density * 1.2);
                float core = saturate(1.0 - density * 0.7);
                float lit = saturate((0.45 + 0.6 * facing + 0.15 * thin) * core * _Scatter);
                float silver = pow(saturate(dot(viewDir, normalize(_LightDirection.xyz))), 10.0) * (1.0 - density) * _SilverLining;

                float3 color = lerp(_ShadowColor.rgb, _LitColor.rgb, lit) + _LitColor.rgb * silver;

                float grazing = smoothstep(0.0, _HorizonFade, abs(viewDir.y));
                float altitudeFade = saturate(abs(cameraPosition.y - input.positionWS.y) / max(distanceToCamera, 1e-3));
                float enterFade = smoothstep(_FadeNear, _FadeFar, abs(cameraPosition.y - input.positionWS.y));
                float alpha = saturate(density) * grazing * enterFade;
                alpha *= smoothstep(0.0, 0.05, altitudeFade);

                float radialDistance = length(input.positionWS.xz - cameraPosition.xz);
                float edgeJitter = (noise.a - 0.5) * _EdgeJitter;
                float edgeFade = 1.0 - smoothstep(_EdgeFadeStart + edgeJitter, _EdgeFadeEnd + edgeJitter, radialDistance);
                alpha *= saturate(edgeFade * 1.6 - noise.a * 0.6);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
