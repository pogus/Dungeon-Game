// B5b-1 Forgotten Grove surface shader. Lighting is a baked directional proxy carried by material properties
// (sun direction in world space, the same vector the Grove Sky uses), hemisphere sky/ground ambient, vertex AO and
// a room-local ground AO texture (terrain only, sampled at the bake's normalized-XZ uv0, so it is rotation safe).
// Scene lights are ignored on purpose: ARCHITECTURE forbids an unrestricted new sun, and Studio captures, Play and the
// generated level then all show the same light. Distance haze blends towards the sky horizon colour.
// Not SRP-batcher compatible on purpose (plain uniforms): identical plant clumps and trees GPU-instance into few draws.
Shader "Shirel/Echo/Grove Lit"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Brightness ("Albedo lift", Range(.5,3)) = 1
        [Toggle] _Triplanar ("World triplanar mapping", Float) = 0
        _TriScale ("Triplanar metres per tile", Float) = 4
        _UV0Scale ("UV0 multiplier", Float) = 1
        _VertexColor ("Vertex colour weight", Range(0,1)) = 0
        _GroundAO ("Ground AO (room uv0)", 2D) = "white" {}
        _GroundAOStrength ("Ground AO strength", Range(0,1)) = 0
        _MacroVar ("Macro colour variation", Range(0,1)) = .15
        _Cutoff ("Alpha clip", Range(0,1)) = 0
        _Translucency ("Leaf translucency", Range(0,1)) = 0
        _Haze ("Extra haze (false perspective)", Range(0,1)) = 0
        [Toggle] _Splat ("Ground splat (uv0 mask: r path, g bank)", Float) = 0
        _SplatMap ("Splat mask (room uv0)", 2D) = "black" {}
        _PathMap ("Path albedo", 2D) = "white" {}
        _BankMap ("Bank albedo", 2D) = "white" {}
        _SteepMap ("Steep slope albedo (triplanar)", 2D) = "white" {}
        _SplatScales ("UV0 scale path, bank; steep m/tile; steep brightness", Vector) = (30,34,5,1.4)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _SunDir ("Sun direction (world, towards sun)", Vector) = (-.55,.80,-.23,0)
        _SunColor ("Sun colour", Color) = (1.05,.96,.82,1)
        _SkyAmbient ("Sky ambient", Color) = (.50,.60,.72,1)
        _GroundAmbient ("Ground ambient", Color) = (.36,.33,.26,1)
        _HazeColor ("Haze colour", Color) = (.86,.85,.78,1)
        _HazeStart ("Haze start (m)", Float) = 18
        _HazeRange ("Haze range (m)", Float) = 70
        _HazeMax ("Haze max", Range(0,1)) = .45
    }
    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_GroundAO); SAMPLER(sampler_GroundAO);
        TEXTURE2D(_SplatMap); SAMPLER(sampler_SplatMap);
        TEXTURE2D(_PathMap); SAMPLER(sampler_PathMap);
        TEXTURE2D(_BankMap); SAMPLER(sampler_BankMap);
        TEXTURE2D(_SteepMap); SAMPLER(sampler_SteepMap);
        float4 _SplatScales; float _Splat;
        float4 _BaseMap_ST;
        half4 _BaseColor, _SunColor, _SkyAmbient, _GroundAmbient, _HazeColor;
        float4 _SunDir;
        float _Brightness, _Triplanar, _TriScale, _UV0Scale, _VertexColor, _GroundAOStrength, _MacroVar, _Cutoff,
              _Translucency, _Haze, _HazeStart, _HazeRange, _HazeMax;

        struct Attributes
        {
            float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2; half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            o.positionWS = TransformObjectToWorld(v.positionOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = v.uv;
            o.color = v.color;
            return o;
        }
        half4 Albedo(Varyings i, float3 n)
        {
            if (_Triplanar > .5)
            {
                float3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
                float3 p = i.positionWS / max(_TriScale, .01);
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy) * w.x +
                       SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz) * w.y +
                       SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy) * w.z;
            }
            half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _UV0Scale * _BaseMap_ST.xy + _BaseMap_ST.zw);
            if (_Splat > .5)
            {
                // One blended ground across the baker's grass/path/bank submeshes: smooth edges instead of the 0.5 m triangle staircase.
                half4 mask = SAMPLE_TEXTURE2D(_SplatMap, sampler_SplatMap, i.uv);
                half4 path = SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, i.uv * _SplatScales.x);
                half4 bank = SAMPLE_TEXTURE2D(_BankMap, sampler_BankMap, i.uv * _SplatScales.y);
                base = lerp(base, bank, mask.g);
                base = lerp(base, path, mask.r);
                float3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
                float3 p = i.positionWS / max(_SplatScales.z, .01);
                half4 steep = (SAMPLE_TEXTURE2D(_SteepMap, sampler_SteepMap, p.zy) * w.x + SAMPLE_TEXTURE2D(_SteepMap, sampler_SteepMap, p.xz) * w.y +
                               SAMPLE_TEXTURE2D(_SteepMap, sampler_SteepMap, p.xy) * w.z) * _SplatScales.w;
                base = lerp(base, steep, smoothstep(.80, .62, n.y) * (1 - mask.r));
            }
            return base;
        }
        float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
        }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "GroveForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                if (!front) n = -n;
                half4 tex = Albedo(i, n);
                clip(tex.a - _Cutoff);
                half3 albedo = tex.rgb * _BaseColor.rgb * _Brightness;
                albedo *= lerp(half3(1, 1, 1), i.color.rgb, _VertexColor);
                float macro = Noise(i.positionWS.xz * .09) * .6 + Noise(i.positionWS.xz * .31 + 7.3) * .4;
                albedo *= 1 + (macro - .5) * 2 * _MacroVar;
                float3 l = normalize(_SunDir.xyz);
                float nl = dot(n, l);
                float direct = saturate((nl + .45) / 1.45);
                direct += _Translucency * saturate(-nl) * .55;
                half3 ambient = lerp(_GroundAmbient.rgb, _SkyAmbient.rgb, saturate(n.y * .5 + .5));
                float ao = 1;
                if (_GroundAOStrength > 0) ao = lerp(1, SAMPLE_TEXTURE2D(_GroundAO, sampler_GroundAO, i.uv).r, _GroundAOStrength);
                half3 col = albedo * (_SunColor.rgb * direct * lerp(.35, 1, ao) + ambient * ao);
                float dist = distance(i.positionWS, GetCameraPositionWS());
                float haze = saturate(_Haze + saturate((dist - _HazeStart) / max(_HazeRange, 1)) * _HazeMax);
                col = lerp(col, _HazeColor.rgb, haze);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull [_Cull]
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                if (_Cutoff > 0) clip(Albedo(i, normalize(i.normalWS)).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                if (!front) n = -n;
                if (_Cutoff > 0) clip(Albedo(i, n).a - _Cutoff);
                // Leaves (translucent cards) report a soft upward normal so the outline pass does not ink every card.
                n = normalize(lerp(n, float3(0, 1, 0), saturate(_Translucency * 1.5)));
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(PackNormalOctQuadEncode(n) * .5 + .5), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
