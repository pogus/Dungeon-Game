// B5b-2 survey-stone reveal: a bounded panel laid a few cm in front of the rock face behind the west inlet.
// uv0 is in METRES on the panel (x along the face, y up). Driven by _RevealT (seconds since the press, < 0 = off) from
// GroveSurveyStone through a MaterialPropertyBlock. Multiplicative 2x blend (DstColor SrcColor): 0.5 leaves the rock as it
// is, darker values read as cut grooves, lighter as the bevel lip, so the lines sit in the rock's own lighting.
// Timing: ripple front from _Origin at _Speed m/s starting 0.15 s after the press, each point ramps in over 0.6 s behind
// the front, everything holds, then fades out over _FadeTime from _FadeStart. No step changes: every ramp is smooth.
Shader "Shirel/Echo/Grove Reveal"
{
    Properties
    {
        _RevealT ("Seconds since press (<0 off)", Float) = -1
        _Size ("Panel size (m)", Vector) = (4, 3.5, 0, 0)
        _Origin ("Ripple origin (m)", Vector) = (3.2, 0, 0, 0)
        _Speed ("Ripple speed (m/s)", Float) = 2.6
        _FadeStart ("Fade start (s)", Float) = 6.4
        _FadeTime ("Fade time (s)", Float) = 3.0
        _Line ("Engraving height (m)", Float) = 1.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Reveal"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor SrcColor
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _RevealT, _Speed, _FadeStart, _FadeTime, _Line;
            float4 _Size, _Origin;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a) { V o; o.pos = TransformObjectToHClip(a.pos.xyz); o.uv = a.uv; return o; }

            float hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            // 1 inside a groove of half-width w at distance d, soft 1.5 cm edge.
            float groove(float d, float w) { return 1 - smoothstep(w, w + .015, d); }
            // B5b-3: wider shadow lip (reads from the ~9 m follow camera).
            float lip(float d, float w) { return smoothstep(w, w + .03, d) * (1 - smoothstep(w + .06, w + .13, d)); }   // B6: wider again

            half4 frag(V i) : SV_Target
            {
                float t = _RevealT;
                if (t < 0) return half4(.5, .5, .5, 1);
                float2 p = i.uv;

                // Dressed ashlar courses: 0.55 m rows, staggered blocks 1.0-1.45 m.
                float row = floor(p.y / .55);
                float fy = frac(p.y / .55) * .55;
                float dRow = min(fy, .55 - fy);
                float len = 1.0 + .45 * hash(row + 3.1);
                float fx = frac((p.x + hash(row) * len) / len) * len;
                float dCol = min(fx, len - fx);
                float dJoint = min(dRow, dCol);
                float g = groove(dJoint, .05);    // B5b-3: .024 -> .038; B6: .05
                float l = lip(dJoint, .05);

                // Directional engraving: survey line across the panel at _Line, a sighting ring at the far (south) end and
                // three chevrons at the north end pointing +x (north-east, towards the shrine recess).
                float dLine = abs(p.y - _Line);
                // B5b-3: engraving grooves .05 -> .085 m half-width, ring .22 -> .36 m, chevrons .27 -> .42 m arms.
                float onLine = step(.98, p.x) * step(p.x, _Size.x - .3);
                float e = groove(dLine, .11) * onLine;   // B6: engraving half-width .085 -> .11
                float el = lip(dLine, .11) * onLine;
                float ring = abs(length(p - float2(.66, _Line)) - .40);   // B6: ring .36 -> .40
                e = max(e, groove(ring, .11)); el = max(el, lip(ring, .11));
                for (int k = 0; k < 3; k++)
                {
                    float cx = _Size.x - .45 - k * .6;
                    float2 q = p - float2(cx, _Line);
                    // ">" : two strokes meeting at the tip (q.x = 0), arms back 0.26 m, spread 0.26 m.
                    float arm = abs(abs(q.y) + q.x * 1.0);
                    float inside = step(-.42, q.x) * step(q.x, .0) ;
                    float dC = arm * .707;
                    e = max(e, groove(dC, .11) * inside); el = max(el, lip(dC, .11) * inside);
                }

                // Reveal timeline: per-point ramp behind the ripple front, hold, slow fade.
                float dist = length(p - _Origin.xy);
                float since = t - .15 - dist / _Speed;
                float rin = smoothstep(0, .6, since);
                float rout = 1 - smoothstep(_FadeStart, _FadeStart + _FadeTime, t);
                // Soft border so the panel never reads as a rectangle.
                float edge = smoothstep(0, .45, p.x) * smoothstep(0, .45, _Size.x - p.x) * smoothstep(0, .35, p.y) * smoothstep(0, .45, _Size.y - p.y);
                float a = rin * rout * edge;
                // Ripple front: a faint lighter band (amplitude 0.05 over neutral), never a flash.
                float front = exp(-since * since / .02) * rout * edge;

                float c = .5;
                // Joints read as dark cuts; the engraving reads as freshly exposed pale stone with a dark shadow rim, so it
                // carries against the dark face from the survey stone (6-7 m away).
                // B5b-3: a little more contrast (joints .2 -> .26, rim .16 -> .22, pale cut .3 -> .36).
                c -= (g * .32 + el * .30) * a;   // B6: joints .26 -> .32, rim .22 -> .30
                c += (l * .06) * a;
                c += e * .44 * a;                 // B6: pale cut .36 -> .44
                c += front * .05;
                return half4(c, c, c, 1);
            }
            ENDHLSL
        }
    }
}
