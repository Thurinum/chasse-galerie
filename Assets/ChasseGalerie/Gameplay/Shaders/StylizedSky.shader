Shader "ChasseGalerie/Gameplay/StylizedSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.1, 0.24, 0.55, 1)
        _HorizonColor ("Horizon Color", Color) = (0.62, 0.74, 0.88, 1)
        _GroundColor ("Ground Color", Color) = (0.16, 0.15, 0.12, 1)
        _SunColor ("Sun Color", Color) = (1, 0.96, 0.88, 1)
        _MoonColor ("Moon Color", Color) = (0.55, 0.65, 0.95, 1)
        _SunDirection ("Sun Direction", Vector) = (0, 1, 0, 0)
        _MoonDirection ("Moon Direction", Vector) = (0, -1, 0, 0)
        _StarIntensity ("Star Intensity", Range(0, 1)) = 0
        _StarPoleDirection ("Star Pole Direction", Vector) = (0, 0.73, 0.68, 0)
        _StarRotation ("Star Rotation", Float) = 0
        _NorthStarColor ("North Star Color", Color) = (1, 0.98, 0.92, 1)
        _NorthStarSize ("North Star Size", Range(0.0005, 0.02)) = 0.006
        _NorthStarIntensity ("North Star Intensity", Float) = 1.5
        _SunDiscIntensity ("Sun Disc Intensity", Float) = 1.3
        _MoonDiscIntensity ("Moon Disc Intensity", Float) = 0.9
        _SunSize ("Sun Size", Range(0.002, 0.1)) = 0.014
        _MoonSize ("Moon Size", Range(0.002, 0.1)) = 0.02
        _GradientPower ("Gradient Power", Range(0.1, 2)) = 0.45
        _HorizonGlow ("Horizon Glow", Range(0, 2)) = 0.55
        _GroundBlend ("Ground Blend", Range(0.02, 1)) = 0.35
        _Exposure ("Exposure", Float) = 1

        [Header(Clouds)]
        _CloudNoise ("Cloud Noise (R shape, G/B erosion, A variation)", 2D) = "gray" {}
        _CloudScale ("Cloud Scale", Float) = 1.2
        _CloudOffset ("Cloud Offset", Vector) = (0, 0, 0, 0)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.45
        _CloudVariation ("Cloud Variation", Range(0, 1)) = 0.6
        _CloudDensity ("Cloud Density", Range(0.1, 8)) = 2.5
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 1
        _CloudNormalScale ("Cloud Normal Scale", Range(1, 32)) = 10
        _CloudScatter ("Cloud Scatter", Range(0, 2)) = 1
        _CloudSilverLining ("Cloud Silver Lining", Range(0, 2)) = 0.5
        _CloudPlaneOffset ("Cloud Plane Offset", Range(0.02, 0.6)) = 0.15
        _CloudHorizonFade ("Cloud Horizon Fade", Range(0.01, 0.4)) = 0.1
        _CloudLightDirection ("Cloud Light Direction", Vector) = (0, 1, 0, 0)
        _CloudLitColor ("Cloud Lit Color", Color) = (1, 0.96, 0.88, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.35, 0.4, 0.5, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_CloudNoise);
            SAMPLER(sampler_CloudNoise);
            float4 _CloudNoise_TexelSize;

            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunColor;
            float4 _MoonColor;
            float4 _SunDirection;
            float4 _MoonDirection;
            float _StarIntensity;
            float4 _StarPoleDirection;
            float _StarRotation;
            float4 _NorthStarColor;
            float _NorthStarSize;
            float _NorthStarIntensity;
            float _SunDiscIntensity;
            float _MoonDiscIntensity;
            float _SunSize;
            float _MoonSize;
            float _GradientPower;
            float _HorizonGlow;
            float _GroundBlend;
            float _Exposure;

            float4 _CloudOffset;
            float _CloudScale;
            float _CloudCoverage;
            float _CloudVariation;
            float _CloudDensity;
            float _CloudOpacity;
            float _CloudNormalScale;
            float _CloudScatter;
            float _CloudSilverLining;
            float _CloudPlaneOffset;
            float _CloudHorizonFade;
            float4 _CloudLightDirection;
            float4 _CloudLitColor;
            float4 _CloudShadowColor;

            float Hash13(float3 value)
            {
                value = frac(value * 0.1031);
                value += dot(value, value.yzx + 33.33);
                return frac((value.x + value.y) * value.z);
            }

            float Disc(float cosAngle, float size)
            {
                return smoothstep(cos(size), cos(size * 0.55), cosAngle);
            }

            float3 RotateAroundAxis(float3 direction, float3 axis, float angle)
            {
                float sine = sin(angle);
                float cosine = cos(angle);
                return direction * cosine + cross(axis, direction) * sine + axis * dot(axis, direction) * (1.0 - cosine);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = mul((float3x3)unity_ObjectToWorld, input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = normalize(input.direction);
                float3 sunDir = normalize(_SunDirection.xyz);
                float3 moonDir = normalize(_MoonDirection.xyz);

                float up = saturate(viewDir.y);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, _GradientPower));
                float groundBlend = smoothstep(0.0, _GroundBlend, -viewDir.y);
                sky = lerp(sky, _GroundColor.rgb, groundBlend);

                float sunCos = dot(viewDir, sunDir);
                float sunAboveHorizon = saturate(sunDir.y * 8.0 + 0.4);
                float glow = pow(saturate(sunCos), 8.0) * _HorizonGlow * saturate(1.0 - up * 1.5);
                sky += _SunColor.rgb * glow * sunAboveHorizon;

                float sunDisc = Disc(sunCos, _SunSize) * _SunDiscIntensity * sunAboveHorizon;
                sky += _SunColor.rgb * sunDisc;

                float moonCos = dot(viewDir, moonDir);
                float moonDisc = Disc(moonCos, _MoonSize) * _MoonDiscIntensity;
                sky += _MoonColor.rgb * moonDisc;
                sky += _MoonColor.rgb * pow(saturate(moonCos), 64.0) * _MoonDiscIntensity * 0.15;

                float3 starPole = normalize(_StarPoleDirection.xyz);
                float3 starDir = RotateAroundAxis(viewDir, starPole, -_StarRotation);

                float3 cell = floor(starDir * 420.0);
                float starNoise = Hash13(cell);
                float star = smoothstep(0.9982, 1.0, starNoise) * _StarIntensity * saturate(viewDir.y * 6.0);

                float poleCos = dot(viewDir, starPole);
                float poleMask = 1.0 - smoothstep(0.9994, 0.9998, poleCos);
                float northStar = Disc(poleCos, _NorthStarSize) * _NorthStarIntensity * _StarIntensity * saturate(viewDir.y * 6.0);

                sky += star * poleMask;
                sky += _NorthStarColor.rgb * northStar;

                if (viewDir.y > 0.0)
                {
                    float2 cloudUv = viewDir.xz / (viewDir.y + _CloudPlaneOffset) * _CloudScale + _CloudOffset.xy;

                    float4 base = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, cloudUv);

                    float texel = _CloudNoise_TexelSize.x * 2.0;
                    float slopeX = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, cloudUv + float2(texel, 0.0), 0).r;
                    float slopeY = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, cloudUv + float2(0.0, texel), 0).r;

                    float erosion = saturate(base.g * 0.75 + base.b * 0.45);
                    float density = saturate(base.r - erosion * 0.4);
                    density *= lerp(1.0, base.a, _CloudVariation);
                    density = saturate((density - (1.0 - _CloudCoverage)) * 3.0);

                    float3 normal = normalize(float3((base.r - slopeX) * _CloudNormalScale, (base.r - slopeY) * _CloudNormalScale, 1.0));
                    float3 lightDir = normalize(_CloudLightDirection.xyz);
                    float sunUp = max(lightDir.y, 0.15);

                    float transmittance = exp(-density * _CloudDensity / sunUp);
                    float powder = 1.0 - exp(-density * 4.0);
                    float scatter = saturate(transmittance * powder * 2.0 * _CloudScatter);
                    float lambert = saturate(dot(normal, lightDir) * 0.5 + 0.5);
                    float forward = pow(saturate(dot(viewDir, lightDir)), 8.0) * (1.0 - density) * _CloudSilverLining;

                    float3 cloudColor = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, scatter * lambert);
                    cloudColor += _CloudLitColor.rgb * forward;

                    float horizonFade = smoothstep(0.0, _CloudHorizonFade, viewDir.y);
                    cloudColor = lerp(_HorizonColor.rgb, cloudColor, horizonFade);

                    sky = lerp(sky, cloudColor, saturate(density * _CloudOpacity) * horizonFade);
                }

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
