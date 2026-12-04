# B7a2 Crystal Grotto art pass: hero crystal formation + plinth, cluster/shard/submerged crystals, stalactites,
# stalagmites, a floor-to-vault column, the entrance rock arch, a light-shaft volume and a haze card.
# Run in the live Blender over MCP:  GROTTO_OUT = r"<this folder>"; exec(open(r"<this file>").read())
# or headless:  blender -b --python grotto_art_b7a2.py
# Builds in its own scene "GrottoArtB7a2" (never the user's scene) and exports one FBX per asset next to this file.
# Units metres, Blender Z up. Unity receives Blender (x, y, z) as (-x, z, -y). Stylized low-poly, flat shaded.
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() and __file__ else None
OUT = globals().get("GROTTO_OUT", OUT)
SCENE = "GrottoArtB7a2"

def scene():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    for o in list(sc.collection.all_objects):
        bpy.data.objects.remove(o, do_unlink=True)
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

def finish(sc, name, bm, mat, uv_mode="box", smooth=False):
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv = bm.loops.layers.uv.verify()
    if uv_mode == "box":
        for f in bm.faces:
            n = f.normal
            for l in f.loops:
                c = l.vert.co
                if abs(n.z) > .75: l[uv].uv = (c.x / 8, c.y / 8)
                elif abs(n.x) > abs(n.y): l[uv].uv = (c.y / 8, c.z / 8)
                else: l[uv].uv = (c.x / 8, c.z / 8)
    bm.to_mesh(me); bm.free()
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o

# ---------------------------------------------------------------- crystals
def crystal(bm, base, axis, length, radius, rng, root=.35):
    axis = axis.normalized()
    side = axis.orthogonal().normalized(); up = axis.cross(side)
    twist = rng.uniform(0, math.pi)
    rootp = base - axis * root
    ring0, ring1 = [], []
    shoulder = length * rng.uniform(.68, .82)
    for k in range(6):
        a = twist + k * math.pi / 3
        r = radius * rng.uniform(.88, 1.08)
        d = side * math.cos(a) + up * math.sin(a)
        ring0.append(bm.verts.new(rootp + d * r))
        ring1.append(bm.verts.new(base + axis * shoulder + d * r * rng.uniform(.86, .98)))
    tip = bm.verts.new(base + axis * length + side * radius * rng.uniform(-.15, .15))
    bm.faces.new(list(reversed(ring0)))
    for k in range(6):
        j = (k + 1) % 6
        bm.faces.new((ring0[k], ring0[j], ring1[j], ring1[k]))
        bm.faces.new((ring1[k], ring1[j], tip))

def outward(rng, base, min_deg, max_deg):
    """Axis tilted away from the cluster centre (crystals fan out from a common root)."""
    ph = math.atan2(base.y, base.x) if base.length > 1e-3 else rng.uniform(0, 2 * math.pi)
    ph += rng.uniform(-.45, .45)
    th = math.radians(rng.uniform(min_deg, max_deg))
    return Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))

def group(bm, rng, count, r0, r1, h0, h1, rad0, rad1, t0, t1, z=0.0, root=.35):
    for _ in range(count):
        a = rng.uniform(0, 2 * math.pi); d = rng.uniform(r0, r1)
        base = Vector((math.cos(a) * d, math.sin(a) * d, z))
        crystal(bm, base, outward(rng, base, t0, t1), rng.uniform(h0, h1), rng.uniform(rad0, rad1), rng, root)

def hero(sc, mat, seed=201):
    rng = random.Random(seed); bm = bmesh.new()
    crystal(bm, Vector((0, 0, 0)), Vector((.06, -.04, 1)), 9.6, .86, rng, root=.6)      # the spire
    group(bm, rng, 5, .5, 1.3, 4.6, 7.4, .44, .68, 12, 26, root=.5)                      # second tier
    group(bm, rng, 12, 1.2, 2.5, 1.3, 3.4, .18, .36, 24, 52)                              # skirt
    group(bm, rng, 12, 2.2, 3.2, .4, 1.1, .08, .18, 30, 64)                               # base chips
    return finish(sc, "Crystal_Hero", bm, mat)

def plain_cluster(sc, name, mat, seed, specs):
    rng = random.Random(seed); bm = bmesh.new()
    for s in specs: group(bm, rng, *s)
    return finish(sc, name, bm, mat)

def shards(sc, name, mat, seed, count, spread, l0, l1, r0, r1, t0, t1):
    """Loose crystal shards lying on the floor (bases spread out, long axes near horizontal)."""
    rng = random.Random(seed); bm = bmesh.new()
    for _ in range(count):
        a = rng.uniform(0, 2 * math.pi); d = spread * math.sqrt(rng.uniform(0, 1))
        base = Vector((math.cos(a) * d, math.sin(a) * d, .02))
        th = math.radians(rng.uniform(t0, t1)); ph = rng.uniform(0, 2 * math.pi)
        ax = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))
        crystal(bm, base, ax, rng.uniform(l0, l1), rng.uniform(r0, r1), rng, root=.12)
    return finish(sc, name, bm, mat)

# ---------------------------------------------------------------- rock (drips, columns, arch)
def lumpy_ring(bm, c, r, sides, rng, phase, squash=1.0):
    ring = []
    for k in range(sides):
        a = phase + k * 2 * math.pi / sides
        j = rng.uniform(.84, 1.12)
        ring.append(bm.verts.new((c.x + math.cos(a) * r * j, c.y + math.sin(a) * r * j * squash, c.z)))
    return ring

def bridge(bm, r0, r1):
    n = len(r0)
    for k in range(n):
        j = (k + 1) % n
        bm.faces.new((r0[k], r0[j], r1[j], r1[k]))

def drip(bm, top, length, r0, rng, sides=7, up=False, embed=.8):
    """Stalactite (down) or stalagmite (up): lumpy cone with drip bulges and a slight meander."""
    s = 1 if up else -1
    steps = max(4, int((length + embed) / .45))
    phase = rng.uniform(0, 6.28); wob = Vector((rng.uniform(-.1, .1), rng.uniform(-.1, .1), 0))
    rings = []
    for i in range(steps + 1):
        t = i / steps
        z = top.z - s * embed + s * (length + embed) * t
        tt = min(1.0, max(0.0, (z - top.z) * s) / length)
        r = r0 * (1 - tt) ** 1.25 * (1 + .14 * math.sin(tt * 17 + phase)) if tt > 0 else r0 * 1.05
        r = max(r, .025)
        c = Vector((top.x, top.y, z)) + wob * tt * length
        if i == steps: break
        rings.append(lumpy_ring(bm, c, r, sides, rng, phase + i * .4))
    tip = bm.verts.new(Vector((top.x, top.y, top.z + s * length)) + wob * length)
    bm.faces.new(list(reversed(rings[0])) if not up else rings[0])
    for i in range(len(rings) - 1): bridge(bm, rings[i], rings[i + 1])
    last = rings[-1]
    for k in range(len(last)): bm.faces.new((last[k], last[(k + 1) % len(last)], tip))

def stalactite(sc, name, mat, seed, specs, up=False):
    rng = random.Random(seed); bm = bmesh.new()
    for (x, y, length, r0) in specs:
        drip(bm, Vector((x, y, 0)), length, r0, rng, up=up, embed=.8 if not up else .45)
    return finish(sc, name, bm, mat)

def column(sc, name, mat, seed, height=10.0):
    """Floor-to-vault column (hourglass: flared foot, waist, flared head). Scale Y in Unity to the vault."""
    rng = random.Random(seed); bm = bmesh.new()
    rings = []; n = int(height / .38)
    for i in range(n + 1):
        t = i / n; z = -.45 + (height + .9) * t
        r = .58 + .85 * (1 - t) ** 3 + .95 * t ** 4 + .1 * math.sin(t * 23 + seed)
        rings.append(lumpy_ring(bm, Vector((rng.uniform(-.04, .04), rng.uniform(-.04, .04), z)), r, 9, rng, i * .5))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    for i in range(n): bridge(bm, rings[i], rings[i + 1])
    # a few drip ribs on the shaft so it does not read as a lathe piece
    for k in range(4):
        a = k * 1.7 + .3
        drip(bm, Vector((math.cos(a) * .9, math.sin(a) * .9, .3)), rng.uniform(1.2, 2.2), .45, rng, up=True, embed=.4)
    return finish(sc, name, bm, mat)

def arch(sc, name, mat, seed):
    """Rough rock arch spanning Blender X (Unity -X), passage along Blender Y. Origin on the ground centre.
    Inner clear width >= 5.5 m at the foot, inner crown ~5.4 m, outer crown ~7.3 m."""
    rng = random.Random(seed); bm = bmesh.new()
    leg_x, spring, crown = 4.1, 3.0, 6.35
    path = []
    for i in range(10): path.append((-leg_x, -.7 + (spring + .7) * i / 9))
    for i in range(1, 19):
        a = math.pi * i / 18
        path.append((-leg_x * math.cos(a), spring + (crown - spring) * math.sin(a)))
    for i in range(1, 10): path.append((leg_x, spring - (spring + .7) * i / 9))
    rows = []
    for i, (x, z) in enumerate(path):
        p0 = path[max(0, i - 1)]; p1 = path[min(len(path) - 1, i + 1)]
        tx, tz = p1[0] - p0[0], p1[1] - p0[1]; l = math.hypot(tx, tz) or 1
        nx, nz = -tz / l, tx / l
        if nx * (0 - x) + nz * (3 - z) < 0: nx, nz = -nx, -nz          # n points to the opening
        foot = max(0.0, 1 - (z + .7) / 2.6)                             # flare at the feet
        w = (1.0 + .45 * foot) * rng.uniform(.9, 1.1)                    # half thickness in the arch plane
        d = (.95 + .35 * foot) * rng.uniform(.88, 1.1)                   # half depth along the passage
        ring = []
        for k in range(8):
            a = k * math.pi / 4 + rng.uniform(-.12, .12)
            j = rng.uniform(.86, 1.12)
            u = math.cos(a) * w * j; v = math.sin(a) * d * j
            ring.append(bm.verts.new((x + nx * u, v, z + nz * u)))
        rows.append(ring)
    bm.faces.new(list(reversed(rows[0]))); bm.faces.new(rows[-1])
    for i in range(len(rows) - 1): bridge(bm, rows[i], rows[i + 1])
    # strata blocks hugging the feet and the shoulders
    for (x, z, rx, ry, h) in ((-5.0, -.4, 1.5, 1.4, 1.8), (5.0, -.4, 1.4, 1.5, 1.6), (-4.6, 4.4, 1.0, 1.1, 1.0), (4.7, 4.6, 1.0, 1.0, .9), (0.6, 6.7, 1.4, 1.0, .75)):
        z0 = z; layers = 0
        while z0 < z + h:
            t = rng.uniform(.35, .7); slab(bm, x + rng.uniform(-.15, .15), rng.uniform(-.2, .2), z0, min(z + h, z0 + t), rx * rng.uniform(.9, 1.05), ry * rng.uniform(.9, 1.05), 9, rng)
            z0 += t - .02; layers += 1
    return finish(sc, name, bm, mat)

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
        bridge_quad = (ring0[k], ring0[(k + 1) % sides], ring1[(k + 1) % sides], ring1[k])
        bm.faces.new(bridge_quad)

def plinth(sc, name, mat, seed, rx, ry, height, shrink, sunk=.45):
    rng = random.Random(seed); bm = bmesh.new()
    z = -sunk
    while z < height - .15:
        t = rng.uniform(.28, .5); z1 = min(height, z + t)
        k = 1 - shrink * max(0, z) / height
        slab(bm, rng.uniform(-.12, .12) * rx, rng.uniform(-.12, .12) * ry, z, z1, rx * k * rng.uniform(.92, 1.04), ry * k * rng.uniform(.92, 1.04), 11, rng)
        z = z1 - .02
    return finish(sc, name, bm, mat)

# ---------------------------------------------------------------- fx volumes (UVs carry the fades)
def shaft(sc, name, mat, sides=10):
    """Light-shaft volume, length 1 along -Z (origin at the top), radius 0.5 at the top -> 1 at the bottom.
    U runs around (0..1), V runs top (1) -> bottom (0); open ends. Scale in Unity."""
    bm = bmesh.new(); uvs = []
    top = [bm.verts.new((.5 * math.cos(k * 2 * math.pi / sides), .5 * math.sin(k * 2 * math.pi / sides), 0)) for k in range(sides)]
    bot = [bm.verts.new((1.0 * math.cos(k * 2 * math.pi / sides), 1.0 * math.sin(k * 2 * math.pi / sides), -1)) for k in range(sides)]
    faces = []
    for k in range(sides):
        j = (k + 1) % sides
        f = bm.faces.new((bot[k], bot[j], top[j], top[k])); faces.append((f, k))
    uv = bm.loops.layers.uv.verify()
    for f, k in faces:
        for l in f.loops:
            idx = (top.index(l.vert) if l.vert in top else bot.index(l.vert))
            u = (k + (1 if idx != k else 0)) / sides
            l[uv].uv = (u, 1.0 if l.vert in top else 0.0)
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    return o

def card(sc, name, mat):
    """1 x 1 m quad in Blender XY (Unity XZ, facing up), UV 0..1."""
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in ((-.5, -.5, 0), (.5, -.5, 0), (.5, .5, 0), (-.5, .5, 0))]
    f = bm.faces.new(v)
    uv = bm.loops.layers.uv.verify()
    for l, t in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): l[uv].uv = t
    me = bpy.data.meshes.get(name)
    if me: bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    return o

def export(obj, folder):
    vl = bpy.data.scenes[SCENE].view_layers[0]
    for o in bpy.data.scenes[SCENE].objects: o.select_set(False, view_layer=vl)
    obj.select_set(True, view_layer=vl)
    with bpy.context.temp_override(scene=bpy.data.scenes[SCENE], view_layer=vl, active_object=obj, selected_objects=[obj]):
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, obj.name + ".fbx"), use_selection=True,
            object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
            bake_space_transform=True, axis_forward="-Z", axis_up="Y",
            mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True)

def build(folder):
    sc = scene()
    glow = material("B7a2CrystalHero", (.56, .96, 1.0), 3.0)
    teal = material("B7a2Crystal", (.3, .9, .85), 1.5)
    rock = material("B7a2Rock", (.22, .2, .3))
    fx = material("B7a2Fx", (1, .7, .36))
    made = [
        hero(sc, glow),
        plinth(sc, "Hero_Plinth", rock, 202, 3.3, 2.8, 1.05, .4),
        plain_cluster(sc, "Crystal_Cluster_M", teal, 203, [(1, 0, .1, 2.0, 2.6, .26, .32, 3, 8), (6, .3, .8, .7, 1.8, .12, .24, 22, 44)]),
        plain_cluster(sc, "Crystal_Cluster_L", teal, 204, [(1, 0, .1, 4.0, 4.8, .45, .55, 2, 6), (3, .4, .9, 2.4, 3.4, .25, .38, 12, 26), (8, .9, 1.7, .6, 1.6, .1, .22, 30, 58)]),
        shards(sc, "Crystal_Shards", teal, 205, 11, 1.7, .14, .42, .03, .07, 55, 82),
        shards(sc, "Crystal_Submerged", teal, 206, 7, 1.1, .28, .55, .07, .14, 62, 80),
        stalactite(sc, "Stalactite_A", rock, 211, [(0, 0, 4.6, .8), (.9, .3, 1.6, .3), (-.6, -.7, 2.2, .36)]),
        stalactite(sc, "Stalactite_B", rock, 212, [(0, 0, 3.4, .62), (1.1, .4, 5.2, .55), (-.9, .6, 2.0, .4), (.2, -1.1, 1.3, .3), (-1.3, -.6, 2.8, .45)]),
        stalactite(sc, "Stalactite_C", rock, 213, [(0, 0, 6.4, .62), (.8, -.5, 2.1, .32), (-.7, .4, 1.2, .26)]),
        stalactite(sc, "Stalagmite_A", rock, 214, [(0, 0, 3.7, 1.15), (1.2, .5, 1.5, .45), (-.9, -.8, 1.0, .38)], up=True),
        stalactite(sc, "Stalagmite_B", rock, 215, [(0, 0, 2.3, .8), (.8, -.4, .9, .32)], up=True),
        column(sc, "Rock_Column", rock, 216),
        arch(sc, "Rock_Arch", rock, 217),
        shaft(sc, "Fx_Shaft", fx),
        card(sc, "Fx_Card", fx),
    ]
    os.makedirs(folder, exist_ok=True)
    for o in made: export(o, folder)
    x = 0
    for o in made:
        o.location = (x, 0, 0); x += max(4.0, o.dimensions.x + 1.5)
    return [(o.name, len(o.data.polygons), tuple(round(v, 2) for v in o.dimensions)) for o in made]

if OUT:
    print(build(OUT))
