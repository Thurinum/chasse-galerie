Shader "ChasseGalerie/Procedural/Terrain"
{
    Properties
    {
        [Header(Main Terrain)]
        _MainTex ("Main Terrain", 2D) = "white" {}
        _MainTiling ("Main Tiling (XY) Offset (ZW)", Vector) = (10, 10, 0, 0)
        _MainRoughness ("Main Roughness", Range(0, 1)) = 0.92
        _MainNormalIntensity ("Main Normal Intensity", Range(0, 2)) = 1

        [Header(Slopes)]
        _SlopeTex ("Slope Rock", 2D) = "gray" {}
        _SlopeTiling ("Slope Tiling (XY) Offset (ZW)", Vector) = (8, 8, 0, 0)
        _SlopeRoughness ("Slope Roughness", Range(0, 1)) = 0.82
        _SlopeNormalIntensity ("Slope Normal Intensity", Range(0, 2)) = 1.2

        [Header(High Elevation)]
        _HighTex ("High Elevation", 2D) = "white" {}
        _HighTiling ("High Tiling (XY) Offset (ZW)", Vector) = (12, 12, 0, 0)
        _HighRoughness ("High Roughness", Range(0, 1)) = 0.95
        _HighNormalIntensity ("High Normal Intensity", Range(0, 2)) = 0.8

        [Header(Variation)]
        _VariationTex ("Main Terrain Variation", 2D) = "gray" {}
        _VariationTiling ("Variation Tiling (XY) Offset (ZW)", Vector) = (14, 14, 0, 0)
        _VariationRoughness ("Variation Roughness", Range(0, 1)) = 0.9
        _VariationNormalIntensity ("Variation Normal Intensity", Range(0, 2)) = 1

        [Header(Variation Mask)]
        _NoiseTex ("Perlin Noise Mask", 2D) = "gray" {}
        _NoiseTiling ("Noise Tiling (XY) Offset (ZW)", Vector) = (2.5, 2.5, 0, 0)
        _NoiseThreshold ("Noise Threshold", Range(0, 1)) = 0.5
        _NoiseSmoothness ("Noise Blend", Range(0.001, 0.5)) = 0.12
        _VariationStrength ("Variation Strength", Range(0, 1)) = 0.8

        [Header(Normals)]
        [Normal] _NormalMap ("Terrain Normal Map", 2D) = "bump" {}
        _NormalTiling ("Normal Tiling (XY) Offset (ZW)", Vector) = (16, 16, 0, 0)
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.7

        [Header(Blend Ranges)]
        _SlopeStart ("Slope Start", Range(0, 1)) = 0.12
        _SlopeEnd ("Slope End", Range(0, 1)) = 0.55
        _HighStart ("High Elevation Start", Range(0, 1)) = 0.82
        _HighEnd ("High Elevation End", Range(0, 1)) = 0.96
        _Tint ("Tint", Color) = (1, 1, 1, 1)

        [Header(Village Roads)]
        _RoadColor ("Road Colour", Color) = (0.36, 0.29, 0.21, 1)
        _RoadStrength ("Road Strength", Range(0, 1)) = 0.9
        _RoadEdgeSoftness ("Road Edge Softness", Range(0.01, 2)) = 0.35
        _RoadRoughness ("Road Roughness", Range(0, 1)) = 0.98
        _RoadNormalIntensity ("Road Normal Intensity", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex TerrainVertex
            #pragma fragment TerrainFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/ChasseGalerie/Rendering/Runtime/Resources/GradientFog.hlsl"
            #include "Assets/ChasseGalerie/Rendering/Runtime/Resources/CloudShadows.hlsl"
            #include "TerrainInput.hlsl"

            float4 _TerrainHeightRange;

            float TerrainRoadDistance(float2 position, float2 from, float2 to)
            {
                float2 delta = to - from;
                float lengthSquared = dot(delta, delta);
                float t = lengthSquared > 0.0001 ? saturate(dot(position - from, delta) / lengthSquared) : 0.0;
                return length(from + delta * t - position);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings TerrainVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = positionInput.positionCS;
                output.positionWS = positionInput.positionWS;
                output.normalWS = normalInput.normalWS;
                output.tangentWS = half4(normalInput.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(positionInput.positionCS.z);

                return output;
            }

            half4 TerrainFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 mainUv = input.uv * _MainTiling.xy + _MainTiling.zw;
                float2 slopeUv = input.uv * _SlopeTiling.xy + _SlopeTiling.zw;
                float2 highUv = input.uv * _HighTiling.xy + _HighTiling.zw;
                float2 variationUv = input.uv * _VariationTiling.xy + _VariationTiling.zw;
                float2 noiseUv = input.uv * _NoiseTiling.xy + _NoiseTiling.zw;
                float2 normalUv = input.uv * _NormalTiling.xy + _NormalTiling.zw;

                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUv);
                half4 slopeSample = SAMPLE_TEXTURE2D(_SlopeTex, sampler_SlopeTex, slopeUv);
                half4 highSample = SAMPLE_TEXTURE2D(_HighTex, sampler_HighTex, highUv);
                half4 variationSample = SAMPLE_TEXTURE2D(_VariationTex, sampler_VariationTex, variationUv);
                half noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUv).r;

                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                float slope = 1.0 - normalWS.y;
                float slopeWeight = smoothstep(_SlopeStart, _SlopeEnd, slope);

                float heightRange = max(0.001, _TerrainHeightRange.y - _TerrainHeightRange.x);
                float height01 = saturate((input.positionWS.y - _TerrainHeightRange.x) / heightRange);
                float highWeight = smoothstep(_HighStart, _HighEnd, height01);

                float variationWeight = smoothstep(
                    _NoiseThreshold - _NoiseSmoothness,
                    _NoiseThreshold + _NoiseSmoothness,
                    noise) * _VariationStrength;

                half3 albedo = mainSample.rgb;
                half roughness = _MainRoughness;
                half normalIntensity = _MainNormalIntensity;

                albedo = lerp(albedo, variationSample.rgb, variationWeight);
                roughness = lerp(roughness, _VariationRoughness, variationWeight);
                normalIntensity = lerp(normalIntensity, _VariationNormalIntensity, variationWeight);

                albedo = lerp(albedo, slopeSample.rgb, slopeWeight);
                roughness = lerp(roughness, _SlopeRoughness, slopeWeight);
                normalIntensity = lerp(normalIntensity, _SlopeNormalIntensity, slopeWeight);

                albedo = lerp(albedo, highSample.rgb, highWeight);
                roughness = lerp(roughness, _HighRoughness, highWeight);
                normalIntensity = lerp(normalIntensity, _HighNormalIntensity, highWeight);

                float roadDistance = 1e6;
                if (_RoadCount > 0.5)
                {
                    float2 roadPoint = input.positionWS.xz;
                    roadDistance = TerrainRoadDistance(roadPoint, _RoadSeg0.xy, _RoadSeg0.zw) - _RoadWidth0.x;
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg1.xy, _RoadSeg1.zw) - _RoadWidth1.x);
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg2.xy, _RoadSeg2.zw) - _RoadWidth2.x);
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg3.xy, _RoadSeg3.zw) - _RoadWidth3.x);
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg4.xy, _RoadSeg4.zw) - _RoadWidth4.x);
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg5.xy, _RoadSeg5.zw) - _RoadWidth5.x);
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg6.xy, _RoadSeg6.zw) - _RoadWidth6.x);
                    roadDistance = min(roadDistance, TerrainRoadDistance(roadPoint, _RoadSeg7.xy, _RoadSeg7.zw) - _RoadWidth7.x);
                }

                float roadEdge = max(_RoadEdgeSoftness, fwidth(roadDistance));
                float roadWeight = (1.0 - smoothstep(-roadEdge, roadEdge, roadDistance)) * _RoadStrength;
                half3 roadAlbedo = lerp(slopeSample.rgb, _RoadColor.rgb, 0.55) * (0.78 + noise * 0.44);

                albedo = lerp(albedo, roadAlbedo, roadWeight);
                roughness = lerp(roughness, _RoadRoughness, roadWeight);
                normalIntensity = lerp(normalIntensity, _RoadNormalIntensity, roadWeight);

                albedo *= _Tint.rgb;

                half3 tangentWS = input.tangentWS.xyz;
                half tangentSign = input.tangentWS.w;
                half3 bitangentWS = tangentSign * cross(normalWS, tangentWS);
                half3x3 tangentToWorld = half3x3(tangentWS, bitangentWS, normalWS);

                half3 normalTS = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, normalUv),
                    _NormalStrength * normalIntensity);
                half3 finalNormalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = finalNormalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.vertexLighting = 0;
                inputData.bakedGI = GradientSkyAmbient(finalNormalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0;
                surfaceData.smoothness = 1.0 - saturate(roughness);
                surfaceData.normalTS = 0;
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb *= CloudShadowAttenuation(input.positionWS);
                float viewDepth = -TransformWorldToView(input.positionWS).z;
                color.rgb = ApplyGradientFogDistance(color.rgb, input.positionWS, inputData.viewDirectionWS, viewDepth);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "TerrainInput.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TerrainInput.hlsl"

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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TerrainInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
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
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = NormalizeNormalPerVertex(normalInput.normalWS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
