Shader "Hidden/Shirel/EchoValidationId"
{
    Properties { _IdColor("ID color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float4 _IdColor;
            float4 Vert(float4 position : POSITION) : SV_POSITION { return UnityObjectToClipPos(position); }
            float4 Frag() : SV_Target { return _IdColor; }
            ENDHLSL
        }
    }
}
