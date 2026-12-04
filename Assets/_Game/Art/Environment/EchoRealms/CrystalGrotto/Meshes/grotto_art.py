# B7a Crystal Grotto art: crystal cluster family, strata rocks and vault ribs.
# Run inside Blender (MCP: exec(open(path).read())) or headless (blender -b --python grotto_art.py).
# Builds everything in its own scene "GrottoArt" (never the user's scene) and exports one FBX per asset
# next to this file. Units metres. Unity receives Blender (x, y, z) as (-x, z, -y).
# Hull constants must match CrystalGrottoBuilder.cs (A, B, N, WALL_TOP, VAULT_RISE).
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix

OUT = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() and __file__ else None
OUT = globals().get("GROTTO_OUT", OUT)
A, B, N, WALL_TOP, VAULT_RISE = 26.4, 31.4, 3.2, 9.0, 10.6

def scene():
    sc = bpy.data.scenes.get("GrottoArt") or bpy.data.scenes.new("GrottoArt")
    for o in list(sc.collection.all_objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for w in bpy.context.window_manager.windows:
        w.scene = sc
    return sc

def material(name, rgb, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    if emit > 0:
        for key in ("Emission Color", "Emission"):
            if key in p.inputs: p.inputs[key].default_value = (*rgb, 1); break
        p.inputs["Emission Strength"].default_value = emit
    return m

def finish(sc, name, bm, mat, box_uv=True):
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if box_uv:
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            n = f.normal
            for l in f.loops:
                c = l.vert.co
                if abs(n.z) > .75: l[uv].uv = (c.x / 8, c.y / 8)
                elif abs(n.x) > abs(n.y): l[uv].uv = (c.y / 8, c.z / 8)
                else: l[uv].uv = (c.x / 8, c.z / 8)
    bm.to_mesh(me); bm.free()
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o

# ---------------------------------------------------------------- crystals
def crystal(bm, base, axis, length, radius, rng):
    """Hexagonal prism with a pointed tip; base sunk along -axis so it roots in rock."""
    axis = axis.normalized()
    side = axis.orthogonal().normalized(); up = axis.cross(side)
    twist = rng.uniform(0, math.pi)
    root = base - axis * .35
    ring0, ring1 = [], []
    shoulder = length * rng.uniform(.68, .82)
    for k in range(6):
        a = twist + k * math.pi / 3
        r = radius * rng.uniform(.88, 1.08)
        d = side * math.cos(a) + up * math.sin(a)
        ring0.append(bm.verts.new(root + d * r))
        ring1.append(bm.verts.new(base + axis * shoulder + d * r * rng.uniform(.86, .98)))
    tip = bm.verts.new(base + axis * length + side * radius * rng.uniform(-.15, .15))
    bm.faces.new(list(reversed(ring0)))
    for k in range(6):
        j = (k + 1) % 6
        bm.faces.new((ring0[k], ring0[j], ring1[j], ring1[k]))
        bm.faces.new((ring1[k], ring1[j], tip))

def tilt(rng, max_deg, bias=None):
    th = math.radians(rng.uniform(0, max_deg)); ph = rng.uniform(0, 2 * math.pi)
    if bias is not None: ph = bias + rng.uniform(-.7, .7)
    return Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))

def cluster(sc, name, mat, seed, specs, down=False):
    rng = random.Random(seed); bm = bmesh.new()
    for (count, r_spread, h0, h1, rad0, rad1, max_tilt, fan) in specs:
        for _ in range(count):
            a = rng.uniform(0, 2 * math.pi); d = rng.uniform(0, r_spread)
            base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
            ax = tilt(rng, max_tilt, fan)
            if down: ax = Vector((ax.x, ax.y, -ax.z))
            crystal(bm, base, ax, rng.uniform(h0, h1), rng.uniform(rad0, rad1), rng)
    return finish(sc, name, bm, mat)

def curtain(sc, mat, seed):
    """A screen of tall crystals along X (6.2 m), two staggered rows, densest at eye height."""
    rng = random.Random(seed); bm = bmesh.new()
    for row, (y0, count, h0, h1) in enumerate(((0.0, 30, 2.2, 4.6), (-.55, 22, 1.4, 3.2), (.5, 18, 1.0, 2.4))):
        for i in range(count):
            x = -3.1 + 6.2 * (i + rng.uniform(.1, .9)) / count
            mid = 1 - abs(x) / 3.4
            base = Vector((x, y0 + rng.uniform(-.18, .18), 0))
            ax = Vector((rng.uniform(-.25, .25), rng.uniform(-.18, .18), 1)).normalized()
            crystal(bm, base, ax, rng.uniform(h0, h1) * (.7 + .4 * mid), rng.uniform(.17, .36), rng)
    return finish(sc, "Crystal_Curtain", bm, mat)

# ---------------------------------------------------------------- strata rock
def slab(bm, cx, cy, z0, z1, rx, ry, sides, rng, taper=.93):
    ring0, ring1 = [], []
    rot = rng.uniform(0, 2 * math.pi)
    for k in range(sides):
        a = rot + k * 2 * math.pi / sides
        j = rng.uniform(.82, 1.12)
        p = (math.cos(a) * rx * j, math.sin(a) * ry * j)
        ring0.append(bm.verts.new((cx + p[0], cy + p[1], z0)))
        ring1.append(bm.verts.new((cx + p[0] * taper * rng.uniform(.95, 1.02), cy + p[1] * taper * rng.uniform(.95, 1.02), z1)))
    bm.faces.new(list(reversed(ring0))); bm.faces.new(ring1)
    for k in range(sides):
        j = (k + 1) % sides
        bm.faces.new((ring0[k], ring0[j], ring1[j], ring1[k]))

def strata(sc, name, mat, seed, rx, ry, height, shrink, sunk=.5):
    rng = random.Random(seed); bm = bmesh.new()
    z = -sunk; layer = 0
    while z < height - .2:
        t = rng.uniform(.35, .85)
        z1 = min(height, z + t)
        k = 1 - shrink * max(0, z) / height
        jitter = .18 * k
        slab(bm, rng.uniform(-jitter, jitter) * rx, rng.uniform(-jitter, jitter) * ry, z, z1,
             rx * k * rng.uniform(.9, 1.05), ry * k * rng.uniform(.9, 1.05), rng.choice((9, 10, 11)), rng)
        z = z1 - .02; layer += 1
    return finish(sc, name, bm, mat)

# ---------------------------------------------------------------- vault ribs (real size, fitted to the hull)
def hull_x(y, c):
    """Half width of the hull at height y for a slice with |z/b|^n = c (inside face, no noise)."""
    if y <= WALL_TOP: return A * max(0.0, 1 - c) ** (1 / N)
    qv = math.sqrt(max(0.0, 1 - ((y - WALL_TOP) / VAULT_RISE) ** 2))
    return A * max(0.0, qv ** N - c) ** (1 / N)

def rib(sc, name, mat, z_unity, seed, outer=.25, inner=1.45, depth=1.7, foot=-1.5):
    rng = random.Random(seed)
    c = abs(z_unity / B) ** N
    # right half of the boundary from foot to apex in (x, y), dense near the crown
    pts = []
    for i in range(40): pts.append((hull_x(foot + (WALL_TOP - foot) * i / 40, c), foot + (WALL_TOP - foot) * i / 40))
    qmin = c ** (1 / N)
    for i in range(0, 121):
        qv = 1 - (1 - qmin) * (1 - (1 - i / 120) ** 2)
        y = WALL_TOP + VAULT_RISE * math.sqrt(max(0.0, 1 - qv * qv))
        pts.append((A * max(0.0, qv ** N - c) ** (1 / N), y))
    # resample by arc length (0.35 m)
    seg = [0.0]
    for i in range(1, len(pts)): seg.append(seg[-1] + math.dist(pts[i], pts[i - 1]))
    L = seg[-1]; count = max(8, int(L / .35)); res = []
    j = 0
    for k in range(count + 1):
        s = L * k / count
        while j < len(seg) - 2 and seg[j + 1] < s: j += 1
        t = (s - seg[j]) / max(1e-6, seg[j + 1] - seg[j])
        res.append((pts[j][0] + (pts[j + 1][0] - pts[j][0]) * t, pts[j][1] + (pts[j + 1][1] - pts[j][1]) * t))
    res[-1] = (0.0, res[-1][1])
    full = [(-x, y) for (x, y) in res] + [(x, y) for (x, y) in reversed(res[:-1])]  # left foot -> crown -> right foot
    bm = bmesh.new(); rows = []
    for i, (x, y) in enumerate(full):
        a = full[max(0, i - 1)]; b = full[min(len(full) - 1, i + 1)]
        tx, ty = b[0] - a[0], b[1] - a[1]; l = math.hypot(tx, ty) or 1
        nx, ny = -ty / l, tx / l                         # left normal; make it point inward (toward (0, 5))
        if nx * (0 - x) + ny * (5 - y) < 0: nx, ny = -nx, -ny
        w = rng.uniform(-.12, .12); band = .12 * math.sin(y * 1.9 + seed)
        o = (x + nx * (outer + w * .5), y + ny * (outer + w * .5))
        n_ = (x + nx * (inner + w + band), y + ny * (inner + w + band))
        d = depth * .5 * rng.uniform(.9, 1.08)
        # Blender coords: bx = -ux, by = -uz, bz = uy
        rows.append([bm.verts.new((-o[0], -d, o[1])), bm.verts.new((-o[0], d, o[1])),
                     bm.verts.new((-n_[0], d * .82, n_[1])), bm.verts.new((-n_[0], -d * .82, n_[1]))])
    for i in range(len(rows) - 1):
        r0, r1 = rows[i], rows[i + 1]
        for k in range(4):
            j = (k + 1) % 4
            bm.faces.new((r0[k], r0[j], r1[j], r1[k]))
    bm.faces.new(rows[0]); bm.faces.new(list(reversed(rows[-1])))
    return finish(sc, name, bm, mat)

def export(sc, obj, folder):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, obj.name + ".fbx"), use_selection=True,
        object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True, axis_forward="-Z", axis_up="Y",
        mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True)

def build(folder):
    sc = scene()
    glow = material("GrottoCrystalGlow", (.35, .95, .9), 2.0)
    rock = material("GrottoStrata", (.32, .3, .28))
    made = [
        cluster(sc, "Crystal_Spire", glow, 71, [(1, 0, 3.8, 4.4, .42, .5, 4, None), (8, 1.0, 1.0, 2.8, .17, .34, 32, None)]),
        cluster(sc, "Crystal_Fan", glow, 72, [(10, .8, .8, 2.5, .14, .3, 48, 0.0)]),
        cluster(sc, "Crystal_Small", glow, 73, [(6, .45, .3, 1.05, .08, .17, 40, None)]),
        cluster(sc, "Crystal_Hanging", glow, 74, [(8, .9, .8, 2.6, .14, .32, 28, None)], down=True),
        curtain(sc, glow, 75),
        strata(sc, "Strata_Boulder", rock, 81, 2.1, 1.7, 3.2, .45),
        strata(sc, "Strata_Cheek", rock, 82, 2.6, 1.5, 6.4, .35),
        strata(sc, "Strata_Shelf", rock, 83, 3.2, 1.7, 1.3, .25, sunk=.4),
        # z must match CrystalGrottoBuilder.RibZ (S, M, N); N sits north of the seam bay entrance
        rib(sc, "Vault_Rib_S", rock, -16.0, 91),
        rib(sc, "Vault_Rib_M", rock, 5.0, 92),
        rib(sc, "Vault_Rib_N", rock, 26.0, 93),
    ]
    os.makedirs(folder, exist_ok=True)
    for o in made: export(sc, o, folder)
    # lay them out for a look (export already done at the origin)
    x = 0
    for o in made:
        if o.name.startswith("Vault"): o.location = (0, -12 - 4 * made.index(o), 0)
        else: o.location = (x, 0, 0); x += 7
    return [(o.name, len(o.data.polygons), tuple(round(v, 2) for v in o.dimensions)) for o in made]

if OUT:
    print(build(OUT))
