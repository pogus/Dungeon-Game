// B5b-1 Forgotten Grove sky. Same contract as Shirel/Echo/Projected Sky (B1): _Skybox 1 = camera skybox (ray = object
// position), _Skybox 0 = projection cap/curtain (ray = world - camera, writes depth). Adds a warm daylight gradient, a soft
// static cloud layer, a high sun disc with glow and a horizon haze band. Everything is static (no time terms): no flicker.
Shader "Shirel/Echo/Grove Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (.27,.47,.78,1)
        _Mid ("Mid sky", Color) = (.52,.70,.88,1)
        _Horizon ("Horizon haze", Color) = (.86,.85,.78,1)
        _SunDir ("Sun direction (world, towards sun)", Vector) = (-.49,.80,-.20,0)
        _SunColor ("Sun colour", Color) = (1,.93,.78,1)
        _CloudColor ("Cloud lit colour", Color) = (1,.98,.94,1)
        _CloudShade ("Cloud shade colour", Color) = (.72,.76,.84,1)
        _CloudCover ("Cloud cover", Range(0,1)) = .46
        _CloudScale ("Cloud scale", Float) = .55
        _HillNear ("Near distant ridge colour", Color) = (.25,.36,.22,1)
        _HillFar ("Far distant ridge colour", Color) = (.47,.57,.60,1)
        _HillHeight ("Ridge elevations (near base, near amp, far base, far amp)", Vector) = (.12,.08,.18,.11)
        [HideInInspector] _Skybox ("Camera skybox mode", Float) = 0
        [HideInInspector] _WriteDepth ("Write depth", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull [_Cull]
            ZWrite [_WriteDepth]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Mid, _Horizon, _SunColor, _CloudColor, _CloudShade;
                float4 _SunDir;
                float _CloudCover, _CloudScale, _Skybox;
                half4 _HillNear, _HillFar; float4 _HillHeight;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.ray = _Skybox > .5 ? positionOS : world - GetCameraPositionWS();
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float v = 0, a = .5;
                for (int k = 0; k < 5; k++) { v += a * Noise(p); p = p * 2.03 + float2(17.1, 9.2); a *= .5; }
                return v;
            }
            // Distant wooded ridge line in view-direction space: rolling ridge (seamless around the azimuth circle) plus a
            // crown line of rounded tree tops of varied height. Returns the elevation (sine) of the ridge top at this azimuth.
            // B5b-1c: the old version used evenly spaced crown cells, which read as a scalloped fence ring. Now every term is
            // continuous noise on the azimuth circle (seamless): broad massifs with sharpened peaks, mid shoulders, saddles that
            // sink below the haze, and a fine irregular tree-top fringe whose amplitude itself varies.
            float Ridge(float2 dir, float phi, float base, float amp, float seed, float crowns, out float tone)
            {
                float big = Fbm(dir * 1.6 + seed);
                float massif = pow(saturate(big * 1.55 - .32), 1.6);
                float mid = Fbm(dir * 5.3 + seed * 2.1) - .5;
                float fringeAmp = .25 + .75 * Noise(dir * 9.0 + seed * 3.3);
                float fringe = (Noise(dir * crowns * .35 + seed) - .5) * .7 + (Noise(dir * crowns * .9 + seed * 1.7) - .5) * .45;
                tone = Noise(dir * 7.0 + seed * 5.1);
                return base + amp * (massif * 1.25 - .3 + mid * .45) + amp * .09 * fringe * fringeAmp;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float3 sun = normalize(_SunDir.xyz);
                float up = saturate(ray.y);
                // Gradient: haze at the horizon, mid blue, deeper zenith.
                half3 sky = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(-.02, .28, ray.y));
                sky = lerp(sky, _Zenith.rgb, smoothstep(.25, .95, ray.y));
                float mu = dot(ray, sun);
                // Warm forward scattering around the sun, strongest near the horizon.
                sky += _SunColor.rgb * (.20 * pow(saturate(mu), 6) + .10 * pow(saturate(mu), 2) * (1 - up));
                // Soft cloud layer on a virtual plane; thins out towards the horizon so the haze band stays clean.
                float2 plane = ray.xz / max(ray.y + .12, .05) * _CloudScale;
                float n = Fbm(plane + float2(3.1, 7.7));
                float d = Fbm(plane * 2.1 + float2(-5.3, 1.9));
                float cover = smoothstep(1 - _CloudCover, 1 - _CloudCover + .32, n * .78 + d * .30);
                cover *= smoothstep(.02, .22, ray.y);
                float lit = saturate(.55 + .45 * mu + (d - .5) * .6);
                half3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, lit);
                sky = lerp(sky, cloud, cover * .85);
                // Sun disc and glow (dimmed where clouds pass in front).
                float disc = smoothstep(.9994, .9997, mu);
                float glow = pow(saturate(mu), 180) * .6;
                sky += _SunColor.rgb * (disc * 2.2 + glow) * (1 - cover * .8);
                // Horizon haze band below ~4 degrees: blends the ridges into the sky.
                sky = lerp(sky, _Horizon.rgb, (1 - smoothstep(-.03, .07, ray.y)) * .65);
                // Two distant ridge layers (B5b-1): far = bluish and hazed, near = darker green, each lighter towards its
                // valley mist. Anti-aliased edge (fwidth), static (no time terms).
                float2 dir = normalize(ray.xz + 1e-5);
                float phi = atan2(dir.y, dir.x) + 3.14159265;
                float toneF, toneN;
                float far = Ridge(dir, phi, _HillHeight.z, _HillHeight.w, 11.3, 260, toneF);
                float nearR = Ridge(dir * 1.4, phi, _HillHeight.x, _HillHeight.y, 4.7, 170, toneN);
                float aa = max(fwidth(ray.y), 1e-4) * 1.2;
                float mF = 1 - smoothstep(far - aa, far + aa, ray.y);
                float mN = 1 - smoothstep(nearR - aa, nearR + aa, ray.y);
                half3 farCol = _HillFar.rgb * (.92 + .16 * toneF);
                farCol = lerp(farCol, _Horizon.rgb, .35 + .4 * (1 - smoothstep(-.02, far, ray.y)));
                half3 nearCol = _HillNear.rgb * (.85 + .3 * toneN);
                nearCol += _SunColor.rgb * .05 * saturate(1 - (nearR - ray.y) * 30);
                nearCol = lerp(nearCol, _Horizon.rgb, .18 + .45 * (1 - smoothstep(-.03, nearR, ray.y)));
                sky = lerp(sky, farCol, mF);
                sky = lerp(sky, nearCol, mN);
                return half4(sky, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "SkyDepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Mid, _Horizon, _SunColor, _CloudColor, _CloudShade;
                float4 _SunDir;
                float _CloudCover, _CloudScale, _Skybox;
                half4 _HillNear, _HillFar; float4 _HillHeight;
            CBUFFER_END
            float4 Vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 Frag() : SV_Target
            {
                clip(.5 - _Skybox);
                half3 skyNormal = half3(0, 1, 0);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(PackNormalOctQuadEncode(skyNormal) * .5 + .5), 0);
                #else
                    return half4(skyNormal, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
