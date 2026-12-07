// B8d Beyond the Painted Sky: golden-dusk sky over a sea of clouds. Same contract as Shirel/Echo/Stag Sky: _Skybox 1 =
// camera skybox (ray = object position), _Skybox 0 = the inset sky bowl (ray = world - camera, writes depth).
// Banded gold -> rose -> violet -> indigo, a low SW sun glow with a soft disc, a few large soft static stars, a pale ringed
// planet low in the north-east, long painted cloud streaks in the rose band, and below the horizon a painted cloud sea
// (lit pale peach towards the sun, lavender in the shade). Everything is static (no time terms): no flicker.
Shader "Shirel/Echo/PaintedSky"
{
    Properties
    {
        _Band0 ("Horizon gold", Color) = (.96,.78,.48,1)
        _Band1 ("Rose", Color) = (.90,.55,.56,1)
        _Band2 ("Violet", Color) = (.60,.42,.62,1)
        _Band3 ("Indigo", Color) = (.29,.23,.48,1)
        _Band4 ("Zenith", Color) = (.14,.11,.27,1)
        _BandY ("Band edges (gold-rose, rose-violet, violet-indigo, indigo-zenith)", Vector) = (.05,.17,.36,.66)
        _SunDir ("Sun direction (world, towards sun)", Vector) = (-.6,.08,-.8,0)
        _SunColor ("Sun colour", Color) = (1,.84,.54,1)
        _SunGlow ("Sun glow (disc, halo, wide, horizon)", Vector) = (1.2,.6,.35,.45)
        _PlanetDir ("Planet direction", Vector) = (.7,.12,.7,0)
        _PlanetColor ("Planet colour", Color) = (.95,.88,.86,1)
        _PlanetSize ("Planet radius (rad), ring outer, ring inner, ring tilt", Vector) = (.055,2.3,1.55,.32)
        _StarColor ("Star colour", Color) = (1,.95,.85,1)
        _StarGlow ("Star size, halo, strength", Vector) = (.006,.02,1,0)
        _CloudLit ("Cloud sea lit", Color) = (.96,.85,.75,1)
        _CloudMid ("Cloud sea mid", Color) = (.66,.54,.69,1)
        _CloudShade ("Cloud sea shade", Color) = (.43,.35,.56,1)
        _CloudScale ("Cloud sea scale", Float) = .09
        _Streaks ("Streak cover, strength", Vector) = (.5,.55,0,0)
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
                half4 _Band0, _Band1, _Band2, _Band3, _Band4; float4 _BandY;
                float4 _SunDir; half4 _SunColor; float4 _SunGlow;
                float4 _PlanetDir; half4 _PlanetColor; float4 _PlanetSize;
                half4 _StarColor; float4 _StarGlow;
                half4 _CloudLit, _CloudMid, _CloudShade; float _CloudScale; float4 _Streaks;
                float _Skybox;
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
            float Star(float3 ray, float3 dir, float size, float halo)
            {
                float d = acos(clamp(dot(ray, normalize(dir)), -1, 1));
                return smoothstep(size, size * .35, d) + .35 * smoothstep(halo, 0, d) * smoothstep(halo, 0, d);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float3 sun = normalize(_SunDir.xyz);
                float y = ray.y;
                float mu = dot(ray, sun);
                float2 hz = normalize(ray.xz + 1e-5), sz = normalize(sun.xz + 1e-5);
                float az = saturate(dot(hz, sz));                                   // 1 facing the sun's azimuth
                // ---- bands (soft edges; the gold band is taller towards the sun)
                float lift = .05 * pow(az, 3);
                half3 sky = _Band0.rgb;
                sky = lerp(sky, _Band1.rgb, smoothstep(_BandY.x - .03 + lift, _BandY.x + .05 + lift, y));
                sky = lerp(sky, _Band2.rgb, smoothstep(_BandY.y - .05 + lift, _BandY.y + .07 + lift, y));
                sky = lerp(sky, _Band3.rgb, smoothstep(_BandY.z - .08, _BandY.z + .10, y));
                sky = lerp(sky, _Band4.rgb, smoothstep(_BandY.w - .10, _BandY.w + .18, y));
                // the side away from the sun is cooler and a little darker
                sky *= lerp(.86, 1.06, az);
                // ---- painted cloud streaks in the rose / gold bands (long, thin, horizontal), lit from below by the sun
                {
                    float2 sp = float2(atan2(hz.y, hz.x) * 2.2, y * 26);
                    float n = Fbm(float2(sp.x * .9, sp.y) + 3.7) * .7 + Fbm(float2(sp.x * 2.3, sp.y * 1.6) + 11.1) * .3;
                    float band = smoothstep(.015, .06, y) * (1 - smoothstep(.20, .34, y));
                    float cover = smoothstep(1 - _Streaks.x, 1.15 - _Streaks.x, n) * band;
                    half3 streak = lerp(_Band2.rgb * .95, _SunColor.rgb * 1.02, .25 + .6 * pow(az, 2));
                    sky = lerp(sky, streak, cover * _Streaks.y);
                }
                // ---- sun: wide warm glow, halo, a soft low disc, horizon glow under it
                float wide = pow(saturate(mu), 5), halo = pow(saturate(mu), 60);
                float disc = smoothstep(.9975, .9990, mu);
                float horizonGlow = pow(az, 8) * (1 - smoothstep(-.04, .22, y));
                sky += _SunColor.rgb * (wide * _SunGlow.z + halo * _SunGlow.y + horizonGlow * _SunGlow.w) * (y > -.02 ? 1 : .6);
                sky = lerp(sky, half3(1, .95, .80) * _SunGlow.x, disc);
                // ---- large soft stars (fixed list, upper bands, away from the north clue sky)
                if (y > .2)
                {
                    float s = 0;
                    s += Star(ray, float3(-.55, .62, -.30), _StarGlow.x * 1.3, _StarGlow.y);
                    s += Star(ray, float3(-.20, .80, -.45), _StarGlow.x, _StarGlow.y);
                    s += Star(ray, float3(.35, .70, -.55), _StarGlow.x * 1.1, _StarGlow.y);
                    s += Star(ray, float3(.70, .55, -.20), _StarGlow.x * .9, _StarGlow.y);
                    s += Star(ray, float3(-.75, .50, .25), _StarGlow.x, _StarGlow.y);
                    s += Star(ray, float3(.10, .95, .05), _StarGlow.x * 1.4, _StarGlow.y * 1.2);
                    s += Star(ray, float3(.80, .45, .30), _StarGlow.x * .8, _StarGlow.y);
                    s += Star(ray, float3(-.40, .88, .20), _StarGlow.x * .9, _StarGlow.y);
                    sky += _StarColor.rgb * s * _StarGlow.z * smoothstep(.2, .45, y);
                }
                // ---- pale ringed planet low in the north-east (disc shaded from the sun side + a tilted thin ring)
                {
                    float3 pd = normalize(_PlanetDir.xyz);
                    float3 right = normalize(cross(float3(0, 1, 0), pd)), up = cross(pd, right);
                    float2 q = float2(dot(ray, right), dot(ray, up)) / _PlanetSize.x;   // in planet radii
                    float front = step(0, dot(ray, pd));
                    float r = length(q);
                    float body = (1 - smoothstep(.96, 1.0, r)) * front;
                    float3 n3 = normalize(float3(q, sqrt(saturate(1 - r * r))));
                    float lightP = saturate(.35 + .65 * dot(n3, normalize(float3(-dot(sun, right), -dot(sun, up) + .2, .6))));
                    half3 pc = _PlanetColor.rgb * lerp(.55, 1.05, lightP);
                    pc = lerp(pc, _Band1.rgb, .25 * (1 - smoothstep(-.2, .6, q.y)));
                    // ring: ellipse in the plane tilted by _PlanetSize.w
                    float c = cos(_PlanetSize.w), sn = sin(_PlanetSize.w);
                    float2 rq = float2(q.x * c + q.y * sn, -q.x * sn + q.y * c);
                    float er = length(float2(rq.x, rq.y / .22));
                    float ring = smoothstep(_PlanetSize.z - .08, _PlanetSize.z, er) * (1 - smoothstep(_PlanetSize.y - .1, _PlanetSize.y, er)) * front;
                    ring *= .55 + .45 * smoothstep(_PlanetSize.z, _PlanetSize.y, er);
                    float behind = step(0, rq.y) * body;                         // the far half of the ring hides behind the body
                    half3 ringCol = lerp(_PlanetColor.rgb, _SunColor.rgb, .35) * .9;
                    sky = lerp(sky, pc, body * .92);
                    sky = lerp(sky, ringCol, ring * (1 - behind) * .8);
                }
                // ---- the cloud sea below the horizon (a painted plane far below: perspective-correct, static)
                if (y < .03)
                {
                    float dn = max(-y, .012);
                    float2 p = ray.xz / dn * _CloudScale;
                    float detail = smoothstep(.06, .32, dn);                                  // fine octave fades out towards the horizon (no aliasing shimmer)
                    float n = Fbm(p * 1.4 + 4.2) * (.6 + .4 * (1 - detail)) + Fbm(p * 4.2 + 9.1) * .4 * detail;
                    float billow = smoothstep(.32, .78, n);
                    float lit = saturate(.25 + .75 * billow) * lerp(.55, 1, pow(az, 1.5));
                    half3 sea = lerp(_CloudShade.rgb, _CloudMid.rgb, smoothstep(.15, .55, lit));
                    sea = lerp(sea, _CloudLit.rgb, smoothstep(.55, .95, lit));
                    sea += _SunColor.rgb * .18 * pow(az, 6) * billow;
                    // far: melts into the horizon gold haze
                    float far = 1 - smoothstep(.0, .28, dn);
                    sea = lerp(sea, lerp(_Band0.rgb, _CloudLit.rgb, .4), far * .9);
                    sky = lerp(sky, sea, smoothstep(.03, -.01, y));
                }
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
                half4 _Band0, _Band1, _Band2, _Band3, _Band4; float4 _BandY;
                float4 _SunDir; half4 _SunColor; float4 _SunGlow;
                float4 _PlanetDir; half4 _PlanetColor; float4 _PlanetSize;
                half4 _StarColor; float4 _StarGlow;
                half4 _CloudLit, _CloudMid, _CloudShade; float _CloudScale; float4 _Streaks;
                float _Skybox;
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
