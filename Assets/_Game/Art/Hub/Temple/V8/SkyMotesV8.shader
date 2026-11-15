// V8-09 coloured motes that rise from the released runes into the sky, plus a few slow ambient motes on the lit bridges.
// Camera-facing quads built in the vertex shader: no CPU work per frame, pure function of (_Seconds, _Clock).
//   position = mote origin (object space, the same for the 4 corners)      uv0 = corner -1..1
//   uv1  x = rune arrival second (release order) or bridge arrival, y = delay after the rune's release (s)
//   uv2  x = head colour index, y = kind (0 release mote, 1 ambient bridge mote), z = size (m), w = seed 0..1
// Release mote: fades in over 0.9 s, rises about 60 m in 7 s on a slow widening sway, fades out over 2.5 s.
// Ambient mote: 9..13 s loop on the idle clock, alpha is zero at both ends of each loop (no pop), low brightness.
Shader "Reliquary/Hub/SkyMotesV8"
{
    Properties { _Gain("Brightness", Range(0, 4)) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+7" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Gain; CBUFFER_END
            float _Seconds, _Clock, _Intensity; float4 _Release; float4 _HeadColours[6];
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 time : TEXCOORD1; float4 data : TEXCOORD2; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : TEXCOORD1; };
            V Vert(A v)
            {
                V o; float seed = v.data.w; half ambient = step(.5, v.data.y);
                float life = 6.2 + seed * .8;
                float age = _Seconds - (_Release.y + (v.time.x - _Release.x) * _Release.z + v.time.y);
                float rise = 1.2 + 4.5 * age + .55 * age * age;
                float alpha = smoothstep(0, .9, age) * (1 - smoothstep(life - 2.5, life, age)) * .9;
                float sway = .5 + .28 * age;
                // ambient: slow loop on the idle clock once the wave has reached the bridge
                float period = 9 + seed * 4, loopAge = frac(_Clock / period + seed * 7.31) * period;
                float ambientAlpha = smoothstep(0, 1.8, loopAge) * (1 - smoothstep(period - 3, period, loopAge)) * smoothstep(v.time.x, v.time.x + 3, _Seconds) * .5;
                age = lerp(age, loopAge, ambient); rise = lerp(rise, .2 + .9 * loopAge, ambient); alpha = lerp(alpha, ambientAlpha, ambient); sway = lerp(sway, .35, ambient);
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                float angle = seed * 6.2831853 + age * (.55 + .4 * seed);
                world += float3(sin(angle) * sway, rise, cos(angle) * sway);
                float dist = distance(world, _WorldSpaceCameraPos);
                float size = v.data.z * clamp(dist / 90.0, 1.0, 3.5) * (1 - .3 * smoothstep(life - 3, life, age) * (1 - ambient));
                world += (UNITY_MATRIX_I_V._m00_m10_m20 * v.uv.x + UNITY_MATRIX_I_V._m01_m11_m21 * v.uv.y) * size * .5;
                alpha *= _Intensity;
                o.positionCS = alpha > .002 ? TransformWorldToHClip(world) : float4(0, 0, 2, 1);
                int index = clamp((int)(v.data.x + .5), 0, 5);
                o.colour = half4(_HeadColours[index].rgb * _Gain, alpha); o.uv = v.uv;
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                half r = saturate(1 - dot(v.uv, v.uv)); half core = r * r;
                return half4(v.colour.rgb * (.6 + .8 * core), core * v.colour.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
