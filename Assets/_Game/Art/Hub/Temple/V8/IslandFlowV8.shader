// V8-08/09 island rune-flow network. One additive draw for the whole island (glyph fragments + connecting veins).
// Same language as Reliquary/Hub/EnergyFlow (A2): every vertex carries its own arrival second, the look is a pure
// function of _Seconds, so it scrubs and reverses exactly. Nothing is drawn before the energy arrives.
//   uv0  glyph: rune atlas uv        vein: x = -1..1 across the strip
//   uv1  x = arrival second, y = kind (0 glyph fragment, 1 vein)
//   uv2  xyz = fragment centre (object space), w = head colour index 0..5
//   uv3  xyz = fragment spread direction (object space), w = seed 0..1
// Release (V8-09): release second R = _Release.y + (arrival - _Release.x) * _Release.z, so the release travels over
// the island in the same order as the arrival. Glyphs charge (slow +45 %), hold, lift, drift apart, shrink and fade over
// about 3.5 s; veins fade over about 2 s as the wave passes. _Release.w = 1 keeps a mesh lit for good (bridges).
// Slow fades only: the fastest term is a 0.8 s smoothstep. Shimmer is 0.11 Hz, +-10 %.
Shader "Reliquary/Hub/IslandFlowV8"
{
    Properties { _RuneMap("Rune atlas", 2D) = "white" {} _Gain("Brightness", Range(0, 4)) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+6" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RuneMap); SAMPLER(sampler_RuneMap);
            CBUFFER_START(UnityPerMaterial) half _Gain; CBUFFER_END
            float _Seconds, _Clock, _Intensity; float4 _Release; float4 _HeadColours[6];
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 arr : TEXCOORD1; float4 centre : TEXCOORD2; float4 spread : TEXCOORD3; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : TEXCOORD1; half2 data : TEXCOORD2; };
            V Vert(A v)
            {
                V o; float arrival = v.arr.x; half vein = step(.5, v.arr.y); float seed = v.spread.w;
                float age = lerp(_Seconds - (_Release.y + (arrival - _Release.x) * _Release.z), -100, _Release.w);
                float3 p = v.positionOS.xyz;
                float lift = smoothstep(0, 3.6, age); lift = lift * lift * (6.5 + 5.5 * seed);
                float apart = smoothstep(.3, 3.2, age), shrink = 1 - .45 * smoothstep(1.5, 3.6, age);
                float3 glyph = v.centre.xyz + (p - v.centre.xyz) * shrink + v.normalOS * (.3 * smoothstep(-1.5, .8, age)) + v.spread.xyz * (apart * 1.5);
                p = lerp(glyph, p, vein);
                float3 world = TransformObjectToWorld(p); world.y += lift * (1 - vein);
                o.positionCS = TransformWorldToHClip(world);
                float since = _Seconds - arrival;
                half on = smoothstep(0, lerp(1.2, .8, vein), since);
                half edge = sin(saturate(since / 1.8) * 3.14159265);
                half charge = 1 + .45 * smoothstep(-2.5, 0, age) * (1 - vein);
                half gone = lerp(1 - smoothstep(1.8, 3.7, age), 1 - smoothstep(-.4, 1.7, age), vein);
                half shimmer = 1 + .1 * sin(6.2831853 * .11 * _Clock - arrival * 1.7);
                half fog = ComputeFogFactor(o.positionCS.z);
                int index = clamp((int)(v.centre.w + .5), 0, 5);
                o.colour.rgb = MixFogColor(_HeadColours[index].rgb * _Gain * (1 + .5 * edge) * charge * shimmer, half3(0, 0, 0), fog);
                o.colour.a = on * gone * _Intensity;
                o.uv = v.uv; o.data = half2(vein, 0);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                half glyph = SAMPLE_TEXTURE2D(_RuneMap, sampler_RuneMap, v.uv).a;
                half strip = saturate(1 - v.uv.x * v.uv.x); strip *= strip;
                return half4(v.colour.rgb, lerp(glyph, strip * .85, v.data.x) * v.colour.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
