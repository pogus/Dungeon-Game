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
        drift(sc, "Leaf_Drift_A", 31, 2.6, 1.8, .35),
        drift(sc, "Leaf_Drift_B", 32, 1.6, 1.3, .28),
        gate_arch(sc, "Gate_Arch", 41),
        column(sc, "Ruin_Column", 42, 3.2),
        lintel(sc, "Ruin_Lintel", 43),
        stele(sc, "Glyph_Stele"),
        brazier_base(sc, "Brazier_Base"),
        brazier_flame(sc, "Brazier_Flame", 51),
    ]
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

if OUT:
    print(build(OUT))
