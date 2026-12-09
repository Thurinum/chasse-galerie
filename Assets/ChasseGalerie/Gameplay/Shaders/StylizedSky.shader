Shader "ChasseGalerie/Gameplay/StylizedSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.1, 0.24, 0.55, 1)
        _HorizonColor ("Horizon Color", Color) = (0.62, 0.74, 0.88, 1)
        _HorizonOppositeColor ("Horizon Opposite Color", Color) = (0.62, 0.74, 0.88, 1)
        _SunAzimuth ("Sun Azimuth", Vector) = (0, 0, 1, 0)
        _GroundColor ("Ground Color", Color) = (0.16, 0.15, 0.12, 1)
        _SunColor ("Sun Color", Color) = (1, 0.96, 0.88, 1)
        _MoonColor ("Moon Color", Color) = (0.55, 0.65, 0.95, 1)
        _MoonTexture ("Moon Texture", 2D) = "white" {}
        _SunDirection ("Sun Direction", Vector) = (0, 1, 0, 0)
        _MoonDirection ("Moon Direction", Vector) = (0, -1, 0, 0)
        _StarIntensity ("Star Intensity", Range(0, 1)) = 0
        _StarDensity ("Star Density", Range(0, 1)) = 0
        _StarPoleDirection ("Star Pole Direction", Vector) = (0, 0.73, 0.68, 0)
        _StarRotation ("Star Rotation", Float) = 0
        _AtmosphereColor ("Atmosphere Color", Color) = (0.36, 0.62, 1, 1)
        _AtmosphereIntensity ("Atmosphere Intensity", Range(0, 2)) = 0
        _AtmosphereSharpness ("Atmosphere Sharpness", Range(1, 16)) = 4
        _NorthStarColor ("North Star Color", Color) = (1, 0.98, 0.92, 1)
        _NorthStarSize ("North Star Size", Range(0.0005, 0.02)) = 0.006
        _NorthStarIntensity ("North Star Intensity", Float) = 1.5
        _SunDiscIntensity ("Sun Disc Intensity", Float) = 1.3
        _MoonDiscIntensity ("Moon Disc Intensity", Float) = 0.9
        _MoonTextureGain ("Moon Texture Gain", Float) = 2.2
        _SunSize ("Sun Size", Range(0.002, 0.1)) = 0.014
        _MoonSize ("Moon Size", Range(0.002, 0.1)) = 0.02
        _GradientPower ("Gradient Power", Range(0.1, 2)) = 0.45
        _HorizonGlow ("Horizon Glow", Range(0, 2)) = 0.55
        _HorizonFogBand ("Horizon Fog Band", Range(0, 0.5)) = 0.06
        [Toggle] _SkyClouds ("Sky Clouds (legacy)", Float) = 0
        _GroundBlend ("Ground Blend", Range(0.02, 1)) = 0.35
        _Exposure ("Exposure", Float) = 1

        [Header(Clouds)]
        _CloudNoise ("Cloud Noise (R shape, G/B erosion, A variation)", 2D) = "gray" {}
        _CloudScale ("Cloud Scale", Float) = 1.1
        _CloudDrift ("Cloud Drift", Vector) = (0, 0, 0, 0)
        _CloudRotation ("Cloud Rotation", Vector) = (1, 0, 0, 0)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.7
        _CloudVariation ("Cloud Variation", Range(0, 1)) = 0.6
        _CloudErosion ("Cloud Erosion", Range(0, 1)) = 0.35
        _CloudDensity ("Cloud Density", Range(0.1, 8)) = 2.5
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 1
        _CloudNormalScale ("Cloud Normal Scale", Range(1, 32)) = 3
        _CloudScatter ("Cloud Scatter", Range(0, 2)) = 1
        _CloudSilverLining ("Cloud Silver Lining", Range(0, 2)) = 0.5
        _CloudHorizonFade ("Cloud Horizon Fade", Range(0.001, 0.4)) = 0.12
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
            #include "Assets/ChasseGalerie/Rendering/Runtime/Resources/GradientFog.hlsl"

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

            TEXTURE2D(_MoonTexture);
            SAMPLER(sampler_MoonTexture);

            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _HorizonOppositeColor;
            float4 _SunAzimuth;
            float4 _GroundColor;
            float4 _SunColor;
            float4 _MoonColor;
            float4 _SunDirection;
            float4 _MoonDirection;
            float _StarIntensity;
            float _StarDensity;
            float4 _StarPoleDirection;
            float _StarRotation;
            float4 _AtmosphereColor;
            float _AtmosphereIntensity;
            float _AtmosphereSharpness;
            float4 _NorthStarColor;
            float _NorthStarSize;
            float _NorthStarIntensity;
            float _SunDiscIntensity;
            float _MoonDiscIntensity;
            float _MoonTextureGain;
            float _SunSize;
            float _MoonSize;
            float _GradientPower;
            float _HorizonGlow;
            float _HorizonFogBand;
            float _SkyHorizonDrop;
            float _SkyClouds;
            float _GroundBlend;
            float _Exposure;

            float4 _CloudDrift;
            float4 _CloudRotation;
            float _CloudScale;
            float _CloudCoverage;
            float _CloudVariation;
            float _CloudErosion;
            float _CloudDensity;
            float _CloudOpacity;
            float _CloudNormalScale;
            float _CloudScatter;
            float _CloudSilverLining;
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

                float horizonElevation = viewDir.y + _SkyHorizonDrop;
                float up = saturate(horizonElevation);
                float sunSide = GradientSunSide(viewDir);
                float3 horizonColor = GradientHorizonColor(viewDir);
                float gradientPower = max(lerp(_GradientPower * 2.5, _GradientPower, sunSide), 0.9);
                float3 sky = lerp(horizonColor, _ZenithColor.rgb, pow(up, gradientPower));

                float groundBlend = smoothstep(0.0, _GroundBlend, -horizonElevation);
                float groundStart = max(_GroundBlend, 0.6);
                float belowDepth = saturate((-horizonElevation - groundStart) / max(1.0 - groundStart, 1e-4));
                float3 groundColor = lerp(GradientFogColor(-viewDir), _GroundColor.rgb,
                                          smoothstep(0.0, 1.0, belowDepth));
                sky = lerp(sky, groundColor, groundBlend);

                float sunCos = dot(viewDir, sunDir);
                float sunAboveHorizon = saturate(sunDir.y * 8.0 + 0.4);
                float glow = pow(saturate(sunCos), 8.0) * _HorizonGlow * saturate(1.0 - up * 1.5);
                sky += _SunColor.rgb * glow * sunAboveHorizon;

                float sunDisc = Disc(sunCos, _SunSize) * _SunDiscIntensity * sunAboveHorizon;
                sky += _SunColor.rgb * sunDisc;

                float moonCos = dot(viewDir, moonDir);
                float moonShape = smoothstep(cos(_MoonSize), cos(_MoonSize * 0.92), moonCos);
                float3 moonTexture = 0.0;

                if (moonShape > 0.0)
                {
                    float3 moonUp = abs(moonDir.y) > 0.99 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
                    float3 moonRight = normalize(cross(moonUp, moonDir));
                    float3 moonTangent = cross(moonDir, moonRight);
                    float2 moonUv = float2(dot(viewDir, moonRight), dot(viewDir, moonTangent))
                                    / max(_MoonSize, 0.0001) * 0.5 + 0.5;

                    moonTexture = SAMPLE_TEXTURE2D(_MoonTexture, sampler_MoonTexture, moonUv).rgb;
                }

                sky += _MoonColor.rgb * moonTexture * moonShape * _MoonDiscIntensity * _MoonTextureGain;
                sky += _MoonColor.rgb * pow(saturate(moonCos), 64.0) * _MoonDiscIntensity * 0.15;

                float3 starPole = normalize(_StarPoleDirection.xyz);
                float3 starDir = RotateAroundAxis(viewDir, starPole, -_StarRotation);

                float3 cell = floor(starDir * 420.0);
                float starNoise = Hash13(cell);
                float starCutoff = lerp(0.9982, 0.9865, saturate(_StarDensity));
                float star = smoothstep(starCutoff, 1.0, starNoise) * _StarIntensity * saturate(viewDir.y * 6.0);

                float poleCos = dot(viewDir, starPole);
                float poleMask = 1.0 - smoothstep(0.9994, 0.9998, poleCos);
                float northStar = Disc(poleCos, _NorthStarSize) * _NorthStarIntensity * _StarIntensity * saturate(viewDir.y * 6.0);
                float moonOcclusion = 1.0 - moonShape;

                sky += star * poleMask * moonOcclusion;
                sky += _NorthStarColor.rgb * northStar * moonOcclusion;

                if (_SkyClouds > 0.5 && viewDir.y > 0.0)
                {
                    float elevation = max(viewDir.y, 0.0025);
                    float2 planeUv = viewDir.xz / elevation * _CloudScale;

                    float2 rotation = _CloudRotation.xy;
                    float2 rotatedUv = float2(planeUv.x * rotation.x - planeUv.y * rotation.y,
                                              planeUv.x * rotation.y + planeUv.y * rotation.x) * 2.3;

                    float4 detailNoise = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, rotatedUv + _CloudDrift.zw);

                    float2 primaryUv = planeUv + _CloudDrift.xy;

                    float4 skyNoise = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, primaryUv);

                    float coverage = saturate(_CloudCoverage * (0.8 + 0.45 * detailNoise.a) + (skyNoise.a - 0.5) * _CloudVariation);
                    float shape = saturate((skyNoise.r * (0.55 + 0.8 * detailNoise.r) - (1.0 - coverage)) * 2.6);
                    shape = shape * shape * (3.0 - 2.0 * shape);
                    float haze = 1.0 - smoothstep(0.0, 0.22, elevation);

                    float erosion = saturate(skyNoise.g * 1.2) * saturate(skyNoise.b * 1.2) * saturate(0.55 + 0.7 * detailNoise.g);
                    erosion = lerp(erosion, 1.0, haze);
                    float density = saturate(shape * lerp(1.0, erosion, _CloudErosion) * 3.2);
                    density = lerp(density, 0.7, haze * 0.85);

                    float texel = _CloudNoise_TexelSize.x * 8.0;
                    float slopeX = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, primaryUv + float2(texel, 0.0), 2).r;
                    float slopeY = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, primaryUv + float2(0.0, texel), 2).r;

                    float detailFade = saturate(elevation * 5.0);
                    float2 slope = clamp(float2(skyNoise.r - slopeX, skyNoise.r - slopeY) * _CloudNormalScale, -1.0, 1.0) * detailFade;
                    float3 normal = normalize(float3(slope, 1.0));

                    float3 lightDir = normalize(_CloudLightDirection.xyz);
                    float3 planeLight = float3(lightDir.x, lightDir.z, lightDir.y);

                    float facing = saturate(dot(normal, planeLight) * 0.5 + 0.5);
                    float thin = 1.0 - saturate(density * 1.2);
                    float core = saturate(1.0 - density * _CloudDensity * 0.07);
                    float lit = saturate((0.45 + 0.6 * facing + 0.15 * thin) * core * _CloudScatter);
                    float forward = pow(saturate(dot(viewDir, lightDir)), 10.0) * (1.0 - density) * _CloudSilverLining;

                    float3 cloudColor = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, lit);
                    cloudColor += _CloudLitColor.rgb * forward;
                    cloudColor = lerp(cloudColor, horizonColor, haze * 0.25);

                    float horizonFade = smoothstep(0.0, _CloudHorizonFade, viewDir.y);
                    cloudColor = lerp(cloudColor, horizonColor, (1.0 - horizonFade) * 0.6);

                    sky = lerp(sky, cloudColor, saturate(density * _CloudOpacity) * horizonFade);
                }

                float3 finalSky = sky * _Exposure;
                float3 fogBandColor = GradientFogColor(-viewDir);
                float fogBand = saturate(1.0 - smoothstep(0.0, _HorizonFogBand, horizonElevation));
                finalSky = lerp(finalSky, fogBandColor, fogBand);

                float limbElevation = viewDir.y;
                float limbWidth = 0.06 / max(_AtmosphereSharpness, 1.0);
                float limbCore = 1.0 - smoothstep(0.0, limbWidth, abs(limbElevation));
                float limbGlow = pow(saturate(1.0 - abs(limbElevation) * 3.0), 3.0);
                float atmosphere = (limbCore * 1.6 + limbGlow * 0.5) * _AtmosphereIntensity;
                float3 finalColor = GradientApplyWeather(finalSky, viewDir)
                                    + _AtmosphereColor.rgb * atmosphere * saturate(0.6 + sunAboveHorizon * 0.4);

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
