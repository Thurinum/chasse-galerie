Shader "Hidden/ChasseGalerie/Impostor Normal Bake"
{
    Properties
    {
        _BasisRight ("Right", Vector) = (1, 0, 0, 0)
        _BasisUp ("Up", Vector) = (0, 1, 0, 0)
        _BasisForward ("Forward", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "NormalBake"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex NormalBakeVertex
            #pragma fragment NormalBakeFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BasisRight;
                float4 _BasisUp;
                float4 _BasisForward;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings NormalBakeVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalBakeFragment(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                half3 tangentNormal = half3(
                    dot(normalWS, _BasisRight.xyz),
                    dot(normalWS, _BasisUp.xyz),
                    dot(normalWS, _BasisForward.xyz));
                return half4(tangentNormal * 0.5h + 0.5h, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
