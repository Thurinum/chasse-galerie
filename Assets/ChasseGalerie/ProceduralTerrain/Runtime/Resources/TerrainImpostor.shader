Shader "ChasseGalerie/Procedural/Terrain Impostor"
{
    Properties
    {
        _BaseMap ("Impostor Texture", 2D) = "white" {}
        _NormalMap ("Impostor Normals", 2D) = "bump" {}
        _EmissionMap ("Impostor Emission", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
        _ImpostorSize ("World Size (Width, Height)", Vector) = (1, 1, 0, 0)
        _LightingScale ("Lighting Scale", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ImpostorVertex
            #pragma fragment ImpostorFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/ChasseGalerie/Rendering/Runtime/Resources/GradientFog.hlsl"
            #include "Assets/ChasseGalerie/Rendering/Runtime/Resources/CloudShadows.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            float _TerrainNightFactor;

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Cutoff;
                float4 _ImpostorSize;
                float _LightingScale;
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
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ImpostorVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float4x4 objectToWorld = UNITY_MATRIX_M;
                float3 center = float3(objectToWorld._m03, objectToWorld._m13, objectToWorld._m23);
                float scale = length(float3(objectToWorld._m00, objectToWorld._m10, objectToWorld._m20));

                float3 toCamera = GetCameraPositionWS() - center;
                toCamera.y = 0;
                float3 cameraRight = cross(normalize(toCamera), float3(0, 1, 0));
                if (dot(cameraRight, cameraRight) < 0.0001)
                    cameraRight = float3(1, 0, 0);
                cameraRight = normalize(cameraRight);

                float3 worldPosition = center
                    + cameraRight * (input.positionOS.x * _ImpostorSize.x * scale)
                    + float3(0, input.positionOS.y * _ImpostorSize.y * scale, 0);

                output.positionCS = TransformWorldToHClip(worldPosition);
                output.positionWS = worldPosition;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 ImpostorFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 sample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _Color;
                clip(sample.a - _Cutoff);

                float3 toCamera = GetCameraPositionWS() - input.positionWS;
                toCamera.y = 0;
                toCamera = normalize(toCamera);
                float3 cameraRight = cross(toCamera, float3(0, 1, 0));
                if (dot(cameraRight, cameraRight) < 0.0001)
                    cameraRight = float3(1, 0, 0);
                cameraRight = normalize(cameraRight);

                half3 tangentNormal = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv).rgb * 2.0h - 1.0h;
                tangentNormal.z = max(tangentNormal.z, 0.25h);
                tangentNormal = normalize(tangentNormal);
                half3 normalWS = normalize(
                    cameraRight * tangentNormal.x +
                    float3(0, 1, 0) * tangentNormal.y +
                    toCamera * tangentNormal.z);
                Light mainLight = GetMainLight();
                half3 ambient = GradientSkyAmbient(normalWS);
                half3 direct = mainLight.color * saturate(dot(normalWS, mainLight.direction)) * mainLight.distanceAttenuation;
                half3 color = sample.rgb * (ambient + direct) * _LightingScale;
                half4 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv);
                color += emission.rgb * emission.a * saturate(_TerrainNightFactor) * 2.0h;
                color *= CloudShadowAttenuation(input.positionWS);
                float viewDepth = -TransformWorldToView(input.positionWS).z;
                color = ApplyGradientFogDistance(color, input.positionWS, GetWorldSpaceNormalizeViewDir(input.positionWS), viewDepth);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ImpostorDepthVertex
            #pragma fragment ImpostorDepthFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Cutoff;
                float4 _ImpostorSize;
                float _LightingScale;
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ImpostorDepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float4x4 objectToWorld = UNITY_MATRIX_M;
                float3 center = float3(objectToWorld._m03, objectToWorld._m13, objectToWorld._m23);
                float scale = length(float3(objectToWorld._m00, objectToWorld._m10, objectToWorld._m20));

                float3 toCamera = GetCameraPositionWS() - center;
                toCamera.y = 0;
                float3 cameraRight = cross(normalize(toCamera), float3(0, 1, 0));
                if (dot(cameraRight, cameraRight) < 0.0001)
                    cameraRight = float3(1, 0, 0);
                cameraRight = normalize(cameraRight);

                float3 worldPosition = center
                    + cameraRight * (input.positionOS.x * _ImpostorSize.x * scale)
                    + float3(0, input.positionOS.y * _ImpostorSize.y * scale, 0);

                output.positionCS = TransformWorldToHClip(worldPosition);
                output.uv = input.uv;
                return output;
            }

            half4 ImpostorDepthFragment(Varyings input) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _Color.a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
