# B8d Beyond the Painted Sky art: island skirts (eroded tapering undersides, moss drapes, hanging roots), bridges (hero
# arch bridge, arch bridges, stepping-slab causeway, the hidden cache bridge), the three projection anchors (obelisk frame +
# plinth dial with shape notches + sigil, rotating fork + aperture ring + lens), the Heart dais, the temple outline
# ribbons (uv.x = arrival time), the constellation marks, cloud billows and sheets, far floating islands, the cache mound
# with its east alcove (hidden temple seal) + seal slab, broken column stubs.
# CREATURE RULE: no birds, dragons, whales, faces or figures, not in clouds, rocks, carvings or marks. Geometry only.
# Live:      PS_OUT = r"<this folder>"; PS_LIVE = True; exec(open(r"<this file>").read()); build(PS_OUT, export_now=True)
# Own scene "PaintedSkyArtB8d" (never the user's scene). One FBX per asset next to this file.
#
# Gradient atlas PaintedSkyAtlas.png (PaintedSkyBuilder.AtlasRows; same 16 row SEMANTICS as the Stag/Guardian atlas so the
# reused Stag meshes recolour): v = row centre, u = light exposure. Export maps Blender (x,y,z) -> Unity (x,z,y): model in
# room coordinates with Blender +Y = room +Z (north), Blender Z = room height. Unity towards-light (-0.55, 0.42, -0.72)
# (low golden sun in the south-west) -> Blender (-0.55, -0.72, 0.42).
import bpy, bmesh, math, os, random, json
from mathutils import Vector, Matrix, noise

OUT = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() and __file__ else None
OUT = globals().get("PS_OUT", OUT)
SCENE = "PaintedSkyArtB8d"
SUN = Vector((-0.55, -0.72, 0.42)).normalized()
ROWS = 16
STONE, CARVING, LICHEN, MOSS, GRASS, WETSTONE, PINE, TIMBER, PALE, YGREEN, CUSHION, BRONZE, FOAM, CRUST, CRYSTAL, TIDE = range(16)
LAYOUT = json.load(open(os.path.join(OUT, "layout.json")))
ISL = {i["id"]: i for i in LAYOUT["islands"]}
CLOUD_Y = LAYOUT["cloudY"]

def scene():
    return bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)

def material():
    return bpy.data.materials.get("PaintedSkyAtlas") or bpy.data.materials.new("PaintedSkyAtlas")

def shade_u(n, z, z0, z1, extra=0.0):
    lit = max(0.0, n.dot(SUN))
    amb = 0.5 + 0.5 * n.z
    ao = 0.0 if z1 <= z0 else min(1.0, max(0.0, (z - z0) / (z1 - z0)))
    return min(0.98, max(0.02, 0.04 + 0.60 * lit + 0.16 * amb + 0.14 * ao + extra))

class Rows:
    def __init__(s, bm): s.bm = bm; s.map = {}; s.extra = {}; s.flat = set()
    def snap(s): return set(s.bm.faces)
    def mark(s, before, row, extra=0.0):
        for f in set(s.bm.faces) - before: s.map[f] = row; s.extra[f] = extra
    def __call__(s, f):
        r = s.map.get(f, STONE)
        return r(f) if callable(r) else r
    def ex(s, f):
        e = s.extra.get(f, 0.0)
        return e(f) if callable(e) else e

def _mesh_obj(sc, name, bm, smooth_angle=None):
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    o = bpy.data.objects.get(name)
    if o: bpy.data.objects.remove(o, do_unlink=True)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    me.materials.append(material())
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o

def finish(sc, name, bm, rows, z0=None, z1=None, recalc=True, smooth=False):
    if recalc: bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    zs = [v.co.z for v in bm.verts]
    z0 = min(zs) if z0 is None else z0
    z1 = max(zs) if z1 is None else z1
    rmap = {f: (rows(f), rows.ex(f)) for f in bm.faces}
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        r, ex = rmap[f]
        v = (r + 0.5) / ROWS
        c = f.calc_center_median()
        for l in f.loops:
            n = (l.vert.normal * .55 + f.normal * .45).normalized() if smooth else f.normal
            l[uv].uv = (shade_u(n, c.z if not smooth else l.vert.co.z, z0, z1, ex), v)
        f.smooth = smooth
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    return _mesh_obj(sc, name, bm)

def prism(bm, poly, z0, z1, taper=1.0, M=None, off=Vector(), top_poly=None):
    before = set(bm.faces)
    bot = [bm.verts.new(Vector((p[0], p[1], z0))) for p in poly]
    top = [bm.verts.new(Vector((p[0] * taper, p[1] * taper, z1))) for p in (top_poly or poly)]
    n = len(poly)
    for i in range(n):
        bm.faces.new((bot[i], bot[(i + 1) % n], top[(i + 1) % n], top[i]))
    bm.faces.new(list(reversed(bot))); bm.faces.new(top)
    new = set(bm.faces) - before
    if M is not None or off.length > 0:
        M = M or Matrix.Identity(3)
        for v in {v for f in new for v in f.verts}: v.co = M @ v.co + off
    return new

def box(bm, x0, x1, y0, y1, z0, z1, M=None, off=Vector()):
    return prism(bm, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, M=M, off=off)

def cyl(bm, r, z0, z1, sides=12, M=None, off=Vector(), taper=1.0):
    return prism(bm, [(math.cos(k / sides * 6.2832) * r, math.sin(k / sides * 6.2832) * r) for k in range(sides)], z0, z1, taper=taper, M=M, off=off)

def _ss(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

def _fbm(p, oct_=3):
    s, a, f = 0.0, 1.0, 1.0
    for _ in range(oct_):
        s += a * noise.noise(p * f); a *= .5; f *= 2.03
    return s

def tube(bm, pts, r0, r1, sides=6):
    """Tapered tube along pts (roots). Closed at the end with a point."""
    before = set(bm.faces)
    rings = []
    for k, p in enumerate(pts):
        t = k / (len(pts) - 1)
        d = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        a = d.orthogonal().normalized(); b = d.cross(a).normalized()
        r = r0 + (r1 - r0) * t
        rings.append([bm.verts.new(p + (a * math.cos(i / sides * 6.2832) + b * math.sin(i / sides * 6.2832)) * r) for i in range(sides)])
    for k in range(len(rings) - 1):
        for i in range(sides):
            bm.faces.new((rings[k][i], rings[k][(i + 1) % sides], rings[k + 1][(i + 1) % sides], rings[k + 1][i]))
    tip = bm.verts.new(pts[-1] + (pts[-1] - pts[-2]).normalized() * .15)
    for i in range(sides): bm.faces.new((rings[-1][i], rings[-1][(i + 1) % sides], tip))
    bm.faces.new(list(reversed(rings[0])))
    return set(bm.faces) - before

# ---------------------------------------------------------------- island outline (same function as PaintedSkyBuilder.Outline)
def outline_r(isl, th):
    p = isl["phase"]
    return 1 + isl["wob"] * (.5 * math.sin(3 * th + p) + .3 * math.sin(5 * th + 2 * p) + .2 * math.sin(2 * th + 3 * p))

def edge_point(isl, th, off=0.0):
    """Island edge at parameter angle th (ellipse param), pushed `off` metres outward along the ellipse normal."""
    r = outline_r(isl, th)
    x = isl["x"] + math.cos(th) * isl["rx"] * r
    z = isl["z"] + math.sin(th) * isl["rz"] * r
    n = Vector((math.cos(th) / isl["rx"], math.sin(th) / isl["rz"], 0)).normalized()
    return Vector((x + n.x * off, z + n.y * off, 0)), n

# ---------------------------------------------------------------- island skirts
# Dense ring grid (0.4 m around, ~0.33 m down) displaced like the Guardian gorge kit: voronoi rock columns that jut their own
# amount, recessed joints, fbm; a rounded turf lip buried under the terrain edge; the body hangs in LOBES (the bottom depth
# varies round the island, 5.5-10 m) and tapers inward; decimated. Rows: turf lip, a few moss curtains, pale lit rock with
# soft strata (u varied, not row switched: no checkerboard), dark violet underside. Roots hang from under the lip.
def skirt_profile(t, lobe):
    """Outward offset (m) at normalised depth t (0 top .. 1 bottom) for a lobe factor 0..1 (1 = fat hanging lobe)."""
    if t < .02: return -.7 + t / .02 * 1.0                  # buried under the turf edge -> lip
    if t < .08: return .3 + .2 * math.sin((t - .02) / .06 * math.pi)
    k = (t - .08) / .92
    return .3 - (4.5 - 2.0 * lobe) * k ** (1.35 - .35 * lobe)

def skirt(sc, name, iid, seed, isl=None, zscale=1.0, top=None):
    cap = isl is not None
    isl = isl or ISL[iid]; rng = random.Random(seed)
    off = Vector((seed * .31, seed * .17, seed * .07))
    per = 2 * math.pi * (isl["rx"] + isl["rz"]) / 2
    NA = max(96, int(per / .4))
    NZ = 34
    bm = bmesh.new(); rows = Rows(bm)
    grid = []
    for i in range(NA):
        th = i / NA * 2 * math.pi
        p, n = edge_point(isl, th, 0)
        arc = th * per / (2 * math.pi)
        lobe = _ss(-.35, .55, noise.noise(Vector((math.cos(th) * 1.6, math.sin(th) * 1.6, 0)) + off))
        bottom = -(5.2 + 4.6 * lobe)
        col = []
        for j in range(NZ):
            t = j / (NZ - 1)
            dy = (-.03 if cap else -.12) if j == 0 else -.05 + (bottom + .05) * t ** 1.08
            o = skirt_profile(t, lobe)
            if t > .04:
                dist, pts = noise.voronoi(Vector((arc * .32, dy * .22, seed * .1)), distance_metric="DISTANCE")
                cell = pts[0]
                jut = .55 * noise.noise(Vector((cell.x * 7.1, cell.y * 5.3, cell.z * 3.7)))
                joint = -.45 * (1 - _ss(.0, .14, dist[1] - dist[0]))
                rough = .3 * _fbm(Vector((arc * .35, dy * .3, 0)) + off) + .1 * noise.noise(Vector((arc * 1.3, dy * 1.1, 2)) + off)
                w = _ss(.04, .12, t)
                o += w * (jut + joint + rough) - (abs(jut) * .6) * _ss(.55, 1.0, t)
            col.append(bm.verts.new(Vector((p.x + n.x * o, p.y + n.y * o, dy))))
        grid.append(col)
    for i in range(NA):
        a, b = grid[i], grid[(i + 1) % NA]
        for j in range(NZ - 1):
            bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    # close the bottom: pull the last ring to a lumpy point under the centre
    tip = bm.verts.new(Vector((isl["x"] + .4, isl["z"] - .3, -10.25)))
    for i in range(NA): bm.faces.new((grid[i][-1], tip, grid[(i + 1) % NA][-1]))
    for i in range(NA):                                         # last ring halfway to the centre (no wide flat disk)
        v = grid[i][-1]; v.co.x = isl["x"] + (v.co.x - isl["x"]) * .35; v.co.y = isl["z"] + (v.co.y - isl["z"]) * .35
        v.co.z = max(v.co.z - .8, -10.2)
    if cap: bm.faces.new([grid[i][0] for i in range(NA)])        # far islands: the turf top. Room islands: open (the terrain is the top; a cap 2 cm over it z-fought)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # decimate (Blender collapse) to budget
    me = bpy.data.meshes.new(name + "_tmp"); bm.to_mesh(me); bm.free()
    tmp = bpy.data.objects.new(name + "_tmp", me); sc.collection.objects.link(tmp)
    mod = tmp.modifiers.new("dec", "DECIMATE"); mod.ratio = .45; mod.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    bm = bmesh.new(); bm.from_object(tmp, dg)
    bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.meshes.remove(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    rows = Rows(bm)
    curtains = [(rng.uniform(0, 2 * math.pi), rng.uniform(.12, .3), rng.uniform(1.0, 2.6)) for _ in range(int(per / 7))]
    def row(f):
        c = f.calc_center_median(); nz = f.normal.z
        if c.z > -.1: return GRASS
        th = math.atan2((c.y - isl["z"]) / isl["rz"], (c.x - isl["x"]) / isl["rx"])
        if c.z > -.45: return GRASS if nz > -.3 else MOSS
        for a0, wid, L in curtains:                                  # a few moss curtains hanging from the lip
            da = abs((th - a0 + math.pi) % (2 * math.pi) - math.pi)
            if da < wid and c.z > -.45 - L * (1 - da / wid * .6): return MOSS
        if nz > .5 and c.z > -3.0: return MOSS                       # ledges carry moss
        if c.z < -5.5: return WETSTONE
        return STONE
    rmap = {f: row(f) for f in bm.faces}
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        r = rmap[f]; v = (r + .5) / ROWS
        for l in f.loops:
            p = l.vert.co
            nn = (l.vert.normal * .6 + f.normal * .4).normalized()
            strata = .07 * math.sin(p.z * 2.4 + 2.0 * noise.noise(Vector((p.x * .15, p.y * .15, 0)) + off))
            ex = strata - (.12 * _ss(-2.5, -6.5, p.z) if r == STONE else 0)
            l[uv].uv = (shade_u(nn, p.z, -8, 0, ex), v)
    for f in bm.faces: f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.link_faces[0].normal.angle(e.link_faces[1].normal) > math.radians(55): e.smooth = False
    # hanging roots under the lip (own rows, flat-shaded)
    nroot = int(per / 4.0)
    for k in range(nroot):
        th = rng.uniform(0, 2 * math.pi)
        p, n = edge_point(isl, th, .25)
        start = Vector((p.x, p.y, -.35))
        L = rng.uniform(1.4, 3.4); pts = [start]
        for s in range(1, 6):
            t = s / 5
            pts.append(start + n * (.3 * math.sin(t * 2.5) + rng.uniform(-.05, .05)) + Vector((rng.uniform(-.12, .12), rng.uniform(-.12, .12), -L * t)))
        before = set(bm.faces)
        tube(bm, pts, rng.uniform(.09, .13), .05)
        for f in set(bm.faces) - before:
            f.smooth = False
            for l in f.loops: l[uv].uv = (shade_u(f.normal, -1, -8, 0, .05), (TIMBER + .5) / ROWS)
    if zscale != 1.0:
        for v in bm.verts: v.co.z *= zscale
    if top: top(bm, uv)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    return _mesh_obj(sc, name, bm)

# ---------------------------------------------------------------- bridges
def bridge(sc, name, bid):
    br = next(b for b in LAYOUT["bridges"] if b["id"] == bid)
    A = Vector((br["ax"], br["az"], 0)); B = Vector((br["bx"], br["bz"], 0))
    L = (B - A).length; d = (B - A).normalized(); s = Vector((-d.y, d.x, 0)); w = br["w"]
    hidden = br["kind"] == "hidden"
    M = Matrix(((d.x, s.x, 0), (d.y, s.y, 0), (0, 0, 1)))     # local x along the bridge, y across
    rng = random.Random(len(bid) * 31 + ord(bid[0]))
    bm = bmesh.new(); rows = Rows(bm)
    def B_(x0, x1, y0, y1, z0, z1, row, extra=0.0):
        b = rows.snap(); box(bm, x0, x1, y0, y1, z0, z1, M=M, off=A); rows.mark(b, row, extra)
    top = .04
    if br["kind"] == "slabs":
        x = 0.0
        while x < L - .05:
            ln = min(L - x, rng.uniform(1.9, 2.5))
            j = rng.uniform(-.25, .25)
            b = rows.snap()
            prism(bm, [(x + .02, -w / 2 + j * .3), (x + ln - .02, -w / 2 - j * .2), (x + ln - .02, w / 2 + j * .2), (x + .02, w / 2 - j * .3)], -.45, top + rng.uniform(-.015, .015), M=M, off=A)
            rows.mark(b, PALE if rng.random() < .5 else STONE, rng.uniform(-.05, .05))
            if .8 < x < L - 2.5:                                            # stubby rock pier under every slab
                b = rows.snap(); cyl(bm, rng.uniform(.75, 1.0), -5.5, -.4, 7, off=A + d * (x + ln / 2) + s * rng.uniform(-.3, .3), taper=1.25); rows.mark(b, WETSTONE)
            x += ln
        for side in (-1, 1):                                                # low curb stones (parapet) on both sides
            x = 0.0
            while x < L - .1:
                ln = min(L - x, rng.uniform(1.2, 1.9))
                B_(x + .05, x + ln - .05, side * (w / 2 - .32), side * (w / 2 + .05), top - .1, top + .55 + rng.uniform(-.05, .05), STONE if rng.random() < .7 else LICHEN, .03)
                x += ln
        return finish(sc, name, bm, rows)
    # arch bridge: deck slab, parapets with posts + gold caps, voussoir spandrels with an arch underside
    B_(0, L, -w / 2, w / 2, -.55, top, PALE, .05)
    for side in (-1, 1):
        y0, y1 = (w / 2 - .34, w / 2 + .06) if side > 0 else (-w / 2 - .06, -w / 2 + .34)
        B_(0, L, y0, y1, top, top + .62, STONE, .02)
        B_(0, L, y0 - .05, y1 + .05, top + .62, top + .74, LICHEN, .06)       # coping
        n = max(2, int(L / 3.2))
        for k in range(n + 1):
            x = min(L - .3, max(.3, k * L / n))
            B_(x - .28, x + .28, y0 - .08, y1 + .08, top - .2, top + 1.0, STONE, .04)
            B_(x - .22, x + .22, y0 - .04, y1 + .04, top + 1.0, top + 1.12, BRONZE, .1)
    # arch: underside depth profile (deep at the abutments, shallow at mid-span), voussoir seams as carving rows
    N = max(8, int(L / .8))
    def under(t): return -.75 - (4.2 if not hidden else 2.6) * (1 - math.sin(math.pi * t)) ** 1.6
    for k in range(N):
        t0, t1 = k / N, (k + 1) / N
        z0a, z1a = under(t0), under(t1)
        b = rows.snap()
        pts = [(t0 * L, -w / 2 + .15), (t1 * L, -w / 2 + .15), (t1 * L, w / 2 - .15), (t0 * L, w / 2 - .15)]
        vs_b = [bm.verts.new(M @ Vector((p[0], p[1], z0a if i in (0, 3) else z1a)) + A) for i, p in enumerate(pts)]
        vs_t = [bm.verts.new(M @ Vector((p[0], p[1], -.55)) + A) for p in pts]
        for i in range(4): bm.faces.new((vs_b[i], vs_b[(i + 1) % 4], vs_t[(i + 1) % 4], vs_t[i]))
        bm.faces.new(list(reversed(vs_b))); bm.faces.new(vs_t)
        rows.mark(b, STONE if k % 2 else LICHEN, .0)
        # arch ring stones (voussoirs) proud of the spandrel on both faces
        for side in (-1, 1):
            b = rows.snap()
            yy0, yy1 = (w / 2 - .15, w / 2 + .03) if side > 0 else (-w / 2 - .03, -w / 2 + .15)
            q = [(t0 * L + .02, z0a - .03), (t1 * L - .02, z1a - .03), (t1 * L - .02, z1a + .5), (t0 * L + .02, z0a + .5)]
            vb = [bm.verts.new(M @ Vector((x, yy0, z)) + A) for x, z in q]; vf = [bm.verts.new(M @ Vector((x, yy1, z)) + A) for x, z in q]
            for i in range(4): bm.faces.new((vb[i], vb[(i + 1) % 4], vf[(i + 1) % 4], vf[i]))
            bm.faces.new(list(reversed(vb))); bm.faces.new(vf)
            rows.mark(b, PALE if k % 2 else STONE, .04)
    # moss hanging under the arch crown + a key stone with a gold star at mid-span
    for side in (-1, 1):
        B_(L / 2 - .45, L / 2 + .45, side * (w / 2 + .05) - .1, side * (w / 2 + .05) + .1, -1.1, -.35, BRONZE, .12)
    for k in range(int(L / 2.2)):
        t = rng.uniform(.25, .75); x = t * L
        B_(x - .3, x + .3, -w / 2 + .3, w / 2 - .3, under(t) - rng.uniform(.4, 1.1), under(t) + .05, MOSS, .1)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- anchors
def mark_shape(kind, cx, cy, s):
    """Footprint polygons (xy) of a sigil/notch shape, size s."""
    if kind == "tri":
        return [[(cx + s * math.cos(math.pi / 2 + k * 2.094), cy + s * math.sin(math.pi / 2 + k * 2.094)) for k in range(3)]]
    if kind == "dia":
        return [[(cx, cy + s), (cx + s * .72, cy), (cx, cy - s), (cx - s * .72, cy)]]
    out = []                                                                    # ring of five dots
    for k in range(5):
        a = math.pi / 2 + k * 2 * math.pi / 5
        out.append([(cx + s * .78 * math.cos(a) + s * .27 * math.cos(q * .785), cy + s * .78 * math.sin(a) + s * .27 * math.sin(q * .785)) for q in range(8)])
    return out

RING_Y = 5.0

def stop_yaws(an):
    """Yaw (deg, Unity: 0 = +z north, clockwise to +x) and pitch (deg up) from the ring centre to each stop's mark."""
    out = []
    for mid in an["stops"]:
        m = next(x for x in LAYOUT["marks"] if x["id"] == mid)
        dx, dz, dy = m["x"] - an["x"], m["z"] - an["z"], m["y"] - RING_Y
        out.append((math.degrees(math.atan2(dx, dz)), math.degrees(math.atan2(dy, math.hypot(dx, dz)))))
    return out

def aperture_fork(sc, name):
    """Rotating part (pivot = axle foot on the dial, local +Y = Unity +Z = aim). Axle column, pointer arm over the dial,
    fork arms holding the ring pivots at the ring's horizontal diameter (ring centre local z = RING_Y - 1.05)."""
    bm = bmesh.new(); rows = Rows(bm)
    h = RING_Y - 1.05
    b = rows.snap(); cyl(bm, .28, 0, h - 1.55, 10); rows.mark(b, STONE, .05)
    b = rows.snap(); box(bm, -.12, .12, 0, 1.25, .1, .26); rows.mark(b, BRONZE, .15)      # pointer
    b = rows.snap(); box(bm, -.18, .18, 1.0, 1.32, .1, .26); rows.mark(b, BRONZE, .15)
    b = rows.snap(); box(bm, -1.62, 1.62, -.2, .2, h - 1.75, h - 1.45); rows.mark(b, STONE, .05)   # fork yoke
    for sx in (-1, 1):
        b = rows.snap(); box(bm, sx * 1.5 - .14, sx * 1.5 + .14, -.18, .18, h - 1.5, h + .2); rows.mark(b, PALE, .05)
        b = rows.snap(); cyl(bm, .2, -.25, .25, 10, M=Matrix.Rotation(math.radians(90), 3, "Y"), off=Vector((sx * 1.42, 0, h))); rows.mark(b, BRONZE, .12)
    return finish(sc, name, bm, rows)

def lens(sc, name):
    """The aperture lens: a slightly domed disc inside the ring (own renderer: glows when aligned)."""
    bm = bmesh.new(); rows = Rows(bm)
    N = 24; c0 = bm.verts.new(Vector((0, .1, 0))); c1 = bm.verts.new(Vector((0, -.1, 0)))
    ring = [bm.verts.new(Vector((math.cos(i / N * 6.2832) * 1.06, 0, math.sin(i / N * 6.2832) * 1.06))) for i in range(N)]
    for i in range(N):
        bm.faces.new((ring[i], ring[(i + 1) % N], c0)); bm.faces.new((ring[(i + 1) % N], ring[i], c1))
    for f in bm.faces: rows.map[f] = CRYSTAL; rows.extra[f] = .25
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- the Heart dais (central island)
# ---------------------------------------------------------------- the temple outline (ribbons; uv.x = arrival 0..1)
def outline(sc, name, width):
    o = LAYOUT["outline"]; Z = o["z"]; y0 = o["y0"]; y1 = o["y1"]; W = o["halfWidth"]
    segs = []   # (polyline [(x,y)], t0, t1)
    for k, (yy, hw) in enumerate(((y0, W), (y0 + 1.2, W - 1.0), (y0 + 2.4, W - 2.0))):
        for sg in (-1, 1): segs.append(([(0, yy), (sg * hw, yy)], .00 + k * .05, .14 + k * .05))
    ycol0, ycol1 = y0 + 2.4, y0 + 13.6
    for k, x in enumerate((2.2, 6.4, 10.4)):
        for sg in (-1, 1): segs.append(([(sg * x, ycol0), (sg * x, ycol1)], .26 + k * .04, .52 + k * .04))
    for k, yy in enumerate((ycol1 + .2, ycol1 + 1.5)):
        for sg in (-1, 1): segs.append(([(0, yy), (sg * (W - 1.2), yy)], .58 + k * .04, .72 + k * .04))
    ped0 = ycol1 + 1.5; apex = y1 - 1.4
    for sg in (-1, 1): segs.append(([(sg * (W - 1.2), ped0), (0, apex)], .74, .92))
    segs.append(([(0, apex), (0, y1)], .92, 1.0))
    # door: an arch between the middle columns
    for sg in (-1, 1): segs.append(([(sg * 1.3, ycol0), (sg * 1.3, ycol0 + 4.2), (sg * .9, ycol0 + 5.2), (0, ycol0 + 5.6)], .4, .6))
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify()
    for pts, t0, t1 in segs:
        P = [Vector((x, Z, y)) for x, y in pts]
        L = sum((P[i + 1] - P[i]).length for i in range(len(P) - 1)); acc = 0
        for i in range(len(P) - 1):
            a, b = P[i], P[i + 1]; d = (b - a).normalized(); nrm = Vector((-d.z, 0, d.x))
            ta = t0 + (t1 - t0) * acc / L; acc += (b - a).length; tb = t0 + (t1 - t0) * acc / L
            ext = d * width * .5
            q = [bm.verts.new(a - ext - nrm * width / 2), bm.verts.new(b + ext - nrm * width / 2), bm.verts.new(b + ext + nrm * width / 2), bm.verts.new(a - ext + nrm * width / 2)]
            f = bm.faces.new(q)
            for l, (u, v) in zip(f.loops, ((ta, 0), (tb, 0), (tb, 1), (ta, 1))): l[uv].uv = (u, v)
    for f in bm.faces:
        if f.normal.y > 0: f.normal_flip()
    return _mesh_obj(sc, name, bm)

# ---------------------------------------------------------------- constellation marks (uv.x 0, uv.y soft across)
def mark(sc, name, mid):
    m = next(x for x in LAYOUT["marks"] if x["id"] == mid); s = m["size"] / 2
    C = Vector((m["x"], m["z"], m["y"]))
    if mid == "tri": stars = [(math.cos(math.pi / 2 + k * 2.094) * s, math.sin(math.pi / 2 + k * 2.094) * s) for k in range(3)]
    elif mid == "dia": stars = [(0, s), (s * .7, 0), (0, -s), (-s * .7, 0)]
    else: stars = [(math.cos(math.pi / 2 + k * 1.2566) * s * .85, math.sin(math.pi / 2 + k * 1.2566) * s * .85) for k in range(5)]
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify()
    def quad(pts, uvs):
        f = bm.faces.new([bm.verts.new(C + Vector((x, 0, y))) for x, y in pts])
        for l, q in zip(f.loops, uvs): l[uv].uv = q
    n = len(stars)
    if mid == "ring":                                                           # B10: a true ring (arcs), it read as a pentagon
        R = s * .85; gap = .7 / R; segs = 5
        for i in range(n):
            a0 = math.pi / 2 + i * 1.2566 + gap; a1 = math.pi / 2 + (i + 1) * 1.2566 - gap
            for k in range(segs):
                t0 = a0 + (a1 - a0) * k / segs; t1 = a0 + (a1 - a0) * (k + 1) / segs
                pi_ = [(math.cos(t) * (R + o), math.sin(t) * (R + o)) for t, o in ((t0, -.2), (t1, -.2), (t1, .2), (t0, .2))]
                quad(pi_, [(0, 0), (0, 0), (0, 1), (0, 1)])
    else:
      for i in range(n):
        a, b = Vector(stars[i]), Vector(stars[(i + 1) % n]); d = (b - a).normalized(); nn = Vector((-d.y, d.x)) * .2
        a2, b2 = a + d * .7, b - d * .7
        quad([a2 - nn, b2 - nn, b2 + nn, a2 + nn], [(0, 0), (0, 0), (0, 1), (0, 1)])
    for x, y in stars:                                                          # soft star discs (centre v .5, rim v 0)
        N = 14; r = .75
        cv = bm.verts.new(C + Vector((x, 0, y)))
        rim = [bm.verts.new(C + Vector((x + math.cos(k / N * 6.2832) * r, 0, y + math.sin(k / N * 6.2832) * r))) for k in range(N)]
        for k in range(N):
            f = bm.faces.new((cv, rim[k], rim[(k + 1) % N]))
            for l, q in zip(f.loops, ((0, .5), (0, 0), (0, 0))): l[uv].uv = q
    for f in bm.faces:
        if f.normal.y > 0: f.normal_flip()
    return _mesh_obj(sc, name, bm)

# ---------------------------------------------------------------- clouds
# ---------------------------------------------------------------- far floating islands (visual only; local origin)
def far_island(sc, name, r, seed, ruin=True):
    """A small floating island far out (visual only, local origin): the skirt kit on a fake outline, depth scaled with r,
    turf top + one or two broken column stubs."""
    isl = {"x": 0.0, "z": 0.0, "rx": r, "rz": r * .85, "wob": .07, "phase": seed * .7}
    rng = random.Random(seed)
    def top(bm, uv):
        if not ruin: return
        for k in range(rng.randint(1, 2)):
            a = rng.uniform(0, 6.283); p = Vector((math.cos(a) * r * .4, math.sin(a) * r * .35, 0))
            hh = rng.uniform(1.0, 2.4) * r / 4.5
            before = set(bm.faces); cyl(bm, .32 * r / 4.5, -.05, hh, 10, off=p)
            for f in set(bm.faces) - before:
                f.smooth = False
                for l in f.loops: l[uv].uv = (shade_u(f.normal, 1, -8, 0, .05), (PALE + .5) / ROWS)
    return skirt(sc, name, None, seed, isl=isl, zscale=max(.35, r / 7.0), top=top)

# ---------------------------------------------------------------- cache mound with the east alcove (hidden temple)
def cache_mound(sc, name):
    """Rock mound on the cache island, origin = cache position (room), alcove opening faces +x (east). The alcove's
    carved surround is part of this mesh (the builder names the piece 'Temple seal surround')."""
    cx = LAYOUT["cache"]
    bm = bmesh.new(); rows = Rows(bm)
    off = Vector((7, 3, 0))
    NA, NZ = 44, 15
    rings = []
    for j in range(NZ):
        t = j / (NZ - 1); z = -.3 + t * 4.7
        shelf = .10 * (1 - min(1, abs(((z + .2) % 1.15) - .2) / .2))            # 2-3 stepped rock shelves (strata ledges)
        rr = []
        for i in range(NA):
            a = i / NA * 2 * math.pi; ca, sa = math.cos(a), math.sin(a)
            r = (3.6 - 2.0 * t ** 1.7) * (1 - shelf)
            r *= 1 + .24 * noise.noise(Vector((ca * 1.1, sa * 1.1, t * 1.3)) + off) + .07 * noise.noise(Vector((ca * 3.7, sa * 3.7, t * 4)) + off * 2)
            x = ca * r - .9; y = sa * r * (.85 if sa > 0 else .74)                  # south side pulled in (reveal path)
            if x > 1.55 and z < 3.95: x = 1.55 + (x - 1.55) * .15                   # flat east face for the carved surround
            rr.append(bm.verts.new(Vector((x, y, z))))
        rings.append(rr)
    for j in range(NZ - 1):
        for i in range(NA):
            bm.faces.new((rings[j][i], rings[j][(i + 1) % NA], rings[j + 1][(i + 1) % NA], rings[j + 1][i]))
    topv = bm.verts.new(Vector((-.9, 0, 4.55)))
    for i in range(NA): bm.faces.new((rings[-1][i], rings[-1][(i + 1) % NA], topv))
    bm.faces.new(list(reversed(rings[0])))
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(7), verts=bm.verts, edges=bm.edges)   # chunky rock facets
    bmesh.ops.triangulate(bm, faces=bm.faces)
    def row(f):
        c = f.calc_center_median()
        if f.normal.z > .62 and c.z > 3.0: return MOSS                            # grass cap
        if f.normal.z > .5: return LICHEN                                       # mossy ledges
        n = noise.noise(Vector((c.x * .45, c.y * .45, c.z * .3)) + off)
        return WETSTONE if n > .28 else (PALE if n < -.3 else STONE)
    for f in bm.faces: rows.map[f] = row(f)
    # boulders slumped against the mound (W, N, S), broken silhouette instead of a dome
    for (bx, by, br, bh, sd) in ((-3.9, 1.6, 1.5, 1.2, 1), (-3.3, -2.0, 1.0, .9, 2), (-1.2, 3.2, 1.0, .8, 3), (.4, 3.0, .9, .7, 4), (-4.4, -.6, .8, 1.6, 5)):
        before = set(bm.faces)
        res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=br)
        for v in res["verts"]:
            q = v.co.copy(); n = noise.noise(q * .9 + Vector((sd * 3.1, sd, 0)))
            v.co = Vector((q.x * (1 + .25 * n), q.y * (1 + .2 * n), max(-.35, q.z * bh / br * (1 + .15 * n)))) + Vector((bx, by, bh * .45))
        for f in set(bm.faces) - before:
            f.smooth = False
            rows.map[f] = MOSS if f.normal.z > .7 else (WETSTONE if sd % 2 else STONE)
    # carved surround on the east face: jambs, lintel with a stepped key band (geometric), threshold, dark recess
    def B_(x0, x1, y0, y1, z0, z1, row, ex=0.0):
        b = rows.snap(); box(bm, x0, x1, y0, y1, z0, z1); rows.mark(b, row, ex)
    B_(.9, 2.0, -1.0, 1.0, -.3, 3.2, CARVING)                                # recess back (dark)
    for s in (-1, 1):
        B_(1.6, 2.5, s * 1.0 - .35, s * 1.0 + .35, -.3, 3.2, PALE, .05)
        B_(2.2, 2.7, s * 1.3 - .25, s * 1.3 + .25, -.3, 3.6, STONE, .05)
    B_(1.6, 2.75, -1.6, 1.6, 3.2, 3.9, PALE, .06)
    for k in range(5):
        y = -1.0 + k * .5
        B_(2.7, 2.85, y - .17, y + .17, 3.35 + .12 * (k % 2), 3.7 + .12 * (k % 2), BRONZE, .12)
    B_(1.6, 3.5, -1.5, 1.5, -.3, .12, PALE, -.02)
    return finish(sc, name, bm, rows)

def seal(sc, name):
    """Seal slab in the alcove opening (origin bottom centre, faces +x): stone with gold concentric ring + triangle."""
    bm = bmesh.new(); rows = Rows(bm)
    B = lambda *a: box(bm, *a)
    b = rows.snap(); box(bm, -.16, .16, -.68, .68, 0, 3.05); rows.mark(b, STONE, .02)
    for r_, row, pr in ((.55, CARVING, .03), (.42, BRONZE, .06), (.22, PALE, .09)):
        b = rows.snap(); box(bm, .16, .16 + pr, -r_, r_, 1.55 - r_, 1.55 + r_); rows.mark(b, row, .1)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- broken column stubs (temple echo on the islands)
def column_stub(sc, name, seed, h):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); box(bm, -.75, .75, -.75, .75, -.3, .35); rows.mark(b, STONE, .02)
    b = rows.snap(); cyl(bm, .52, .35, h, 14, taper=.94); rows.mark(b, PALE, .04)
    for v in [v for v in bm.verts if v.co.z > h - .01]:
        v.co.z -= rng.uniform(0, .45) * (1 + v.co.x)                             # broken slanted top
    b = rows.snap(); cyl(bm, .56, .35, .5, 14); rows.mark(b, BRONZE, .08)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- build + export
# ---------------------------------------------------------------- B10 helpers
def annulus(bm, r0, r1, z0, z1, N=40, off=Vector(), a0=0.0, a1=None):
    """Flat ring (or ring sector a0..a1 rad) between radii r0..r1, z0..z1, closed solid."""
    full = a1 is None
    a1 = 2 * math.pi if full else a1
    n = N if full else max(2, int(N * (a1 - a0) / (2 * math.pi)) + 1)
    vs = []
    for i in range(n if full else n + 1):
        a = a0 + (a1 - a0) * i / n; c, s = math.cos(a), math.sin(a)
        vs.append([bm.verts.new(Vector((c * r, s * r, z)) + off) for r, z in ((r0, z0), (r1, z0), (r1, z1), (r0, z1))])
    before = set(bm.faces)
    rng_ = range(n) if full else range(n)
    for i in rng_:
        a, b = vs[i], vs[(i + 1) % len(vs)]
        for k in range(4): bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    if not full:
        bm.faces.new(list(reversed(vs[0]))); bm.faces.new(vs[-1])
    return set(bm.faces) - before

ANCHOR_STYLE = {"A": ("obelisk", "bars"), "B": ("arch", "chevrons"), "C": ("obelisk", "chevrons")}

def anchor(sc, name, aid):
    """B10 anchor: weathered two-step plinth with the dial (notches, sigil, capstan - unchanged) carrying an elegant carved
    frame: two tapered obelisk posts (base moulding, cornice, inset carved panels, bronze bands, capitals). Variant
    'obelisk' (A, C): flat lintel + stepped pediment + gilded pyramidions on the posts; variant 'arch' (B): a round arch of
    voussoirs with a bronze keystone and finial. The ring pivot (RING_Y) and interaction point are unchanged; the
    collider stays the v04 mesh (Ps_AnchorCol_<id>)."""
    an = next(a for a in LAYOUT["anchors"] if a["id"] == aid)
    style, motif = ANCHOR_STYLE.get(aid, ("obelisk", "bars"))
    C = Vector((an["x"], an["z"], 0)); f = math.radians(an["face"])
    fd = Vector((math.sin(f), math.cos(f), 0)); sd = Vector((fd.y, -fd.x, 0))
    M = Matrix(((sd.x, fd.x, 0), (sd.y, fd.y, 0), (0, 0, 1)))
    bm = bmesh.new(); rows = Rows(bm)
    def P_(poly, z0, z1, row, extra=0.0, top=None):
        b = rows.snap(); prism(bm, poly, z0, z1, M=M, off=C, top_poly=top); rows.mark(b, row, extra)
    def B_(x0, x1, y0, y1, z0, z1, row, extra=0.0, taper=1.0):
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        poly = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        top = None if taper == 1.0 else [(cx + (x - cx) * taper, cy + (y - cy) * taper) for x, y in poly]
        P_(poly, z0, z1, row, extra, top)
    def weathered(seed):
        def fn(face):
            c = face.calc_center_median(); n = face.normal
            m = noise.noise(c * .6 + Vector((seed, 3, 1)))
            if n.z > .6: return LICHEN if m > .15 else (MOSS if m < -.45 else STONE)
            return LICHEN if m > .5 else STONE
        return fn
    # plinth (two steps, weathered tops) + chipped corner blocks
    B_(-2.2, 2.2, -2.2, 2.2, -.4, .3, weathered(1), -.02)
    B_(-1.75, 1.75, -1.75, 1.75, .3, .9, PALE, .02)
    B_(-1.82, 1.82, -1.82, 1.82, .78, .9, STONE, .06)                                    # top lip moulding
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        B_(sx * 2.2 - .28 * (sx > 0), sx * 2.2 + .28 * (sx < 0), sy * 2.2 - .28 * (sy > 0), sy * 2.2 + .28 * (sy < 0), .3, .42, MOSS, .02)
    for sx in (-1, 1):
        X = sx * 1.85
        B_(X - .62, X + .62, -.62, .62, .9, 1.22, STONE, .02)                               # base block
        B_(X - .56, X + .56, -.56, .56, 1.22, 1.4, PALE, .06, taper=.94)                    # moulding
        B_(X - .64, X + .64, -.64, .64, 1.4, 1.58, STONE, .08, taper=.8)                    # cornice (chamfered)
        H0, H1, w0, w1 = 1.58, 8.5, .44, .32
        P_([(X - w0, -w0), (X + w0, -w0), (X + w0, w0), (X - w0, w0)], H0, H1, PALE, .03,
           top=[(X - w1, -w1), (X + w1, -w1), (X + w1, w1), (X - w1, w1)])
        def hw(z): return w0 + (w1 - w0) * (z - H0) / (H1 - H0)
        for zb in (3.0, 7.2):                                                            # bronze bands
            B_(X - hw(zb) - .05, X + hw(zb) + .05, -hw(zb) - .05, hw(zb) + .05, zb, zb + .18, BRONZE, .1)
        # inset panels on the approach and back faces: raised pale frame strips + a dark sunken field + motif
        for fy in (-1, 1):
            for z0, z1 in ((1.8, 2.85), (3.35, 7.0)):
                def face_y(z, proud): return fy * (hw(z) + proud)
                def strip(xa, xb, za, zb, proud, row, extra):
                    yy0, yy1 = sorted((face_y(za, -.02), face_y(za, proud))); yt0, yt1 = sorted((face_y(zb, -.02), face_y(zb, proud)))
                    P_([(X + xa, yy0), (X + xb, yy0), (X + xb, yy1), (X + xa, yy1)], za, zb, row, extra,
                       top=[(X + xa, yt0), (X + xb, yt0), (X + xb, yt1), (X + xa, yt1)])
                k = hw(z1) / w0; e = .27 * k
                strip(-e - .07, -e, z0, z1, .06, PALE, .1); strip(e, e + .07, z0, z1, .06, PALE, .1)
                strip(-e, e, z0, z0 + .07, .06, PALE, .1); strip(-e, e, z1 - .07, z1, .06, PALE, .1)
                strip(-e, e, z0 + .07, z1 - .07, .015, CARVING, .02)
                if z1 - z0 > 2:                                                          # motif on the tall panel
                    if motif == "bars":
                        strip(-.04, .04, z0 + .35, z1 - .35, .05, BRONZE, .12)
                        for zz in (z0 + .9, (z0 + z1) / 2, z1 - .9):
                            strip(-.14, .14, zz - .04, zz + .04, .05, BRONZE, .12)
                    else:                                                                # stepped ladder of bars, narrowing upwards
                        for j in range(5):
                            zz = z0 + .45 + j * (z1 - z0 - .9) / 4; wd = .2 - .03 * j
                            strip(-wd, wd, zz - .045, zz + .045, .05, BRONZE, .12)
        B_(X - .4, X + .4, -.4, .4, H1, H1 + .25, STONE, .04)                               # capital
        B_(X - .5, X + .5, -.5, .5, H1 + .25, H1 + .45, PALE, .08, taper=.9)
    if style == "obelisk":
        B_(-2.6, 2.6, -.55, .55, 8.95, 9.5, STONE, .04)
        B_(-2.45, 2.45, -.6, .6, 9.5, 9.62, BRONZE, .12)
        B_(-1.3, 1.3, -.46, .46, 9.62, 9.95, PALE, .05)                                     # stepped pediment
        B_(-.7, .7, -.4, .4, 9.95, 10.25, STONE, .05)
        for sx in (-1, 1):
            X = sx * 1.85
            B_(X - .34, X + .34, -.34, .34, 9.62, 10.7, PALE, .05, taper=.86)
            b = rows.snap(); prism(bm, [(X - .3, -.3), (X + .3, -.3), (X + .3, .3), (X - .3, .3)], 10.7, 11.55, M=M, off=C,
                                   top_poly=[(X - .02, -.02), (X + .02, -.02), (X + .02, .02), (X - .02, .02)]); rows.mark(b, BRONZE, .14)
    else:
        # round arch of 9 voussoirs over the posts (centre z 8.95, radius 1.85 on the post axes), bronze keystone + finial
        R0, R1, Z = 1.42, 2.3, 8.95
        N = 9
        for i in range(N):
            a0 = math.pi * i / N; a1 = math.pi * (i + 1) / N
            pts = [(R0, a0), (R1, a0), (R1, a1), (R0, a1)]
            xz = [(r * math.cos(a), Z + r * math.sin(a)) for r, a in pts]
            row = BRONZE if i == N // 2 else (PALE if i % 2 == 0 else STONE)
            dep = .58 if i == N // 2 else .5
            b = rows.snap()
            bot = [bm.verts.new(M @ Vector((x, -dep, z)) + C) for x, z in xz]
            top = [bm.verts.new(M @ Vector((x, dep, z)) + C) for x, z in xz]
            for k in range(4): bm.faces.new((bot[k], bot[(k + 1) % 4], top[(k + 1) % 4], top[k]))
            bm.faces.new(list(reversed(bot))); bm.faces.new(top)
            rows.mark(b, row, .12 if row == BRONZE else .05)
        B_(-.22, .22, -.22, .22, Z + R1, Z + R1 + .5, STONE, .05)
        b = rows.snap(); cyl(bm, .26, Z + R1 + .5, Z + R1 + .66, 10, M=M, off=C); rows.mark(b, BRONZE, .12)
        b = rows.snap(); prism(bm, [(-.18, -.18), (.18, -.18), (.18, .18), (-.18, .18)], Z + R1 + .66, Z + R1 + 1.15, M=M, off=C,
                               top_poly=[(-.02, -.02), (.02, -.02), (.02, .02), (-.02, .02)]); rows.mark(b, BRONZE, .14)
    # dial disc on the plinth top round the axle + 3 raised notch shapes at the stops (unchanged from v04)
    b = rows.snap(); cyl(bm, 1.35, .9, 1.05, 24, off=C); rows.mark(b, STONE, .04)
    for (yaw, _), mid in zip(stop_yaws(an), an["stops"]):
        a = math.radians(yaw); p = C + Vector((math.sin(a), math.cos(a), 0)) * 1.05
        for poly in mark_shape(mid, 0, 0, .2):
            b = rows.snap(); prism(bm, [(p.x + x, p.y + y) for x, y in poly], 1.0, 1.14); rows.mark(b, BRONZE, .12)
    for poly in mark_shape(an["sigil"], 0, .6, .42):
        b = rows.snap()
        vs = [M @ Vector((x, 1.76, z)) + C for x, z in poly]
        bot = [bm.verts.new(v) for v in vs]; topv = [bm.verts.new(v + fd * .1) for v in vs]
        n = len(vs)
        for i in range(n): bm.faces.new((bot[i], bot[(i + 1) % n], topv[(i + 1) % n], topv[i]))
        bm.faces.new(list(reversed(topv))); bm.faces.new(bot)
        rows.mark(b, BRONZE, .15)
    B_(-.75, .75, 1.74, 1.8, .22, 1.0, CARVING, .0)
    b = rows.snap(); cyl(bm, .32, .9, 1.55, 10, off=C + fd * 1.3); rows.mark(b, STONE, .04)
    b = rows.snap(); cyl(bm, .4, 1.55, 1.7, 10, off=C + fd * 1.3); rows.mark(b, BRONZE, .12)
    return finish(sc, name, bm, rows)

def aperture_ring(sc, name):
    """B10 ring (pivot = ring centre, faces local +Y): bronze square-section torus, six rim studs and twelve engraved stop
    ticks on the front face. Same bounds as v04 (the PostBuild BoxCollider is fixed to the v04 size)."""
    bm = bmesh.new(); rows = Rows(bm)
    R0, R1, T = 1.05, 1.32, .16
    N = 32
    vs = []
    for i in range(N):
        a = i / N * 2 * math.pi; c, s = math.cos(a), math.sin(a)
        vs.append([bm.verts.new(Vector((c * r, y, s * r))) for r, y in ((R0, -T), (R1, -T), (R1, T), (R0, T))])
    for i in range(N):
        a, b2 = vs[i], vs[(i + 1) % N]
        for k in range(4): bm.faces.new((a[k], a[(k + 1) % 4], b2[(k + 1) % 4], b2[k]))
    for f in bm.faces: rows.map[f] = BRONZE; rows.extra[f] = .08 if abs(f.normal.y) > .5 else -.06
    for k in range(6):
        a = k / 6 * 2 * math.pi
        b = rows.snap(); box(bm, -.09, .09, -.05, .05, -.09, .09, off=Vector((math.cos(a) * 1.185, T + .02, math.sin(a) * 1.185))); rows.mark(b, BRONZE, .2)
    for k in range(12):                                                         # engraved stops between the studs
        a = (k + .5) / 12 * 2 * math.pi
        if k % 2 == 0: continue
        R = Matrix.Rotation(-a, 3, "Y")
        b = rows.snap(); box(bm, 1.09, 1.28, -.0, .03, -.03, .03, M=R, off=Vector((0, T, 0))); rows.mark(b, CARVING, .0)
    return finish(sc, name, bm, rows, z0=-1.4, z1=1.4)

def heart(sc, name):
    """B10 carved Heart dais: three tiers with carved rim mouldings, a ring of carved rim blocks on the outer tier, a
    bronze-inlaid groove on the middle tier, the gold inlay lines to the anchors and the crystal centre."""
    isl = ISL["H"]; C = Vector((isl["x"], isl["z"], 0))
    bm = bmesh.new(); rows = Rows(bm)
    for r, z1, row in ((4.6, .14, STONE), (3.5, .28, PALE), (2.2, .42, STONE)):
        b = rows.snap(); cyl(bm, r, -.3, z1, 40, off=C); rows.mark(b, row, .03)
        b = rows.snap(); annulus(bm, r - .02, r + .08, z1 - .1, z1 + .02, 40, off=C); rows.mark(b, PALE if row == STONE else STONE, .1)   # rim moulding
    for k in range(16):                                                         # carved rim blocks on the outer tier
        a0 = k / 16 * 2 * math.pi + .05; a1 = a0 + 2 * math.pi / 16 - .1
        b = rows.snap(); annulus(bm, 3.75, 4.3, .14, .24 + .04 * (k % 2), 40, off=C, a0=a0, a1=a1); rows.mark(b, PALE if k % 2 else LICHEN, .06)
    b = rows.snap(); annulus(bm, 2.75, 2.95, .28, .31, 48, off=C); rows.mark(b, BRONZE, .12)     # inlaid groove ring (proud .03)
    for k in range(24):                                                         # carved ticks round the inner tier edge
        a = k / 24 * 2 * math.pi
        b = rows.snap(); annulus(bm, 1.75, 2.1, .42, .46, 96, off=C, a0=a, a1=a + .06); rows.mark(b, CARVING, .0)
    b = rows.snap(); cyl(bm, 1.0, .42, .5, 24, off=C); rows.mark(b, BRONZE, .1)
    b = rows.snap(); cyl(bm, .8, .5, .54, 24, off=C); rows.mark(b, CRYSTAL, .1)
    for an in LAYOUT["anchors"]:
        d = Vector((an["x"] - C.x, an["z"] - C.y, 0)).normalized(); s = Vector((-d.y, d.x, 0))
        for k in range(3):
            r0 = 1.25 + k * 1.15
            p0 = C + d * r0; p1 = C + d * (r0 + .8)
            b = rows.snap()
            prism(bm, [(p0 - s * .14).to_2d(), (p1 - s * .14).to_2d(), (p1 + s * .14).to_2d(), (p0 + s * .14).to_2d()], .0, .43 - k * .14 + .015 + (.04 if k == 0 else 0))
            rows.mark(b, BRONZE, .12)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- B10 cloud banks (soft layered sheets, vertex colour + alpha)
CLOUD_LIT, CLOUD_MID, CLOUD_SHADE = (0.97, 0.87, 0.78), (0.76, 0.64, 0.76), (0.52, 0.43, 0.62)

def _cmix(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))

def cloud(sc, name, seed, w, d, h, n, flat=1.0, streak=False):
    """Layered cloud bank: 3-5 stacked soft sheets (largest + darkest at the bottom, smaller + sunlit cream on top, each
    shifted towards the low south-west sun), lumpy wispy outline, domed middles, alpha fading to 0 at every rim (soft
    edge, no outline: the material is transparent ZWrite Off). Vertex colour = painted value (lavender shade -> cream lit)
    with low-frequency brush blotches. `streak` = a long thin low band of two sheets."""
    rng = random.Random(seed)
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Col")
    layers = 2 if streak else max(3, min(5, n // 3))
    sun2 = Vector((SUN.x, SUN.y)).normalized()
    for L in range(layers):
        t = L / max(1, layers - 1)                                              # 0 bottom .. 1 top
        sx = w / 2 * (1 - .42 * t) * rng.uniform(.92, 1.05); sy = d / 2 * (1 - .38 * t) * rng.uniform(.9, 1.05)
        off = sun2 * (min(w, d) * .12 * t) + Vector((rng.uniform(-1, 1) * w * .05, rng.uniform(-1, 1) * d * .05))
        z0 = h * .22 * t * flat
        dome = (h * (.16 + .14 * t) * flat) if not streak else h * .1
        NA, NR = 40, 6
        ph = rng.uniform(0, 100)
        grid = []
        for k in range(NR + 1):
            r = k / NR
            row = []
            for i in range(NA if k else 1):
                a = i / NA * 2 * math.pi
                lump = 1 + .22 * noise.noise(Vector((math.cos(a) * 1.6 + ph, math.sin(a) * 1.6, L * 3.1))) + .1 * math.sin(a * 5 + ph)
                rr = r * (lump if k == NR else 1 + (lump - 1) * r)
                x = off.x + math.cos(a) * sx * rr; y = off.y + math.sin(a) * sy * rr
                z = z0 + dome * (1 - r * r) + .25 * flat * noise.noise(Vector((x * .15, y * .15, L))) * (1 - r)
                row.append(bm.verts.new(Vector((x, y, z))))
            grid.append(row)
        def C_(v, r):
            p = v.co
            blot = .5 + .5 * noise.noise(Vector((p.x * .09 + seed, p.y * .09, L * .7)))
            lit = max(0.0, min(1.0, .18 + .5 * t + .2 * Vector((p.x - off.x, p.y - off.y)).normalized().dot(sun2) * r + .1 * (blot - .5)))   # v06: calmer (v05 read as white blobs with faceted blotches)
            c = _cmix(CLOUD_SHADE, CLOUD_MID, min(1, lit * 1.6)) if lit < .62 else _cmix(CLOUD_MID, CLOUD_LIT, (lit - .62) / .38)
            alpha = (1 - _ss(.45, 1.0, r)) * ((.62 + .2 * t) if not streak else .42)
            return (c[0], c[1], c[2], alpha)
        for k in range(NR):
            for i in range(NA):
                if k == 0:
                    vs = (grid[0][0], grid[1][i], grid[1][(i + 1) % NA]); rs = (0, 1 / NR, 1 / NR)
                else:
                    vs = (grid[k][i], grid[k + 1][i], grid[k + 1][(i + 1) % NA], grid[k][(i + 1) % NA]); rs = (k / NR, (k + 1) / NR, (k + 1) / NR, k / NR)
                f = bm.faces.new(vs)
                if f.normal.z < 0: f.normal_flip()
                for l in f.loops:
                    rr = rs[list(vs).index(l.vert)]
                    l[col] = C_(l.vert, rr)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for f in bm.faces: f.smooth = True
    o = _mesh_obj(sc, name, bm)
    uvl = o.data.uv_layers.new(name="UVMap")
    return o

def makers(sc):
    m = []
    for k, iid in enumerate("SHABMCNK"): m.append((lambda iid=iid, k=k: skirt(sc, f"Ps_Skirt_{iid}", iid, 40 + k)))
    for br in LAYOUT["bridges"]: m.append((lambda bid=br["id"]: bridge(sc, f"Ps_Bridge_{bid}", bid)))
    for an in LAYOUT["anchors"]: m.append((lambda aid=an["id"]: anchor(sc, f"Ps_Anchor_{aid}", aid)))
    m += [lambda: aperture_fork(sc, "Ps_ApertureFork"), lambda: aperture_ring(sc, "Ps_ApertureRing"), lambda: lens(sc, "Ps_Lens"),
          lambda: heart(sc, "Ps_Heart"), lambda: outline(sc, "Ps_Outline", .55), lambda: outline(sc, "Ps_OutlineGlow", 1.8)]
    for mk in LAYOUT["marks"]: m.append((lambda mid=mk["id"]: mark(sc, f"Ps_Mark_{mid}", mid)))
    m += [lambda: cloud(sc, "Ps_Cloud_A", 61, 12, 8, 4.5, 9), lambda: cloud(sc, "Ps_Cloud_B", 62, 9, 7, 3.6, 7),
          lambda: cloud(sc, "Ps_Cloud_C", 63, 16, 9, 4.0, 12), lambda: cloud(sc, "Ps_Cloud_D", 64, 7, 6, 3.0, 6),
          lambda: cloud(sc, "Ps_CloudSheet", 65, 30, 12, 3.0, 16, flat=.6),
          lambda: cloud(sc, "Ps_CloudStreak", 66, 46, 4.5, 1.2, 4, flat=.5, streak=True)]   # B10: long low streak
    for f in LAYOUT["far"]: m.append((lambda f=f: far_island(sc, f"Ps_Far_{f['id']}", f["r"], f["seed"], f["r"] > 3)))
    m += [lambda: cache_mound(sc, "Ps_CacheMound"), lambda: seal(sc, "Ps_Seal"),
          lambda: column_stub(sc, "Ps_Column_A", 81, 2.6), lambda: column_stub(sc, "Ps_Column_B", 82, 1.5)]
    return m

def build(folder=None, only=None, export_now=False):
    sc = scene()
    win = bpy.context.window
    prev = win.scene if win else None
    if win: win.scene = sc                                                      # modifiers evaluate in the window's scene
    made = []
    try:
        for mk in makers(sc):
            o = mk()
            if only and o.name not in only: continue
            made.append(o)
    finally:
        if win and prev: win.scene = prev
    if export_now and folder:
        for o in made: export(o, folder)
    return f"built {len(made)}: " + ", ".join(f"{o.name}({len(o.data.polygons)})" for o in made)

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

if OUT and not globals().get("PS_LIVE"):
    print(build(OUT, export_now=True))
