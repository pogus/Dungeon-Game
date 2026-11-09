// P4 soft additive effects, two modes in one shader (both fully scrubbable from _Phase, no randomness at runtime):
//  _Mode 0 = light shaft card: uv.x across (soft gaussian), uv.y along (fades at both ends); uv1.x = per-card seed.
//  _Mode 1 = GPU motes: each quad stores its corner in uv (-1..1) and its seed in uv1 (x angle, y radius, z height phase,
//            w speed). The vertex shader moves and billboards it, so the mesh never changes (cap = quads in the mesh).
// _Alpha fades everything; motion is slow (< 0.1 Hz brightness drift), no flicker.
Shader "Reliquary/Portal/Soft"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.35, 0.9, 0.85, 1)
        _Alpha("Alpha", Range(0, 1)) = 1
        _Phase("Time (s)", Float) = 0
        [Enum(Shaft,0,Motes,1)] _Mode("Mode", Float) = 0
        _MoteSize("Mote size (m)", Float) = 0.13
        _MoteArea("Motes: centre y, height, depth, unused", Vector) = (6.3, 12, -1.8, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
                half _Alpha;
                float _Phase, _Mode, _MoteSize;
                float4 _MoteArea;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.uv = i.uv;
                if (_Mode < 0.5)
                {
                    o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                    o.fade = 0.78 + 0.22 * sin(_Phase * 0.31 + i.seed.x * 6.283); // ~0.05 Hz breathing
                }
                else
                {
                    float4 s = i.seed;
                    float ang = s.x + _Phase * (0.05 + 0.08 * s.w);
                    float h = frac(s.z + _Phase * (0.012 + 0.02 * s.w));
                    float r = s.y * (0.85 + 0.15 * sin(_Phase * 0.2 + s.x));
                    float3 posOS = float3(cos(ang) * r, _MoteArea.x + (h - 0.5) * _MoteArea.y, _MoteArea.z - 1.6 * frac(s.z * 7.13) + sin(ang) * 0.5);
                    float3 posVS = TransformWorldToView(TransformObjectToWorld(posOS));
                    float size = _MoteSize * (0.7 + 0.6 * frac(s.x * 3.7));
                    posVS.xy += i.uv * size;
                    o.positionCS = TransformWViewToHClip(posVS);
                    o.fade = sin(h * 3.14159);
                }
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a;
                if (_Mode < 0.5)
                {
                    half across = exp(-pow((i.uv.x - 0.5) / 0.2, 2.0));
                    half along = smoothstep(0.0, 0.3, i.uv.y) * smoothstep(1.0, 0.55, i.uv.y);
                    a = across * along;
                }
                else
                {
                    half r2 = dot(i.uv, i.uv);
                    a = exp(-r2 * 3.5) * saturate(1.0 - r2);
                }
                a *= i.fade * _Alpha;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
