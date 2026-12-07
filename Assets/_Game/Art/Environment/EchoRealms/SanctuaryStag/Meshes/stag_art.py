# B8b Sanctuary of the Stag art: standing stones, drum posts + drums, the seal + its carved surround (the temple), relic,
# shore/bluff rocks, grass and flower clumps, lone pines, door monoliths. NO CREATURES: no animal, antler or animal shape.
# Live:      STAG_OUT = r"<this folder>"; exec(open(r"<this file>").read())     (then build(STAG_OUT) / look / export)
# Headless:  blender -b --python stag_art.py
# Builds in its own scene "StagArtB8b" (never the user's scene), exports one FBX per asset next to this file.
#
# Baked morning sun: every face gets UV (u, v) into the 16-row gradient atlas StagAtlas.png made by SanctuaryStagBuilder:
#   v = row centre (colour family), u = sun exposure (0 = shade, 1 = sunlit). Assets are placed with yaw 0 in Unity.
# Unity towards-sun = (0.55, 0.42, -0.72) (south-east, ~25 deg up). This FBX export maps Blender (x,y,z) -> Unity (x,z,y)
# (normals and positions), so the Blender sun is (0.55, -0.72, 0.42). Blender +Y = Unity +Z (north).
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

OUT = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() and __file__ else None
OUT = globals().get("STAG_OUT", OUT)
SCENE = "StagArtB8b"
SUN = Vector((0.55, -0.72, 0.42)).normalized()
ROWS = 16
# rows (must match SanctuaryStagBuilder.AtlasRows)
STONE, CARVING, LICHEN, MOSS, GRASS, GRASSDRY, PINE, BARK, FWHITE, FBUTTER, HEATHER, GOLD, PALEBLUE, ROSE, CRYSTAL, EARTH = range(16)

def scene():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    return sc

def material():
    return bpy.data.materials.get("StagAtlas") or bpy.data.materials.new("StagAtlas")

def shade_u(n, z, z0, z1, extra=0.0, sun=True):
    lit = max(0.0, n.dot(SUN)) if sun else 0.35
    amb = 0.5 + 0.5 * n.z
    ao = 0.0 if z1 <= z0 else min(1.0, max(0.0, (z - z0) / (z1 - z0)))
    return min(0.98, max(0.02, 0.06 + 0.58 * lit + 0.16 * amb + 0.16 * ao + extra))

class Rows:
    """face -> atlas row (int or callable(face)); extra u offsets per face."""
    def __init__(s, bm): s.bm = bm; s.map = {}; s.extra = {}
    def snap(s): return set(s.bm.faces)
    def mark(s, before, row, extra=0.0):
        for f in set(s.bm.faces) - before: s.map[f] = row; s.extra[f] = extra
    def __call__(s, f):
        r = s.map.get(f, STONE)
        return r(f) if callable(r) else r
    def ex(s, f): return s.extra.get(f, 0.0)

def _mesh_obj(sc, name, bm, smooth):
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    o = bpy.data.objects.get(name)
    if o: bpy.data.objects.remove(o, do_unlink=True)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    me.materials.append(material())
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o

def finish(sc, name, bm, rows, z0=None, z1=None, sun=True, smooth=False):
    """u per face (flat) or per loop from the vertex normal (smooth)."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    zs = [v.co.z for v in bm.verts]
    z0 = min(zs) if z0 is None else z0
    z1 = max(zs) if z1 is None else z1
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        c = f.calc_center_median()
        v = (rows(f) + 0.5) / ROWS
        for l in f.loops:
            n = l.vert.normal if smooth else f.normal
            z = l.vert.co.z if smooth else c.z
            l[uv].uv = (shade_u(n, z, z0, z1, rows.ex(f), sun), v)
    return _mesh_obj(sc, name, bm, smooth)

def tube(bm, pts, radii, sides=7):
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = d.orthogonal().normalized(); up = d.cross(side)
        ring = [bm.verts.new(p + (side * math.cos(2 * math.pi * k / sides) + up * math.sin(2 * math.pi * k / sides)) * radii[i]) for k in range(sides)]
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[-1])))
    bm.faces.new(rings[0])

def rough_rock(bm, c, sx, sy, sz, seed, sub=1, sink=.3, amp=.2):
    before = set(bm.faces)
    r = bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in r["verts"]:
        d = v.co.normalized()
        k = 1 - amp * abs(noise.noise(d * 1.4 + Vector((seed, 0, 0))))
        p = Vector((d.x * sx, d.y * sy, d.z * sz)) * k
        if p.z < 0: p.z *= .4
        p.z -= sz * sink
        v.co = p + c
    return set(bm.faces) - before

def prism(bm, poly, z0, z1, taper=1.0, lean=(0.0, 0.0), M=None, off=Vector()):
    """Closed prism from a 2D polygon (CCW), z0..z1, top scaled by taper and shifted by lean. Returns faces."""
    before = set(bm.faces)
    bot = [bm.verts.new(Vector((p[0], p[1], z0))) for p in poly]
    top = [bm.verts.new(Vector((p[0] * taper + lean[0], p[1] * taper + lean[1], z1))) for p in poly]
    n = len(poly)
    for i in range(n):
        bm.faces.new((bot[i], bot[(i + 1) % n], top[(i + 1) % n], top[i]))
    bm.faces.new(list(reversed(bot))); bm.faces.new(top)
    new = set(bm.faces) - before
    if M is not None or off.length > 0:
        M = M or Matrix.Identity(3)
        for v in {v for f in new for v in f.verts}: v.co = M @ v.co + off
    return new

def blade(bm, base, h, w, lean, ang):
    d = Vector((math.cos(ang), math.sin(ang), 0))
    s = Vector((-d.y, d.x, 0)) * w * .5
    m = base + d * lean * .35 + Vector((0, 0, h * .55))
    t = base + d * lean + Vector((0, 0, h))
    v = [bm.verts.new(base - s), bm.verts.new(base + s), bm.verts.new(m + s * .6), bm.verts.new(m - s * .6), bm.verts.new(t)]
    bm.faces.new((v[0], v[1], v[2], v[3])); bm.faces.new((v[3], v[2], v[4]))
    w2 = [bm.verts.new(x.co.copy()) for x in v]
    bm.faces.new((w2[3], w2[2], w2[1], w2[0])); bm.faces.new((w2[4], w2[2], w2[3]))

# ---------------------------------------------------------------- standing stones
def slab_body(bm, rows, rng, seed, height, w, d, secs=8, npts=10, base_z=-0.5, top_chip=.35):
    """Irregular menhir slab: sections of a noisy rounded-rectangle outline, broad at the base, bulging, leaning a
    little, with a broken sloping top. Returns (rings, section widths)."""
    lean = (rng.uniform(-.1, .1), rng.uniform(-.06, .06))
    rings = []
    for s_ in range(secs + 1):
        t = s_ / secs
        z = base_z + t * (height - base_z)
        ws = w * (1.0 - .32 * t ** 1.6 + .07 * math.sin(t * 3.4 + seed))
        ds = d * (1.0 - .2 * t + .05 * math.cos(t * 2.7 + seed))
        ring = []
        for k in range(npts):
            a = (k + .5) / npts * 2 * math.pi
            c, sn = math.cos(a), math.sin(a)
            # superellipse-ish rounded rectangle
            rx = math.copysign(abs(c) ** .6, c) * ws * .5
            ry = math.copysign(abs(sn) ** .6, sn) * ds * .5
            j = 1 + .09 * noise.noise(Vector((c * 1.3 + seed, sn * 1.3, t * 2.2)))
            ring.append(bm.verts.new(Vector((rx * j + lean[0] * t * height * .12, ry * j + lean[1] * t * height * .12, z))))
        rings.append(ring)
    ang = rng.uniform(0, 6.28)
    for v in rings[-1]:
        v.co.z += top_chip * math.cos(math.atan2(v.co.y, v.co.x) - ang) + rng.uniform(-.05, .05)
    for v in rings[-2]:
        v.co.z += top_chip * .3 * math.cos(math.atan2(v.co.y, v.co.x) - ang)
    n = npts
    for s_ in range(secs):
        for k in range(n):
            bm.faces.new((rings[s_][k], rings[s_][(k + 1) % n], rings[s_ + 1][(k + 1) % n], rings[s_ + 1][k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    return rings

def stone_row_fn(seed, height):
    def f(face):
        c = face.calc_center_median()
        m = noise.noise(c * 1.1 + Vector((seed, 2, 0)))
        if c.z < .55 and m > -.15: return MOSS
        if face.normal.z > .45: return LICHEN if m > -.3 else MOSS
        l = noise.noise(c * .7 + Vector((0, seed, 5)))
        return LICHEN if l > .3 else STONE
    return f

def carve_on(bm, rows, polys_xz, depth, row, face_y=-1):
    """Raised carving plates on the stone surface facing face_y (-1 = Blender -Y = Unity south). polys_xz: list of 2D
    polygons in (x, z) world coords. Each plate is raycast onto the current surface."""
    from mathutils.bvhtree import BVHTree
    bm.faces.ensure_lookup_table()
    tree = BVHTree.FromBMesh(bm)
    for poly in polys_xz:
        cx = sum(p[0] for p in poly) / len(poly); cz = sum(p[1] for p in poly) / len(poly)
        hit = tree.ray_cast(Vector((cx, face_y * 5, cz)), Vector((0, -face_y, 0)))
        if hit[0] is None: continue
        y0 = hit[0].y
        b = rows.snap()
        new = prism(bm, [(p[0], p[1]) for p in poly], 0, depth)
        for v in {v for f in new for v in f.verts}:
            v.co = Vector((v.co.x, y0 + face_y * (v.co.z - .03), v.co.y))
        rows.mark(b, row)

def ring_polys(cx, cz, r0, r1, n=16):
    out = []
    for k in range(n):
        a0, a1 = k / n * 6.283, (k + 1) / n * 6.283
        out.append([(cx + math.cos(a0) * r0, cz + math.sin(a0) * r0), (cx + math.cos(a1) * r0, cz + math.sin(a1) * r0),
                    (cx + math.cos(a1) * r1, cz + math.sin(a1) * r1), (cx + math.cos(a0) * r1, cz + math.sin(a0) * r1)])
    return out

def chevron_polys(cx, cz, wdt, h, bar):
    """A V made of two chunky bars (>= .12 m)."""
    return [[(cx - wdt, cz + h), (cx - wdt + bar, cz + h), (cx + bar * .5, cz), (cx - bar * .5, cz)],
            [(cx + wdt - bar, cz + h), (cx + wdt, cz + h), (cx + bar * .5, cz), (cx - bar * .5, cz)]]

def standing_stone(sc, name, seed, height, w, d, carve=True):
    """Tall carved upright (menhir slab), carvings are geometric only (cup-and-ring, chevrons): never figures."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap()
    slab_body(bm, rows, rng, seed, height, w, d)
    rows.mark(b, stone_row_fn(seed, height))
    if carve:
        polys = []
        zc = height * rng.uniform(.5, .6)
        # asymmetric, so the marks never read as a face: cup-and-ring high on one side, a chevron column low on the other
        side = -1 if rng.random() < .5 else 1
        rx = side * w * .2
        polys += ring_polys(rx, zc, .30, .44)
        polys += ring_polys(rx, zc, .12, .2, 12)
        z1 = height * rng.uniform(.18, .24)
        for k in range(3):
            polys += chevron_polys(-side * w * .17, z1 + k * .42, .3, .28, .13)
        carve_on(bm, rows, polys, .07, CARVING)
    return finish(sc, name, bm, rows)

def drum_post(sc, name, seed):
    """Short broad upright that carries a drum: slab 0..1.58 m, a spindle, gap 1.58..2.96 for the drum, a broad
    capstone slab 2.96..3.4 and a broken crown to ~4.2."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); slab_body(bm, rows, rng, seed, 1.58, 1.9, 1.25, secs=3, top_chip=0); rows.mark(b, stone_row_fn(seed, 1.6))
    for v in bm.verts:   # flat top for the drum to sit on
        if v.co.z > 1.4: v.co.z = 1.58
    b = rows.snap(); prism(bm, [(math.cos(k / 8 * 6.283) * .3, math.sin(k / 8 * 6.283) * .3) for k in range(8)], 1.5, 3.0); rows.mark(b, CARVING)
    cap = [(math.cos((k + .5) / 10 * 6.283) * 1.2 * (1 + rng.uniform(-.06, .06)), math.sin((k + .5) / 10 * 6.283) * .95 * (1 + rng.uniform(-.06, .06))) for k in range(10)]
    b = rows.snap(); prism(bm, cap, 2.96, 3.42, taper=.93); rows.mark(b, lambda f: LICHEN if f.normal.z > .5 else STONE)
    b = rows.snap(); bb = set(bm.faces)
    rng2 = random.Random(seed + 1)
    rings = slab_body(bm, rows, rng2, seed + 1, 1.0, 1.5, .9, secs=3, base_z=0.0, top_chip=.3)
    for v in {v for f in set(bm.faces) - bb for v in f.verts}: v.co.z += 3.38
    rows.mark(b, stone_row_fn(seed + 1, 4.4))
    return finish(sc, name, bm, rows)

def symbol_poly(kind):
    """2D outline(s) of a drum symbol in a 1 m box, symmetric about the horizontal axis (survives a vertical mirror)."""
    if kind == "sun":
        polys = [[(math.cos(k / 14 * 6.283) * .2, math.sin(k / 14 * 6.283) * .2) for k in range(14)]]
        for i in range(8):
            a = i / 8 * 6.283; d = (math.cos(a), math.sin(a)); s = (-d[1], d[0])
            polys.append([(d[0] * .26 + s[0] * .07, d[1] * .26 + s[1] * .07), (d[0] * .46, d[1] * .46), (d[0] * .26 - s[0] * .07, d[1] * .26 - s[1] * .07)])
        return polys
    if kind == "moon":   # crescent opening to the right (+x): outer circle r .42 minus a circle r .34 offset +.2 in x
        outer = []; N = 24
        for k in range(N + 1):
            a = math.pi * .5 + k / N * math.pi * 1.0 + (-.55 if False else 0)
        # sample the crescent boundary: outer arc from 50 deg to 310 deg, inner arc back
        o = [(math.cos(math.radians(a)) * .42, math.sin(math.radians(a)) * .42) for a in range(52, 309, 12)]
        i_ = []
        for a in range(300, 59, -12):
            x = .2 + math.cos(math.radians(a)) * .34; y = math.sin(math.radians(a)) * .34
            if x * x + y * y <= .42 * .42: i_.append((x, y))
        return [o + i_]
    if kind == "star":   # four-point star
        pts = []
        for k in range(8):
            a = k / 8 * 6.283 + math.pi / 2
            r = .46 if k % 2 == 0 else .13
            pts.append((math.cos(a) * r, math.sin(a) * r))
        return [pts]
    raise ValueError(kind)

def fan_slab(bm, poly, depth):
    """Extruded polygon (fan from the centroid, works for star-shaped outlines) in local xy, z 0..depth."""
    cx = sum(p[0] for p in poly) / len(poly); cy = sum(p[1] for p in poly) / len(poly)
    before = set(bm.faces)
    for z, flip in ((depth, False), (0.0, True)):
        c = bm.verts.new(Vector((cx, cy, z)))
        ring = [bm.verts.new(Vector((p[0], p[1], z))) for p in poly]
        for i in range(len(poly)):
            tri = (c, ring[i], ring[(i + 1) % len(poly)])
            bm.faces.new(tuple(reversed(tri)) if flip else tri)
    lo = [bm.verts.new(Vector((p[0], p[1], 0))) for p in poly]
    hi = [bm.verts.new(Vector((p[0], p[1], depth))) for p in poly]
    for i in range(len(poly)):
        j = (i + 1) % len(poly)
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    return set(bm.faces) - before

def crescent_tris(bm, poly, depth):
    """Crescent is not star-shaped from its centroid: triangulate by ear-clipping via bmesh."""
    before = set(bm.faces)
    lo = [bm.verts.new(Vector((p[0], p[1], 0))) for p in poly]
    hi = [bm.verts.new(Vector((p[0], p[1], depth))) for p in poly]
    fb = bm.faces.new(list(reversed(lo))); ft = bm.faces.new(hi)
    for i in range(len(poly)):
        j = (i + 1) % len(poly)
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.triangulate(bm, faces=[fb, ft])
    return set(bm.faces) - before

SYMBOLS = ["sun", "moon", "star"]
SYMROW = {"sun": GOLD, "moon": PALEBLUE, "star": ROSE}

def drum(sc, name, seed):
    """Rotating stone drum (local origin at its base centre, 1.4 m tall): a hexagonal block with three broad faces at
    Unity yaw 0/120/240 (face g normal = Blender (sin 120g, cos 120g, 0)), a carved recessed panel on each and an inlaid
    symbol (sun gold / moon pale blue / star rose) standing 6 cm proud. Shaded without the sun (it rotates)."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    R = .80   # apothem of the broad faces
    # hexagon with broad faces at angles 120g (Unity yaw) and chamfer faces between
    pts = []
    for g in range(3):
        a = math.radians(120 * g)
        nrm = Vector((math.sin(a), math.cos(a)))
        tan = Vector((nrm.y, -nrm.x))
        pts.append(nrm * R - tan * .62)
        pts.append(nrm * R + tan * .62)
    # order CCW in blender xy
    pts.sort(key=lambda p: math.atan2(p.y, p.x))
    b = rows.snap(); prism(bm, [(p.x, p.y) for p in pts], 0.0, 1.38); rows.mark(b, STONE)
    # rims (top and bottom bands slightly wider)
    for z0, z1 in ((0.0, .12), (1.26, 1.38)):
        b = rows.snap(); prism(bm, [(p.x * 1.04, p.y * 1.04) for p in pts], z0, z1); rows.mark(b, LICHEN)
    for g, kind in enumerate(SYMBOLS):
        a = math.radians(120 * g)
        nrm = Vector((math.sin(a), math.cos(a), 0)); tan = Vector((nrm.y, -nrm.x, 0))
        M = Matrix((tan, Vector((0, 0, 1)), nrm)).transposed()   # local x -> tan, y -> up, z -> out
        # dark carved panel (recess look: a thin dark plate flush on the face)
        b = rows.snap()
        f = prism(bm, [(-.52, -.5), (.52, -.5), (.52, .5), (-.52, .5)], 0, .015)
        for v in {v for ff in f for v in ff.verts}: v.co = M @ v.co + nrm * R + Vector((0, 0, .69))
        rows.mark(b, CARVING)
        b = rows.snap()
        for poly in symbol_poly(kind):
            f = crescent_tris(bm, poly, .07) if kind == "moon" else fan_slab(bm, poly, .07)
            for v in {v for ff in f for v in ff.verts}: v.co = M @ (v.co * 1.05) + nrm * (R + .012) + Vector((0, 0, .69))
        rows.mark(b, SYMROW[kind], .25)
    return finish(sc, name, bm, rows, sun=False)

# ---------------------------------------------------------------- seal + temple surround (front faces Blender +X = Unity east)
def seal_disc(sc, name):
    """Carved stone disc, axis along X, radius 1.25, 0.34 thick, centred at the origin. Carvings: concentric rings and
    twelve radial notches (a wheel). Shaded without the sun (it rolls)."""
    bm = bmesh.new(); rows = Rows(bm)
    M = Matrix.Rotation(math.radians(90), 3, 'Y')   # prism z -> x
    disc = [(math.cos(k / 24 * 6.283) * 1.25, math.sin(k / 24 * 6.283) * 1.25) for k in range(24)]
    b = rows.snap(); prism(bm, disc, -.17, .17, M=M); rows.mark(b, STONE)
    for r0, r1 in ((1.02, 1.12), (.55, .64)):
        ring_pts = 24
        for k in range(ring_pts):
            a0, a1 = k / ring_pts * 6.283, (k + 1) / ring_pts * 6.283
            quad = [(math.cos(a0) * r0, math.sin(a0) * r0), (math.cos(a1) * r0, math.sin(a1) * r0), (math.cos(a1) * r1, math.sin(a1) * r1), (math.cos(a0) * r1, math.sin(a0) * r1)]
            b = rows.snap(); prism(bm, quad, .17, .2, M=M); rows.mark(b, CARVING)
    for k in range(12):
        a = k / 12 * 6.283; d = (math.cos(a), math.sin(a)); s = (-d[1] * .05, d[0] * .05)
        quad = [(d[0] * .66 + s[0], d[1] * .66 + s[1]), (d[0] * 1.0 + s[0], d[1] * 1.0 + s[1]), (d[0] * 1.0 - s[0], d[1] * 1.0 - s[1]), (d[0] * .66 - s[0], d[1] * .66 - s[1])]
        b = rows.snap(); prism(bm, quad, .17, .2, M=M); rows.mark(b, CARVING)
    hub = [(math.cos(k / 12 * 6.283) * .28, math.sin(k / 12 * 6.283) * .28) for k in range(12)]
    b = rows.snap(); prism(bm, hub, .17, .22, M=M); rows.mark(b, LICHEN)
    return finish(sc, name, bm, rows, sun=False)

def seal_inlay(sc, name):
    """The light channels of the seal (glow when solved): two thin rings + 12 spokes, just proud of the carvings."""
    bm = bmesh.new(); rows = Rows(bm)
    M = Matrix.Rotation(math.radians(90), 3, 'Y')
    for r0, r1 in ((1.045, 1.095), (.575, .615)):
        for k in range(24):
            a0, a1 = k / 24 * 6.283, (k + 1) / 24 * 6.283
            quad = [(math.cos(a0) * r0, math.sin(a0) * r0), (math.cos(a1) * r0, math.sin(a1) * r0), (math.cos(a1) * r1, math.sin(a1) * r1), (math.cos(a0) * r1, math.sin(a0) * r1)]
            b = rows.snap(); prism(bm, quad, .2, .215, M=M); rows.mark(b, CRYSTAL)
    for k in range(12):
        a = k / 12 * 6.283; d = (math.cos(a), math.sin(a)); s = (-d[1] * .025, d[0] * .025)
        quad = [(d[0] * .68 + s[0], d[1] * .68 + s[1]), (d[0] * .98 + s[0], d[1] * .98 + s[1]), (d[0] * .98 - s[0], d[1] * .98 - s[1]), (d[0] * .68 - s[0], d[1] * .68 - s[1])]
        b = rows.snap(); prism(bm, quad, .2, .215, M=M); rows.mark(b, CRYSTAL)
    return finish(sc, name, bm, rows, sun=False)

def seal_surround(sc, name, seed):
    """The hidden temple: a carved stone surround set into the bank, front facing +X. A round opening (r 1.32, centre
    y 0, z 1.45) in a dressed wall 5.6 m wide x 3.9 m high, two jamb pillars, a stepped lintel with a carved band, a
    threshold step; behind the opening a niche (back wall at x -1.4, floor at z .1) for the cache. The disc rests in the
    opening; it rolls north (+Blender Y) into a slot inside the wall (x -.45..-.05, y up to 3.1)."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    cz = 1.45; R = 1.32
    # front wall: built as blocks around the opening (x from -.45 to .05 = 0.5 m thick at the face)
    def blk(x0, x1, y0, y1, z0, z1, row=STONE, j=.02):
        b = rows.snap()
        poly = [(y0, z0), (y1, z0), (y1, z1), (y0, z1)]
        # prism in yz extruded along x
        f = prism(bm, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1)
        for v in {v for ff in f for v in ff.verts}: v.co += Vector((rng.uniform(-j, j), rng.uniform(-j, j), rng.uniform(-j, j) * .5))
        rows.mark(b, row)
    # wall courses with a circular hole: per course, the solid y-intervals outside the circle (plus the disc slot north)
    zc = 0.0
    courses = [(.0, .55), (.55, 1.05), (1.05, 1.55), (1.55, 2.05), (2.05, 2.55), (2.55, 3.0)]
    for ci, (z0, z1) in enumerate(courses):
        zm = (z0 + z1) / 2
        dz = abs(zm - cz)
        half = math.sqrt(max(0.0, R * R - dz * dz)) if dz < R else 0.0
        # south part
        blk(-.45, .05, -2.8, -half - .01 if half > 0 else -1.4 - ci % 2 * .3, z0, z1)
        if half > 0:
            blk(-.45, .05, half + .01, 2.8, z0, z1)
        else:
            blk(-.45, .05, -1.4 - ci % 2 * .3, 2.8, z0, z1)
    # stepped lintel + carved band
    blk(-.55, .18, -3.0, 3.0, 3.0, 3.45, LICHEN)
    blk(-.6, .1, -2.4, 2.4, 3.45, 3.85, STONE)
    for k in range(-4, 5):   # carved lozenge band on the lintel front
        b = rows.snap()
        f = prism(bm, [(-.1, 0), (0, .14), (.1, 0), (0, -.14)], 0, .05)
        for v in {v for ff in f for v in ff.verts}: v.co = Vector((.18 + v.co.z, k * .55 + v.co.x, 3.22 + v.co.y))
        rows.mark(b, CARVING)
    # jamb pillars
    for y in (-2.85, 2.85):
        blk(-.6, .3, y - .35, y + .35, -.3, 3.1, STONE, .03)
    # carved ring around the opening (raised torus-like band of segments)
    for k in range(28):
        a0, a1 = k / 28 * 6.283, (k + 1) / 28 * 6.283
        b = rows.snap()
        quad = [(math.cos(a0) * (R + .02), math.sin(a0) * (R + .02)), (math.cos(a1) * (R + .02), math.sin(a1) * (R + .02)), (math.cos(a1) * (R + .24), math.sin(a1) * (R + .24)), (math.cos(a0) * (R + .24), math.sin(a0) * (R + .24))]
        f = prism(bm, quad, 0, .1)
        for v in {v for ff in f for v in ff.verts}: v.co = Vector((.05 + v.co.z, v.co.x, cz + v.co.y))
        rows.mark(b, CARVING if k % 2 else LICHEN)
    # threshold step + niche (floor, back wall, side walls, roof) behind the opening
    blk(-.4, .9, -2.0, 2.0, -.3, .1, STONE)
    blk(-1.6, -.45, -1.5, 1.5, -.3, .1, CARVING)        # niche floor
    blk(-1.75, -1.45, -1.6, 1.6, -.3, 3.0, STONE)       # back wall
    blk(-1.6, -.45, -1.7, -1.4, -.3, 3.0, STONE)        # south side wall
    blk(-1.6, -.45, 3.2, 3.5, -.3, 3.0, STONE)          # north end of the disc slot
    blk(-1.6, -.45, 1.4, 1.7, -.3, .2, STONE)
    blk(-1.75, -.45, -1.7, 3.5, 3.0, 3.25, STONE)       # roof slab
    # plinth for the cache
    b = rows.snap(); prism(bm, [(math.cos(k / 8 * 6.283) * .3 - 1.0, math.sin(k / 8 * 6.283) * .3) for k in range(8)], .1, .75, taper=.85); rows.mark(b, LICHEN)
    # moss on low faces, lichen on top faces
    old = dict(rows.map)
    def r2(f):
        r = old.get(f, STONE)
        r = r(f) if callable(r) else r
        c = f.calc_center_median()
        if r == STONE and f.normal.z > .6 and noise.noise(c * 1.3) > .1: return LICHEN
        return r
    rows.map = {f: r2 for f in bm.faces}
    return finish(sc, name, bm, rows)

def seal_bank(sc, name, seed):
    """Rock mass that sets the surround into the hill: boulders behind/around it (front plane x <= -.3 except the side
    buttresses), so from the cove it reads as a carved face in a rocky bank."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    spots = [(-2.4, -3.9, 1.2, 1.6, 1.4, 2.2), (-1.8, -4.6, .4, 1.3, 1.1, 1.3), (-2.6, 4.4, 1.4, 1.7, 1.5, 2.4), (-1.6, 5.0, .4, 1.2, 1.2, 1.2),
             (-3.6, 0, 2.6, 2.8, 4.4, 2.0), (-4.4, -3, 1.8, 2.4, 2.4, 2.4), (-4.4, 3.6, 1.8, 2.4, 2.4, 2.4), (-1.0, -3.6, -.1, .7, .6, .5), (-.9, 3.9, -.1, .6, .7, .45)]
    for i, (x, y, z, sx, sy, sz) in enumerate(spots):
        b = rows.snap(); rough_rock(bm, Vector((x, y, z)), sx, sy, sz, seed + i * 3.1, 2, .25, .22)
        rows.mark(b, lambda f: MOSS if f.normal.z > .55 and f.calc_center_median().z < 3.2 else (LICHEN if f.normal.z > .5 else STONE))
    return finish(sc, name, bm, rows)

def relic(sc, name):
    """Cache: a tall pale crystal (elongated octahedron with a cut crown) - no figure."""
    bm = bmesh.new(); rows = Rows(bm)
    pts = [(math.cos(k / 6 * 6.283) * .16, math.sin(k / 6 * 6.283) * .16) for k in range(6)]
    b = rows.snap()
    bot = bm.verts.new(Vector((0, 0, 0)))
    mid = [bm.verts.new(Vector((p[0], p[1], .22))) for p in pts]
    top = [bm.verts.new(Vector((p[0] * .7, p[1] * .7, .56))) for p in pts]
    tip = bm.verts.new(Vector((0, 0, .7)))
    for i in range(6):
        j = (i + 1) % 6
        bm.faces.new((bot, mid[j], mid[i])); bm.faces.new((mid[i], mid[j], top[j], top[i])); bm.faces.new((top[i], top[j], tip))
    rows.mark(b, CRYSTAL, .2)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- rocks, ground cover, pines
def shore_rock(sc, name, seed, sx, sy, sz, lumps=3):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for i in range(lumps):
        c = Vector((rng.uniform(-.35, .35) * sx, rng.uniform(-.35, .35) * sy, 0)) if i else Vector()
        k = 1 if i == 0 else rng.uniform(.45, .7)
        b = rows.snap(); rough_rock(bm, c, sx * k, sy * k, sz * k, seed + i * 1.7, 2, .28, .22)
        rows.mark(b, lambda f: MOSS if f.normal.z > .7 and noise.noise(f.calc_center_median() * 1.1 + Vector((seed, 0, 0))) > -.1 else (LICHEN if f.normal.z > .35 else STONE))
    return finish(sc, name, bm, rows)

def grass_clump(sc, name, seed, r, ntufts, dry=.25):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for t in range(ntufts):
        c = Vector((rng.uniform(-r, r), rng.uniform(-r, r), -.03))
        for k in range(rng.randint(5, 7)):
            a = rng.uniform(0, 6.28)
            base = c + Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(0, .08)
            b = rows.snap()
            blade(bm, base, rng.uniform(.3, .55), rng.uniform(.17, .22), rng.uniform(.1, .2), a)
            rows.mark(b, GRASSDRY if rng.random() < dry else GRASS, .28)   # grass reads sunlit from both sides
    return finish(sc, name, bm, rows)

def flower(bm, rows, p, h, row, petals, rad, rng):
    """Stem + a flat star-shaped flower head (petals >= 6 cm wide so the outline does not eat them)."""
    b = rows.snap()
    tube(bm, [p, p + Vector((rng.uniform(-.03, .03), rng.uniform(-.03, .03), h))], [.018, .014], 4)
    rows.mark(b, GRASS, .25)
    top = p + Vector((0, 0, h))
    poly = []
    for k in range(petals * 2):
        a = k / (petals * 2) * 6.283
        rr = rad if k % 2 == 0 else rad * .45
        poly.append((math.cos(a) * rr, math.sin(a) * rr))
    b = rows.snap()
    f = fan_slab(bm, poly, .025)
    tilt = Matrix.Rotation(rng.uniform(-.35, .35), 3, 'X') @ Matrix.Rotation(rng.uniform(-.35, .35), 3, 'Y')
    for v in {v for ff in f for v in ff.verts}: v.co = tilt @ v.co + top
    rows.mark(b, row, .3)
    b = rows.snap()
    f = fan_slab(bm, [(math.cos(k / 6 * 6.283) * rad * .3, math.sin(k / 6 * 6.283) * rad * .3) for k in range(6)], .045)
    for v in {v for ff in f for v in ff.verts}: v.co = tilt @ v.co + top
    rows.mark(b, FBUTTER if row != FBUTTER else GOLD)

def flower_clump(sc, name, seed, r, n, mix):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for t in range(max(2, n // 3)):   # some grass under the flowers
        c = Vector((rng.uniform(-r, r) * .8, rng.uniform(-r, r) * .8, -.03))
        for k in range(4):
            a = rng.uniform(0, 6.28); b = rows.snap()
            blade(bm, c + Vector((math.cos(a), math.sin(a), 0)) * .05, rng.uniform(.2, .34), .14, .12, a)
            rows.mark(b, GRASS, .28)
    for k in range(n):
        p = Vector((rng.uniform(-r, r), rng.uniform(-r, r), -.02))
        if p.length > r: continue
        row = rng.choice(mix)
        flower(bm, rows, p, rng.uniform(.24, .46), row, 5 if row != HEATHER else 6, rng.uniform(.1, .14), rng)
    return finish(sc, name, bm, rows)

def pine(sc, name, seed, height):
    """Lone highland pine: short trunk + 5 stacked faceted cone tiers, dark green, sun-lit on the south-east."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); tube(bm, [Vector((0, 0, -.4)), Vector((0, 0, height * .4))], [.26, .16], 6); rows.mark(b, BARK)
    tiers = 5
    for i in range(tiers):
        t = i / tiers
        z0 = height * (.18 + .15 * i); z1 = z0 + height * (.36 - .03 * i)
        r = height * (.27 - .045 * i) * rng.uniform(.92, 1.08)
        poly = [(math.cos(k / 9 * 6.283 + i) * r * rng.uniform(.85, 1.1), math.sin(k / 9 * 6.283 + i) * r * rng.uniform(.85, 1.1)) for k in range(9)]
        b = rows.snap(); prism(bm, poly, z0, z1, taper=.08, lean=(rng.uniform(-.1, .1), rng.uniform(-.1, .1))); rows.mark(b, PINE, -.04 * i * 0)
    return finish(sc, name, bm, rows, z0=height * .15, z1=height)

def door_stone(sc, name, seed):
    return standing_stone(sc, name, seed, 4.4, 1.6, .95, carve=True)

def fallen_stone(sc, name, seed):
    """A toppled upright lying on its side (long axis Blender X), half sunk."""
    o = standing_stone(sc, name + "_tmp", seed, 4.8, 1.8, 1.0, carve=False)
    me = o.data
    R = Matrix.Rotation(math.radians(86), 4, 'Y')
    me.transform(R); me.transform(Matrix.Translation((2.2, 0, .1)))
    # re-shade after the rotation
    bm = bmesh.new(); bm.from_mesh(me)
    rows = Rows(bm); rows.map = {f: (lambda f: MOSS if f.normal.z > .6 and noise.noise(f.calc_center_median() * 1.2) > .1 else (LICHEN if f.normal.z > .5 else STONE)) for f in bm.faces}
    bpy.data.objects.remove(o, do_unlink=True)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- build + export
def makers(sc):
    return {
        "Stag_Upright_A": lambda: standing_stone(sc, "Stag_Upright_A", 101, 5.4, 2.0, 1.0),
        "Stag_Upright_B": lambda: standing_stone(sc, "Stag_Upright_B", 102, 6.4, 2.2, 1.1),
        "Stag_Upright_C": lambda: standing_stone(sc, "Stag_Upright_C", 103, 4.6, 1.8, .95),
        "Stag_Upright_D": lambda: standing_stone(sc, "Stag_Upright_D", 104, 5.0, 2.3, .9),
        "Stag_Upright_E": lambda: standing_stone(sc, "Stag_Upright_E", 105, 5.8, 1.9, 1.05),
        "Stag_DrumPost": lambda: drum_post(sc, "Stag_DrumPost", 111),
        "Stag_Drum": lambda: drum(sc, "Stag_Drum", 112),
        "Stag_FallenStone": lambda: fallen_stone(sc, "Stag_FallenStone", 113),
        "Stag_DoorStone": lambda: door_stone(sc, "Stag_DoorStone", 114),
        "Stag_Seal": lambda: seal_disc(sc, "Stag_Seal"),
        "Stag_SealInlay": lambda: seal_inlay(sc, "Stag_SealInlay"),
        "Stag_SealSurround": lambda: seal_surround(sc, "Stag_SealSurround", 121),
        "Stag_SealBank": lambda: seal_bank(sc, "Stag_SealBank", 122),
        "Stag_Relic": lambda: relic(sc, "Stag_Relic"),
        "Stag_Rock_A": lambda: shore_rock(sc, "Stag_Rock_A", 131, 1.6, 1.2, .8),
        "Stag_Rock_B": lambda: shore_rock(sc, "Stag_Rock_B", 132, .9, .7, .55, 2),
        "Stag_Rock_C": lambda: shore_rock(sc, "Stag_Rock_C", 133, 3.4, 2.4, 2.2, 4),
        "Stag_Grass_A": lambda: grass_clump(sc, "Stag_Grass_A", 141, .8, 9),
        "Stag_Grass_B": lambda: grass_clump(sc, "Stag_Grass_B", 142, .55, 6, .5),
        "Stag_Flowers_A": lambda: flower_clump(sc, "Stag_Flowers_A", 151, .8, 26, [FWHITE, FWHITE, FBUTTER]),
        "Stag_Flowers_B": lambda: flower_clump(sc, "Stag_Flowers_B", 152, .7, 22, [HEATHER, HEATHER, FWHITE]),
        "Stag_Flowers_C": lambda: flower_clump(sc, "Stag_Flowers_C", 153, .6, 18, [FBUTTER, FBUTTER, FWHITE]),
        "Stag_Pine_A": lambda: pine(sc, "Stag_Pine_A", 161, 7.5),
        "Stag_Pine_B": lambda: pine(sc, "Stag_Pine_B", 162, 5.5),
    }

def build(folder=None, only=None, export_now=False):
    sc = scene()
    made = []
    for n, mk in makers(sc).items():
        if only and n not in only: continue
        made.append(mk())
    x = 0
    for o in made:
        o.location = (x, 0, 0); x += max(3.0, o.dimensions.x + 1.5)
    if export_now and folder:
        for o in made: export(o, folder)
    return [(o.name, len(o.data.polygons), tuple(round(v, 2) for v in o.dimensions)) for o in made]

def export(obj, folder):
    vl = bpy.data.scenes[SCENE].view_layers[0]
    loc = obj.location.copy(); obj.location = (0, 0, 0)
    for o in bpy.data.scenes[SCENE].objects: o.select_set(False, view_layer=vl)
    obj.select_set(True, view_layer=vl)
    with bpy.context.temp_override(scene=bpy.data.scenes[SCENE], view_layer=vl, active_object=obj, selected_objects=[obj]):
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, obj.name + ".fbx"), use_selection=True,
            object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
            bake_space_transform=True, axis_forward="-Z", axis_up="Y",
            mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True, embed_textures=False, path_mode="STRIP")
    obj.location = loc

if OUT and not globals().get("STAG_LIVE"):
    print(build(OUT, export_now=True))
