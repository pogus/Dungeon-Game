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

def finish(sc, name, bm, rows, z0=None, z1=None, recalc=True):
    if recalc: bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f not in rows.leaves])
    bm.normal_update()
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
        b = rows.snap(); box(bm, x0, x1, -d, d, 0, H + rng.uniform(-.06, .0)); rows.mark(b, lambda f: MOSS if f.calc_center_median().z < .5 and f.normal.z < .5 else TIMBER)
    for z in (.5, 2.55, 4.6):
        b = rows.snap(); box(bm, -W / 2, W / 2, -.29, .29, z, z + .34); rows.mark(b, BRONZE, .06)
    for x in (-W / 2, W / 2 - .3):
        b = rows.snap(); box(bm, x, x + .3, -.3, .3, 0, H); rows.mark(b, BRONZE)
    # lifting lugs on top
    for x in (-1.6, 1.6):
        b = rows.snap(); box(bm, x - .25, x + .25, -.18, .18, H, H + .45); rows.mark(b, BRONZE)
    return finish(sc, name, bm, rows)

def counterweight(sc, name):
    """Plain octagonal stone weight with two bronze bands, hung from a yoke. Origin = top of the yoke."""
    bm = bmesh.new(); rows = Rows(bm)
    oct_ = [(math.cos((k + .5) / 8 * 6.283) * .78, math.sin((k + .5) / 8 * 6.283) * .78) for k in range(8)]
    b = rows.snap(); prism(bm, oct_, -2.0, -.35); rows.mark(b, mossy(5))
    for z in (-1.75, -.75):
        b = rows.snap(); prism(bm, [(p[0] * 1.06, p[1] * 1.06) for p in oct_], z, z + .22); rows.mark(b, BRONZE, .05)
    b = rows.snap(); box(bm, -.55, .55, -.16, .16, -.38, -.1); rows.mark(b, BRONZE)
    b = rows.snap(); box(bm, -.12, .12, -.12, .12, -.12, 0); rows.mark(b, BRONZE)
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
        crust_top = zm - .16; crust_bot = crust_top - .17
        for (ya, yb) in ((cz - 1.65, cz - .72), (cz + .72, gy - .3), (gy + .3, cz + 1.65)):
            if yb - ya < .05: continue
            plate_x(bm, rows, [(ya, F0 + .02), (yb, F0 + .02), (yb, crust_bot), (ya, crust_bot)], xw1, .1, TIDE)
            plate_x(bm, rows, [(ya, crust_bot), (yb, crust_bot), (yb, crust_top), (ya, crust_top)], xw1, .13, CRUST, .3)
            plate_x(bm, rows, [(ya, crust_top + .03), (yb, crust_top + .03), (yb, .44), (ya, .44)], xw1, .07, PALE, .1)   # dry bleached stone above the line
        # across the mouth: tide/crust on the lintel/sill faces when the line is above/below the mouth
        if crust_top > -.05:
            plate_x(bm, rows, [(cz - .72, -.08), (cz + .72, -.08), (cz + .72, crust_bot), (cz - .72, crust_bot)], xw1, .1, TIDE)
            plate_x(bm, rows, [(cz - .72, crust_bot), (cz + .72, crust_bot), (cz + .72, crust_top), (cz - .72, crust_top)], xw1, .13, CRUST, .3)
        plate_x(bm, rows, [(cz - .72, F0 + .02), (cz + .72, F0 + .02), (cz + .72, -1.17), (cz - .72, -1.17)], xw1, .1, TIDE)
        # gauge strip (pale, unstained) + marks + ticks
        plate_x(bm, rows, [(gy - .28, F0 + .02), (gy + .28, F0 + .02), (gy + .28, .44), (gy - .28, .44)], xw1, .15, PALE, .2)
        for k, zz in MARKS.items():
            for poly in mark_poly(k, gy, zz, .19):
                plate_x(bm, rows, poly, xw1 + .15, .06, CARVING, .05)
        # crust tick on the gauge exactly under the target mark (the water stopped here)
        plate_x(bm, rows, [(gy - .3, crust_bot), (gy + .3, crust_bot), (gy + .3, crust_top), (gy - .3, crust_top)], xw1 + .15, .04, CRUST, .3)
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
    """The paved basin floor as its own NON-colliding mesh (v09): players walk on the terrain at -1.5; flagstone
    colliders 4 cm proud put the validator's ground eye starts inside geometry."""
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
                t2 = top + rng.uniform(-.06, .05)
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
        b = rows.snap(); box(bm, x1 + .03, x - .03, -1.25, 1.25, -.12, .07 + rng.uniform(-.015, .02)); rows.mark(b, lambda f: PALE if f.normal.z > .5 else STONE, -.05)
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
def lever_base(sc, name, seed):
    """Lever stand: plinth, two cheeks (x +-.35) with the bronze pivot pin at z 1.5, and the notched quadrant plate on the
    east side (x .48..62) in the YZ plane: three notches at -35 / 0 / +35 deg (from +Y towards +Z), each carved with its
    mark: triangle down (low), disc (middle), triangle up (high). Origin = ground under the pivot."""
    bm = bmesh.new(); rows = Rows(bm)
    P = 1.5
    b = rows.snap(); box(bm, -.6, .9, -.85, .85, -.3, .35); rows.mark(b, mossy(seed))
    for x in (-.35, .35):
        b = rows.snap(); box(bm, x - .12, x + .12, -.3, .3, .3, P + .55); rows.mark(b, STONE)
    Ry = Matrix.Rotation(math.radians(90), 3, "Y")
    b = rows.snap(); cyl(bm, .13, -.55, .62, 10, M=Ry, off=Vector((0, 0, P))); rows.mark(b, BRONZE, .08)
    # quadrant: fan of segments in YZ, angles -52..52 deg; rim teeth between notches
    R0, R1 = .9, 1.28
    def seg(a0, a1, r0, r1, x0, x1, row, extra=0.0):
        pts = []
        for a in (a0, a1):
            pass
        q = [(r0, a0), (r0, a1), (r1, a1), (r1, a0)]
        yz = [(r * math.cos(math.radians(a)), P + r * math.sin(math.radians(a))) for r, a in q]
        b2 = rows.snap()
        bot = [bm.verts.new(Vector((x0, y, z))) for y, z in yz]
        top = [bm.verts.new(Vector((x1, y, z))) for y, z in yz]
        for i in range(4): bm.faces.new((bot[i], bot[(i + 1) % 4], top[(i + 1) % 4], top[i]))
        bm.faces.new(list(reversed(bot))); bm.faces.new(top)
        rows.mark(b2, row, extra)
    steps = [-52 + i * 8 for i in range(14)]
    for i in range(13):
        seg(steps[i], steps[i + 1], .25, R0, .48, .62, WETSTONE, .1)
    notch = [-35, 0, 35]
    a = -52.0
    for i in range(26):
        a0 = -52 + i * 4; a1 = a0 + 4
        mid = (a0 + a1) / 2
        if any(abs(mid - n) < 5 for n in notch): continue
        seg(a0, a1, R0, R1, .48, .62, STONE)
    # plate support down to the plinth
    b = rows.snap(); box(bm, .48, .62, -.25, .25, .3, P); rows.mark(b, STONE)
    # marks on the plate face (x .62) at radius .62 next to each notch: low = triangle down, mid = disc, high = up
    for kind, ang in ((0, -35), (1, 0), (2, 35)):
        cy = .62 * math.cos(math.radians(ang)); cz = P + .62 * math.sin(math.radians(ang))
        for poly in mark_poly(kind, cy, cz, .15):
            plate_x(bm, rows, poly, .62, .05, CRUST, .2)
    return finish(sc, name, bm, rows)

def lever_arm(sc, name, seed):
    """The swinging arm (pivot at origin, rotation about Unity x): timber beam along y from -1.3 to 2.1, stone
    counterweight at the south end, bronze handle at the north end, and a bronze pointer that sits in the quadrant
    notches (x .66..80, radius 1.02..1.32 along +y)."""
    bm = bmesh.new(); rows = Rows(bm)
    b = rows.snap(); box(bm, -.17, .17, -1.35, 2.15, -.15, .15); rows.mark(b, TIMBER)
    b = rows.snap(); box(bm, -.36, .36, -1.45, -.65, -.62, .22); rows.mark(b, mossy(seed))
    b = rows.snap(); box(bm, -.22, .22, 2.0, 2.3, -.2, .2); rows.mark(b, BRONZE, .05)
    b = rows.snap(); box(bm, -.2, .2, .2, .48, -.19, .19); rows.mark(b, BRONZE)
    b = rows.snap(); box(bm, .1, .82, 1.06, 1.24, -.06, .06); rows.mark(b, BRONZE, .05)        # bar out to the plate
    b = rows.snap(); box(bm, .66, .82, 1.0, 1.36, -.09, .09); rows.mark(b, BRONZE, .1)          # pointer tongue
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
        lambda: cliff(sc, "Gd_CliffE_A", 21, 16, 21, "E"),
        lambda: cliff(sc, "Gd_CliffE_B", 22, 13, 17, "E"),
        lambda: cliff(sc, "Gd_CliffW_A", 23, 16, 21, "W"),
        lambda: cliff(sc, "Gd_CliffW_B", 24, 13, 17, "W"),
        lambda: cliff(sc, "Gd_CliffS_A", 25, 16, 23, "S"),
        lambda: cliff(sc, "Gd_CliffS_B", 26, 12, 19, "S"),
        lambda: cliff(sc, "Gd_CliffN_A", 27, 14, 14, "N", depth=2.0),
        lambda: cliff(sc, "Gd_CliffRidge", 41, 14, 15, "N", depth=2.0, rough_back=True),
        lambda: cliff(sc, "Gd_CliffE_C", 53, 12, 17, "E", depth=2.0),
        lambda: basin_floor(sc, "Gd_BasinFloor", 5),
        lambda: cliff(sc, "Gd_RidgeE", 61, 12, 9, "E", depth=2.0, rough_back=True),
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
