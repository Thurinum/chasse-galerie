Shader "ChasseGalerie/Procedural/IceWater"
{
    Properties
    {
        [Header(Ice)]
        _IceColor ("Ice Color", Color) = (0.55, 0.72, 0.81, 1)
        _DeepColor ("Deep Ice Color", Color) = (0.18, 0.33, 0.43, 1)
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.82

        [Header(Cracks)]
        _CrackColor ("Crack Color", Color) = (0.28, 0.46, 0.57, 1)
        _CrackScale ("Crack Scale", Float) = 0.07
        _CrackWidth ("Crack Width", Range(0.002, 0.2)) = 0.04
        _CrackStrength ("Crack Strength", Range(0, 1)) = 0.8

        [Header(Snow)]
        _SnowColor ("Snow Color", Color) = (0.86, 0.91, 0.95, 1)
        _SnowScale ("Snow Scale", Float) = 0.02
        _SnowThreshold ("Snow Threshold", Range(0, 1)) = 0.58
        _SnowBlend ("Snow Blend", Range(0.001, 0.4)) = 0.12
        _SnowStrength ("Snow Strength", Range(0, 1)) = 0.85

        [Header(Shine)]
        _FresnelColor ("Fresnel Color", Color) = (0.72, 0.87, 0.96, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 4
        _FresnelStrength ("Fresnel Strength", Range(0, 2)) = 0.65
        _SpecularStrength ("Specular Strength", Range(0, 4)) = 1.1
        _SpecularPower ("Specular Power", Range(4, 256)) = 72
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/ChasseGalerie/Rendering/Runtime/Resources/GradientFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _IceColor;
                float4 _DeepColor;
                float4 _Tint;
                float _Smoothness;
                float4 _CrackColor;
                float _CrackScale;
                float _CrackWidth;
                float _CrackStrength;
                float4 _SnowColor;
                float _SnowScale;
                float _SnowThreshold;
                float _SnowBlend;
                float _SnowStrength;
                float4 _FresnelColor;
                float _FresnelPower;
                float _FresnelStrength;
                float _SpecularStrength;
                float _SpecularPower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(cell);
                float b = Hash21(cell + float2(1.0, 0.0));
                float c = Hash21(cell + float2(0.0, 1.0));
                float d = Hash21(cell + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    sum += ValueNoise(p) * amplitude;
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.5;
                }

                return sum;
            }

            float VoronoiEdge(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float first = 8.0;
                float second = 8.0;

                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 offset = float2(x, y);
                        float2 candidate = offset + float2(
                            Hash21(cell + offset),
                            Hash21(cell + offset + float2(37.1, 17.7))) - f;

                        float distanceSquared = dot(candidate, candidate);
                        if (distanceSquared < first)
                        {
                            second = first;
                            first = distanceSquared;
                        }
                        else if (distanceSquared < second)
                        {
                            second = distanceSquared;
                        }
                    }
                }

                return sqrt(second) - sqrt(first);
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 world = input.positionWS.xz;
                float3 normalWS = float3(0.0, 1.0, 0.0);
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float mainEdge = VoronoiEdge(world * _CrackScale);
                float fineEdge = VoronoiEdge(world * _CrackScale * 3.1 + 19.3);
                float crack = 1.0 - smoothstep(0.0, _CrackWidth, mainEdge);
                crack = max(crack, (1.0 - smoothstep(0.0, _CrackWidth * 0.7, fineEdge)) * 0.5);
                crack = saturate(crack) * _CrackStrength;

                float snowNoise = Fbm(world * _SnowScale);
                float snow = smoothstep(
                    _SnowThreshold - _SnowBlend,
                    _SnowThreshold + _SnowBlend,
                    snowNoise) * _SnowStrength;
                snow *= 1.0 - crack * 0.5;

                float variation = ValueNoise(world * _SnowScale * 0.32 + 7.0);
                half3 albedo = lerp(_DeepColor.rgb, _IceColor.rgb, saturate(variation * 1.4 - 0.2));
                albedo = lerp(albedo, _CrackColor.rgb, crack);
                albedo = lerp(albedo, _SnowColor.rgb, snow);
                albedo *= _Tint.rgb;

                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirectionWS)), _FresnelPower);
                float specularPower = lerp(8.0, _SpecularPower, _Smoothness);

                Light mainLight = GetMainLight();
                #if defined(_LIGHT_COOKIES)
                    mainLight.color *= SampleMainLightCookie(input.positionWS);
                #endif
                half3 ambient = SampleSH(normalWS);
                float diffuseTerm = saturate(dot(normalWS, mainLight.direction));
                half3 diffuse = albedo * (ambient + mainLight.color * diffuseTerm);

                float3 halfDirection = normalize(mainLight.direction + viewDirectionWS);
                float specular = pow(saturate(dot(normalWS, halfDirection)), specularPower);
                specular *= _SpecularStrength * saturate(1.0 - snow * 0.8);

                half3 color = diffuse + mainLight.color * specular;
                color += _FresnelColor.rgb * (fresnel * _FresnelStrength);

                float viewDepth = -TransformWorldToView(input.positionWS).z;
                color = ApplyGradientFogDistance(color, input.positionWS, viewDirectionWS, viewDepth);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = float3(0.0, 1.0, 0.0);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
