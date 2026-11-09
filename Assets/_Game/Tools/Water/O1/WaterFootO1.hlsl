// O1 2026-11-09: waterfall-foot blend shared by SplineWaterfall_O1 / SplineRiver_O1 (copies of the user's shaders).
// Only acts near the waterfall foot (the "cap line" where the hub river RiverSurface starts); upstream the fall looks as before.
//   s = metres from the cap line, positive = upstream (same convention as ValleyRiverV3.CapSide).
// Needs these in the shader's UnityPerMaterial CBUFFER:
//   float4 _FootLine;   // xy = cap point A (x,z), zw = cap point B (x,z)
//   float  _PoolLevel;  // river surface level at the foot (m); the tail never draws below it
//   float4 _FootZone;   // x = s where the foot zone is full, y = s where it ends (upstream), z/w = unused (were a depth soft edge, removed: see README trap)
//   float4 _TailFade;   // x = s where the tail starts fading, y = s where it is gone (river shows), z = tint amount, w = flatten normals amount
//   float4 _FoamLine;   // x = s of the plunge line, y = width upstream, z = width downstream, w = max foam alpha
//   float4 _FoamNoise;  // x = noise scale (1/m), y = drift speed (m/s, downstream), z = line wobble (m), w = unused
//   float4 _PoolTint;   // rgb = river pool colour (Hub_PondWater _PoolColor)
//   float4 _FootFoamColor;
#ifndef WATER_FOOT_O1_INCLUDED
#define WATER_FOOT_O1_INCLUDED


float O1_Side(float3 p)
{
    float2 A = _FootLine.xy, d = _FootLine.zw - _FootLine.xy;
    return ((p.z - A.y) * d.x - (p.x - A.x) * d.y) / max(length(d), 1e-3);
}

float2 O1_Downstream()   // unit vector in xz pointing away from the fall
{
    float2 d = _FootLine.zw - _FootLine.xy;
    return normalize(float2(d.y, -d.x));
}

float O1_Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float O1_Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(O1_Hash(i), O1_Hash(i + float2(1, 0)), f.x), lerp(O1_Hash(i + float2(0, 1)), O1_Hash(i + float2(1, 1)), f.x), f.y);
}

// 1 inside the foot zone, 0 upstream of it
float O1_FootWeight(float s) { return 1.0 - smoothstep(_FootZone.x, _FootZone.y, s); }

// Vertex: lift top-surface vertices of the tail up to the pool level (the spline tail dips ~0.8 m below the river).
float3 O1_LiftTail(float3 posWS, float4 vcolor)
{
    float s = O1_Side(posWS);
    float w = O1_FootWeight(s) * step(0.9, vcolor.a);   // a = 1 on the surface, 0.3 on the side walls
    posWS.y = lerp(posWS.y, max(posWS.y, _PoolLevel - 0.03), w);
    return posWS;
}

// s with a slow, static wobble along the cap line so no fade or foam line is straight
float O1_WobbledSide(float3 posWS)
{
    float2 down = O1_Downstream();
    float2 across = float2(-down.y, down.x);
    float along = dot(posWS.xz, across);
    float wob = (O1_Noise(float2(along * 0.11, 3.7)) - 0.5) * 2.0 + (O1_Noise(float2(along * 0.31, 9.1)) - 0.5) * 0.6;
    return O1_Side(posWS) + wob * _FoamNoise.z;
}

struct O1Out
{
    float tint;      // 0..1 how much to tint toward the pool colour
    float flatten;   // 0..1 how much to flatten the normal
    float waterMul;  // multiplier on the water alpha
    float foam;      // foam alpha (soft, wide band at the plunge)
    float edge;      // depth soft-edge factor (applies to foam too)
};

O1Out O1_Evaluate(float3 posWS, float4 screenPos, float clipZ)
{
    O1Out o;
    float s = O1_Side(posWS);
    float w = O1_FootWeight(s);
    float sw = O1_WobbledSide(posWS);

    // downstream of the plunge the tail becomes river-coloured and calm, then fades out over the river
    float below = smoothstep(_FoamLine.x + 1.5, _FoamLine.x - 2.0, sw);
    o.tint = below * _TailFade.z * w;
    o.flatten = below * _TailFade.w * w;
    o.waterMul = lerp(1.0, smoothstep(_TailFade.y, _TailFade.x, sw), w);

    // No scene-depth soft edge on purpose: sampling _CameraDepthTexture in this transparent pass turned the whole fall and river
    // black once post-processing (Bloom/Tonemapping) was on (O1 trap, see README). The bank contour is handled by the mesh
    // (spline widths) and the side walls are buried, so the edge stays geometric; edge = 1.
    o.edge = 1.0;

    // plunge foam band: sharper upstream edge, long soft tail downstream, slow downstream drift (no time-varying amplitude -> no flicker)
    float d = sw - _FoamLine.x;
    float wd = d > 0 ? _FoamLine.y : _FoamLine.z;
    float prof = exp(-(d * d) / max(wd * wd, 1e-3));
    float2 down = O1_Downstream();
    float2 np = posWS.xz * _FoamNoise.x - down * (_Time.y * _FoamNoise.y * _FoamNoise.x);
    float2 np2 = posWS.xz * (_FoamNoise.x * 2.3) - down * (_Time.y * _FoamNoise.y * 0.6 * _FoamNoise.x * 2.3) + 7.7;
    float n = O1_Noise(np) * 0.6 + O1_Noise(np2) * 0.4;
    float f = smoothstep(0.22, 0.8, prof * (0.2 + 1.15 * n));
    o.foam = f * _FoamLine.w * w;
    return o;
}

#endif
