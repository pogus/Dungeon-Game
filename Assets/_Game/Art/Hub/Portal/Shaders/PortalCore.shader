// P4 portal core: a square-ish, slowly swirling energy surface in a cartoon style (soft tone steps, no noise, no flicker).
// Driven only by properties so a timeline can scrub it (PortalFX sets them through a MaterialPropertyBlock):
//   _Phase     seconds of swirl time (advance it slowly; never jump it back and forth fast)
//   _Reveal    0..1, the surface appears from the centre outward
//   _Intensity 0..1, overall opacity/brightness
// Mesh: one quad, uv (0,0) bottom-left .. (1,1) top-right; _Size = the quad size in metres.
Shader "Reliquary/Portal/Core"
{
    Properties
    {
        _Size("Quad size (m)", Vector) = (10.5, 11.9, 0, 0)
        [HDR] _Deep("Deep colour", Color) = (0.008, 0.035, 0.07, 1)
        [HDR] _Mid("Mid colour", Color) = (0.02, 0.17, 0.26, 1)
        [HDR] _Bright("Bright colour", Color) = (0.12, 0.62, 0.70, 1)
        [HDR] _CentreColor("Centre glow", Color) = (0.9, 1.35, 1.3, 1)
        [HDR] _RimColor("Rim glow", Color) = (0.25, 1.1, 1.05, 1)
        _RingRadii("Guide circle radii (m)", Vector) = (2.0, 3.15, 4.35, 0)
        _Phase("Swirl time (s)", Float) = 0
        _Reveal("Reveal 0..1", Range(0, 1)) = 1
        _Intensity("Intensity 0..1", Range(0, 1)) = 1
        _SwirlSpeed("Swirl speed", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Size;
                half4 _Deep, _Mid, _Bright, _CentreColor, _RimColor;
                float4 _RingRadii;
                float _Phase;
                half _Reveal, _Intensity;
                float _SwirlSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.uv = i.uv; o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 half_ = _Size.xy * 0.5;
                float2 p = (i.uv - 0.5) * _Size.xy;                 // metres from the centre
                float rc = length(p) / min(half_.x, half_.y);       // circular distance, 1 at the short edge
                float2 q = abs(p) / half_;
                float rs = pow(pow(q.x, 4.0) + pow(q.y, 4.0), 0.25); // square-ish distance, 1 at the edges
                float d = lerp(rc, rs, 0.65);

                float t = _Phase * _SwirlSpeed;
                float ang = atan2(p.y, p.x);
                // two slow spiral layers; the twist grows towards the centre
                float s1 = sin(ang * 3.0 + d * 7.0 - t * 1.7 + 1.2 * sin(d * 3.0 - t * 0.6));
                float s2 = sin(ang * 5.0 - d * 10.0 + t * 1.1);
                float v = 0.5 + 0.5 * (0.65 * s1 + 0.35 * s2);
                float calm = smoothstep(0.06, 0.42, rc);            // the centre stays calm
                v = lerp(0.62, v, calm);
                // cartoon tone steps with soft edges
                half tone1 = smoothstep(0.44, 0.52, v);
                half tone2 = smoothstep(0.70, 0.78, v);
                half3 col = lerp(_Deep.rgb, _Mid.rgb, tone1);
                col = lerp(col, _Bright.rgb, tone2 * 0.8);
                // depth: darker towards the frame, a soft square rim of light at the edge
                col *= 0.45 + 0.55 * smoothstep(1.02, 0.55, rs);
                col += _RimColor.rgb * exp(-pow((rs - 0.955) / 0.035, 2.0)) * 0.55;
                // darker lanes under the rune rings (so the glyphs pop) edged by thin light circles
                float len = length(p);
                float3 dR = float3(len, len, len) - _RingRadii.xyz;
                half lane = dot(exp(-pow(dR / 0.42, 2.0)), half3(1, 1, 1));
                col *= 1.0 - 0.55 * saturate(lane);
                float3 e1 = abs(dR) - float3(0.52, 0.58, 0.64);
                half edge = dot(exp(-pow(e1 / 0.035, 2.0)), half3(1, 1, 1));
                col += _Bright.rgb * edge * 0.55;
                // calm centre glow (small and soft)
                col += _CentreColor.rgb * (exp(-rc * rc / 0.012) * 0.9 + exp(-rc * rc / 0.08) * 0.22);

                // reveal from the centre outward, with a soft bright front
                float R = _Reveal * 1.25;
                half mask = smoothstep(R, R - 0.18, d);
                half front = exp(-pow((d - (R - 0.09)) / 0.07, 2.0)) * saturate(1.0 - _Reveal) * step(0.001, _Reveal);
                col += _Bright.rgb * front * 0.8;
                half a = saturate(mask + front * 0.5) * _Intensity * saturate(1.08 - rs * 0.08);
                col = MixFog(col, i.fog);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
