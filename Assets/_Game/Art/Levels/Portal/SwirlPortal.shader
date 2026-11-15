// Borderless round swirl for the level-travel portals (arrival portal in the start room, the screen transition).
// Pure function of its properties: the script drives _Phase (spin), _Open, _Dissolve and _Alpha, so the look can be
// scrubbed and never strobes. Brightness is capped by the colours; no pulsing terms.
Shader "Reliquary/Portal/Swirl"
{
    Properties
    {
        _ColorDeep ("Deep colour", Color) = (0.03, 0.05, 0.10, 1)
        _ColorArm ("Arm colour", Color) = (0.20, 0.85, 0.55, 1)
        _ColorRim ("Rim colour", Color) = (0.55, 1.00, 0.75, 1)
        _Arms ("Arms", Float) = 3
        _Twist ("Twist", Float) = 5
        _Phase ("Phase (radians, script driven)", Float) = 0
        _Open ("Open 0..1 (radius)", Range(0, 3)) = 1
        _Softness ("Edge softness", Range(0.01, 0.6)) = 0.25
        _Dissolve ("Dissolve 0..1", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Intensity ("Intensity", Range(0, 4)) = 1.4
        _Aspect ("Aspect (screen overlay: width/height)", Float) = 1
        _MainTex ("Unused (UI)", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            Name "Swirl"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorDeep, _ColorArm, _ColorRim;
                float _Arms, _Twist, _Phase, _Open, _Softness, _Dissolve, _Alpha, _Intensity, _Aspect, _ZTest;
                float4 _MainTex_ST;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;          // -1..1, radius 1 = quad edge
                p.x *= _Aspect;
                float r = length(p);
                float a = atan2(p.y, p.x);

                // Log-spiral arms turning slowly with _Phase.
                float spiral = a * _Arms + _Twist * log(r + 0.08) - _Phase;
                float arms = 0.5 + 0.5 * sin(spiral);
                arms = smoothstep(0.25, 0.95, arms);
                // Soft second octave so the arms look like cloud, not stripes.
                float n = vnoise(float2(spiral * 0.9, r * 6.0 - _Phase * 0.3));
                arms = saturate(arms * (0.65 + 0.5 * n));

                float radius = max(_Open, 1e-3);
                float body = 1.0 - smoothstep(radius * (1.0 - _Softness), radius, r);   // borderless soft disc
                float rimBand = smoothstep(radius * (1.0 - _Softness * 1.6), radius * (1.0 - _Softness * 0.6), r) * body;
                float core = 1.0 - smoothstep(0.0, radius * 0.45, r);

                half3 col = lerp(_ColorDeep.rgb, _ColorArm.rgb, arms * (1.0 - core * 0.6));
                col = lerp(col, _ColorRim.rgb, rimBand * 0.55);
                col *= _Intensity;

                // Dissolve into grains from the rim inwards (keeps a steady brightness, only coverage drops).
                float grain = vnoise(p * 9.0 + 3.1) * 0.7 + vnoise(p * 23.0) * 0.3;
                float keep = smoothstep(_Dissolve - 0.05, _Dissolve + 0.05, grain * (1.0 - 0.35 * r) + 0.35 * (1.0 - r) * (1.0 - _Dissolve));
                if (_Dissolve <= 0.0) keep = 1.0;

                float alpha = body * keep * _Alpha * i.color.a * lerp(0.82, 1.0, arms);
                return half4(col * i.color.rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
