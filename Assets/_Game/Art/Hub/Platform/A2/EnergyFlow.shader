// A2 energy overlay (platform veins, border glyphs, stair glyphs, temple vein).
// Additive and fully transparent until the energy arrives: nothing at all is drawn while dormant (no dark line, no blue).
// Per vertex: uv0 = atlas uv (white texture for plain veins), uv1.x = arrival time in seconds of the P6 timeline, uv1.y = brightness 0..1.
// _EnergyTime = P6 seconds (driven by PlatformEnergyA2 through a property block). Pure function of time: running it backwards
// retracts the energy in exact reverse order. The only periodic term is a slow shimmer at 0.11 Hz (+-12 %); no flicker.
Shader "Reliquary/Hub/EnergyFlow"
{
    Properties
    {
        _BaseMap("Atlas (white = plain vein)", 2D) = "white" {}
        [HDR] _Color("Energy colour", Color) = (0.25, 1.6, 1.5, 1)
        _EnergyTime("Energy time (s)", Float) = 0
        _Idle("Idle clock (s)", Float) = 0
        _Ramp("Fade-in length (s)", Range(0.05, 3)) = 0.7
        _Edge("Leading edge boost", Range(0, 2)) = 0.8
        _Shimmer("Shimmer amount", Range(0, 0.3)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Energy"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                float _EnergyTime;
                float _Idle;
                half _Ramp;
                half _Edge;
                half _Shimmer;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 arr : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 arr : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.arr = i.arr;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = _EnergyTime - i.arr.x;
                if (a <= 0.0) return half4(0, 0, 0, 0);
                half on = smoothstep(0.0, _Ramp, a);
                half edge = sin(saturate(a / (_Ramp * 2.0)) * 3.14159265);   // one soft bump as the front passes
                half shimmer = 1.0 + _Shimmer * sin(6.2831853 * 0.11 * (_EnergyTime + _Idle) - i.arr.x * 1.7);
                half tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                half k = saturate(on * shimmer + _Edge * edge * 0.5);
                half3 c = _Color.rgb * (0.55 + 0.45 * i.arr.y) * (1.0 + _Edge * edge * 0.6);
                c = MixFogColor(c, half3(0, 0, 0), i.fog);
                return half4(c, tex * k);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
