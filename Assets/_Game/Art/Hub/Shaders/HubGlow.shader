// Soft additive glow for the Expedition Portal disc and magical accents.
// Steady by design: the pattern turns very slowly (no flashing/flicker - see project rule).
Shader "Reliquary/Hub/Glow"
{
    Properties
    {
        _MainTex("Pattern (R=ring mask, G=falloff)", 2D) = "white" {}
        [HDR] _Color("Glow colour", Color) = (0.1, 0.9, 0.85, 1)
        _Intensity("Intensity", Range(0, 4)) = 1.2
        _Spin("Spin (turns per minute)", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Intensity;
                float _Spin;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 c = i.uv - 0.5;
                float ang = _Time.y * _Spin * 6.2831853 / 60.0;
                float s = sin(ang), co = cos(ang);
                float2 r = float2(c.x * co - c.y * s, c.x * s + c.y * co) + 0.5;
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, r);
                float d = length(c) * 2.0;
                half edge = saturate((1.0 - d) * 3.0);
                half core = t.g * 0.55 + t.r * 0.9;
                half a = core * edge;
                return half4(_Color.rgb * a * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
