// B8b Sanctuary of the Stag: reflection-only copies of the stone ring (the puzzle clue). The copies are real meshes
// mirrored under the lake plane (parent scale y -1). They are drawn unlit, softly tinted toward the water colour and
// faded with depth below the surface, ONLY where the lake surface itself is visible: the lake mask (Stag Water Mask,
// queue 2999) writes stencil bit 128 where its depth test passes, and this pass tests that bit with ZTest Always (the
// copies lie under the terrain). Transparent queue => back-to-front per renderer, so far stones draw first. Static: no
// time terms, no flicker.
Shader "Shirel/Echo/Stag Reflection"
{
    Properties
    {
        _BaseMap ("Atlas", 2D) = "white" {}
        _EmissionMap ("Atlas glow", 2D) = "black" {}
        _Tint ("Water tint", Color) = (.62,.72,.80,1)
        _TintAmount ("Tint amount", Range(0,1)) = .28
        _Alpha ("Opacity", Range(0,1)) = .78
        _Bright ("Brightness", Range(0,1.5)) = .58
        _WaterY ("Water level (world y)", Float) = 0
        _FadeDepth ("Fade depth (m below the surface)", Float) = 9
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "StagReflection"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Back
            Stencil { Ref 128 ReadMask 128 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; float4 _EmissionMap_ST;
                half4 _Tint; half _TintAmount, _Alpha, _Bright; float _WaterY, _FadeDepth;
            CBUFFER_END
            struct A { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };
            V Vert(A i)
            {
                V o;
                float3 w = TransformObjectToWorld(i.positionOS);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = i.uv;
                o.depth = max(0, _WaterY - w.y);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 e = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb;
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb + .35 * e;
                c = lerp(c * _Bright, _Tint.rgb * .7, _TintAmount);   // a reflection reads a little darker than the lit stone
                // the bright inlaid symbols (gold / pale blue / rose rows glow ~1) keep their strength: the clue must read from the shore
                c += e * smoothstep(.6, .85, max(e.r, max(e.g, e.b))) * .9;
                float f = saturate(i.depth / _FadeDepth);
                return half4(c, _Alpha * (1 - .55 * f * f));
            }
            ENDHLSL
        }
    }
}
