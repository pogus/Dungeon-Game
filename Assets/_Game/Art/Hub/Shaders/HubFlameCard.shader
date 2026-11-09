// P3b brazier flame: crossed vertical cards, additive, unlit. Motion is a slow sway and a slow height
// "breath" only (both < 0.3 Hz, smooth sines). No flicker, no strobing, no texture scrolling.
// Object space: the card base sits at y = 0 (the brazier bowl), so the breath scales upward from the coals.
// Vertex colour R = per-card phase (0..1).
Shader "Reliquary/Hub/FlameCard"
{
    Properties
    {
        [MainTexture] _MainTex("Flame (RGBA)", 2D) = "white" {}
        [HDR] _Color("Tint", Color) = (1.6, 0.85, 0.4, 1)
        _SwayHz("Sway frequency (Hz, keep < 0.3)", Range(0, 0.3)) = 0.21
        _Sway("Sway (m at the tip)", Float) = 0.06
        _PulseHz("Breath frequency (Hz, keep < 0.3)", Range(0, 0.3)) = 0.15
        _Pulse("Breath amount", Range(0, 0.2)) = 0.06
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _SwayHz, _Sway, _PulseHz, _Pulse;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;
                float h = saturate(IN.uv.y);
                float ph = IN.color.r * 6.2831853;
                float t = _Time.y * 6.2831853;
                p.y *= 1.0 + _Pulse * sin(t * _PulseHz + ph) * h;
                p.x += sin(t * _SwayHz + ph) * _Sway * h * h;
                p.z += sin(t * _SwayHz * 0.83 + ph * 1.7) * _Sway * 0.7 * h * h;
                OUT.positionCS = TransformObjectToHClip(p);
                OUT.uv = IN.uv;
                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * _Color;
                c.rgb = MixFog(c.rgb, IN.fog);
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
