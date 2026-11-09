// P4 portal runes. Unlit, transparent, no depth write (so the outline post-effect never scribbles over thin strokes).
//  _Solid = 1: extruded glyph geometry (RuneMeshBuilder.AppendExtruded) and gems; faces facing the viewer side (-Z local)
//              get the full colour, side walls a darker shade, so the glyph reads as a solid carved shape.
//  _Solid = 0: atlas quads (RuneMeshBuilder.BuildBand) with RuneAtlas.png alpha.
// Per-glyph order lives in uv1.x (0..1). _Reveal sweeps through it: a glyph lights when _Reveal passes its order.
//  _Glow 0..1 lerps dormant -> glow colour; _AlphaByReveal = 1 also fades unrevealed glyphs out (rings draw on).
// Fade slowly; never pulse fast (no-flicker rule).
Shader "Reliquary/Portal/Rune"
{
    Properties
    {
        _BaseMap("Rune atlas", 2D) = "white" {}
        [HDR] _Color("Glow colour", Color) = (0.9, 1.6, 1.5, 1)
        _DormantColor("Dormant colour", Color) = (0.08, 0.11, 0.11, 1)
        _SideShade("Side wall shade", Range(0, 1)) = 0.35
        _Glow("Glow 0..1", Range(0, 1)) = 1
        _Alpha("Alpha", Range(0, 1)) = 1
        _Reveal("Reveal sweep 0..1.2", Range(0, 1.2)) = 1.2
        _RevealSoft("Reveal softness", Range(0.01, 0.5)) = 0.12
        _AlphaByReveal("Alpha follows reveal", Range(0, 1)) = 0
        [Toggle] _Solid("Solid geometry", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color, _DormantColor;
                half _SideShade, _Glow, _Alpha, _Reveal, _RevealSoft, _AlphaByReveal, _Solid;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half2 data : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = i.uv;
                half front = saturate(-normalize(i.normalOS).z);
                o.data = half2(i.uv1.x, front);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, 1.0h, _Solid);
                half on = saturate((_Reveal - i.data.x) / _RevealSoft);
                on = on * on * (3.0h - 2.0h * on);
                half g = _Glow * on;
                half3 c = lerp(_DormantColor.rgb, _Color.rgb, g);
                half shade = lerp(1.0h, lerp(_SideShade, 1.0h, i.data.y), _Solid);
                c *= shade;
                a *= _Alpha * lerp(1.0h, on, _AlphaByReveal);
                c = MixFog(c, i.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
