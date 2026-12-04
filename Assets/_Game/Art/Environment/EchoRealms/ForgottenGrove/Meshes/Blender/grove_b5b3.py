"""B5b-3 Forgotten Grove art pass pieces (Blender 5.2, headless):
  blender -b --factory-startup --python grove_b5b3.py -- [SurveyStone] [ShrineRock] [ShrineArch] [InletButtress_1] [InletButtress_2]
No argument builds all. FBX + _preview.png next to this script.

Axis note: exported Forward -Z / Up Y, so Blender (x, y, z) arrives in Unity as (-x, z, -y). Pieces that must face the
player are modelled facing Blender +Y (= Unity -Z, south).

SurveyStone   low weathered survey bollard, origin at ground centre: chamfered tapered shaft, chipped arrises, a press-plate
              pocket in the top (the moving plate is a separate Unity child), cut staff-gauge marks on two faces, scree.
ShrineRock    the recess outcrop around the shrine, modelled in WORLD metres relative to (x -24, z 15.6): a 3.6 x 3.2 x 6.37 m
              block with a rough-cut alcove (open to Unity -Z) and an arched niche cut into the alcove's back face. It is
              displaced only INTO the solid, so it never leaves the validated recess box colliders.
ShrineArch    dressed stone lining for the niche: sill, two jamb courses each side and seven voussoirs (keystone), per-face
              0..1 UVs for the ShrineDressed texture. Same world-relative frame as ShrineRock.
InletButtress broad-footed rock for the west inlet (ER-49): radius only ever DEcreases with height (no undercut, no
              rounded bottom tip, no loose scree shards); Unity BlenderMass conforms its foot band to the bank.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grove_rock_lib as G

HERE = os.path.dirname(os.path.abspath(__file__))


def out(name):
    return os.path.join(HERE, name + ".fbx")


def link(bm, name):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def box_ob(name, lo, hi):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector(((lo[0] + hi[0]) / 2 + v.co.x * (hi[0] - lo[0]), (lo[1] + hi[1]) / 2 + v.co.y * (hi[1] - lo[1]),
                       (lo[2] + hi[2]) / 2 + v.co.z * (hi[2] - lo[2])))
    return link(bm, name)


def arch_prism(name, half, z0, spring, y0, y1, segs=16):
    """Prism along y (y0..y1) with a round-headed opening profile in xz: x +-half, from z0 up to spring, semicircle above."""
    pts = [(-half, z0), (half, z0), (half, spring)]
    for k in range(1, segs):
        a = math.pi * k / segs
        pts.append((half * math.cos(a), spring + half * math.sin(a)))
    pts.append((-half, spring))
    bm = bmesh.new()
    a_ = [bm.verts.new((x, y0, z)) for x, z in pts]
    b_ = [bm.verts.new((x, y1, z)) for x, z in pts]
    n = len(pts)
    bm.faces.new(a_[::-1]); bm.faces.new(b_)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a_[i], a_[j], b_[j], b_[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return link(bm, name)


def boolean(ob, cutter, op='DIFFERENCE'):
    # B6 guard: an EXACT boolean on coplanar cutter faces can return an empty mesh; keep the previous mesh then.
    keep = ob.data.copy(); n0 = tris_of(ob)
    solvers = [s.identifier for s in bpy.types.BooleanModifier.bl_rna.properties["solver"].enum_items]
    order = ['EXACT'] + [s for s in solvers if s != 'EXACT']
    ok = False
    for solver in order:
        m = ob.modifiers.new("b", 'BOOLEAN'); m.object = cutter; m.operation = op; m.solver = solver
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=m.name)
        if tris_of(ob) >= n0 * 0.5:
            ok = True
            if solver != 'EXACT':
                print(f"[b5b3] boolean {cutter.name} on {ob.name}: EXACT collapsed, {solver} used")
            break
        old = ob.data; ob.data = keep.copy(); bpy.data.meshes.remove(old)
    if not ok:
        print(f"[b5b3] WARNING boolean {cutter.name} collapsed {ob.name} with every solver; cut skipped")
    bpy.data.meshes.remove(keep)
    bpy.data.objects.remove(cutter, do_unlink=True)


def apply_mod(ob, kind, **kw):
    m = ob.modifiers.new("m", kind)
    for k, v in kw.items():
        setattr(m, k, v)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=m.name)


def displace_inward(ob, amp, scale, seed, mask=None):
    """Move every vertex along its inward normal by amp * fbm (0..1): the surface only ever retreats into the solid."""
    me = ob.data
    me.update()
    off = Vector((seed * 3.1, seed * 1.7, seed * 0.9))
    for v in me.vertices:
        p = v.co * scale + off
        f = 0.5 + 0.5 * noise.fractal(p, 0.6, 2.1, 3)
        f = max(0.0, min(1.0, f))
        k = mask(v.co) if mask else 1.0
        v.co -= v.normal * (amp * f * k)


def count_folds(ob, thresh=-0.2):
    """Faces whose normal points against the area-weighted normal of their edge neighbours (decimate / boolean flaps)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    n = len(fold_faces(bm, thresh)); bm.free()
    return n


def fold_faces(bm, thresh=-0.2):
    bm.normal_update()
    out_ = []
    for f in bm.faces:
        avg = Vector()
        for e in f.edges:
            for g in e.link_faces:
                if g is not f:
                    avg += g.normal * g.calc_area()
        if avg.length > 0 and f.normal.dot(avg.normalized()) < thresh:
            out_.append(f)
    return out_


def clean_folds(ob, passes=12, thresh=-0.2):
    """B6: remove folded flaps (they render as thin dark slivers under the outline pass). Each pass collapses the shortest
    edge of every folded face, dissolves degenerate faces and relaxes the ring around them; repeats until none are left."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    before = len(fold_faces(bm, thresh))
    for _ in range(passes):
        folds = fold_faces(bm, thresh)
        if not folds:
            break
        edges = set()
        ring = set()
        for f in folds:
            edges.add(min(f.edges, key=lambda e: e.calc_length()))
            for v in f.verts:
                ring.add(v)
                for e in v.link_edges:
                    ring.add(e.other_vert(v))
        bmesh.ops.collapse(bm, edges=[e for e in edges if e.is_valid], uvs=True)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges[:])
        ring = [v for v in ring if v.is_valid]
        bmesh.ops.smooth_vert(bm, verts=ring, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    # Close any pinhole a collapse opened (boundary edges render as see-through cracks).
    bnd = [e for e in bm.edges if e.is_boundary]
    if bnd:
        bmesh.ops.holes_fill(bm, edges=bnd, sides=8)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    after = len(fold_faces(bm, thresh))
    bm.to_mesh(ob.data); bm.free(); ob.data.update()
    print(f"[b5b3] clean_folds {ob.name}: {before} -> {after}")
    return after


def tris_of(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def export(ob, name, smooth=True):
    me = ob.data
    for p in me.polygons:
        p.use_smooth = smooth
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    path = out(name)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
    b0 = [min(v.co[i] for v in me.vertices) for i in range(3)]
    b1 = [max(v.co[i] for v in me.vertices) for i in range(3)]
    print(f"[b5b3] {name} tris={len(me.polygons)} min={tuple(round(x, 3) for x in b0)} max={tuple(round(x, 3) for x in b1)}")
    return len(me.polygons)


def preview(ob, name, look_from=(1.0, 1.0, 0.45)):
    scn = bpy.context.scene
    try:
        scn.render.engine = 'BLENDER_WORKBENCH'
    except TypeError:
        pass
    scn.render.resolution_x = 480; scn.render.resolution_y = 480
    scn.display.shading.light = 'STUDIO'
    scn.display.shading.color_type = 'SINGLE'
    scn.display.shading.single_color = (0.62, 0.56, 0.48)
    scn.display.shading.show_cavity = True
    scn.world = bpy.data.worlds.new("w")
    me = ob.data
    b0 = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
    b1 = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    cen = (b0 + b1) / 2
    r = (b1 - b0).length * 1.25
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scn.collection.objects.link(cam); scn.camera = cam
    d = Vector(look_from).normalized()
    cam.location = cen + d * r
    cam.rotation_euler = (cen - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scn.render.filepath = os.path.join(HERE, name + "_preview.png")
    bpy.ops.render.render(write_still=True)


# ------------------------------------------------------------------------------------------------ survey stone
SURVEY_HEAD = 0.64   # B6 (was 0.96); Unity ApplyB5b2 places the plate at SURVEY_HEAD - 0.02


def build_survey_stone():
    G.reset()
    rnd = random.Random(5303)
    # B6: lower and wider (it read as a dark bin at 0.96 m): a squat block 1.04 m square at the ground, 0.88 at the
    # head (z 0.64), buried to -0.22. Mossy cap is vertex colour in Unity (StoneColour).
    bm = bmesh.new()
    H = SURVEY_HEAD
    rings = [(-0.22, 0.53), (0.0, 0.52), (0.18, 0.50), (0.36, 0.475), (0.54, 0.45), (H, 0.44)]
    loops = []
    for z, h in rings:
        ch = 0.075  # chamfer on the vertical arrises
        pts = [(h, h - ch), (h - ch, h), (-h + ch, h), (-h, h - ch), (-h, -h + ch), (-h + ch, -h), (h - ch, -h), (h, -h + ch)]
        loops.append([bm.verts.new((x, y, z)) for x, y in pts])
    for a, b in zip(loops, loops[1:]):
        for i in range(8):
            j = (i + 1) % 8
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(loops[0][::-1])
    top = bm.faces.new(loops[-1])
    # Weathered head: inset + slight dome so the head edge reads rounded, not machined.
    r = bmesh.ops.inset_region(bm, faces=[top], thickness=0.07, depth=0.03)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = link(bm, "SurveyStone")
    apply_mod(ob, 'SUBSURF', levels=1, render_levels=1, subdivision_type='CATMULL_CLARK')
    # Worn surface: shallow pitting (only into the stone), stronger toward the base and the arrises.
    displace_inward(ob, 0.018, 6.0, 11)
    # Chipped arrises: pull the arris vertices in around a few random spots (a bite, never a loose flap).
    me = ob.data
    for k in range(7):
        ang = math.radians(rnd.choice([45, 135, 225, 315]) + rnd.uniform(-10, 10))
        z = rnd.uniform(0.10, H - 0.08)
        c = Vector((0.50 * math.cos(ang) * 1.41, 0.50 * math.sin(ang) * 1.41, z))
        rad = rnd.uniform(0.09, 0.15)
        for v in me.vertices:
            d = (Vector((v.co.x, v.co.y, v.co.z)) - c).length
            if d < rad:
                f = (1 - d / rad) ** 1.5
                hor = Vector((v.co.x, v.co.y, 0))
                v.co -= hor.normalized() * 0.07 * f if hor.length > 0 else Vector()
    # Press-plate pocket in the head (plate 0.40 square sits at z H-0.02, drops 0.25 m into it).
    boolean(ob, box_ob("pocket", (-0.225, -0.225, H - 0.31), (0.225, 0.225, 1.2)))
    # Staff-gauge marks on the two faces toward the path (Blender -X = Unity +X east, Blender +Y = Unity -Z south):
    # a short tick every 0.10 m, a long one every 0.30 m, and a vertical rule line beside them. B6: wider ticks.
    hz = lambda z: 0.52 - (0.08 / H) * z     # face half-width at height z (before pitting)
    depth = 0.035
    for face in ("x", "y"):
        for k in range(6):
            z = 0.06 + 0.10 * k
            w = 0.26 if k % 3 == 0 else 0.14
            if face == "x":
                c = box_ob("tick", (-0.7, -0.05 - w, z - 0.014), (-hz(z) + depth, -0.05, z + 0.014))
            else:
                c = box_ob("tick", (0.05, hz(z) - depth, z - 0.014), (0.05 + w, 0.7, z + 0.014))
            boolean(ob, c)
        # vertical rule line beside the ticks (follows the batter in two steps)
        for z0, z1 in ((0.03, 0.327), (0.293, H - 0.06)):
            if face == "x":
                boolean(ob, box_ob("rule", (-0.7, -0.087, z0), (-hz(z1) + depth, -0.043, z1)))
            else:
                boolean(ob, box_ob("rule", (0.043, hz(z1) - depth, z0), (0.087, 0.7, z1)))
    # Scree: a few half-buried chips around the foot (outside the shaft, inside a 1.5 m square).
    parts = []
    for k in range(7):
        a = rnd.uniform(0, 2 * math.pi)
        d = rnd.uniform(0.60, 0.72)
        rr = rnd.uniform(0.05, 0.10)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=rr, location=(d * math.cos(a), d * math.sin(a), rr * 0.15))
        s = bpy.context.active_object
        s.scale = (rnd.uniform(.9, 1.4), rnd.uniform(.8, 1.2), rnd.uniform(.5, .7))
        s.rotation_euler = (0, 0, rnd.uniform(0, 3))
        parts.append(s)
    for s in parts:
        s.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()
    G.decimate(ob, 2400)
    clean_folds(ob)
    n = export(ob, "SurveyStone", smooth=False)
    preview(ob, "SurveyStone", (-1.0, 0.9, 0.55))
    return n


# ------------------------------------------------------------------------------------------------ shrine recess rock
# World frame: Blender x = -(Unity x + 24), Blender y = 15.6 - Unity z, Blender z = Unity y.
NICHE_HALF, NICHE_Z0, NICHE_SPRING = 0.72, 2.10, 3.00     # opening inside the dressed lining
LINING = 0.16                                              # lining block thickness
FACE_Y = 15.6 - 15.80                                      # back face of the alcove (Unity z 15.80)
NICHE_BACK_Y = 15.6 - 16.56


def build_shrine_rock():
    G.reset()
    # B6: 9 cm inside the collider box on every side, so the voxel remesh never overshoots and clamp_box has nothing to
    # flatten (clamped overshoot made pinched diamond creases along the vertical edges).
    ob = box_ob("ShrineRock", (-1.71, -1.51, 0.13), (1.71, 1.51, 6.41))
    # Round the outcrop's big edges first (a bevel on convex edges only removes material: stays inside the colliders).
    apply_mod(ob, 'BEVEL', width=0.45, segments=4, limit_method='NONE')
    # Alcove: Unity x -25.2..-22.8, z 14.0..15.80, y 1.0..4.1 (floor slab hides below 1.56).
    boolean(ob, box_ob("alcove", (-1.2, FACE_Y, 1.0), (1.2, 2.5, 4.1)))
    apply_mod(ob, 'REMESH', mode='VOXEL', voxel_size=0.07)
    # Rough-cut: outside of the outcrop strongly weathered, alcove walls tooled (shallower).
    def mask(co):
        inside = abs(co.x) < 1.25 and co.y > FACE_Y - 0.05 and 1.0 < co.z < 4.15
        return 0.45 if inside else 1.0
    displace_inward(ob, 0.22, 0.9, 21, mask)
    apply_mod(ob, 'SMOOTH', factor=0.6, iterations=4)
    displace_inward(ob, 0.05, 2.6, 23, mask)
    apply_mod(ob, 'SMOOTH', factor=0.5, iterations=2)
    G.decimate(ob, 3400)
    # Arched niche through the alcove's back face (rock hole slightly inside the lining's outer edge).
    hole = arch_prism("hole", NICHE_HALF + LINING - 0.04, NICHE_Z0 - 0.14, NICHE_SPRING, NICHE_BACK_Y, FACE_Y + 0.4)
    boolean(ob, hole)
    G.clamp_box(ob, 3.6, 3.2, 99)
    for v in ob.data.vertices:
        v.co.z = max(0.13, min(6.5, v.co.z))
    # B6: the decimate + boolean left 55 folded flaps (thin dark slivers along the outcrop edges and above the arch).
    clean_folds(ob)
    G.clamp_box(ob, 3.6, 3.2, 99)
    for v in ob.data.vertices:
        v.co.z = max(0.13, min(6.5, v.co.z))
    n = export(ob, "ShrineRock", smooth=True)
    preview(ob, "ShrineRock", (0.35, 1.0, 0.25))
    return n


def build_shrine_arch():
    G.reset()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    y0, y1 = FACE_Y + 0.09, NICHE_BACK_Y          # 9 cm proud of the rock face, back to the niche back
    gap = 0.012

    def block(profile):
        """profile: list of (x, z) convex polygon (counter-clockwise seen from +y); extruded y0..y1."""
        a = [bm.verts.new((x, y0, z)) for x, z in profile]
        b = [bm.verts.new((x, y1, z)) for x, z in profile]
        faces = [bm.faces.new(a), bm.faces.new(b[::-1])]
        n = len(profile)
        for i in range(n):
            j = (i + 1) % n
            faces.append(bm.faces.new((a[j], a[i], b[i], b[j])))
        for f in faces:
            corners = [(0, 0), (1, 0), (1, 1), (0, 1)]
            for k, l in enumerate(f.loops):
                l[uv].uv = corners[k % 4] if len(f.loops) == 4 else (0.5 + 0.5 * l.vert.co.x / 1.0, l.vert.co.z / 4.0)
    H, T = NICHE_HALF, LINING
    # Sill (full width under the jambs, projects 4 cm more).
    block([(-H - T - 0.06, NICHE_Z0 - 0.15), (H + T + 0.06, NICHE_Z0 - 0.15), (H + T + 0.06, NICHE_Z0), (-H - T - 0.06, NICHE_Z0)])
    # Jambs: two courses each side.
    for s in (-1, 1):
        for z0, z1 in ((NICHE_Z0, 2.55), (2.55, NICHE_SPRING)):
            xa, xb = sorted((s * H, s * (H + T)))
            block([(xa, z0 + gap), (xb, z0 + gap), (xb, z1), (xa, z1)])
    # Voussoirs: 7 wedges, the keystone (middle) taller.
    n = 7
    for k in range(n):
        a0 = math.pi * (k / n) + 0.012
        a1 = math.pi * ((k + 1) / n) - 0.012
        ro = H + T + (0.07 if k == n // 2 else 0.0)
        pts = [(H * math.cos(a0), NICHE_SPRING + H * math.sin(a0)), (ro * math.cos(a0), NICHE_SPRING + ro * math.sin(a0)),
               (ro * math.cos(a1), NICHE_SPRING + ro * math.sin(a1)), (H * math.cos(a1), NICHE_SPRING + H * math.sin(a1))]
        # counter-clockwise seen from +y (Blender): reverse so the front face points +y
        block(pts[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = link(bm, "ShrineArch")
    n = export(ob, "ShrineArch", smooth=False)
    preview(ob, "ShrineArch", (0.3, 1.0, 0.2))
    return n


# ------------------------------------------------------------------------------------------------ inlet buttress
def build_buttress(variant, seed):
    G.reset()
    W, L, Hh = 2.6, 5.0, 6.0
    j = lambda a: 0.05 * noise.noise(Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, seed * 0.37)))
    if variant == "1":
        crown = lambda a, al: 0.92 - 0.22 * G_ss(-0.4, 0.5, al) + j(a)
    else:
        crown = lambda a, al: 0.80 + 0.14 * math.cos(math.pi * (al + 0.15) * 1.3) + j(a)

    def profile(t):
        # Widest at the buried ring and never wider higher up: a battered, broad talus foot that rolls into the body.
        # v2 (in-Play review): a 5 % foot flare still read as a capsule standing on its round end. The foot band (which
        # Unity stretches over ground -0.3 .. +1.6 m) now flares 1.0 -> 0.80 as a concave talus skirt, the body tapers on.
        if t < 0.02:
            return 1.0
        if t < G.FOOT:
            u = (t - 0.02) / (G.FOOT - 0.02)
            return 1.0 - 0.20 * (1 - (1 - u) ** 2)
        if t < 0.80:
            u = (t - G.FOOT) / (0.80 - G.FOOT)
            return 0.80 - 0.24 * u + 0.012 * math.sin(t * 29 + seed) * (1 - u) - 0.012
        u = (t - 0.80) / 0.20
        return 0.548 * (0.62 + 0.38 * math.sqrt(max(0.0, 1.0 - u * u)))
    ob = G.ring_rock("InletButtress_" + variant, W, L, Hh, crown, seed, segs=48, rings=40, profile=profile, lobes=0.05, ledge=0.0)
    G.erode(ob, seed, voronoi_scale=0.8, voronoi_strength=0.10, cloud_scale=1.9, cloud_strength=0.14, subdiv=1)
    # Erosion may push a few foot vertices out and up; flatten anything above the foot that is wider than the foot.
    G.decimate(ob, 1500)
    tris, outward = G.finish_and_export(ob, out("InletButtress_" + variant), W, L, Hh)
    G.preview(ob, out("InletButtress_" + variant).replace(".fbx", "_preview.png"))
    return tris


def G_ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    todo = argv or ["SurveyStone", "ShrineRock", "ShrineArch", "InletButtress_1", "InletButtress_2"]
    for t in todo:
        if t == "SurveyStone": build_survey_stone()
        elif t == "ShrineRock": build_shrine_rock()
        elif t == "ShrineArch": build_shrine_arch()
        elif t == "InletButtress_1": build_buttress("1", 241)
        elif t == "InletButtress_2": build_buttress("2", 257)
    print("[b5b3] done", todo)
