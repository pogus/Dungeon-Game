# B8a Eternal Autumn art: autumn tree family, rocks, leaf drifts, brazier base + flame, gate arch, ruin pieces, stele.
# Headless:  blender -b --python autumn_art.py      (or live: AUTUMN_OUT = r"<this folder>"; exec(open(r"<this file>").read()))
# Builds in its own scene "AutumnArtB8a" (never the user's scene), exports one FBX per asset next to this file.
#
# Baked low sun: every face gets UV (u, v) into the 16-row gradient atlas AutumnAtlas.png made by EternalAutumnBuilder:
#   v = row centre (colour family), u = sun exposure (0 = deep shadow side, 1 = fully sunlit). Flat per-face => faceted toon look.
# The sun direction is fixed in ROOM space, so Unity places these assets with yaw 0 only.
# Unity sun (towards the sun) = (-0.85, 0.30, -0.25) (low, west-south-west). Measured in Unity (v01): this export maps
# Blender (x,y,z) -> Unity (x, z, y) for normals, so in Blender the sun is (-0.85, -0.25, 0.30). (v01 used the textbook
# (-x, z, -y) mapping and came out mirrored: lit faces pointed away from the sun.)
import bpy, bmesh, math, os, random
from mathutils import Vector, noise

OUT = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() and __file__ else None
OUT = globals().get("AUTUMN_OUT", OUT)
SCENE = "AutumnArtB8a"
SUN = Vector((-0.85, -0.25, 0.30)).normalized()
ROWS = 16
# rows (must match EternalAutumnBuilder.AtlasRows)
COPPER, CRIMSON, GOLD, AMBER, BARK, STONE, MOSS, BRONZE, FLAME, LITTER, DARKSTONE = 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10
GRASS, REED, IVY, BROWNLEAF, CARVING = 11, 12, 13, 14, 15          # B8a2
LEAFROWS = [CRIMSON, AMBER, GOLD, COPPER, BROWNLEAF, BROWNLEAF, CRIMSON, AMBER]

def scene():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    for o in list(sc.collection.all_objects):
        bpy.data.objects.remove(o, do_unlink=True)
    return sc

def material():
    m = bpy.data.materials.get("AutumnAtlas") or bpy.data.materials.new("AutumnAtlas")
    return m

def shade_u(n, z, z0, z1, extra=0.0):
    lit = max(0.0, n.dot(SUN))
    amb = 0.5 + 0.5 * n.z
    ao = 0.0 if z1 <= z0 else min(1.0, max(0.0, (z - z0) / (z1 - z0)))
    return min(0.98, max(0.02, 0.06 + 0.58 * lit + 0.16 * amb + 0.16 * ao + extra))

def finish(sc, name, bm, rowfn, z0=None, z1=None, extrafn=None):
    """rowfn(face) -> row, extrafn(face) -> u offset. u from the face normal (flat, per face)."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    zs = [v.co.z for v in bm.verts]
    z0 = min(zs) if z0 is None else z0
    z1 = max(zs) if z1 is None else z1
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        c = f.calc_center_median()
        u = shade_u(f.normal, c.z, z0, z1, extrafn(f) if extrafn else 0.0)
        v = (rowfn(f) + 0.5) / ROWS
        for l in f.loops:
            l[uv].uv = (u, v)
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    me.materials.append(material())
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o

def blob(bm, centre, radius, rng, subdiv=2, squash=1.0, amp=0.16, seed=0.0, tag=None, store=None):
    r = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    verts = r["verts"]
    for v in verts:
        d = v.co.normalized()
        n = noise.noise(d * 1.7 + Vector((seed, seed * .7, seed * 1.3)))
        v.co = Vector((d.x * radius, d.y * radius, d.z * radius * squash)) * (1 + amp * n) + centre
    if store is not None:
        faces = {f for v in verts for f in v.link_faces}
        for f in faces: store[f.index if False else id(f)] = tag
    return verts

def tube(bm, pts, radii, sides=7):
    """Tapered tube along pts (closed at the top)."""
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = d.orthogonal().normalized(); up = d.cross(side)
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            ring.append(bm.verts.new(p + (side * math.cos(a) + up * math.sin(a)) * radii[i]))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[-1])))
    bm.faces.new(rings[0])

# ---------------------------------------------------------------- trees
def tree(sc, name, seed, height, crown_r, rows, lean=0.0, clumps=11, trunk_r=0.3):
    rng = random.Random(seed)
    bm = bmesh.new()
    tag = {}
    # trunk: gentle S curve, root flare buried 0.4 m
    top = height * 0.58
    pts = [Vector((0, 0, -0.4))]
    for k in range(1, 7):
        t = k / 6
        pts.append(Vector((lean * t * t * height * .12 + .25 * math.sin(t * 2.6 + seed), .2 * math.cos(t * 2.1 + seed), t * top)))
    radii = [trunk_r * (1.5 if i == 0 else 1.25 if i == 1 else 1 - .55 * (i / 6)) for i in range(len(pts))]
    tube(bm, pts, radii)
    trunk_faces = set(bm.faces)
    centre = Vector((pts[-1].x, pts[-1].y, height * 0.70))
    # branches into the crown
    for b in range(3):
        a = rng.uniform(0, 2 * math.pi) + b * 2.1
        s = pts[3] + Vector((0, 0, rng.uniform(-.3, .6)))
        e = centre + Vector((math.cos(a) * crown_r * .55, math.sin(a) * crown_r * .55, rng.uniform(-.6, .8)))
        mid = (s + e) * .5 + Vector((0, 0, .5))
        tube(bm, [s, mid, e], [trunk_r * .45, trunk_r * .32, trunk_r * .2], 5)
    trunk_faces = set(f for f in bm.faces)
    # crown: clumps on an ellipsoid shell + core
    clump_info = {}
    for c in range(clumps):
        if c == 0:
            p = centre.copy(); r = crown_r * .75
        else:
            th = rng.uniform(0, 2 * math.pi); ph = rng.uniform(-.35, 1.0)
            p = centre + Vector((math.cos(th) * math.cos(ph) * crown_r * .72, math.sin(th) * math.cos(ph) * crown_r * .72, math.sin(ph) * crown_r * .55))
            r = crown_r * rng.uniform(.38, .55)
        row = rng.choice(rows)
        before = set(bm.faces)
        blob(bm, p, r, rng, 2, .82, .2, seed * 3.1 + c)
        new = set(bm.faces) - before
        # clumps on the far side from the sun sit in the crown's own shadow
        self_sh = -0.16 * max(0.0, -(p - centre).normalized().dot(SUN)) if c else -0.1
        for f in new: clump_info[f] = (row, self_sh)
    z1 = centre.z + crown_r * .9
    z0 = centre.z - crown_r * .9
    return finish(sc, name, bm, lambda f: clump_info[f][0] if f in clump_info else BARK, z0, z1,
                  lambda f: clump_info[f][1] if f in clump_info else -0.05)

# ---------------------------------------------------------------- rocks, drifts
def rock(sc, name, seed, sx, sy, sz, litter=True):
    rng = random.Random(seed)
    bm = bmesh.new()
    r = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    for v in r["verts"]:
        d = v.co.normalized()
        n = noise.noise(d * 1.3 + Vector((seed, 0, 0)))
        k = 1 - .18 * abs(n) - .08 * abs(noise.noise(d * 3.1 + Vector((0, seed, 0))))   # inward only
        p = Vector((d.x * sx, d.y * sy, d.z * sz)) * k
        if p.z < 0: p.z *= .35            # no undercut: flat, wide foot
        p.z -= sz * .22                    # sink the foot
        v.co = p
    def row(f):
        c = f.calc_center_median()
        if litter and f.normal.z > .72 and noise.noise(c * .9 + Vector((seed, 1, 2))) > -.1: return LITTER
        if f.normal.z > .5 and noise.noise(c * .7) > .25: return MOSS
        return STONE
    return finish(sc, name, bm, row)

def drift(sc, name, seed, rx, ry, h):
    rng = random.Random(seed)
    bm = bmesh.new()
    r = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    for v in r["verts"]:
        d = v.co.normalized()
        n = noise.noise(d * 2.0 + Vector((seed, 2, 0)))
        p = Vector((d.x * rx * (1 + .18 * n), d.y * ry * (1 + .18 * n), max(d.z, -.2) * h))
        p.z -= .12
        v.co = p
    rows = [COPPER, CRIMSON, GOLD, AMBER, LITTER, LITTER]
    return finish(sc, name, bm, lambda f: rng.choice(rows))

# ---------------------------------------------------------------- stone pieces
def stack(bm, rng, x, y, z0, z1, w, d, step=.6, jitter=.06):
    z = z0
    while z < z1 - .05:
        h = min(z1 - z, rng.uniform(step * .8, step * 1.25))
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector((v.co.x * (w + rng.uniform(-jitter, jitter) * 2), v.co.y * (d + rng.uniform(-jitter, jitter) * 2), v.co.z * h))
            v.co += Vector((x + rng.uniform(-jitter, jitter), y + rng.uniform(-jitter, jitter), z + h / 2))
        z += h

def gate_arch(sc, name, seed):
    """Rough dressed-stone arch: inner clear 4.6 m wide, 5.0 m high, 1.8 m deep. Opening along Blender Y (Unity Z)."""
    rng = random.Random(seed)
    bm = bmesh.new()
    for sx in (-1, 1):
        stack(bm, rng, sx * 3.0, 0, -.4, 5.0, 1.4, 1.8, .7, .08)
    stack(bm, rng, 0, 0, 5.0, 6.2, 7.6, 1.9, 1.2, .05)
    stack(bm, rng, rng.uniform(-.6, .6), 0, 6.2, 6.9, 3.2, 1.6, .7, .05)
    return finish(sc, name, bm, lambda f: MOSS if f.normal.z > .8 else STONE)

def column(sc, name, seed, height):
    rng = random.Random(seed)
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]: v.co = Vector((v.co.x * 1.2, v.co.y * 1.2, v.co.z * .4 + .0))
    z = .2
    while z < height:
        h = rng.uniform(.55, .8)
        rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=.42, radius2=.4, depth=h)
        for v in rr["verts"]: v.co += Vector((rng.uniform(-.03, .03), rng.uniform(-.03, .03), z + h / 2))
        z += h + .01
    return finish(sc, name, bm, lambda f: MOSS if f.normal.z > .8 and rng.random() < .5 else STONE)

def lintel(sc, name, seed):
    rng = random.Random(seed)
    bm = bmesh.new()
    stack(bm, rng, 0, 0, -.25, .45, 3.0, .7, .7, .05)
    return finish(sc, name, bm, lambda f: LITTER if f.normal.z > .8 else STONE)

def stele(sc, name):
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        x, y, z = v.co
        v.co = Vector((x * 1.5, y * .34, (z + .5) * 2.5 - .3))
        if v.co.z > 2 and v.co.x > 0: v.co.z -= .25    # chipped top corner
    r2 = bmesh.ops.create_cube(bm, size=1.0)
    for v in r2["verts"]: v.co = Vector((v.co.x * 2.0, v.co.y * .8, v.co.z * .35 - .15))
    return finish(sc, name, bm, lambda f: STONE)

# ---------------------------------------------------------------- brazier
def brazier_base(sc, name):
    bm = bmesh.new()
    rows = {}
    def cone(r1, r2, z0, z1, segs, row):
        before = set(bm.faces)
        rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r1, radius2=r2, depth=z1 - z0)
        for v in rr["verts"]: v.co.z += (z0 + z1) / 2
        for f in set(bm.faces) - before: rows[f] = row
    cone(.85, .8, -.3, .25, 8, STONE)
    cone(.6, .5, .25, .95, 8, STONE)
    cone(.66, .66, .95, 1.08, 8, STONE)
    cone(.35, .62, 1.08, 1.42, 10, BRONZE)    # bowl
    return finish(sc, name, bm, lambda f: rows[f])

def brazier_flame(sc, name, seed):
    rng = random.Random(seed)
    bm = bmesh.new()
    for k in range(5):
        a = k * 2 * math.pi / 5
        r = .0 if k == 0 else .17
        h = .85 if k == 0 else rng.uniform(.45, .65)
        rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=.16 if k == 0 else .1, radius2=0.0, depth=h)
        for v in rr["verts"]: v.co += Vector((math.cos(a) * r, math.sin(a) * r, h / 2))
    def ex(f): return 0.6   # always bright
    return finish(sc, name, bm, lambda f: FLAME, extrafn=ex)

# ================================================================ B8a2 art pass
# Unity-local helper. MEASURED (B8a2, Ruin_Facade/Ruin_Rubble bounds after import): this export + import maps Blender
# (x, y, z) to Unity (x, z, y) for POSITIONS too (same as the normals), so a Unity-local point (ux, uy, uz) is modelled
# at Blender (ux, uz, uy). (The textbook (-x, z, -y) put the ruin returns in front of the face.)
from mathutils import Matrix
import json

def U(x, y, z): return Vector((x, z, y))

class Rows:
    """face -> atlas row (int or callable(face))"""
    def __init__(s, bm): s.bm = bm; s.map = {}
    def snap(s): return set(s.bm.faces)
    def mark(s, before, row):
        for f in set(s.bm.faces) - before: s.map[f] = row
    def __call__(s, f):
        r = s.map.get(f, STONE)
        return r(f) if callable(r) else r

def finish_smooth(sc, name, bm, rowfn, extrafn=None):
    """Like finish(), but u per loop from the smooth vertex normal (soft mounds), smooth shading."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    uv = bm.loops.layers.uv.verify()
    zs = [v.co.z for v in bm.verts]; z0, z1 = min(zs), max(zs)
    for f in bm.faces:
        v = (rowfn(f) + 0.5) / ROWS
        ex = extrafn(f) if extrafn else 0.0
        for l in f.loops:
            l[uv].uv = (shade_u(l.vert.normal, l.vert.co.z, z0, z1, ex), v)
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    me.materials.append(material())
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o

def block(bm, c, size, rng, jit=.03, bevel=.035, rot=0.0, tilt=(0.0, 0.0)):
    """Chamfered box (Blender axes), jittered corners, rotated, centred at c. Returns its faces."""
    before = set(bm.faces)
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    for v in vs:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector((rng.uniform(-jit, jit), rng.uniform(-jit, jit), rng.uniform(-jit, jit)))
    if bevel > 0:
        edges = list({e for v in vs for e in v.link_edges})
        try:
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=1, profile=.5, affect='EDGES', clamp_overlap=True)
        except TypeError:
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, profile=.5, affect='EDGES')
    M = Matrix.Rotation(rot, 3, 'Z') @ Matrix.Rotation(tilt[0], 3, 'X') @ Matrix.Rotation(tilt[1], 3, 'Y')
    new = set(bm.faces) - before
    for v in {v for f in new for v in f.verts}: v.co = M @ v.co + c
    return new

def leaf(bm, p, ang, length, n=Vector((0, 0, 1)), width=.48, fold=.18, both=False):
    """Diamond leaf card folded along its midrib, lying in the plane normal to n. Returns its faces."""
    n = n.normalized()
    ref = Vector((math.cos(ang), math.sin(ang), 0))
    f = ref - n * ref.dot(n)
    if f.length < 1e-4: f = n.orthogonal()
    f.normalize(); s = n.cross(f)
    L, W = length, length * width
    base = bm.verts.new(p - f * L * .5)
    tip = bm.verts.new(p + f * L * .5 + n * L * .04)
    rt = bm.verts.new(p + f * L * .02 + s * W * .5 - n * W * fold)
    lt = bm.verts.new(p + f * L * .02 - s * W * .5 - n * W * fold)
    faces = []
    for a, b, c in ((base, rt, tip), (base, tip, lt)):
        nn = (b.co - a.co).cross(c.co - a.co)
        tri = (a, b, c) if nn.dot(n) > 0 else (a, c, b)
        faces.append(bm.faces.new(tri))
        if both: faces.append(bm.faces.new(tuple(bm.verts.new(x.co.copy()) for x in reversed(tri))))
    return faces

def blade(bm, base, h, w, lean, ang, both=True):
    """Grass/reed blade: quad + tip, bending along lean direction. Double-sided."""
    d = Vector((math.cos(ang), math.sin(ang), 0))
    s = Vector((-d.y, d.x, 0)) * w * .5
    m = base + d * lean * .35 + Vector((0, 0, h * .55))
    t = base + d * lean + Vector((0, 0, h))
    v = [bm.verts.new(base - s), bm.verts.new(base + s), bm.verts.new(m + s * .6), bm.verts.new(m - s * .6), bm.verts.new(t)]
    faces = [bm.faces.new((v[0], v[1], v[2], v[3])), bm.faces.new((v[3], v[2], v[4]))]
    if both:   # back side needs its own vertices (bmesh refuses a second face on the same verts)
        w2 = [bm.verts.new(x.co + Vector((0, 0, 0))) for x in v]
        faces += [bm.faces.new((w2[3], w2[2], w2[1], w2[0])), bm.faces.new((w2[4], w2[2], w2[3]))]
    return faces

def rough_rock(bm, c, sx, sy, sz, seed, sub=1, sink=.3):
    before = set(bm.faces)
    r = bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in r["verts"]:
        d = v.co.normalized()
        k = 1 - .2 * abs(noise.noise(d * 1.4 + Vector((seed, 0, 0))))
        p = Vector((d.x * sx, d.y * sy, d.z * sz)) * k
        if p.z < 0: p.z *= .4
        p.z -= sz * sink
        v.co = p + c
    return set(bm.faces) - before

def rough_slab(bm, c, size, seed, cuts=3, amp=.09, rot=0.0, tilt=(0.0, 0.0)):
    """Weathered block: subdivided box, corners rounded and faces dented INWARD by low-frequency noise."""
    before = set(bm.faces)
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    edges = list({e for v in vs for e in v.link_edges})
    res = bmesh.ops.subdivide_edges(bm, edges=edges, cuts=cuts, use_grid_fill=True)
    new = set(bm.faces) - before
    verts = {v for f in new for v in f.verts}
    hs = Vector(size) * .5
    M = Matrix.Rotation(rot, 3, 'Z') @ Matrix.Rotation(tilt[0], 3, 'X') @ Matrix.Rotation(tilt[1], 3, 'Y')
    for v in verts:
        q = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        # round the corners: pull toward the centre where two or three coordinates sit at the extremes
        ext = sum(1 for i in range(3) if abs(v.co[i]) > .49)
        q *= 1 - .05 * max(0, ext - 1)
        n1 = noise.noise(q * .9 + Vector((seed, seed * .3, 0)))
        n2 = noise.noise(q * 2.3 + Vector((0, seed, seed)))
        k = 1 - amp * abs(n1) - amp * .45 * abs(n2)
        v.co = M @ Vector((q.x * k, q.y * k, q.z * (1 - (1 - k) * .6))) + c
    return new

# ---------------------------------------------------------------- gate: weathered tapered monoliths + broken lintel
def gate_arch2(sc, name, seed):
    """Ruin arch: inner clear >= 4.6 m wide (|x| >= 2.3) and >= 5.2 m high; 1.9 m deep. Opening along Blender Y (Unity Z)."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm); shade_extra = {}
    for sx in (-1, 1):
        # plinth (ground contact, wide foot)
        b = rows.snap(); rough_slab(bm, Vector((sx * 3.3, 0, -.08)), (1.85, 2.3, .8), seed + sx, 2, .07); rows.mark(b, lambda f: MOSS if f.normal.z > .7 else STONE)
        # tapered rough shaft from rings
        b = rows.snap()
        K, S = 12, 10
        rings = []
        for k in range(K):
            t = k / (K - 1)
            z = .3 + t * 4.75
            cx = sx * (3.3 - .16 * t * t)
            hx, hy = .93 - .38 * t, 1.02 - .36 * t
            ring = []
            for j in range(S):
                a = 2 * math.pi * j / S
                d = Vector((math.cos(a), math.sin(a), 0))
                nz = noise.noise(Vector((d.x * 1.3 + sx * 5, d.y * 1.3, z * .45 + seed)))
                k2 = 1 - .2 * abs(nz) - .08 * abs(noise.noise(Vector((d.x * 3, d.y * 3, z * 1.3 + seed))))
                band = .95 if (1.55 < z < 1.75 or 3.55 < z < 3.75) else 1.0      # carved grooves (the outline draws them)
                ring.append(bm.verts.new(Vector((cx + d.x * hx * k2 * band, d.y * hy * k2 * band, z))))
            rings.append(ring)
        for k in range(K - 1):
            for j in range(S):
                bm.faces.new((rings[k][j], rings[k][(j + 1) % S], rings[k + 1][(j + 1) % S], rings[k + 1][j]))
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
        def shaft_row(f):
            c = f.calc_center_median()
            if f.normal.z > .25 or (c.z > 3.9 and noise.noise(c * 1.7) > .05) or (c.z < 1.2 and noise.noise(c * 2.1) > .35): return MOSS
            return STONE
        rows.mark(b, shaft_row)
        for f in set(bm.faces) - b:   # weathering as a smooth value change on ONE row (v12 row blotches read as a checkerboard)
            c = f.calc_center_median()
            shade_extra[f] = -.1 - .16 * (noise.noise(c * .55 + Vector((seed, 2, 0))) + .5) - .12 * max(0.0, 1 - c.z / 2.2)
        # carved leaf reliefs on both faces between the grooves (pale stone on a dark groove field)
        for side in (-1, 1):
            b = rows.snap()
            yb = side * (1.02 - .36 * .5) * .86
            leaf(bm, Vector((sx * 3.24, yb + side * .07, 2.65)), math.pi / 2, .85, Vector((0, side, 0)), .5, .1)
            rows.mark(b, STONE)
        # capital
        b = rows.snap(); rough_slab(bm, Vector((sx * 3.15, 0, 5.18)), (1.5, 1.65, .42), seed + 3 * sx, 2, .08, rng.uniform(-.06, .06)); rows.mark(b, lambda f: MOSS if f.normal.z > .6 else STONE)
    # lintel: two pieces with a crack, slight sag at the break
    b = rows.snap()
    rough_slab(bm, Vector((-1.85, 0, 5.86)), (4.5, 1.55, .95), seed + 7, 4, .1, .0, (0.0, -.025))
    rough_slab(bm, Vector((2.25, 0, 5.86)), (3.7, 1.5, .9), seed + 8, 4, .1, .02, (0.0, .03))
    rows.mark(b, lambda f: MOSS if f.normal.z > .5 or (f.normal.z > .1 and noise.noise(f.calc_center_median() * 2) > .2) else STONE)
    # moss cushions on the lintel top
    for k in range(7):
        b = rows.snap()
        rough_rock(bm, Vector((rng.uniform(-3.6, 3.6), rng.uniform(-.5, .5), 6.27)), rng.uniform(.4, .8), rng.uniform(.35, .6), .16, seed + k, 1, .2)
        rows.mark(b, MOSS)
    # ivy: strands down the outer pillar faces and the lintel ends (never inside |x| < 2.45)
    for k in range(8):
        sx = -1 if k % 2 else 1
        side = -1 if (k // 2) % 2 else 1
        x0 = sx * rng.uniform(2.95, 3.8)
        L = rng.uniform(1.8, 4.2)
        z = 6.1
        while z > 6.1 - L:
            t = max(0.0, min(1.0, (z - .3) / 4.75))
            y = side * ((1.02 - .36 * t) * .97 + .05)
            if z > 5.3: y = side * .8
            x = x0 + .12 * math.sin(z * 2.1 + k)
            b = rows.snap()
            for dx in (-.11, .11):
                leaf(bm, Vector((x + dx + rng.uniform(-.04, .04), y + side * rng.uniform(0, .04), z + rng.uniform(-.05, .05))), -math.pi / 2 + rng.uniform(-.9, .9), rng.uniform(.3, .42), Vector((rng.uniform(-.3, .3), side, rng.uniform(-.1, .3))), .6, .12)
            rows.mark(b, rng.choice([CRIMSON, CRIMSON, COPPER, AMBER, IVY]))
            z -= rng.uniform(.16, .24)
    return finish(sc, name, bm, rows, extrafn=lambda f: shade_extra.get(f, -.06))

# ---------------------------------------------------------------- leaf drift: soft mound + leaf cards
def leaf_drift2(sc, name, seed, rx, ry, h, nleaves):
    rng = random.Random(seed)
    def edge(a): return 1 + .28 * noise.noise(Vector((math.cos(a) * 1.5 + seed, math.sin(a) * 1.5, 0))) + .08 * math.sin(3 * a + seed) + .05 * math.sin(5 * a + 2 * seed)
    def H(x, y):
        a = math.atan2(y / ry, x / rx); rho = math.hypot(x / rx, y / ry) / edge(a)
        if rho >= 1: return -.05
        lump = 1 + .3 * noise.noise(Vector((x * .9 + seed, y * .9, 0)))
        return -.05 + (h + .05) * (1 - rho * rho) ** .85 * lump
    bm = bmesh.new()
    RR, S = 7, 30
    centre = bm.verts.new(Vector((0, 0, H(0, 0))))
    rings = []
    for i in range(1, RR + 1):
        rho = i / RR
        ring = []
        for j in range(S):
            a = 2 * math.pi * j / S
            e = edge(a) * (rho if i < RR else 1.0)
            x, y = math.cos(a) * rx * e, math.sin(a) * ry * e
            ring.append(bm.verts.new(Vector((x, y, H(x * .999, y * .999) if i < RR else -.05))))
        rings.append(ring)
    for j in range(S): bm.faces.new((centre, rings[0][j], rings[0][(j + 1) % S]))
    for i in range(RR - 1):
        for j in range(S):
            bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][(j + 1) % S], rings[i][(j + 1) % S]))
    body = set(bm.faces)
    cards = []
    for k in range(nleaves):
        rho = math.sqrt(rng.random()) * 1.15
        a = rng.uniform(0, 2 * math.pi)
        x, y = math.cos(a) * rx * rho, math.sin(a) * ry * rho
        z = H(x, y)
        if z <= -.04: z = .006
        e = .05
        nrm = Vector((-(H(x + e, y) - H(x - e, y)) / (2 * e), -(H(x, y + e) - H(x, y - e)) / (2 * e), 1)).normalized()
        nrm = (nrm + Vector((rng.uniform(-.35, .35), rng.uniform(-.35, .35), 0))).normalized()
        fs = leaf(bm, Vector((x, y, z + .02)), rng.uniform(0, 6.28), rng.uniform(.2, .34), nrm, .5, .16)
        row = rng.choice(LEAFROWS)
        cards.append((fs, row))
    rowmap = {}
    for fs, r in cards:
        for f in fs: rowmap[f] = r
    # body: smooth; cards: flat per face
    return finish_smooth(sc, name, bm, lambda f: rowmap.get(f, BROWNLEAF), lambda f: 0.08 if f in rowmap else 0.04)

# ---------------------------------------------------------------- ground clusters
def litter_patch(sc, name, seed, r, n):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    blobs = [(Vector((rng.uniform(-r, r) * .6, rng.uniform(-r, r) * .6, 0)), rng.uniform(.4, .8) * r) for _ in range(3)]
    k = 0
    while k < n:
        p = Vector((rng.uniform(-r, r), rng.uniform(-r, r), 0))
        if not any((p - c).length < cr * rng.uniform(.6, 1.1) for c, cr in blobs): continue
        nrm = Vector((rng.uniform(-.3, .3), rng.uniform(-.3, .3), 1))
        b = rows.snap()
        leaf(bm, p + Vector((0, 0, rng.uniform(.012, .035))), rng.uniform(0, 6.28), rng.uniform(.15, .28), nrm, .5, .15)
        rows.mark(b, rng.choice(LEAFROWS)); k += 1
    for t in range(3):   # twigs
        a = rng.uniform(0, 6.28); c = Vector((rng.uniform(-r, r) * .5, rng.uniform(-r, r) * .5, .02))
        d = Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(.25, .45)
        b = rows.snap(); tube(bm, [c - d, c, c + d + Vector((0, 0, .02))], [.018, .015, .01], 4); rows.mark(b, BARK)
    return finish(sc, name, bm, rows)

def grass_tufts(sc, name, seed, r, ntufts):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for t in range(ntufts):
        c = Vector((rng.uniform(-r, r), rng.uniform(-r, r), -.03))
        for k in range(rng.randint(6, 9)):
            a = rng.uniform(0, 6.28)
            base = c + Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(0, .07)
            b = rows.snap()
            blade(bm, base, rng.uniform(.2, .38), rng.uniform(.07, .1), rng.uniform(.06, .16), a)
            rows.mark(b, GRASS if rng.random() < .8 else REED)
    return finish(sc, name, bm, rows)

def pebbles(sc, name, seed, r, n):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for k in range(n):
        s = rng.uniform(.08, .22)
        b = rows.snap()
        rough_rock(bm, Vector((rng.uniform(-r, r), rng.uniform(-r, r), 0)), s, s * rng.uniform(.7, 1), s * rng.uniform(.4, .6), seed + k, 1, .35)
        rows.mark(b, lambda f: MOSS if f.normal.z > .8 and rng.random() < .3 else STONE)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- pond bank (from Unity terrain samples)
def pond_bank(sc, name, samples, seed):
    rng = random.Random(seed)
    data = json.load(open(samples))
    lvl = data["level"]; offs = data["offsets"]
    rays = data["rays"]
    bm = bmesh.new(); rows = Rows(bm)
    def hgt(ray, off):
        hs = ray["h"]
        for i in range(len(offs) - 1):
            if offs[i] <= off <= offs[i + 1]:
                t = (off - offs[i]) / (offs[i + 1] - offs[i]); return hs[i] + (hs[i + 1] - hs[i]) * t - lvl
        return (hs[0] if off < offs[0] else hs[-1]) - lvl
    def pt(ray, off, z): a = ray["a"]; r = ray["r"] + off; return U(math.cos(a) * r, z, math.sin(a) * r)
    def exitzone(a): return 2.75 < a < 3.55            # west shore walk-outs (6.9,-3)/(6.9,-4.1): keep clear
    n = len(rays)
    # stones: clustered by a slow noise along the shore
    for i, ray in enumerate(rays):
        a = ray["a"]
        dens = noise.noise(Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, seed)))
        if exitzone(a) or dens < -.25: continue
        for k in range(1 if dens < .25 else 2):
            off = rng.uniform(-.3, .5); s = rng.uniform(.16, .42) * (1.25 if dens > .3 else 1)
            z = hgt(ray, off)
            b = rows.snap()
            rough_rock(bm, pt(ray, off, z), s, s * rng.uniform(.7, 1), s * rng.uniform(.45, .7), seed + i * 3 + k, 1, .4)
            rows.mark(b, lambda f: DARKSTONE if f.calc_center_median().z < .05 else (MOSS if f.normal.z > .75 and rng.random() < .4 else STONE))
    # reeds: far (east) shore and the north bay
    for (a0, a1, clumps) in ((-0.55, 0.35, 5), (1.45, 2.05, 3), (4.5, 4.9, 2)):
        for c in range(clumps):
            a = a0 + (a1 - a0) * (c + rng.uniform(.2, .8)) / clumps
            i = int(round((a % (2 * math.pi)) / (2 * math.pi) * n)) % n
            ray = rays[i]
            for k in range(rng.randint(7, 11)):
                off = rng.uniform(-.7, .15)
                z = min(hgt(ray, off), 0.0) - .04
                base = pt(ray, off, z) + Vector((rng.uniform(-.25, .25), rng.uniform(-.25, .25), 0))
                hgt_b = rng.uniform(.6, 1.05)   # v14: wide blades (thin ones drew as black outline scribbles at 10 m)
                b = rows.snap(); blade(bm, base, hgt_b, rng.uniform(.09, .13), rng.uniform(.05, .16), rng.uniform(0, 6.28)); rows.mark(b, REED)
                if rng.random() < .22:
                    b = rows.snap()
                    tube(bm, [base + Vector((0, 0, hgt_b * .78)), base + Vector((0, 0, hgt_b * .95))], [.045, .04], 6)
                    rows.mark(b, BARK)
    # floating leaves: drifted against the near (west / south) shores
    for (ac, cnt) in ((3.9, 16), (4.3, 12), (2.4, 12), (5.4, 10), (0.9, 8)):
        for k in range(cnt):
            a = ac + rng.uniform(-.18, .18)
            i = int(round((a % (2 * math.pi)) / (2 * math.pi) * n)) % n
            off = -rng.uniform(.08, 1.3) ** 1.4
            b = rows.snap()
            leaf(bm, pt(rays[i], off, .014), rng.uniform(0, 6.28), rng.uniform(.17, .28), Vector((rng.uniform(-.08, .08), rng.uniform(-.08, .08), 1)), .5, .06)
            rows.mark(b, rng.choice(LEAFROWS))
    # a fallen branch reaching into the water on the north-east shore
    ray = rays[int(round(1.0 / (2 * math.pi) * n))]
    p0 = pt(ray, 1.2, hgt(ray, 1.2) + .05); p1 = pt(ray, -.4, .03); p2 = pt(ray, -1.6, -.04)
    b = rows.snap(); tube(bm, [p0, p1, p2], [.13, .1, .07], 6); rows.mark(b, BARK)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- hidden temple ruin
# Facade top profile (Unity local x, origin = niche centre; west = -x). The Builder's hidden "Temple ashlar" colliders
# use exactly these heights, and every visual block top is >= them (no invisible wall above a broken top).
RUIN_PROFILE = [(-3.6, -2.6, 1.5), (-2.6, -1.9, 2.6), (-1.9, -.75, 3.5), (-.75, .75, 3.7), (.75, 2.2, 3.5), (2.2, 3.6, 3.0)]
def ruin_top(x):
    for a, b, h in RUIN_PROFILE:
        if a <= x <= b: return h
    return 0.0

def ruin_facade(sc, name, seed):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    NX, NY0, NY1 = .75, .55, 2.15
    def ublock(x0, x1, y0, y1, z0, z1, row, jit=.02, bev=.03, tilt=(0.0, 0.0)):
        b = rows.snap()
        block(bm, U((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, z1 - z0, y1 - y0), rng, jit, bev, 0.0, tilt)
        rows.mark(b, row)
    def stone_row(f):
        c = f.calc_center_median()
        if f.normal.z > .6 and noise.noise(c * 1.3 + Vector((seed, 0, 0))) > -.25: return MOSS
        return STONE
    # core fill (dark) around the niche, a little under the skin tops
    for a, b2, h in RUIN_PROFILE:
        if b2 <= -NX or a >= NX:
            ublock(a, b2, -.3, h + .005, -.51, .38, DARKSTONE, 0, 0)   # full collider height and depth (cover check)
    ublock(-NX, NX, -.3, NY0 - .02, -.51, .38, DARKSTONE, 0, 0)
    ublock(-NX, NX, NY1 + .02, 3.705, -.51, .38, DARKSTONE, 0, 0)
    ublock(-NX, NX, NY0, NY1, -.51, -.2, DARKSTONE, 0, 0)                # niche back
    # coursed skin, front 0.50 .. 0.58
    y = -.3
    course = 0
    while y < 3.75:
        hgt_c = .5 if y > 0 else .3
        x = -3.6 + (rng.uniform(0, .5) if course % 2 else 0)
        if course % 2 and y + hgt_c <= ruin_top(-3.59) + .1: ublock(-3.6, x, y, y + hgt_c, .3, .54, stone_row)
        while x < 3.6 - .05:
            w = rng.uniform(.65, 1.15); x1 = min(3.6, x + w)
            # split at profile steps and around the niche opening
            cuts = sorted({x, x1} | {p for s in RUIN_PROFILE for p in s[:2] if x < p < x1} | {p for p in (-NX - .3, NX + .3) if x < p < x1})
            for xa, xb in zip(cuts[:-1], cuts[1:]):
                top = min(ruin_top((xa + xb) / 2), ruin_top(xa + 1e-3), ruin_top(xb - 1e-3))
                if y >= top: continue
                yb = min(y + hgt_c, top + rng.uniform(.02, .1)) if y + hgt_c >= top - .05 else y + hgt_c
                if abs((xa + xb) / 2) < NX + .3 and y + hgt_c > NY0 - .02 and y < NY1 + .58: continue   # niche frame region
                if y > .4 and y + hgt_c < top - .3 and rng.random() < .06: continue                     # a fallen-out block
                last = yb >= top
                tilt = (rng.uniform(-.06, .06), rng.uniform(-.05, .05)) if last else (0.0, 0.0)
                ublock(xa + .015, xb - .015, y + .012, yb, .3 + rng.uniform(-.02, 0), .52 + rng.uniform(0, .06), stone_row, .02, .035, tilt)
            x = x1
        y += hgt_c; course += 1
    # niche frame: sill, jambs, carved head course (front exactly 0.62: the rune hangs at 0.64)
    ublock(-NX - .3, NX + .3, -.3, NY0, .2, .58, stone_row, .01, .03)
    for s in (-1, 1):
        ublock(min(s * NX, s * (NX + .3)), max(s * NX, s * (NX + .3)), NY0, NY1, .2, .6, STONE, .01, .03)
    ublock(-NX - .32, NX + .32, NY1, NY1 + .55, .2, .62, STONE, .0, .03)
    ublock(-NX - .3, NX + .3, NY1 + .55, 3.7 + .05, .2, .56, stone_row, .02, .03)
    for k in range(5):   # carved dentils under the head course
        xx = -.6 + k * .3
        ublock(xx - .07, xx + .07, NY1 - .12, NY1, .52, .6, CARVING, 0, .01)
    # pilasters flanking the niche (west one broken off)
    for s, h in ((-1, 2.45), (1, 3.45)):
        x0, x1 = s * 1.15, s * 1.55
        ublock(min(x0, x1), max(x0, x1), -.3, h, .45, .68, STONE, .01, .04)
        if h > 3: ublock(min(x0, x1) - .08, max(x0, x1) + .08, h - .02, h + .25, .4, .74, stone_row, .02, .04)
        for yy in (1.0, 1.9, 2.8):
            if yy < h - .2: ublock(min(x0, x1) + .04, max(x0, x1) - .04, yy, yy + .07, .66, .70, CARVING, 0, .0)
    # short returns into the cleft
    ublock(-3.6, -3.15, -.3, 1.25, -2.2, -.45, stone_row, .04, .04, (0.0, .05))
    ublock(3.15, 3.6, -.3, 2.4, -2.2, -.45, stone_row, .04, .04)
    # autumn vines down the face (never over the niche: |x| > 1.0)
    for k, x0 in enumerate((-2.45, -1.7, 1.75, 2.35, 3.25, -3.3)):
        top = ruin_top(x0) + .05
        L = rng.uniform(.8, min(2.4, top - .2))
        yy = top
        while yy > top - L:
            xx = x0 + .1 * math.sin(yy * 2.4 + k)
            b = rows.snap()
            leaf(bm, U(xx, yy, .61 + rng.uniform(0, .04)), -math.pi / 2 + rng.uniform(-.8, .8), rng.uniform(.25, .36), Vector((rng.uniform(-.25, .25), 1, rng.uniform(0, .3))), .55, .12)   # faces Unity +Z (Blender +Y)
            rows.mark(b, rng.choice([CRIMSON, CRIMSON, AMBER, IVY, COPPER]))
            yy -= rng.uniform(.09, .15)
    # moss cushions along the broken top
    for k in range(9):
        x0 = rng.uniform(-3.4, 3.4)
        b = rows.snap()
        rough_rock(bm, U(x0, ruin_top(x0) + .06, rng.uniform(.0, .4)), rng.uniform(.2, .45), rng.uniform(.18, .3), .09, seed + k, 1, .2)
        rows.mark(b, MOSS)
    return finish(sc, name, bm, rows, extrafn=lambda f: .38)   # the face looks north (away from the low sun): lift the bounce

def ruin_rubble(sc, name, seed, samples):
    """Blocks tumbled from the collapsed west corner (local x -4..-2, z +0.7..+2.4) and a few at the east foot."""
    rng = random.Random(seed)
    data = json.load(open(samples)); gy = -.71
    pts = data["ruin"]
    def ground(x, z):
        best = min(pts, key=lambda p: (p[0] - x) ** 2 + (p[1] - z) ** 2)
        return best[2] - gy
    bm = bmesh.new(); rows = Rows(bm)
    spots = [(-3.3, 1.0, .7), (-2.6, 1.3, .55), (-3.7, 1.9, .5), (-2.2, 2.1, .4), (-3.0, 2.4, .45), (-3.9, .9, .45), (2.9, .95, .45), (3.4, 1.4, .35)]
    for k, (x, z, s) in enumerate(spots):
        g = ground(x, z)
        b = rows.snap()
        block(bm, U(x, g + s * .32, z), (s * 1.3, s * .9, s * .8), rng, .03, .04, rng.uniform(-.6, .6), (rng.uniform(-.25, .25), rng.uniform(-.25, .25)))
        rows.mark(b, lambda f: MOSS if f.normal.z > .7 and rng.random() < .5 else STONE)
    return finish(sc, name, bm, rows)

def column2(sc, name, seed, height):
    """Broken fluted column: plinth, fluted drums, jagged broken top, moss and a vine."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); block(bm, Vector((0, 0, -.05)), (1.15, 1.15, .45), rng, .02, .05); rows.mark(b, STONE)
    S = 16; z = .18; rings = []
    nr = max(3, int(height / .45))
    for k in range(nr + 1):
        zz = .18 + (height - .18) * k / nr
        ring = []
        for j in range(S):
            a = 2 * math.pi * j / S
            r = (.40 if j % 2 == 0 else .35) * (1 - .06 * k / nr)
            top = zz
            if k == nr: top = zz - rng.uniform(0, .45) * (1 if j < S // 2 else .4)
            ring.append(bm.verts.new(Vector((math.cos(a) * r, math.sin(a) * r, top))))
        rings.append(ring)
    b = rows.snap()
    for k in range(nr):
        for j in range(S):
            bm.faces.new((rings[k][j], rings[k][(j + 1) % S], rings[k + 1][(j + 1) % S], rings[k + 1][j]))
    bm.faces.new(rings[-1])
    rows.mark(b, lambda f: MOSS if f.normal.z > .5 else STONE)
    zz = height - .3
    while zz > height - 1.8:
        b = rows.snap()
        a = 1.2 + .4 * math.sin(zz * 3)
        leaf(bm, Vector((math.cos(a) * .42, math.sin(a) * .42, zz)), -math.pi / 2, rng.uniform(.17, .24), Vector((math.cos(a), math.sin(a), .2)), .55, .12)
        rows.mark(b, rng.choice([CRIMSON, AMBER, IVY])); zz -= .12
    return finish(sc, name, bm, rows)

def fallen_column(sc, name, seed):
    """Three fallen drums and a capital lying along X (~3.1 m), half sunk."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    x = -1.45
    for k in range(3):
        L = rng.uniform(.7, .85)
        rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=14, radius1=.37, radius2=.36, depth=L)
        b0 = set(f for f in bm.faces if any(v in rr["verts"] for v in f.verts))
        M = Matrix.Rotation(math.pi / 2, 3, 'Y'); M = Matrix.Rotation(rng.uniform(-.25, .25), 3, 'Z') @ M
        for v in rr["verts"]: v.co = M @ v.co + Vector((x + L / 2, rng.uniform(-.12, .12), .2))
        for f in b0: rows.map[f] = (lambda f: MOSS if f.normal.z > .7 and rng.random() < .6 else STONE)
        x += L + rng.uniform(.03, .12)
    b = rows.snap(); block(bm, Vector((x + .35, .1, .12)), (.7, .85, .55), rng, .03, .05, .3, (.2, .0)); rows.mark(b, STONE)
    for k in range(10):
        b = rows.snap()
        leaf(bm, Vector((rng.uniform(-1.4, 1.4), rng.uniform(-.5, .5), rng.uniform(.03, .55))), rng.uniform(0, 6.28), rng.uniform(.17, .26), Vector((0, 0, 1)), .5, .15)
        rows.mark(b, rng.choice(LEAFROWS))
    return finish(sc, name, bm, rows)

def build_b8a2(folder, only=None, export_now=False):
    """B8a2 assets. Returns the objects (laid out in a row for looking)."""
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    samples = os.path.join(folder, "autumn_terrain_samples.json")
    makers = {
        "Gate_Arch": lambda: gate_arch2(sc, "Gate_Arch", 41),
        "Leaf_Drift_A": lambda: leaf_drift2(sc, "Leaf_Drift_A", 31, 2.4, 1.7, .26, 230),
        "Leaf_Drift_B": lambda: leaf_drift2(sc, "Leaf_Drift_B", 32, 1.5, 1.2, .2, 120),
        "Litter_Patch_A": lambda: litter_patch(sc, "Litter_Patch_A", 61, 1.4, 46),
        "Litter_Patch_B": lambda: litter_patch(sc, "Litter_Patch_B", 62, .9, 28),
        "Grass_Tufts_A": lambda: grass_tufts(sc, "Grass_Tufts_A", 63, 1.1, 6),
        "Grass_Tufts_B": lambda: grass_tufts(sc, "Grass_Tufts_B", 64, .7, 4),
        "Pebbles_A": lambda: pebbles(sc, "Pebbles_A", 65, .8, 7),
        "Pond_Bank": lambda: pond_bank(sc, "Pond_Bank", samples, 71),
        "Ruin_Facade": lambda: ruin_facade(sc, "Ruin_Facade", 72),
        "Ruin_Rubble": lambda: ruin_rubble(sc, "Ruin_Rubble", 73, samples),
        "Ruin_Column": lambda: column2(sc, "Ruin_Column", 42, 3.2),
        "Ruin_Lintel": lambda: fallen_column(sc, "Ruin_Lintel", 43),
    }
    made = []
    for n, mk in makers.items():
        if only and n not in only: continue
        o = bpy.data.objects.get(n)
        if o: bpy.data.objects.remove(o, do_unlink=True)
        made.append(mk())
    if export_now:
        os.makedirs(folder, exist_ok=True)
        for o in made: export(o, folder)
    return made

def build(folder):
    sc = scene()
    made = [
        tree(sc, "Tree_Autumn_A", 11, 11.0, 3.6, [COPPER, COPPER, CRIMSON, AMBER], lean=.3, clumps=13),
        tree(sc, "Tree_Autumn_B", 12, 8.5, 3.0, [GOLD, AMBER, GOLD, COPPER], lean=-.2, clumps=11),
        tree(sc, "Tree_Autumn_C", 13, 10.0, 2.6, [CRIMSON, CRIMSON, COPPER], lean=.15, clumps=10, trunk_r=.24),
        tree(sc, "Tree_Autumn_D", 14, 5.5, 1.8, [GOLD, COPPER, CRIMSON], lean=.4, clumps=7, trunk_r=.16),
        rock(sc, "Rock_Autumn_A", 21, 2.2, 1.6, 1.3),
        rock(sc, "Rock_Autumn_B", 22, 1.2, 1.0, .9),
        rock(sc, "Rock_Autumn_C", 23, 3.6, 2.4, 2.2),
        stele(sc, "Glyph_Stele"),
        brazier_base(sc, "Brazier_Base"),
        brazier_flame(sc, "Brazier_Flame", 51),
    ]
    made += build_b8a2(folder)          # B8a2: gate, drifts, ground clusters, pond bank, ruin (replace the B8a versions)
    os.makedirs(folder, exist_ok=True)
    for o in made: export(o, folder)
    x = 0
    for o in made:
        o.location = (x, 0, 0); x += max(4.0, o.dimensions.x + 1.5)
    return [(o.name, len(o.data.polygons), tuple(round(v, 2) for v in o.dimensions)) for o in made]

def export(obj, folder):
    vl = bpy.data.scenes[SCENE].view_layers[0]
    for o in bpy.data.scenes[SCENE].objects: o.select_set(False, view_layer=vl)
    obj.select_set(True, view_layer=vl)
    with bpy.context.temp_override(scene=bpy.data.scenes[SCENE], view_layer=vl, active_object=obj, selected_objects=[obj]):
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, obj.name + ".fbx"), use_selection=True,
            object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
            bake_space_transform=True, axis_forward="-Z", axis_up="Y",
            mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True)

if OUT and not globals().get("AUTUMN_B8A2_ONLY"):
    print(build(OUT))
