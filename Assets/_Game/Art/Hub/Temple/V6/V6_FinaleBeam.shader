// V6 finale beams (head ribbons, sky column, crown ring). Plain additive cards: uv.x across (soft gaussian + white core),
// uv.y along. _Grow reveals the card from uv.y = 0 with a soft front; _EndFade fades both ends (ribbons) or not (ring).
// Pure function of the property block (TempleFinale sets _Grow/_Alpha/_Phase): scrubbable, reversible, no flicker
// (the only motion is a slow 0.06 Hz breathing of +-8 %).
Shader "Reliquary/Hub/FinaleBeam"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.4, 1, 0.95, 1)
        _Alpha("Alpha", Range(0, 1)) = 0
        _Grow("Grow along", Range(0, 1)) = 1
        _Phase("Time (s)", Float) = 0
        _Core("White core", Range(0, 1)) = 0.6
        [Toggle] _EndFade("Fade both ends", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha, _Grow, _Core, _EndFade;
                float _Phase;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half x = i.uv.x - 0.5;
                half across = exp(-(x * x) / 0.032);
                half core = exp(-(x * x) / 0.0035);
                half along = lerp(1.0, smoothstep(0.0, 0.06, i.uv.y) * smoothstep(1.0, 0.7, i.uv.y), _EndFade);
                half g = _Grow * 1.08;
                half front = 1.0 - smoothstep(g - 0.08, g, i.uv.y);
                half breathe = 0.92 + 0.08 * sin(_Phase * 0.38);
                half3 c = _Color.rgb / max(1.0, max(_Color.r, max(_Color.g, _Color.b)));
                half3 col = c * across * 0.8 + lerp(c, half3(1, 1, 1), 0.7) * core * _Core;
                return half4(col * along * front * breathe * _Alpha, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
