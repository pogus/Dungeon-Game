# B8c The Sleeping Guardian art: the dormant sluice regulator (gate frame, gate slab, counterweights, ropes), the sunken
# basin with the stain-line clue wall, channel troughs + culvert covers, counterweight levers, gorge cliffs, broken ivy
# walls, the old-waterfall niche (the hidden temple) + shutter, the thin waterfall ribbon, header trough, foam.
# CREATURE RULE: the "guardian" is the machine. No figure, face, statue, body or creature silhouette anywhere.
# Live:      GD_OUT = r"<this folder>"; GD_LIVE = True; exec(open(r"<this file>").read()); build(GD_OUT, export_now=True)
# Headless:  blender -b --python guardian_art.py
# Own scene "GuardianArtB8c" (never the user's scene). One FBX per asset next to this file.
#
# Gradient atlas GuardianAtlas.png (SleepingGuardianBuilder.AtlasRows, same 16-row layout as the Stag atlas so reused Stag
# meshes recolour): v = row centre, u = light exposure. Export maps Blender (x,y,z) -> Unity (x,z,y): model in Unity
# coordinates with Blender +Y = Unity +Z (north). Unity towards-light (0.30, 0.85, -0.43) -> Blender (0.30, -0.43, 0.85).
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

OUT = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() and __file__ else None
OUT = globals().get("GD_OUT", OUT)
SCENE = "GuardianArtB8c"
SUN = Vector((0.30, -0.43, 0.85)).normalized()
ROWS = 16
STONE, CARVING, LICHEN, MOSS, GRASS, WETSTONE, PINE, TIMBER, PALE, YGREEN, CUSHION, BRONZE, FOAM, CRUST, CRYSTAL, TIDE = range(16)

def scene():
    return bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)

def material():
    return bpy.data.materials.get("GuardianAtlas") or bpy.data.materials.new("GuardianAtlas")

def shade_u(n, z, z0, z1, extra=0.0):
    lit = max(0.0, n.dot(SUN))
    amb = 0.5 + 0.5 * n.z
    ao = 0.0 if z1 <= z0 else min(1.0, max(0.0, (z - z0) / (z1 - z0)))
    return min(0.98, max(0.02, 0.05 + 0.56 * lit + 0.17 * amb + 0.16 * ao + extra))

def shade_key(n, z, z0, z1, extra=0.0):
    """B10 cliff shading: a stronger key (lit faces brighter, faces turned away clearly darker) than shade_u."""
    lit = max(0.0, n.dot(SUN))
    amb = 0.5 + 0.5 * n.z
    ao = 0.0 if z1 <= z0 else min(1.0, max(0.0, (z - z0) / (z1 - z0)))
    return min(0.98, max(0.02, 0.02 + 0.80 * lit ** 1.2 + 0.10 * amb + 0.12 * ao + extra))

class Rows:
    def __init__(s, bm): s.bm = bm; s.map = {}; s.extra = {}; s.leaves = set()
    def snap(s): return set(s.bm.faces)
    def mark(s, before, row, extra=0.0):
        for f in set(s.bm.faces) - before: s.map[f] = row; s.extra[f] = extra
    def __call__(s, f):
        r = s.map.get(f, STONE)
        return r(f) if callable(r) else r
    def ex(s, f):
        e = s.extra.get(f, 0.0)
        return e(f) if callable(e) else e

def _mesh_obj(sc, name, bm):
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

# B8c2 wear pass for the hero pieces: name -> (bevel offset, vertex jitter, seed, moss on top chamfers)
WEAR = {
    "Gd_GateFrame": (.07, .025, 1, True), "Gd_GateSlab": (.035, .015, 2, False),   # B10: Counterweight + LeverArm modelled with their own chamfers (rings/chains must not bevel)
    "Gd_Channel": (.05, .025, 4, True), "Gd_HeaderTrough": (.05, .025, 6, True),
    "Gd_Basin": (.03, .01, 9, True),
    "Gd_RuinWall_X": (.06, .025, 10, True), "Gd_RuinWall_Y": (.06, .025, 11, True), "Gd_Niche": (.05, .02, 12, True),
}

def wear(bm, rows, off, jit, seed, moss):
    """Bevel every hard edge (chamfers catch light = edge highlight), moss on the upward chamfers (moss in the course
    joints and on the lips), dark crack shade on the downward ones, then jitter the vertices (chipped, worn edges)."""
    rng = random.Random(seed)
    leafv = {v for f in rows.leaves for v in f.verts}
    bm.normal_update()
    edges = [e for e in bm.edges if not (set(e.verts) & leafv) and len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(30)]
    if not edges: return
    # bevel may replace faces: carry row / extra / leaf through face layers, then rebuild the maps
    data = [(rows.map.get(f, STONE), rows.extra.get(f, 0.0), 1 if f in rows.leaves else 0) for f in bm.faces]   # read BEFORE adding face layers (that invalidates the face keys)
    lr = bm.faces.layers.int.new("row"); le = bm.faces.layers.float.new("ext"); ll = bm.faces.layers.int.new("leaf")
    for f, (r_, e_, l_) in zip(bm.faces, data):
        f[lr] = r_; f[le] = e_; f[ll] = l_
    edges = [e for e in bm.edges if not any(f[ll] for f in e.link_faces) and len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(30)]
    res = bmesh.ops.bevel(bm, geom=edges, offset=off, offset_type="OFFSET", segments=1, profile=.5, affect="EDGES", clamp_overlap=True)
    bm.normal_update()
    newf = set(res.get("faces", []))
    rows.map = {f: f[lr] for f in bm.faces}; rows.extra = {f: f[le] for f in bm.faces}; rows.leaves = {f for f in bm.faces if f[ll] and f not in newf}
    leafv = {v for f in rows.leaves for v in f.verts}
    for f in newf:
        n = f.normal
        nb = [g for e in f.edges for g in e.link_faces if g not in newf and g not in rows.leaves]
        src = max(nb, key=lambda g: g.normal.z) if nb else None
        base = rows(src) if src else STONE
        if moss and n.z > .3 and base not in (BRONZE, TIMBER, CARVING, CRYSTAL): rows.map[f] = MOSS; rows.extra[f] = .05
        elif n.z < -.3: rows.map[f] = TIDE if base not in (BRONZE, TIMBER) else base; rows.extra[f] = -.1
        else: rows.map[f] = base; rows.extra[f] = (rows.ex(src) if src else 0) + .12
    for v in bm.verts:
        if v not in leafv: v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * jit
    bm.normal_update()

def finish(sc, name, bm, rows, z0=None, z1=None, recalc=True):
    if recalc: bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f not in rows.leaves])
    bm.normal_update()
    if name in WEAR:
        # resolve callable rows on the ORIGINAL faces first (a bevel shrinks faces and moves their centres)
        for f in list(bm.faces):
            r = rows.map.get(f, STONE)
            if callable(r): rows.map[f] = r(f)
            e = rows.extra.get(f, 0.0)
            if callable(e): rows.extra[f] = e(f)
        wear(bm, rows, *WEAR[name])
    zs = [v.co.z for v in bm.verts]
    z0 = min(zs) if z0 is None else z0
    z1 = max(zs) if z1 is None else z1
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        c = f.calc_center_median()
        v = (rows(f) + 0.5) / ROWS
        u = shade_u(f.normal, c.z, z0, z1, rows.ex(f))
        for l in f.loops: l[uv].uv = (u, v)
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

def cyl(bm, r, z0, z1, sides=10, M=None, off=Vector()):
    return prism(bm, [(math.cos(k / sides * 6.283) * r, math.sin(k / sides * 6.283) * r) for k in range(sides)], z0, z1, M=M, off=off)

def lump(bm, c, sx, sy, sz, seed, sub=1, amp=.2, sink=.3):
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

def leaf(bm, p, nrm, size, rng):
    """One ivy leaf card: a rhombus facing roughly nrm, tilted down, double-sided (separate verts)."""
    up = Vector((0, 0, 1))
    side = nrm.cross(up)
    if side.length < 1e-3: side = Vector((1, 0, 0))
    side.normalize()
    down = (-up + nrm * rng.uniform(.3, .8)).normalized()
    a = rng.uniform(-.6, .6)
    d2 = (down * math.cos(a) + side * math.sin(a)).normalized()
    s2 = d2.cross(nrm).normalized()
    q = [p, p + d2 * size * .5 + s2 * size * .32, p + d2 * size, p + d2 * size * .5 - s2 * size * .32]
    before = set(bm.faces)
    v1 = [bm.verts.new(x) for x in q]; bm.faces.new(v1)
    v2 = [bm.verts.new(x - nrm * .01) for x in q]; bm.faces.new(list(reversed(v2)))
    return set(bm.faces) - before

def ivy(bm, rows, x0, x1, ytop, face_y, ztop, length, n, rng, along="x"):
    """Ivy curtain hanging from ztop down a face. along x: face at y=ytop facing face_y (+-1); along y: face at x=ytop
    facing face_y in x."""
    for i in range(n):
        t = rng.uniform(x0, x1)
        L = length * rng.uniform(.4, 1.0)
        z = ztop
        while z > ztop - L:
            jit = rng.uniform(-.25, .25)
            if along == "x":
                p = Vector((t + jit, ytop + face_y * .04, z)); nrm = Vector((rng.uniform(-.3, .3), face_y, rng.uniform(.1, .5))).normalized()
            else:
                p = Vector((ytop + face_y * .04, t + jit, z)); nrm = Vector((face_y, rng.uniform(-.3, .3), rng.uniform(.1, .5))).normalized()
            b = rows.snap(); rows.leaves |= leaf(bm, p, nrm, rng.uniform(.32, .42), rng)
            rows.mark(b, MOSS if rng.random() < .45 else GRASS, .12)
            z -= rng.uniform(.16, .26)

def mossy(seed, base=STONE, wet_below=None):
    def f(face):
        c = face.calc_center_median(); n = face.normal
        m = noise.noise(c * .9 + Vector((seed, 2, 0)))
        if n.z > .6: return MOSS if m > -.35 else CUSHION
        if wet_below is not None and c.z < wet_below: return WETSTONE
        if n.z > .25: return MOSS if m > .1 else LICHEN
        s = noise.noise(Vector((c.x * .55 + seed, c.y * .55, 0)))   # vertical streaks: depends on x/y only
        if s > .35: return WETSTONE
        return LICHEN if m > .42 else base
    return f

# ---------------------------------------------------------------- the regulator (the sleeping machine)
def gate_frame(sc, name, seed):
    """Two stepped ashlar towers (x +-4.45) on the basin's north wall line, a stone beam with bronze straps, pulley
    housings at the beam ends (x +-7) and guide rails for the gate slab. Origin = room (0, 0, 8.5); y 0 = terrace."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    def course(cx, w, d, z0, z1, row=None):
        b = rows.snap(); box(bm, cx - w / 2, cx + w / 2, -d / 2, d / 2, z0, z1); rows.mark(b, row or (lambda f: MOSS if f.normal.z > .6 else (WETSTONE if f.calc_center_median().z < .2 else PALE)))   # pale limestone machine vs the dark gorge (focal), no streaks
    for s in (-1, 1):
        cx = s * 4.45
        course(cx, 3.4, 3.6, -1.6, .6)
        z = .6; k = 0
        for h in (1.25, 1.1, 1.3, 1.15, 1.2, 1.4):
            w = 2.86 - .04 * k + (.06 if k % 2 else 0)
            course(cx, w, w + .2, z, z + h); z += h; k += 1
        course(cx, 3.1, 3.3, z, z + .55, LICHEN)       # cap at ~8.6
        # guide rails on the inner face, both sides of the slab
        xi = cx - s * 1.43
        for ry in (-.55, .4):
            b = rows.snap(); box(bm, min(xi, xi - s * .26), max(xi, xi - s * .26), ry, ry + .15, -1.55, 8.4); rows.mark(b, STONE, -.05)
    top = 8.6 + .55
    b = rows.snap(); box(bm, -7.7, 7.7, -.8, .8, top, top + 1.3); rows.mark(b, mossy(seed + 3, base=PALE))
    b = rows.snap(); box(bm, -8.0, 8.0, -.95, .95, top + 1.3, top + 1.62); rows.mark(b, lambda f: MOSS if f.normal.z > .5 else LICHEN)
    # bronze straps around the beam
    for x in (-6.0, -2.4, 2.4, 6.0):
        b = rows.snap(); box(bm, x - .17, x + .17, -.86, .86, top - .06, top + 1.36); rows.mark(b, BRONZE, .05)
    # carved stepped band along the beam front (Unity south = Blender -Y): chunky blocks, geometric only
    for i in range(14):
        x = -6.5 + i * 1.0
        hi = i % 2
        b = rows.snap(); box(bm, x - .32, x + .32, -.9, -.8, top + .3 + .2 * hi, top + .75 + .2 * hi); rows.mark(b, CARVING, .1)
    # central plaque: concentric squares (machine mark)
    for r_, row in ((.75, STONE), (.5, CARVING), (.28, BRONZE)):
        b = rows.snap(); box(bm, -r_, r_, -.95 - (.75 - r_) * .1, -.8, top + .65 - r_ * .6, top + .65 + r_ * .6); rows.mark(b, row, .1)
    # pulley housings at the beam ends + bronze wheels (axis Blender y)
    Rx = Matrix.Rotation(math.radians(90), 3, "X")
    for s in (-1, 1):
        x = s * 7.0
        for cy in (-.55, .55):
            b = rows.snap(); box(bm, x - .55, x + .55, cy - .12, cy + .12, top - 1.4, top + .1); rows.mark(b, STONE)
        b = rows.snap(); cyl(bm, .52, -.3, .3, 12, M=Rx, off=Vector((x, 0, top - .75))); rows.mark(b, BRONZE, .08)
        b = rows.snap(); cyl(bm, .14, -.7, .7, 8, M=Rx, off=Vector((x, 0, top - .75))); rows.mark(b, BRONZE)
    # ivy on the east tower front and a little on the beam
    ivy(bm, rows, 3.3, 5.6, -1.82, -1, 8.4, 4.2, 9, rng)
    ivy(bm, rows, -5.4, -3.6, -1.82, -1, 8.4, 2.0, 4, rng)
    ivy(bm, rows, 1.0, 4.0, -.97, -1, top + 1.3, 1.2, 6, rng)
    return finish(sc, name, bm, rows)

def gate_slab(sc, name, seed):
    """Sluice gate: 6 vertical timber planks with bronze bands and stiles; 6.2 x 5.5 x 0.5, origin bottom centre."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    W, H = 6.2, 5.5
    for i in range(6):
        x0 = -W / 2 + i * W / 6 + .03; x1 = x0 + W / 6 - .06
        d = .22 + rng.uniform(-.02, .02)
        b = rows.snap(); box(bm, x0, x1, -d, d, 0, H + rng.uniform(-.22, .0)); rows.mark(b, lambda f: MOSS if f.calc_center_median().z < .5 and f.normal.z < .5 else TIMBER, .22 + rng.uniform(-.08, .1))   # B8c2: ragged plank tops, per-plank wear tone (v14: lighter warm wood, the gate is the focal)
    for z in (.5, 2.55, 4.6):
        b = rows.snap(); box(bm, -W / 2, W / 2, -.29, .29, z, z + .34); rows.mark(b, CARVING, .18)   # B8c2: iron straps
    for x in (-W / 2, W / 2 - .3):
        b = rows.snap(); box(bm, x, x + .3, -.3, .3, 0, H); rows.mark(b, CARVING, .15)
    # lifting lugs on top
    for x in (-1.6, 1.6):
        b = rows.snap(); box(bm, x - .25, x + .25, -.18, .18, H, H + .45); rows.mark(b, BRONZE)
    return finish(sc, name, bm, rows)

def rope(sc, name):
    """1 m rope (r .09) from z 0 down to -1; the runtime scales it in Unity y."""
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); cyl(bm, .09, -1, 0, 8); rows.mark(b, TIMBER, .1)
    return finish(sc, name, bm, rows, z0=-1, z1=0)

# ---------------------------------------------------------------- basin + clue wall
CHANNELS = (-4.0, 0.0, 4.0)       # room z of channels A, B, C
MARKS = {0: -.85, 1: -.38, 2: .12}  # gauge mark centre heights: low / middle / high (room y)
TARGET = (2, 1, 0)                 # A high, B middle, C low

def mark_poly(kind, cx, cz, s):
    """Carved count mark: low = 1 bar, middle = 2 bars, high = 3 bars (upright bars side by side). Bars, not
    triangles/discs: three stacked shapes on a pale plate read as a face from the door (creature rule)."""
    n = kind + 1; w = s * .3; h = s * 1.7; gap = s * .5
    x0 = cx - (n * w + (n - 1) * gap) / 2
    return [[(x0 + k * (w + gap), cz - h / 2), (x0 + k * (w + gap) + w, cz - h / 2), (x0 + k * (w + gap) + w, cz + h / 2), (x0 + k * (w + gap), cz + h / 2)] for k in range(n)]

def plate_x(bm, rows, poly_yz, x_face, proud, row, extra=0.0):
    """A plate on a wall face at x = x_face standing out towards +x by `proud`. poly_yz in (y, z)."""
    b = rows.snap()
    ps = [(p[0], p[1]) for p in poly_yz]
    # build in (y,z) as prism along x
    bot = [bm.verts.new(Vector((x_face - .02, p[0], p[1]))) for p in ps]
    top = [bm.verts.new(Vector((x_face + proud, p[0], p[1]))) for p in ps]
    n = len(ps)
    for i in range(n): bm.faces.new((bot[i], bot[(i + 1) % n], top[(i + 1) % n], top[i]))
    bm.faces.new(list(reversed(bot))); bm.faces.new(top)
    rows.mark(b, row, extra)

def basin(sc, name, seed):
    """U of coursed walls round the sunken basin (floor room y -1.5): west wall with the three channel mouths, the gauges
    and the dry stain lines (the clue), east wall with ivy, north wall with the gate sill, wing walls down the apron.
    Origin = room origin."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    F0, TOP = -1.6, .5
    def coursed_x(x_in, x_out, y0, y1, holes, face):
        """Wall between x_in (inner face) and x_out, along y0..y1, courses with proud blocks on the inner face."""
        b = rows.snap(); box(bm, min(x_in, x_out), max(x_in, x_out), y0, y1, F0, TOP); rows.mark(b, mossy(seed, wet_below=-1.1))
        z = F0; ci = 0
        while z < TOP - .05:
            h = (.52, .44, .5, .4)[ci % 4]; z1 = min(TOP, z + h)
            y = y0 + (rng.uniform(.3, .7) if ci % 2 else 0)
            while y < y1 - .05:
                yy = min(y1, y + rng.uniform(1.0, 1.7))
                ok = all(not (yy > hy0 and y < hy1 and z1 > hz0 and z < hz1) for hy0, hy1, hz0, hz1 in holes)
                if ok:
                    pr = rng.uniform(.03, .09)
                    plate_x(bm, rows, [(y + .03, z + .03), (yy - .03, z + .03), (yy - .03, z1 - .03), (y + .03, z1 - .03)] if face > 0 else
                            [(y + .03, z + .03), (y + .03, z1 - .03), (yy - .03, z1 - .03), (yy - .03, z + .03)], x_in if face > 0 else x_in, pr * face, mossy(seed + ci, wet_below=-1.15))
                y = yy
            z = z1; ci += 1
    holes = []
    for cz in CHANNELS: holes.append((cz - .75, cz + .75, -1.15, -.05))
    # west wall built from pieces around the mouths
    xw0, xw1 = -9.2, -8.0
    ys = [-7.0] + [v for cz in CHANNELS for v in (cz - .65, cz + .65)] + [8.7]
    for i in range(0, len(ys), 2):
        b = rows.snap(); box(bm, xw0, xw1, ys[i], ys[i + 1], F0, TOP); rows.mark(b, mossy(seed, wet_below=-1.1))
    for cz in CHANNELS:
        b = rows.snap(); box(bm, xw0, xw1, cz - .65, cz + .65, F0, -1.1); rows.mark(b, WETSTONE)       # sill
        b = rows.snap(); box(bm, xw0, xw1, cz - .65, cz + .65, -.1, TOP); rows.mark(b, STONE)         # lintel
        b = rows.snap(); box(bm, xw1 - .02, xw1 + .16, cz - .95, cz + .95, -.12, .2); rows.mark(b, LICHEN, .05)   # lintel stone proud
        b = rows.snap(); box(bm, -9.9, -9.6, cz - .7, cz + .7, F0, TOP); rows.mark(b, TIDE)            # dark culvert back
    # courses on the west wall inner face (x -8.0 facing +x) skipping the clue zones (they get their own plates)
    clue = [(cz - 1.7, cz + 1.7, F0, .45) for cz in CHANNELS]
    z = F0; ci = 0
    while z < TOP - .05:
        h = (.52, .44, .5, .4)[ci % 4]; z1 = min(TOP, z + h)
        y = -7.0 + (rng.uniform(.3, .7) if ci % 2 else 0)
        while y < 8.65:
            yy = min(8.7, y + rng.uniform(1.0, 1.6))
            if all(not (yy > a and y < c and z1 > d and z < e) for a, c, d, e in holes + clue):
                plate_x(bm, rows, [(y + .03, z + .03), (yy - .03, z + .03), (yy - .03, z1 - .03), (y + .03, z1 - .03)], xw1, rng.uniform(.03, .08), mossy(seed + ci, wet_below=-1.15))
            y = yy
        z = z1; ci += 1
    # THE CLUE: per channel a gauge strip with three carved marks (triangle up / disc / triangle down) and a dry stain:
    # dark tide zone from the floor up to a pale mineral crust line just under the target mark.
    for i, cz in enumerate(CHANNELS):
        tgt = TARGET[i]; zm = MARKS[tgt]
        gy = cz + 1.2                       # gauge strip north of the mouth
        # B8c2: ONE thick dark water-stain band (0.32 m) at the target mark height on light wet stone, a thin pale crust
        # line on its top edge; reads from the hero pose at 960 px and in grayscale (dark band vs pale wall).
        band_bot = zm - .26; band_top = zm + .26   # v13: 0.40 m; B10: 0.52 m (bolder from the basin pose)
        for (ya, yb) in ((cz - 1.65, cz - .72), (cz + .72, gy - .3), (gy + .3, cz + 1.65)):
            if yb - ya < .05: continue
            plate_x(bm, rows, [(ya, F0 + .02), (yb, F0 + .02), (yb, .44), (ya, .44)], xw1, .07, PALE, .12)          # light wet stone
            plate_x(bm, rows, [(ya, band_bot), (yb, band_bot), (yb, band_top), (ya, band_top)], xw1, .13, TIDE, -.1)   # the stain band
            plate_x(bm, rows, [(ya, band_top), (yb, band_top), (yb, band_top + .12), (ya, band_top + .12)], xw1, .14, CRUST, .35)
        # across the mouth: the band on the lintel face when it is above the opening
        if band_bot > -.12:
            plate_x(bm, rows, [(cz - .72, band_bot), (cz + .72, band_bot), (cz + .72, band_top), (cz - .72, band_top)], xw1, .13, TIDE, -.1)
            plate_x(bm, rows, [(cz - .72, band_top), (cz + .72, band_top), (cz + .72, band_top + .06), (cz - .72, band_top + .06)], xw1, .14, CRUST, .3)
        # gauge strip (pale, unstained) + marks; the stain crosses the gauge at the target mark
        plate_x(bm, rows, [(gy - .28, F0 + .02), (gy + .28, F0 + .02), (gy + .28, .44), (gy - .28, .44)], xw1, .15, PALE, .2)
        for k, zz in MARKS.items():
            for poly in mark_poly(k, gy, zz, .19):
                plate_x(bm, rows, poly, xw1 + .15, .06, CARVING, .05)
        plate_x(bm, rows, [(gy - .3, band_bot), (gy + .3, band_bot), (gy + .3, zm - .1), (gy - .3, zm - .1)], xw1 + .15, .04, TIDE, -.1)
    # coping on the west wall
    b = rows.snap(); box(bm, -9.45, -7.82, -7.1, 8.8, TOP, TOP + .26); rows.mark(b, lambda f: MOSS if f.normal.z > .5 else LICHEN)
    # east wall + courses (inner face x 8.0 facing -x) + coping + ivy
    b = rows.snap(); box(bm, 8.0, 9.2, -7.0, 8.7, F0, TOP); rows.mark(b, mossy(seed + 1, wet_below=-1.1))
    z = F0; ci = 0
    while z < TOP - .05:
        h = (.48, .52, .42, .5)[ci % 4]; z1 = min(TOP, z + h)
        y = -7.0 + (rng.uniform(.3, .7) if ci % 2 else 0)
        while y < 8.65:
            yy = min(8.7, y + rng.uniform(1.0, 1.7))
            pr = rng.uniform(.03, .08)
            bb = rows.snap()
            box(bm, 8.0 - pr, 8.02, y + .03, yy - .03, z + .03, z1 - .03); rows.mark(bb, mossy(seed + 7 + ci, wet_below=-1.15))
            y = yy
        z = z1; ci += 1
    b = rows.snap(); box(bm, 7.82, 9.45, -7.1, 8.8, TOP, TOP + .26); rows.mark(b, lambda f: MOSS if f.normal.z > .5 else LICHEN)
    ivy(bm, rows, -6.0, 7.5, 7.78, -1, TOP + .2, 1.6, 26, rng, along="y")
    # north wall (z room 7.6..8.8) either side of the gate opening + the sill under the gate
    for x0, x1 in ((-9.2, -3.1), (3.1, 9.2)):
        b = rows.snap(); box(bm, x0, x1, 7.6, 8.8, F0, TOP); rows.mark(b, mossy(seed + 2, wet_below=-1.1))
        b = rows.snap(); box(bm, x0 - .1, x1 + .1, 7.5, 8.95, TOP, TOP + .26); rows.mark(b, lambda f: MOSS if f.normal.z > .5 else LICHEN)
    b = rows.snap(); box(bm, -3.1, 3.1, 7.6, 9.3, F0, -.45); rows.mark(b, WETSTONE)
    # wing walls down the apron (top slopes from .5 at z -7 to .25 at z -14), buried bottom
    for x0, x1 in ((-9.2, -8.0), (8.0, 9.2)):
        b = rows.snap()
        new = box(bm, x0, x1, -14.0, -7.0, F0, TOP)
        for v in {v for f in new for v in f.verts}:
            if v.co.z > 0: v.co.z = .25 + .25 * (v.co.y + 14) / 7
        rows.mark(b, mossy(seed + 4))
    return finish(sc, name, bm, rows)

def basin_floor(sc, name, seed):
    """B8c2: the paved basin floor as irregular worn flagstones with moss joints (NON-colliding, players walk on the
    terrain at -1.5). Courses of varying depth, stones of varying width with jittered, corner-cut outlines and a
    bevelled top; the joints show a moss bed underneath; a few stones lifted or missing; tide-dark near the walls;
    three shallow puddles (pale sky sheen in a dark wet rim)."""
    bm = bmesh.new(); rows = Rows(bm); rng = random.Random(seed)
    X0, X1, Y0, Y1 = -7.95, 7.95, -7.0, 7.55
    b = rows.snap(); box(bm, X0, X1, Y0, Y1, -1.62, -1.535); rows.mark(b, lambda f: MOSS if f.normal.z > .5 else TIDE, -.1)   # moss bed in the joints
    y = Y0
    while y < Y1 - .2:
        rh = min(Y1 - y, rng.uniform(.85, 1.45)); x = X0 - rng.uniform(0, .7)
        while x < X1 - .1:
            w = rng.uniform(.75, 1.75); xa, xb = max(X0, x), min(X1, x + w)
            if xb - xa > .3 and rng.random() > .07:
                j = .028
                pts = [(xa + j, y + j), (xb - j, y + j), (xb - j, y + rh - j), (xa + j, y + rh - j)]
                pts = [(px + rng.uniform(-.13, .13), py + rng.uniform(-.11, .11)) for px, py in pts]
                poly = []
                for k in range(4):                                     # corner cuts: worn, irregular outlines
                    p0, p1, p2 = Vector(pts[k - 1]), Vector(pts[k]), Vector(pts[(k + 1) % 4])
                    c = rng.uniform(.0, .13) if rng.random() < .6 else rng.uniform(.0, .03)
                    q0 = p1 + (p0 - p1).normalized() * c; q1 = p1 + (p2 - p1).normalized() * c
                    poly += [(q0.x, q0.y), (q1.x, q1.y)]
                cx = sum(p[0] for p in poly) / len(poly); cy = sum(p[1] for p in poly) / len(poly)
                top = -1.475 + rng.uniform(-.02, .015) + (.035 if rng.random() < .06 else 0)
                inset = [(cx + (px - cx) * .94, cy + (py - cy) * .94) for px, py in poly]
                edge = min(xa - X0, X1 - xb, y - Y0) < .5
                r = TIDE if edge and rng.random() < .7 else WETSTONE
                t = rng.uniform(-.12, .16)   # v14: wet grey flags only, tone varies (STONE lit end is beige and popped as tiles)
                b = rows.snap(); prism(bm, poly, -1.6, top, top_poly=inset)
                rows.mark(b, lambda f, r=r: r if f.normal.z > .9 else (MOSS if f.normal.z > .3 else TIDE), t)
            x += w
        y += rh
    # puddles: dark wet rim + a pale sky reflection (reads as a sheen without a reflective shader)
    for (px, py, s) in ((-3.2, -2.4, 1.0), (2.6, 3.1, .8), (4.8, -4.6, .6)):
        ring = [(px + math.cos(a) * s * (1.3 + .25 * math.sin(3 * a + px)), py + math.sin(a) * s * (.8 + .2 * math.cos(2 * a + py))) for a in [k / 12 * 6.283 for k in range(12)]]
        b = rows.snap(); prism(bm, ring, -1.47, -1.452); rows.mark(b, TIDE, -.1)
        inner = [(px + (qx - px) * .72 + .1 * s, py + (qy - py) * .62 + .08 * s) for qx, qy in ring]
        b = rows.snap(); prism(bm, inner, -1.452, -1.446); rows.mark(b, FOAM, -.3)
    return finish(sc, name, bm, rows)

def puddle(sc, name, seed, s):
    """Ground puddle decal (collider-free, laid on the terrain): wet dark soil rim, dark water, pale sky sheen."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    ph = [rng.uniform(0, 6.283) for _ in range(3)]
    def ring(k):
        return [(math.cos(a) * s * k * (1 + .22 * math.sin(2 * a + ph[0]) + .12 * math.sin(5 * a + ph[1])), math.sin(a) * s * .7 * k * (1 + .2 * math.cos(3 * a + ph[2]))) for a in [i / 16 * 6.283 for i in range(16)]]
    b = rows.snap(); prism(bm, ring(1.35), -.05, .025); rows.mark(b, lambda f: WETSTONE if f.normal.z > .5 else TIDE, -.12)
    b = rows.snap(); prism(bm, ring(1.0), .025, .035); rows.mark(b, TIDE, -.05)
    sheen = [(x * .62 + .18 * s, y * .55 + .1 * s) for x, y in ring(1.0)]
    b = rows.snap(); prism(bm, sheen, .035, .04); rows.mark(b, FOAM, -.25)
    return finish(sc, name, bm, rows)

def pebbles(sc, name, seed):
    """A scatter group of 7-9 wet stones (0.15-0.5 m), mossy tops; origin = ground centre."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for k in range(rng.randint(7, 9)):
        r = rng.uniform(.15, .5) * (1.3 if k == 0 else 1)
        a = rng.uniform(0, 6.283); d = 0 if k == 0 else rng.uniform(.4, 1.4)
        b = rows.snap(); lump(bm, Vector((math.cos(a) * d, math.sin(a) * d, 0)), r * rng.uniform(.9, 1.3), r, r * .62, seed + k, amp=.25, sink=.35)
        rows.mark(b, lambda f: MOSS if f.normal.z > .75 and f.calc_center_median().z > .08 else (WETSTONE if f.calc_center_median().z < .06 else STONE))
    return finish(sc, name, bm, rows)

def fern(sc, name, seed, n=8):
    """Fern / moss clump: a mossy mound with n arching fronds (tapered strips 0.2 m wide at the base, so the outline
    cannot turn them into scribbles), double-sided. Origin = ground centre."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); lump(bm, Vector((0, 0, 0)), .45, .4, .22, seed, amp=.2, sink=.4); rows.mark(b, CUSHION)
    for k in range(n):
        a = k / n * 6.283 + rng.uniform(-.3, .3); L = rng.uniform(.75, 1.15); up = rng.uniform(.5, .85)
        d = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-d.y, d.x, 0))
        seg = 5; left = []; right = []
        for i in range(seg + 1):
            t = i / seg
            p = d * (L * t) + Vector((0, 0, .1 + up * math.sin(t * 2.4) * L * .55))
            w = .11 * (1 - t) + .02
            left.append(p + side * w); right.append(p - side * w)
        before = set(bm.faces)
        for i in range(seg):
            for off_ in (0, -.012):
                vs = [bm.verts.new(v + Vector((0, 0, off_))) for v in (left[i], right[i], right[i + 1], left[i + 1])]
                bm.faces.new(vs if off_ == 0 else list(reversed(vs)))
        new = set(bm.faces) - before; rows.leaves |= new
        rr = GRASS if rng.random() < .5 else (YGREEN if rng.random() < .4 else MOSS)
        for f in new: rows.map[f] = rr; rows.extra[f] = .15
    return finish(sc, name, bm, rows)

def basin_floor_v10(sc, name, seed):
    """(v10 regular flag grid, kept for reference; not exported.)"""
    bm = bmesh.new(); rows = Rows(bm); rng = random.Random(seed)
    # paved basin floor: wet flagstone grid, a few lifted/missing (moss and silt show through), tide-dark near the walls
    fx = [-7.9 + k * 1.44 for k in range(12)]; fy = [-7.0 + k * 1.21 for k in range(13)]
    for x0 in fx[:-1]:
        for y0 in fy[:-1]:
            if rng.random() < .14: continue
            xa, xb, ya, yb = x0 + .05, x0 + 1.39, y0 + .05, y0 + 1.16
            lift = .03 if rng.random() < .1 else 0
            edge = min(xa + 7.9, 7.9 - xb, ya + 7.0) < .6
            b = rows.snap(); box(bm, xa, xb, ya, yb, -1.56, -1.46 + lift)
            r = TIDE if edge or rng.random() < .12 else (MOSS if rng.random() < .08 else WETSTONE)
            rows.mark(b, lambda f, r=r: r if f.normal.z > .5 else TIDE)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- channels, culverts, header trough
def trough_run(bm, rows, rng, pts, width, wall, bed, top, seed):
    """Open stone trough along a 2D polyline (Blender xy = room xz)."""
    for i in range(len(pts) - 1):
        a, c = Vector(pts[i]), Vector(pts[i + 1])
        d = c - a; L = d.length; ang = math.atan2(d.y, d.x)
        M = Matrix.Rotation(ang, 3, "Z")
        ext = .3 if i < len(pts) - 2 else 0
        b = rows.snap(); box(bm, -ext, L + ext, -width / 2 - wall, width / 2 + wall, bed - .25, bed, M=M, off=a.to_3d()); rows.mark(b, WETSTONE)
        s = 0.0
        while s < L - .05:
            s1 = min(L, s + rng.uniform(1.2, 1.9))
            for side in (-1, 1):
                y0 = side * width / 2; y1 = side * (width / 2 + wall)
                t2 = top + rng.uniform(-.06, .05) - (rng.uniform(.14, .32) if rng.random() < .28 else 0)   # B8c2: broken lips
                b = rows.snap(); box(bm, s + .02, s1 - .02, min(y0, y1), max(y0, y1), bed - .2, t2, M=M, off=a.to_3d()); rows.mark(b, mossy(seed + int(s * 3) + side))
            s = s1

def channel(sc, name, seed):
    """Open channel trough 8 m long running WEST (-x) from its origin (the culvert outlet at room x -14): culvert head
    with an arch-like opening, walls with joints, mossy rims, a broken spill end. bed -0.65, top +0.42."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    trough_run(bm, rows, rng, [(0, 0), (-8.2, 0)], 1.3, .35, -.65, .42, seed)
    # culvert head (facing west): a block wall across the channel with an opening
    for y0, y1 in ((-1.35, -.62), (.62, 1.35)):
        b = rows.snap(); box(bm, -.15, .35, y0, y1, -.9, .35); rows.mark(b, mossy(seed + 9))
    b = rows.snap(); box(bm, -.2, .35, -.7, .7, -.08, .38); rows.mark(b, LICHEN)
    b = rows.snap(); box(bm, .3, .5, -.62, .62, -.9, -.05); rows.mark(b, TIDE)
    # broken spill end: a few fallen blocks
    for k in range(3):
        b = rows.snap(); lump(bm, Vector((-8.6 - rng.uniform(0, 1.2), rng.uniform(-1.2, 1.2), -.4)), .45, .4, .3, seed + k, amp=.15); rows.mark(b, mossy(seed + k))
    return finish(sc, name, bm, rows)

def culvert(sc, name, seed):
    """Covered culvert: paving slabs over the buried channel, 4.8 m along -x from origin (room x -9.2 -> -14)."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    x = 0.0
    while x > -4.8:
        x1 = max(-4.8, x - rng.uniform(.8, 1.3))
        b = rows.snap(); box(bm, x1 + .03, x - .03, -1.25, 1.25, -.12, .07 + rng.uniform(-.015, .02)); tr = random.Random(int(-x * 100) + 7); tone = tr.choice((WETSTONE, LICHEN, WETSTONE, PALE)); ex = tr.uniform(-.18, .06)   # B10: per-slab tone, no flat pale run
        rows.mark(b, (lambda t: (lambda f: (MOSS if noise.noise(f.calc_center_median() * 1.7) > .38 else t) if f.normal.z > .5 else WETSTONE))(tone), ex)
        x = x1
    for side in (-1, 1):
        b = rows.snap(); box(bm, -4.8, 0, side * 1.25, side * 1.45, -.12, .1); rows.mark(b, MOSS)
    return finish(sc, name, bm, rows)

TROUGH = [(0.0, 9.1), (0.0, 13.2), (-3.0, 17.0), (-4.6, 20.6)]   # header trough: gate -> pool (room x, z)

def header_trough(sc, name, seed):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    trough_run(bm, rows, rng, TROUGH, 1.7, .38, -.45, .45, seed)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- levers
# ---------------------------------------------------------------- B10 hero helpers: rings, chain links, straps
def torus(bm, c, R, r, axis="z", segs=14, tube=6, sx=1.0):
    """Torus at c, main radius R (stretched by sx along its first in-plane axis), tube radius r, ring normal = axis."""
    before = set(bm.faces)
    grid = []
    for i in range(segs):
        a = i / segs * 6.283
        ca, sa = math.cos(a), math.sin(a)
        row = []
        for j in range(tube):
            b = j / tube * 6.283
            u = (R + r * math.cos(b)) * ca * sx; w = (R + r * math.cos(b)) * sa; h = r * math.sin(b)
            if axis == "z": p = Vector((u, w, h))
            elif axis == "x": p = Vector((h, u, w))
            else: p = Vector((u, h, w))
            row.append(bm.verts.new(p + c))
        grid.append(row)
    for i in range(segs):
        for j in range(tube):
            a, b2 = grid[i][j], grid[(i + 1) % segs][j]
            c2, d = grid[(i + 1) % segs][(j + 1) % tube], grid[i][(j + 1) % tube]
            bm.faces.new((a, b2, c2, d))
    return set(bm.faces) - before

def chain(bm, rows, top, bottom, link=.16, r=.035, row=None):
    """Chain of alternating links (x / y plane) hanging straight from `top` down to `bottom` (Blender z)."""
    row = BRONZE if row is None else row
    n = max(1, int(round((top.z - bottom.z) / (link * 1.55))))
    for k in range(n):
        z = top.z - (k + .5) * (top.z - bottom.z) / n
        b = rows.snap(); torus(bm, Vector((top.x, top.y, z)), link * .5, r, "x" if k % 2 else "y", 10, 5, sx=1.0); rows.mark(b, row, -.05)

def strap(bm, rows, y, hx, hz, t=.05, w=.10, x0=0.0, z0=0.0):
    """A metal band around a beam that runs along y (half sizes hx, hz), standing out by t."""
    b = rows.snap(); box(bm, x0 - hx - t, x0 + hx + t, y - w / 2, y + w / 2, z0 - hz - t, z0 + hz + t); rows.mark(b, BRONZE, .08)

def counterweight(sc, name):
    """B10: carved stone counterweight hung from the yoke by two chains on a lifting ring. Origin = top of the yoke.
    Stays inside the PostBuild box collider (x/z +-.75, y -2..0): block -1.95..-.62, ring + chains up to the yoke."""
    bm = bmesh.new(); rows = Rows(bm)
    # block: square with chamfered corners, wider waist band, tapered pyramidal cap (lifting boss on top)
    def octa(hw, ch): return [(hw, -hw + ch), (hw, hw - ch), (hw - ch, hw), (-hw + ch, hw), (-hw, hw - ch), (-hw, -hw + ch), (-hw + ch, -hw), (hw - ch, -hw)]
    b = rows.snap(); prism(bm, octa(.62, .16), -1.95, -1.78); rows.mark(b, WETSTONE, -.05)           # foot (darker, wet)
    b = rows.snap(); prism(bm, octa(.58, .15), -1.78, -1.05, top_poly=octa(.56, .15)); rows.mark(b, mossy(5, base=WETSTONE, wet_below=-1.6))
    b = rows.snap(); prism(bm, octa(.66, .17), -1.05, -.90); rows.mark(b, CARVING, .06)               # carved band (proud)
    b = rows.snap(); prism(bm, octa(.56, .15), -.90, -.78, top_poly=octa(.34, .10)); rows.mark(b, mossy(6))   # cap
    b = rows.snap(); prism(bm, octa(.34, .10), -.78, -.66, top_poly=octa(.22, .07)); rows.mark(b, MOSS, .05)
    # two horizontal carved grooves round the body (dark, sunk: a chunky ring course, never a face-like pair of slots)
    for z in (-1.62, -1.32):
        b = rows.snap(); prism(bm, octa(.6, .16), z, z + .07); rows.mark(b, TIDE, -.12)
    # moss cushion draped over one cap corner
    b = rows.snap(); lump(bm, Vector((.25, -.2, -.8)), .3, .26, .1, 7, sub=1, amp=.25, sink=.1); rows.mark(b, CUSHION, .05)
    # lifting ring on the boss + two chains up to the yoke, yoke bar with end bosses
    b = rows.snap(); torus(bm, Vector((0, 0, -.52)), .13, .04, "y", 14, 6); rows.mark(b, BRONZE, .1)
    chain(bm, rows, Vector((0, 0, -.1)), Vector((0, 0, -.43)), link=.1, r=.03)   # ONE vertical chain (a pair of links over the ring read as a face)
    b = rows.snap(); box(bm, -.42, .42, -.13, .13, -.14, .02); rows.mark(b, BRONZE, .05)
    for s in (-1, 1):
        b = rows.snap(); cyl(bm, .09, -.22, .06, 8, M=Matrix.Rotation(math.radians(90), 3, "X"), off=Vector((s * .42, .11, -.06))); rows.mark(b, BRONZE, .12)
    b = rows.snap(); box(bm, -.12, .12, -.12, .12, -.12, 0); rows.mark(b, BRONZE)
    return finish(sc, name, bm, rows)

def lever_base(sc, name, seed):
    """B10 lever stand (same frame as v14: origin = ground under the pivot, pivot pin at z 1.5 along x, quadrant plate on
    the east side in the YZ plane, notches at -35 / 0 / +35 deg from +Y towards +Z with 1/2/3-bar marks).
    Stepped mossy plinth, two carved tapered posts with capitals, big bronze pivot hubs with bolt heads, a thick stone
    quadrant with deep notches and a carved bronze rim. The collider stays the v14 mesh (Gd_LeverBaseCol)."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    P = 1.5
    b = rows.snap(); box(bm, -.66, .96, -.9, .9, -.3, .12); rows.mark(b, mossy(seed, wet_below=-.05))      # plinth tiers
    b = rows.snap(); box(bm, -.54, .84, -.74, .74, .12, .34); rows.mark(b, mossy(seed + 3))
    for x in (-.35, .35):
        # tapered post with a base moulding and a capital, square-ish (chunky pieces only: the toon outline)
        b = rows.snap(); box(bm, x - .17, x + .17, -.34, .34, .34, .5); rows.mark(b, STONE, .05)
        b = rows.snap(); prism(bm, [(x - .13, -.27), (x + .13, -.27), (x + .13, .27), (x - .13, .27)], .5, P + .35,
                               top_poly=[(x - .11, -.21), (x + .11, -.21), (x + .11, .21), (x - .11, .21)]); rows.mark(b, mossy(seed + 5))
        b = rows.snap(); box(bm, x - .15, x + .15, -.26, .26, P + .35, P + .47); rows.mark(b, CARVING, .08)
        b = rows.snap(); prism(bm, [(x - .15, -.26), (x + .15, -.26), (x + .15, .26), (x - .15, .26)], P + .47, P + .6,
                               top_poly=[(x - .08, -.16), (x + .08, -.16), (x + .08, .16), (x - .08, .16)]); rows.mark(b, MOSS, .04)
        # carved notch marks on the south face of the post (low / middle / high = 1 / 2 / 3 bars), deep and chunky
        for k, zz in enumerate((.72, 1.0, 1.28)):
            for j in range(k + 1):
                xx = x - .07 * k + .14 * j - .03
                b = rows.snap(); box(bm, xx, xx + .07, -.33, -.25, zz, zz + .16); rows.mark(b, CRUST, .15)
    Ry = Matrix.Rotation(math.radians(90), 3, "Y")
    b = rows.snap(); cyl(bm, .11, -.62, .64, 10, M=Ry, off=Vector((0, 0, P))); rows.mark(b, BRONZE, .08)           # pivot pin
    for x0, x1 in ((-.58, -.5), (.5, .58)):                                                                     # hubs (outer faces of the posts)
        b = rows.snap(); cyl(bm, .24, x0, x1, 12, M=Ry, off=Vector((0, 0, P))); rows.mark(b, BRONZE, .12)
    for k in range(6):                                                                                          # bolt heads on the west hub
        a = k / 6 * 6.283
        b = rows.snap(); cyl(bm, .045, -.64, -.58, 6, M=Ry, off=Vector((0, math.cos(a) * .17, P + math.sin(a) * .17))); rows.mark(b, BRONZE, .2)
    # quadrant: thick stone fan (x .46..64), deep notches: rim teeth from R0 .95 to R1 1.36 except at the 3 notch angles
    R0, R1 = .95, 1.36
    def seg(a0, a1, r0, r1, x0, x1, row, extra=0.0):
        q = [(r0, a0), (r0, a1), (r1, a1), (r1, a0)]
        yz = [(r * math.cos(math.radians(a)), P + r * math.sin(math.radians(a))) for r, a in q]
        b2 = rows.snap()
        bot = [bm.verts.new(Vector((x0, y, z))) for y, z in yz]
        top = [bm.verts.new(Vector((x1, y, z))) for y, z in yz]
        for i in range(4): bm.faces.new((bot[i], bot[(i + 1) % 4], top[(i + 1) % 4], top[i]))
        bm.faces.new(list(reversed(bot))); bm.faces.new(top)
        rows.mark(b2, row, extra)
    steps = [-54 + i * 9 for i in range(13)]
    for i in range(12):
        seg(steps[i], steps[i + 1], .25, R0, .46, .64, WETSTONE, .12)
    notch = [-35, 0, 35]
    for i in range(27):
        a0 = -54 + i * 4; a1 = a0 + 4
        if any(abs((a0 + a1) / 2 - n) < 6 for n in notch): continue
        seg(a0, a1, R0, R1, .46, .64, STONE, .02)
    for n in notch:                                                                                 # notch floors: dark tide stone
        seg(n - 6, n + 6, R0 - .07, R0, .45, .65, TIDE, -.1)
    for a0 in (-56, 52):                                                                            # bronze end caps of the rim
        seg(a0, a0 + 4, .25, R1 + .04, .44, .66, BRONZE, .1)
    b = rows.snap(); box(bm, .46, .64, -.3, .3, .34, P - .1); rows.mark(b, STONE)                       # plate support
    # marks on the plate face (x .64) next to each notch, bigger than v14 (.15 -> .2)
    for kind, ang in ((0, -35), (1, 0), (2, 35)):
        cy = .6 * math.cos(math.radians(ang)); cz = P + .6 * math.sin(math.radians(ang))
        for poly in mark_poly(kind, cy, cz, .2):
            plate_x(bm, rows, poly, .64, .06, CRUST, .22)
    # moss tufts at the plinth foot
    for k in range(4):
        a = rng.uniform(0, 6.283)
        b = rows.snap(); lump(bm, Vector((.15 + math.cos(a) * .85, math.sin(a) * .85, .02)), .22, .18, .1, seed + k, sub=1, amp=.3, sink=.3); rows.mark(b, CUSHION, .02)
    return finish(sc, name, bm, rows)

def lever_arm(sc, name, seed):
    """B10 swinging arm (pivot at origin, rotation about x; same extents/pointer as v14): worn timber beam along y with
    three bronze straps, a carved stone counterweight with a lifting ring at the south end, a bronze grip at the north
    end, and the bronze pointer tongue that sits in the quadrant notches (x .66..82, y 1.0..1.36)."""
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); prism(bm, [(-.16, -1.35), (.16, -1.35), (.16, 2.05), (-.16, 2.05)], -.15, .15); rows.mark(b, TIMBER, .04)
    b = rows.snap(); box(bm, -.17, .17, -1.3, 2.0, .13, .16); rows.mark(b, TIMBER, .16)               # lighter worn top
    for y in (-.45, .75, 1.7):
        strap(bm, rows, y, .16, .15, t=.04, w=.12)
    for y in (-.45, .75, 1.7):                                                                       # rivets on the straps
        for s in (-1, 1):
            b = rows.snap(); box(bm, s * .21 - .03, s * .21 + .03, y - .03, y + .03, -.03, .03); rows.mark(b, BRONZE, .2)
    # counterweight: chamfered stone block + carved band + lifting ring on top
    def oct_(hx, hy, ch): return [(hx, -hy + ch), (hx, hy - ch), (hx - ch, hy), (-hx + ch, hy), (-hx, hy - ch), (-hx, -hy + ch), (-hx + ch, -hy), (hx - ch, -hy)]
    b = rows.snap(); prism(bm, [(p[0], p[1] - 1.05) for p in oct_(.36, .4, .1)], -.62, .05); rows.mark(b, mossy(seed, wet_below=-.45))
    b = rows.snap(); prism(bm, [(p[0], p[1] - 1.05) for p in oct_(.40, .44, .11)], -.32, -.2); rows.mark(b, CARVING, .08)
    b = rows.snap(); prism(bm, [(p[0], p[1] - 1.05) for p in oct_(.36, .4, .1)], .05, .16, top_poly=[(p[0], p[1] - 1.05) for p in oct_(.24, .28, .07)]); rows.mark(b, MOSS, .04)
    b = rows.snap(); torus(bm, Vector((0, -1.05, .26)), .1, .035, "x", 12, 5); rows.mark(b, BRONZE, .12)
    # grip: bronze socket + rounded knob
    b = rows.snap(); box(bm, -.2, .2, 2.0, 2.18, -.19, .19); rows.mark(b, BRONZE, .05)
    b = rows.snap(); cyl(bm, .13, 2.18, 2.32, 10, M=Matrix.Rotation(math.radians(-90), 3, "X")); rows.mark(b, BRONZE, .15)
    b = rows.snap(); box(bm, -.2, .2, .2, .48, -.19, .19); rows.mark(b, BRONZE)                       # pivot boss
    b = rows.snap(); box(bm, .1, .82, 1.06, 1.24, -.06, .06); rows.mark(b, BRONZE, .05)               # bar out to the plate
    b = rows.snap(); box(bm, .66, .82, 1.0, 1.36, -.09, .09); rows.mark(b, BRONZE, .1)                # pointer tongue
    return finish(sc, name, bm, rows, z0=-.6, z1=.3)

# ---------------------------------------------------------------- gorge cliffs
def cliff(sc, name, seed, width, height, facing, far=False, depth=6.0, rough_back=False):
    """Layered gorge wall facing `facing` (Unity: 'E' faces +x (west wall), 'W' faces -x, 'S' faces -z (north wall),
    'N' faces +z (south wall)). Dipping strata layers with ledges and overhangs (dark undersides), deep vertical cracks,
    wet vertical streaks carried in u (one row, no checkerboard), moss on ledges and cushions."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    n = 26; z = -2.0; k = 0
    cracks = [rng.uniform(-width * .4, width * .4) for _ in range(3)]
    def streak(f):
        c = f.calc_center_median()
        s_ = noise.noise(Vector((c.x * .45 + seed, c.y * .45, 0)))
        return -.12 - .22 * max(0.0, s_ - .1) / .6 - (.15 if c.z < 1.0 else 0)
    def row(f):
        if f.normal.z > .6: return MOSS if noise.noise(f.calc_center_median() * .8 + Vector((seed, 0, 0))) > -.4 else CUSHION
        if f.normal.z > .3: return MOSS
        c = f.calc_center_median()                  # damp seeps: vertical green streaks down the faces
        sp = noise.noise(Vector((c.x * .2 + seed, c.y * .2, c.z * .025)))
        if sp > .32: return MOSS
        if sp > .22: return LICHEN
        if c.z < 2.2: return WETSTONE
        return STONE
    while z < height:
        h = rng.uniform(1.1, 2.6) if z < height - 3 else height - z + .5
        d0 = 1.1 * math.sin(k * 1.9 + seed) + rng.uniform(-.6, .6) + z * .04
        if rng.random() < .25: d0 -= 1.0            # an overhanging band
        front = []
        for i in range(n + 1):
            x = -width / 2 + i * width / n
            e = abs(x) / (width / 2)
            off = d0 + .9 * noise.noise(Vector((x * .3 + seed, k * .55, 0))) + .35 * noise.noise(Vector((x * 1.1, k, seed)))
            off -= (2.6 * (e - .78) / .22 if e > .78 else 0)
            for cx in cracks:
                if abs(x - cx) < width / n * .6: off -= 1.6
            front.append((x, -min(max(off, -min(3.2, depth - .4)), 1.9)))
        if rough_back:                              # free-standing ridge: the back is rock too (seen from the far side)
            back = [(x, depth + max(0.0, min(1.6, .2 + .6 * math.sin(k * 2.3 + seed) + 1.0 * noise.noise(Vector((x * .35 - seed, k * 1.3, 3))) + .5 * noise.noise(Vector((x * 1.2, k * 2.1, 7)))) - (1.2 * (abs(x) / (width / 2) - .8) / .2 if abs(x) / (width / 2) > .8 else 0))) for x, _ in front]
            poly = front + list(reversed(back))
        else:
            poly = front + [(width / 2, depth), (-width / 2, depth)]
        # battered / overhanging band faces (v07): the front leans back or out per band, so the faces catch light unevenly
        lean = h * rng.uniform(-.12, .25)
        nf = len(front)
        top_poly = [(px, min(depth - .15, py + lean + .12 * h * noise.noise(Vector((px * .4, k * 1.7, seed))))) if i < nf else (px, py) for i, (px, py) in enumerate(poly)]
        b = rows.snap(); prism(bm, poly, z, z + h, top_poly=top_poly); rows.mark(b, row, streak)
        if k > 0 and rng.random() < .75:
            for j in range(rng.randint(1, 3)):
                x = rng.uniform(-width * .4, width * .4)
                b = rows.snap(); lump(bm, Vector((x, -min(d0, 1.5) - .2, z + .05)), rng.uniform(.7, 1.4), .55, .34, seed + j + k, amp=.2, sink=.1); rows.mark(b, CUSHION)
        for _iv in range(2 if rng.random() < .5 else 1):
          if k > 1 and rng.random() < .8:
            i0 = rng.randint(3, n - 4)
            yv = max(front[j][1] for j in (i0 - 1, i0, i0 + 1))
            ivy(bm, rows, front[i0][0] - .45, front[i0][0] + .45, yv, -1, z + h, rng.uniform(1.2, min(3.2, h + 1.5)), rng.randint(3, 6), rng)
        z += h; k += 1
    for v in bm.verts: v.co.z += v.co.x * .09                    # dipping strata
    rot = {"S": 0, "E": 90, "N": 180, "W": -90}[facing]
    M = Matrix.Rotation(math.radians(rot), 3, "Z")
    for v in bm.verts: v.co = M @ v.co
    return finish(sc, name, bm, rows, z0=-2, z1=height * .8)

# ---------------------------------------------------------------- B8c2 gorge rock kit (replaces the slab-stack cliffs)
# Six rock SHAPES (GORGE below), each a closed heightfield shell: a subdivided blockout grid displaced by voronoi
# columns (vertical joints + cracks) and fbm, 2-3 big shelves that fade along the wall, rounded crown and ends,
# decimated to budget. Rows act as vertex colour: moss on up-facing shelves/crown, dark wet streaks running down
# from under the shelves, a pale lichen band, wet dark foot. Baked light per facing (rotated before shading), so
# a shape is exported once per facing it is used in (Gd_Cliff* names kept: the builder placements are unchanged).
def _ss(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

def _fbm(p, oct_=3):
    s, a, f = 0.0, 1.0, 1.0
    for _ in range(oct_):
        s += a * noise.noise(p * f); a *= .5; f *= 2.03
    return s

GORGE = {   # shape: width, height, depth, shelves [(height frac, recess m)], rough back, seed
    "A": (16.0, 21.0, 6.0, [(.30, 1.3), (.58, 1.1), (.80, .9)], False, 101),
    "B": (13.0, 17.0, 6.0, [(.36, 1.2), (.68, 1.0)], False, 202),
    "C": (16.0, 23.0, 6.0, [(.26, 1.2), (.50, 1.2), (.76, 1.0)], False, 303),
    "D": (14.0, 14.0, 2.0, [(.40, .7), (.72, .5)], False, 404),
    "E": (14.0, 15.0, 2.0, [(.42, .6), (.74, .5)], True, 505),
    "F": (12.0, 9.0, 2.0, [(.55, .5)], True, 606),
}

def gorge(sc, name, shape, facing, sx=1.0, sz=1.0, ratio=.42):
    W, H, D, shelves, rough, seed = GORGE[shape]
    rng = random.Random(seed)
    NX = int(W / .4) + 1; NZ = int((H + 2) / .3) + 1
    off = Vector((seed * .37, seed * .11, seed * .53))
    def top_of(x):
        tx = abs(x) / (W / 2)
        return min(H - .5, H * (1 - .16 * _ss(.55, 1.0, tx)) - 1.2 + 2.6 * _fbm(Vector((x * .09, 0, 0)) + off, 3) + .9 * noise.noise(Vector((x * .35, 1, 0)) + off))
    SH = 4                                                              # rows spent on each shelf (fixed, so the grid stays regular)
    NB = NZ
    NZ = NB + SH * len(shelves)
    def face_y(x, z):
        """Rock relief of the face without the shelves: buttresses/gullies, voronoi columns + joints, fbm."""
        y = -.75 + .04 * max(0.0, z)                                   # leans back with height (battered gorge wall)
        y -= 1.1 * noise.noise(Vector((x * .13, z * .028, 5)) + off)   # big buttresses and gullies running down the wall
        dist, pts = noise.voronoi(Vector((x * .22, z * .085, seed * .1)), distance_metric="DISTANCE")
        cell = pts[0]
        y -= .8 * noise.noise(Vector((cell.x * 7.1, cell.y * 5.3, cell.z * 3.7)))   # each column juts out its own amount
        y += .7 * (1 - _ss(.0, .16, dist[1] - dist[0]))                 # vertical joints / cracks recess
        y += .45 * _fbm(Vector((x * .4, z * .3, 0)) + off) + .14 * noise.noise(Vector((x * 1.4, z * 1.1, 2)) + off)
        return y
    def column(x):
        """(z, y) profile of one column: the face rises; at each shelf the profile runs back nearly level (a ledge
        that carries moss), so ledges are real flat tops, not steep bands. Never overhangs (cummax), so no dark
        eye-like undersides."""
        zt = top_of(x)
        sh = []
        for k, (hf, R) in enumerate(shelves):
            hs = hf * (zt + 2) - 2 + .05 * x + 1.6 * noise.noise(Vector((x * .07, k * 3.1, 0)) + off)
            amt = R * _ss(-.15, .3, noise.noise(Vector((x * .09 + k * 5, 0, 1)) + off) + .05)
            sh.append((hs, amt))
        sh.sort()
        SHELF_AT[round(x, 2)] = sh
        knots = [(0, -2.0)]
        span = NB - 1
        for k, (hs, amt) in enumerate(sh):                              # shelf k occupies rows [a, a+SH]
            a = round((hs + 2) / (zt + 2) * span) + k * SH
            a = max(knots[-1][0] + 2, a)
            knots.append((a, hs)); knots.append((a + SH, hs + .08 + .04 * amt))
        knots.append((NZ - 1, zt))
        prof = []; push = 0.0; ki = 0; ymax = -9.0
        for j in range(NZ):
            while ki < len(knots) - 2 and j > knots[ki + 1][0]: ki += 1
            (j0, z0), (j1, z1) = knots[ki], knots[ki + 1]
            f = (j - j0) / max(1, j1 - j0); z = z0 + (z1 - z0) * f
            shelf = (ki % 2 == 1)                                       # odd segments are the ledges
            if shelf: push_j = sum(a for (_, a) in sh[:(ki // 2)]) + sh[ki // 2][1] * f
            else: push_j = sum(a for (_, a) in sh[:(ki + 1) // 2])
            y = face_y(x, z) + push_j
            if j: y = max(y, prof[-1][1] - .3 * abs(z - prof[-1][0]))   # leans out at most ~17 deg: no deep eye-like undersides
            prof.append((z, min(max(y, -1.9), D - .45)))
        return prof
    def back_y(x, z):
        if not rough: return D
        b = .9 + .5 * _fbm(Vector((x * .2, z * .15, 9)) + off) + .35 * noise.noise(Vector((x * .6, z * .5, 4)) + off)
        return D + max(.15, b)
    SHELF_AT = {}
    bm = bmesh.new(); rows = Rows(bm)
    F = [[None] * NZ for _ in range(NX)]; Bk = [[None] * NZ for _ in range(NX)]
    for i in range(NX):
        x = -W / 2 + i * W / (NX - 1); tx = abs(x) / (W / 2)
        prof = column(x)
        for j in range(NZ):
            t = j / (NZ - 1)
            z, yf = prof[j]
            endw = _ss(.74, 1.0, tx); capw = _ss(.9, 1.0, t)
            w = max(endw, capw)
            zz = z + (.8 * capw) * (1 - endw)                           # rounded crown keeps rising a little as it rolls back
            yb = back_y(x, z)
            spine = (yf + yb) / 2 if rough else D
            xin = x - math.copysign(endw * (1.1 + .9 * _fbm(Vector((z * .25, 7, 0)) + off, 2)), x) * (1 - capw)   # ends roll inward (no flat side slab)
            boundary = i in (0, NX - 1) or j == NZ - 1
            if boundary:
                v = bm.verts.new(Vector((xin, spine, zz))); F[i][j] = Bk[i][j] = v; continue
            F[i][j] = bm.verts.new(Vector((xin, yf + (spine - yf) * w, zz)))
            Bk[i][j] = bm.verts.new(Vector((xin if rough else x, yb + (spine - yb) * w if rough else D, zz)))
    def face(vs):
        u = []
        for v in vs:
            if v not in u: u.append(v)
        if len(u) >= 3:
            try: bm.faces.new(u)
            except ValueError: pass
    for i in range(NX - 1):
        for j in range(NZ - 1):
            face([F[i][j], F[i + 1][j], F[i + 1][j + 1], F[i][j + 1]])
            face([Bk[i][j + 1], Bk[i + 1][j + 1], Bk[i + 1][j], Bk[i][j]])
        face([F[i][0], Bk[i][0], Bk[i + 1][0], F[i + 1][0]])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.002)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if sx != 1.0 or sz != 1.0:
        for v in bm.verts: v.co.x *= sx; v.co.z = -2 + (v.co.z + 2) * sz
    for v in bm.verts: v.co.z += v.co.x * .05                          # gentle dip of the beds
    rot = {"S": 0, "E": 90, "N": 180, "W": -90}[facing]
    M = Matrix.Rotation(math.radians(rot), 3, "Z")
    for v in bm.verts: v.co = M @ v.co
    # decimate the dense blockout to budget (Blender collapse), then shade + rows on the final faces
    me = bpy.data.meshes.new(name + "_tmp"); bm.to_mesh(me); bm.free()
    tmp = bpy.data.objects.new(name + "_tmp", me); sc.collection.objects.link(tmp)
    mod = tmp.modifiers.new("dec", "DECIMATE"); mod.ratio = ratio; mod.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    bm = bmesh.new(); bm.from_object(tmp, dg)
    bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.meshes.remove(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    HH = H * sz
    Mi = M.transposed()
    def local(c): return Mi @ c                                        # back to shape space (x along wall, -y = front)
    def row(f):
        c = local(f.calc_center_median()); n = f.normal
        lz = (c.z - c.x * .05 + 2) / sz - 2; hf = (lz + 2) / (H + 2)   # back in authoring heights (undo dip + z scale)
        m = noise.noise(Vector((c.x * .5, c.z * .5, seed)))
        if n.z > .62: return MOSS if m > -.45 else CUSHION
        if n.z > .38: return MOSS if m > .05 else YGREEN
        if n.z < -.75: return WETSTONE                                 # shelf undersides: dark, wet
        if lz < .6 + .5 * noise.noise(Vector((c.x * .3, 0, seed))): return WETSTONE   # wet dark foot
        xs = min(SHELF_AT, key=lambda k: abs(k - c.x / sx))
        for hs, amt in SHELF_AT[xs]:                                    # moss drapes over each shelf edge (reads from below)
            drape = (.5 + 1.1 * amt) * (.6 + .5 * noise.noise(Vector((c.x * .8, hs, seed))))
            if amt > .2 and hs - drape < lz < hs + .15: return MOSS if m > -.3 else CUSHION
        st = noise.noise(Vector((c.x * .55 + seed, 0, c.z * .03)))     # streaks: vertical (x only, very long in z)
        if st > .33 and hf < .85: return WETSTONE
        if st > .25 and hf < .85: return TIDE if st > .45 else WETSTONE
        lb = .52 + .06 * noise.noise(Vector((c.x * .15, 3, seed)))     # pale lichen band
        if abs(hf - lb) < .055: return LICHEN if m > -.5 else PALE
        if m > .48: return LICHEN
        return STONE
    rmap = {f: row(f) for f in bm.faces}
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        r = rmap[f]; v = (r + .5) / ROWS
        c = f.calc_center_median()
        ex = -.08 if r in (WETSTONE, TIDE) else (.06 if r in (LICHEN, PALE) else 0.0)
        for l in f.loops:
            n = (l.vert.normal * .6 + f.normal * .4).normalized()
            u = shade_key(n, l.vert.co.z, -2, HH * .85, ex)   # B10: value steps (lit vs shade) on the gorge walls
            l[uv].uv = (u, v)
    for f in bm.faces: f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.link_faces[0].normal.angle(e.link_faces[1].normal) > math.radians(55): e.smooth = False
    return _mesh_obj(sc, name, bm)

# ---------------------------------------------------------------- broken ivy walls
def ruin_wall(sc, name, seed, length, height, along):
    """Broken ashlar wall: courses of blocks, top stepping down towards one end, ivy curtains on both faces."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    T = .8; z = -.4; ci = 0
    while z < height:
        h = rng.uniform(.42, .58); z1 = z + h
        x = -length / 2 + (rng.uniform(.2, .5) if ci % 2 else 0)
        if x > -length / 2:
            b = rows.snap(); box(bm, -length / 2, x - .03, -T / 2, T / 2, z, z1 - .03); rows.mark(b, mossy(seed + ci))
        while x < length / 2:
            x1 = min(length / 2, x + rng.uniform(.7, 1.3))
            frac = (x1 + length / 2) / length
            limit = height * (1 - .75 * frac ** 1.4) + rng.uniform(-.3, .3)
            if z1 <= limit + .2:
                dy = rng.uniform(-.05, .05)
                b = rows.snap(); box(bm, x + .03, x1 - .03, -T / 2 + dy, T / 2 + dy, z, z1 - .03); rows.mark(b, mossy(seed + ci + int(x * 5), wet_below=.2))
            x = x1
        z = z1; ci += 1
    for k in range(4):
        b = rows.snap(); lump(bm, Vector((rng.uniform(-length / 2, length / 2), rng.choice((-1, 1)) * rng.uniform(.8, 1.4), .1)), .4, .35, .28, seed + k, amp=.15); rows.mark(b, mossy(seed + k))
    ivy(bm, rows, -length / 2 + .2, length * .1, -T / 2, -1, height * .95, 2.4, 10, rng)
    ivy(bm, rows, -length / 2 + .2, length * .1, T / 2, 1, height * .95, 2.4, 8, rng)
    if along == "y":
        M = Matrix.Rotation(math.radians(90), 3, "Z")
        for v in bm.verts: v.co = M @ v.co
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- the hidden temple: old-waterfall niche + shutter
def niche(sc, name, seed):
    """Carved surround set in the west cliff pocket, front facing Unity -z (south). Opening x +-1.4, 3.4 high; recess 2.6
    deep with a plinth for the cache; stepped jambs, lintel with a stepped key band (geometric), the dry spill lip of the
    old waterfall above with a dark wet streak. The shutter (separate) closes the opening. Origin = ground at the
    opening's centre (front plane y 0)."""
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    W, H, D = 1.4, 3.4, 2.6
    def B(x0, x1, y0, y1, z0, z1, row=None, extra=0.0):
        b = rows.snap(); box(bm, x0, x1, y0, y1, z0, z1); rows.mark(b, row if row is not None else mossy(seed, wet_below=.3), extra)
    B(-3.8, -W, 0, 2.0, -.5, 6.4); B(W, 3.8, 0, 2.0, -.5, 6.4)
    B(-W, W, 0, 2.0, H, 6.4)
    B(-W - .3, W + .3, D, D + .4, -.5, H + .3, CARVING)                   # back wall (dark)
    B(-W - .3, -W, 0, D + .2, -.5, H + .3, CARVING); B(W, W + .3, 0, D + .2, -.5, H + .3, CARVING)
    B(-W - .3, W + .3, 0, D + .3, H, H + .3, CARVING)
    B(-W, W, 0, D, -.5, .08, STONE)
    B(-.4, .4, 1.5, 2.2, .08, .85, PALE, .1)                               # plinth for the cache
    # stepped jambs + lintel mouldings
    for s in (-1, 1):
        B(min(s * W, s * (W + .75)), max(s * W, s * (W + .75)), -.26, 0, -.3, H + .3, STONE, .05)
        B(min(s * (W + .75), s * (W + 1.35)), max(s * (W + .75), s * (W + 1.35)), -.13, 0, -.3, H + .7, LICHEN)
    B(-W - 1.35, W + 1.35, -.32, 0, H + .3, H + 1.1, STONE, .05)
    for i in range(7):
        x = -2.1 + i * .7; hi = i % 2
        B(x - .24, x + .24, -.42, -.3, H + .42 + .18 * hi, H + .82 + .18 * hi, CARVING, .1)
    # spill lip of the old waterfall + its dark streak down the surround
    B(-1.15, 1.15, -1.5, 0, 5.75, 6.05, mossy(seed + 4))
    for s in (-1, 1): B(s * 1.15 - .15, s * 1.15 + .15, -1.5, 0, 5.75, 6.35, LICHEN)
    B(-.85, .85, -.36, -.3, H + 1.15, 5.75, TIDE)
    # steps in front
    B(-2.0, 2.0, -1.4, 0, -.4, .14, PALE, -.05); B(-1.6, 1.6, -.7, 0, -.4, .26, PALE, -.05)
    ivy(bm, rows, 1.6, 3.6, -.02, -1, 6.3, 3.0, 8, rng)
    ivy(bm, rows, -3.6, -2.4, -.02, -1, 6.3, 2.0, 4, rng)
    return finish(sc, name, bm, rows)

def shutter(sc, name):
    """Stone shutter 2.9 x 3.45 x .36 (origin bottom centre, front at y -.18) with carved concentric squares."""
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); box(bm, -1.45, 1.45, -.18, .18, 0, 3.45); rows.mark(b, STONE)
    for r_, row, pr in ((1.05, CARVING, .04), (.8, STONE, .07), (.5, CARVING, .1), (.25, LICHEN, .13)):
        b = rows.snap(); box(bm, -r_, r_, -.18 - pr, -.18, 1.72 - r_, 1.72 + r_); rows.mark(b, row, .1)
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- water pieces
def waterfall(sc, name, height):
    """Thin ribbon (own material, UV v runs down in metres / 4 for a slow scroll). Origin = top lip; front faces -Y."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.verify()
    R = 30; C = 3
    grid = []
    for j in range(R + 1):
        t = j / R; z = -t * height
        w = .55 + .5 * t
        bow = -.35 * math.sin(min(1, t * 6) * math.pi / 2)
        row = []
        for i in range(C + 1):
            s = i / C * 2 - 1
            x = s * w + .08 * math.sin(t * 9 + s)
            row.append(bm.verts.new(Vector((x, bow - .06 * (1 - s * s), z))))
        grid.append(row)
    for j in range(R):
        for i in range(C):
            f = bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
            for l in f.loops:
                jj = next(k for k in range(R + 1) if l.vert in grid[k]); ii = grid[jj].index(l.vert)
                l[uv].uv = (ii / C, -jj / R * height / 4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bm.faces[0].normal.y > 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return _mesh_obj(sc, name, bm)

def foam(sc, name, seed):
    rng = random.Random(seed)
    bm = bmesh.new(); rows = Rows(bm)
    for k in range(9):
        a = rng.uniform(0, 6.283); r = rng.uniform(0, 1.0)
        b = rows.snap(); lump(bm, Vector((math.cos(a) * r, math.sin(a) * r * .7, 0)), rng.uniform(.45, .8), rng.uniform(.4, .7), rng.uniform(.18, .3), seed + k, amp=.25, sink=.2); rows.mark(b, FOAM, .3)
    return finish(sc, name, bm, rows)

def fall_lip(sc, name, seed):
    """Stone spout at the top of the waterfall (front -Y)."""
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); box(bm, -1.3, 1.3, -1.2, .6, -.6, 0); rows.mark(b, mossy(seed))
    for s in (-1, 1):
        b = rows.snap(); box(bm, s * 1.0 - .3, s * 1.0 + .3, -1.2, .6, 0, .45); rows.mark(b, mossy(seed + 1))
    return finish(sc, name, bm, rows)

# ---------------------------------------------------------------- build + export
def makers(sc):
    return [
        lambda: gate_frame(sc, "Gd_GateFrame", 11),
        lambda: gate_slab(sc, "Gd_GateSlab", 12),
        lambda: counterweight(sc, "Gd_Counterweight"),
        lambda: rope(sc, "Gd_Rope"),
        lambda: basin(sc, "Gd_Basin", 13),
        lambda: channel(sc, "Gd_Channel", 14),
        lambda: culvert(sc, "Gd_Culvert", 15),
        lambda: header_trough(sc, "Gd_HeaderTrough", 16),
        lambda: lever_base(sc, "Gd_LeverBase", 17),
        lambda: lever_arm(sc, "Gd_LeverArm", 18),
        lambda: gorge(sc, "Gd_CliffE_A", "A", "E"),
        lambda: gorge(sc, "Gd_CliffE_B", "B", "E"),
        lambda: gorge(sc, "Gd_CliffW_A", "A", "W"),
        lambda: gorge(sc, "Gd_CliffW_B", "B", "W"),
        lambda: gorge(sc, "Gd_CliffS_A", "C", "S"),
        lambda: gorge(sc, "Gd_CliffS_B", "C", "S", sx=.75, sz=.83),
        lambda: gorge(sc, "Gd_CliffN_A", "D", "N"),
        lambda: gorge(sc, "Gd_CliffRidge", "E", "N"),
        lambda: gorge(sc, "Gd_CliffE_C", "D", "E", sx=.86, sz=1.2),
        lambda: basin_floor(sc, "Gd_BasinFloor", 5),
        lambda: puddle(sc, "Gd_Puddle_A", 71, 1.1),
        lambda: puddle(sc, "Gd_Puddle_B", 72, .75),
        lambda: pebbles(sc, "Gd_Pebbles_A", 73),
        lambda: pebbles(sc, "Gd_Pebbles_B", 74),
        lambda: fern(sc, "Gd_Fern_A", 75, 8),
        lambda: fern(sc, "Gd_Fern_B", 76, 6),
        lambda: gorge(sc, "Gd_RidgeE", "F", "E"),
        lambda: ruin_wall(sc, "Gd_RuinWall_X", 31, 6.0, 3.2, "x"),
        lambda: ruin_wall(sc, "Gd_RuinWall_Y", 32, 5.0, 2.8, "y"),
        lambda: niche(sc, "Gd_Niche", 33),
        lambda: shutter(sc, "Gd_Shutter"),
        lambda: waterfall(sc, "Gd_Waterfall", 21.5),
        lambda: foam(sc, "Gd_FallFoam", 34),
        lambda: fall_lip(sc, "Gd_FallLip", 35),
    ]

def build(folder=None, only=None, export_now=False):
    sc = scene()
    made = []
    for mk in makers(sc):
        o = mk()
        if only and o.name not in only: continue
        made.append(o)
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

if OUT and not globals().get("GD_LIVE"):
    print(build(OUT, export_now=True))
