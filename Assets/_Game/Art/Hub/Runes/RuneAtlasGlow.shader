// Rune glow for the Reliquary rune library. Unlit, transparent, no depth write.
// Atlas mode (_Solid = 0): alpha from RuneAtlas.png (bands, squares, frames built by RuneMeshBuilder.BuildBand/BuildGrid).
// Solid mode (_Solid = 1): ignores the texture, for extruded glyph geometry (BuildExtruded/BuildRing has no UVs).
// _Glow 0..1 is the value awakening/RuneSquare scripts fade (via MaterialPropertyBlock) - fade it slowly, never pulse fast.
Shader "Reliquary/RuneAtlasGlow"
{
    Properties
    {
        _BaseMap("Rune atlas", 2D) = "black" {}
        [HDR] _Color("Glow colour", Color) = (0.25, 1.6, 1.5, 1)
        _DormantColor("Dormant (carved) colour", Color) = (0.10, 0.13, 0.13, 1)
        _Glow("Glow 0..1", Range(0, 1)) = 1
        _Alpha("Overall alpha", Range(0, 1)) = 1
        [Toggle] _Solid("Solid (extruded geometry, no texture)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst blend (One = additive, OneMinusSrcAlpha = normal)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                half4 _DormantColor;
                half _Glow;
                half _Alpha;
                half _Solid;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, 1.0h, _Solid);
                half3 c = lerp(_DormantColor.rgb, _Color.rgb, _Glow);
                c = MixFog(c, i.fog);
                return half4(c, a * _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
