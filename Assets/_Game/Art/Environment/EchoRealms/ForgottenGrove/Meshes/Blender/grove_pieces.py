"""B5b-1f piece definitions (imported by the per-piece scripts RimRock_*.py, InletPillar_*.py, OverlookParapet.py)."""
import math, os
from mathutils import Vector, noise
import grove_rock_lib as G


def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def jitter(seed, amp):
    off = Vector((seed * 1.7, seed * 0.3, 5.0))
    return lambda a: amp * noise.noise(Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, 0)) + off)


RIM = dict(W=2.4, L=7.5, Hh=9.0)


def rim_crown(variant, seed):
    j = jitter(seed, 0.07)
    if variant == "A":   # slanted buttress: high at one end, stepping down the length
        return lambda a, al: 1.0 - 0.40 * ss(-0.45, 0.5, al) + j(a) - 0.04
    if variant == "B":   # twin lobes with a rounded saddle
        return lambda a, al: 0.70 + 0.27 * (0.5 + 0.5 * math.cos(4 * math.pi * (al - 0.25))) ** 0.8 + j(a)
    if variant == "C":   # low broken ledge in three rounded steps
        return lambda a, al: 0.56 + 0.17 * ss(-0.32, -0.16, -al) + 0.24 * ss(0.06, 0.22, -al) + j(a)
    if variant == "D":   # rounded knob leaning off-centre
        return lambda a, al: 0.80 + 0.17 * math.cos(math.pi * (al + 0.12) * 1.6) + j(a)
    raise ValueError(variant)


def build_rim(variant, seed, out):
    G.reset()
    W, L, Hh = RIM["W"], RIM["L"], RIM["Hh"]
    ob = G.ring_rock("RimRock_" + variant, W, L, Hh, rim_crown(variant, seed), seed, segs=40, rings=30,
                     under=0.72, bulge=0.93, shoulder=0.70, ledge=0.03, lobes=0.16)
    ob = G.scree(ob, W, L, Hh, seed, count=10, rmin=0.25, rmax=0.55)
    G.erode(ob, seed, voronoi_scale=1.1, voronoi_strength=0.22, cloud_scale=2.6, cloud_strength=0.32, subdiv=1)
    G.decimate(ob, 1100)
    tris, outward = G.finish_and_export(ob, out, W, L, Hh)
    G.preview(ob, out.replace(".fbx", "_preview.png"))
    return tris


PILLAR = dict(W=1.8, L=5.0, Hh=9.0)


def build_pillar(variant, seed, out):
    G.reset()
    W, L, Hh = PILLAR["W"], PILLAR["L"], PILLAR["Hh"]
    j = jitter(seed, 0.05)
    if variant == "1":
        crown = lambda a, al: 0.93 - 0.20 * ss(-0.3, 0.5, al) + j(a)
    else:
        crown = lambda a, al: 0.86 + 0.10 * math.cos(math.pi * (al - 0.2) * 1.4) + j(a)
    # B5b-1f review: an undercut base read as a stalactite from the inlet path (the column narrowed toward the
    # ground). Pillars instead FLARE monotonically into the ground: talus apron, concave root flare up to ~35%,
    # then a slowly tapering body and a rounded shoulder (never wider above than below).
    def profile(t):
        if t < 0.02:
            return 1.0
        if t < G.FOOT:
            return 1.0 - 0.08 * (t - 0.02) / (G.FOOT - 0.02)
        if t < 0.36:
            u = (t - G.FOOT) / (0.36 - G.FOOT)
            return 0.92 - 0.22 * math.sin(u * math.pi / 2)          # concave flare 0.92 -> 0.70
        if t < 0.80:
            return 0.70 - 0.06 * (t - 0.36) / 0.44 + 0.02 * math.sin(t * 31 + seed)   # body with faint strata
        u = (t - 0.80) / 0.20
        return 0.64 * (0.55 + 0.45 * math.sqrt(max(0.0, 1.0 - u * u)))
    ob = G.ring_rock("InletPillar_" + variant, W, L, Hh, crown, seed, segs=56, rings=48, profile=profile, lobes=0.07,
                     ledge=0.0)
    ob = G.scree(ob, W, L, Hh, seed, count=12, rmin=0.14, rmax=0.30)
    G.erode(ob, seed, voronoi_scale=0.7, voronoi_strength=0.16, cloud_scale=1.8, cloud_strength=0.22, subdiv=1)
    G.decimate(ob, 2600)
    tris, outward = G.finish_and_export(ob, out, W, L, Hh)
    G.preview(ob, out.replace(".fbx", "_preview.png"))
    return tris


PARAPET = dict(W=0.5, L=5.6, Hh=1.76)


def build_parapet(seed, out):
    G.reset()
    W, L, Hh = PARAPET["W"], PARAPET["L"], PARAPET["Hh"]
    j = jitter(seed, 0.012)
    def crown(a, al):
        # weathered top: worn by a few cm overall, two broken bites on the edges, chipped ends (never more than ~0.12 m
        # inside the walking span, so the box collider stays honest)
        bite = 0.07 * math.exp(-((al + 0.18) / 0.05) ** 2) + 0.06 * math.exp(-((al - 0.27) / 0.04) ** 2)
        ends = 0.20 * ss(0.40, 0.5, abs(al))
        return 1.0 - 0.015 - bite - ends + j(a)
    def profile(t):
        if t > 0.93:  # rounded worn coping edge
            u = (t - 0.93) / 0.07
            return 0.98 * math.sqrt(max(0.0, 1 - u * u)) * 0.6 + 0.4 * 0.98
        return 0.985 - 0.035 * (1 if (t * Hh / 0.38) % 1.0 < 0.12 else 0)   # course joints every 0.38 m
    ob = G.ring_rock("OverlookParapet", W, L, Hh, crown, seed, segs=64, rings=36, profile=profile, e=0.22, lobes=0.02,
                     ledge=0.0)
    G.erode(ob, seed, voronoi_scale=0.35, voronoi_strength=0.035, cloud_scale=0.8, cloud_strength=0.03, subdiv=1)
    G.decimate(ob, 1400)
    tris, outward = G.finish_and_export(ob, out, W, L, Hh)
    G.preview(ob, out.replace(".fbx", "_preview.png"))
    return tris
