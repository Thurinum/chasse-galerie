Shader "ChasseGalerie/Weather/Precipitation"
{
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
            Name "Precipitation"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PrecipitationVertex
            #pragma fragment PrecipitationFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _WeatherBoxSize;
            float3 _WeatherAnchor;
            float3 _WeatherWind;
            float4 _WeatherFall;
            float _WeatherTurbulence;
            float4 _WeatherDisc;
            float _WeatherViewDistance;
            float _WeatherNearFade;
            float _WeatherEdgeFade;
            float4 _WeatherColor;
            float4 _WeatherNightColor;
            float _WeatherNightFactor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 seed : TEXCOORD0;
                float4 meta : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings PrecipitationVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                float3 box = max(_WeatherBoxSize, 1.0);
                float time = _Time.y;

                float speed = _WeatherFall.w * input.meta.z;
                float3 travel = _WeatherFall.xyz * speed + _WeatherWind * input.meta.z;

                float3 offset = input.seed.xyz * box + travel * time - _WeatherAnchor;
                offset = (frac(offset / box + 0.5) - 0.5) * box;

                float phase = input.meta.w * 6.2831853;
                offset.x += sin(time * 1.27 + phase + offset.y * 0.37) * _WeatherTurbulence;
                offset.z += cos(time * 1.09 + phase * 1.61 + offset.y * 0.29) * _WeatherTurbulence;

                float3 worldPosition = _WeatherAnchor + offset;
                float distanceToCamera = max(length(offset), 1e-3);

                float3 viewTravel = TransformWorldToViewDir(travel, false);
                float2 travel2D = viewTravel.xy;
                float travelLength = length(travel2D);
                float2 axis = travelLength > 1e-4 ? travel2D / travelLength : float2(0.0, -1.0);
                float2 perpendicular = float2(-axis.y, axis.x);
                float stretch = 1.0 + (_WeatherDisc.y - 1.0) * saturate(travelLength / max(length(viewTravel), 1e-5));

                float radius = _WeatherDisc.x * input.meta.y;
                float pixelScale = _ScreenParams.y * UNITY_MATRIX_P._m11 / (2.0 * distanceToCamera);
                radius = min(radius, _WeatherDisc.z / max(pixelScale, 1e-6));
                radius = min(radius, _WeatherDisc.z * 8.0 / max(pixelScale * stretch, 1e-6));
                radius *= smoothstep(0.0, max(_WeatherNearFade, 1e-3), distanceToCamera);
                radius *= saturate((_WeatherViewDistance - distanceToCamera) / max(_WeatherViewDistance * 0.35, 1e-3));

                float3 halfSize = box * 0.5;
                float edge = min(min(halfSize.x - abs(offset.x), halfSize.z - abs(offset.z)), halfSize.y - abs(offset.y));
                radius *= saturate(edge / max(_WeatherEdgeFade, 1e-3));
                radius *= step(input.seed.w, _WeatherDisc.w);

                float3 viewPosition = TransformWorldToView(worldPosition);
                float2 corner = input.positionOS.xy;
                viewPosition.xy += (perpendicular * corner.x + axis * corner.y * stretch) * radius;

                float4 clipPosition = TransformWViewToHClip(viewPosition);

                float3 normalVS = float3(corner, sqrt(saturate(1.0 - dot(corner, corner))));

                output.positionCS = clipPosition;
                output.normalWS = TransformViewToWorldDir(normalVS, true);
                output.fogFactor = ComputeFogFactor(clipPosition.z);
                return output;
            }

            half4 PrecipitationFragment(Varyings input) : SV_Target
            {
                half3 baseColor = lerp(_WeatherColor.rgb, _WeatherNightColor.rgb, _WeatherNightFactor);
                half3 normalWS = normalize(input.normalWS);

                Light mainLight = GetMainLight();
                half3 lighting = SampleSH(normalWS) + mainLight.color * saturate(dot(normalWS, mainLight.direction));

                half3 color = baseColor * lighting;
                color = MixFogColor(color, unity_FogColor.rgb, input.fogFactor);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
