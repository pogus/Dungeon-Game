Shader "Reliquary/Water/VolumeV7"
{
    Properties { _BaseColor("Volume colour", Color) = (.035,.20,.23,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; };
            struct V { float4 positionCS:SV_POSITION; };
            CBUFFER_START(UnityPerMaterial) half4 _BaseColor; CBUFFER_END
            V Vert(A v) { V o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 Frag(V input):SV_Target { return _BaseColor; }
            ENDHLSL
        }
    }
}
