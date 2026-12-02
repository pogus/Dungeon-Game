// B5b-1 Forgotten Grove water. Works on the B2 baker's stream mesh (uv.x across 0..1, uv.y = metres along the stream,
// colour r = shore foam, b = depth) and on the authored spillway fall sheets (same uv convention, uv.y down the fall).
// Motion is a slow scroll of low-contrast streaks (a few percent of luma): no flashing, no strobing highlights.
Shader "Shirel/Echo/Grove Water"
{
    Properties
    {
        _Shallow ("Shallow colour", Color) = (.42,.56,.47,.55)
        _Deep ("Deep colour", Color) = (.12,.30,.33,.85)
        _Foam ("Foam colour", Color) = (.92,.94,.90,1)
        _SkyTint ("Sky reflection", Color) = (.72,.80,.88,1)
        _Flow ("Flow speed (m/s)", Float) = .35
        _Streak ("Streak contrast", Range(0,.3)) = .07
        _FoamAmount ("Foam amount", Range(0,1)) = .6
        _Fall ("Fall sheet (0 stream, 1 fall)", Range(0,1)) = 0
        _SunDir ("Sun direction (world, towards sun)", Vector) = (-.55,.80,-.23,0)
        _SunColor ("Sun colour", Color) = (1.05,.96,.82,1)
        _HazeColor ("Haze colour", Color) = (.86,.85,.78,1)
        _HazeStart ("Haze start (m)", Float) = 18
        _HazeRange ("Haze range (m)", Float) = 70
        _HazeMax ("Haze max", Range(0,1)) = .45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "GroveWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Foam, _SkyTint, _SunColor, _HazeColor;
                float4 _SunDir;
                float _Flow, _Streak, _FoamAmount, _Fall, _HazeStart, _HazeRange, _HazeMax;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.color = v.color;
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Flow;
                float across = i.uv.x * (_Fall > .5 ? 6 : 3);
                // Streaks stretched along the flow, two layers scrolling at different speeds.
                float s1 = Noise(float2(across * 2.0, i.uv.y * .9 - t * 1.0));
                float s2 = Noise(float2(across * 4.3 + 3.1, i.uv.y * 2.2 - t * 1.6));
                float streak = (s1 * .6 + s2 * .4) - .5;
                float depth = _Fall > .5 ? .7 : saturate(i.color.b);
                half4 water = lerp(_Shallow, _Deep, saturate((depth - .25) / .55));
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float3 n = normalize(i.normalWS);
                float fres = pow(1 - saturate(abs(dot(view, n))), 4);
                half3 col = lerp(water.rgb, _SkyTint.rgb, fres * .55);
                col *= 1 + streak * _Streak * 2;
                float foam = _Fall > .5 ? saturate(.35 + streak * 1.4 + (1 - abs(i.uv.x * 2 - 1)) * .1) * _FoamAmount
                                        : saturate(i.color.r * 2.2 + streak * .5) * _FoamAmount;
                col = lerp(col, _Foam.rgb, foam);
                float3 h = normalize(normalize(_SunDir.xyz) + view);
                col += _SunColor.rgb * pow(saturate(dot(n, h)), 90) * .18;
                float alpha = saturate(lerp(water.a, 1, max(fres * .5, foam)));
                if (_Fall > .5) alpha = saturate(.55 + foam * .45);
                float dist = distance(i.positionWS, GetCameraPositionWS());
                col = lerp(col, _HazeColor.rgb, saturate((dist - _HazeStart) / max(_HazeRange, 1)) * _HazeMax);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
