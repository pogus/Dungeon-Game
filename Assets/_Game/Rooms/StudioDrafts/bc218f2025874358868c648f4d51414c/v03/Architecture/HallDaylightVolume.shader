Shader "Reliquary/Hall Daylight Volume"
{
    Properties
    {
        _BaseColor("Warm daylight", Color) = (1, 0.84, 0.53, 0.36)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Daylight"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Input
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };
            struct Interpolator
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half strength : TEXCOORD1;
            };

            Interpolator Vertex(Input input)
            {
                Interpolator output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.strength = input.color.a;
                return output;
            }

            half4 Fragment(Interpolator input) : SV_Target
            {
                half edge = smoothstep(.60, 2.35, distance(input.positionWS, GetCameraPositionWS()));
                return half4(_BaseColor.rgb, _BaseColor.a * input.strength * edge);
            }
            ENDHLSL
        }
    }
}
