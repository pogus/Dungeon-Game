// A3 pedestal glow: soft additive light on one pedestal while its crystal sits on it.
// _Glow (0..1) comes from OrbAltar through a property block, already eased (~1.2 s), so this shader never pops.
// Per vertex: uv0 = (across 0..1, along 0..1), color.r = mode (0 = face wash rising to the top, 0.5 = soft band, 1 = ground pool),
// color.a = strength. The only periodic term is a slow breath at 0.09 Hz (+-8 %): no flicker.
Shader "Reliquary/Hub/PedestalGlow"
{
    Properties
    {
        [HDR] _Color("Glow colour", Color) = (0.25, 1.6, 1.5, 1)
        _Glow("Glow (driven)", Range(0, 1)) = 0
        _Breath("Breath amount", Range(0, 0.2)) = 0.08
        _Phase("Breath phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "PedestalGlow"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Glow;
                half _Breath;
                float _Phase;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = i.uv;
                o.color = i.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Glow <= 0.0001) return half4(0, 0, 0, 0);
                half across = 1.0 - pow(abs(i.uv.x * 2.0 - 1.0), 3.0);
                half wash = pow(saturate(i.uv.y), 1.6) * (0.55 + 0.45 * across);
                half band = sin(saturate(i.uv.y) * 3.14159265) * (0.7 + 0.3 * across);
                half pool = (1.0 - saturate(i.uv.y)); pool *= pool;
                half m = i.color.r;
                half prof = m < 0.25 ? wash : (m < 0.75 ? band : pool);
                half breath = 1.0 + _Breath * sin(6.2831853 * 0.09 * _Time.y + _Phase);
                half k = saturate(_Glow * i.color.a * prof * breath);
                half3 c = MixFogColor(_Color.rgb, half3(0, 0, 0), i.fog);
                return half4(c, k);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
