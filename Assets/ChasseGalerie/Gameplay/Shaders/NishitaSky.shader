Shader "ChasseGalerie/Gameplay/NishitaSky"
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
        _SunDiscIntensity ("Sun Disc Intensity", Float) = 1.3
        _MoonDiscIntensity ("Moon Disc Intensity", Float) = 0.9
        _SunSize ("Sun Size", Range(0.002, 0.1)) = 0.014
        _MoonSize ("Moon Size", Range(0.002, 0.1)) = 0.02
        _GradientPower ("Gradient Power", Range(0.1, 2)) = 0.45
        _HorizonGlow ("Horizon Glow", Range(0, 2)) = 0.55
        _GroundBlend ("Ground Blend", Range(0.02, 1)) = 0.35
        _Exposure ("Exposure", Float) = 1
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

            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunColor;
            float4 _MoonColor;
            float4 _SunDirection;
            float4 _MoonDirection;
            float _StarIntensity;
            float _SunDiscIntensity;
            float _MoonDiscIntensity;
            float _SunSize;
            float _MoonSize;
            float _GradientPower;
            float _HorizonGlow;
            float _GroundBlend;
            float _Exposure;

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

                float3 cell = floor(viewDir * 420.0);
                float starNoise = Hash13(cell);
                float star = smoothstep(0.9982, 1.0, starNoise) * _StarIntensity * saturate(viewDir.y * 6.0);

                sky += star;

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
