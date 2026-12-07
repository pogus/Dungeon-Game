// B8b: invisible lake mask. Drawn just after the opaque lake surface (queue 2999), depth-tested, colour off; it writes
// stencil bit 128 where the lake surface is the visible surface (players, shore and stones in front keep it clear).
// Shirel/Echo/Stag Reflection draws only on that bit.
Shader "Shirel/Echo/Stag Water Mask"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "StagWaterMask"
            Tags { "LightMode"="UniversalForward" }
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Cull Back
            Stencil { Ref 128 WriteMask 128 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
