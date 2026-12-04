"""B5b-1f Forgotten Grove hero rocks: shared Blender builder (Blender 5.2, run headless).

Each piece is modelled in a nominal box: x = width (-W/2..W/2), y = length (-L/2..L/2), z = height (0..Hh), z up.
Unity (ForgottenGroveLook.BlenderMass) normalises the mesh bounds into each placement box, so only the PROPORTIONS
and the normalised height bands matter:
  z/Hh 0.00-0.02  buried base ring
  z/Hh 0.02-FOOT  talus/scree skirt (Unity conforms this band to the local ground, -0.3 .. +rise m)
  z/Hh FOOT-1.00  body: undercut above the skirt, strata ledges, rounded eroded shoulders, uneven crown.
Every vertex is clamped into the box (the Unity box collider bounds the visible rock: camera clipping rule).
Export: FBX, Y up / -Z forward, space transform baked, smooth shading, no materials (Unity uses RockStrata triplanar).
"""
import math, random, sys, os
import bpy, bmesh
from mathutils import Vector, noise

FOOT = 0.12


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def superellipse(a, e=0.77):
    c, s = math.cos(a), math.sin(a)
    return math.copysign(abs(c) ** e, c), math.copysign(abs(s) ** e, s)


def body_profile(t, under=0.70, bulge=0.92, shoulder=0.74):
    """Fraction of the half-extent at normalised height t: flared talus skirt, concave sweep into an undercut,
    overhanging bulge, slowly tapering body, rounded shoulder."""
    if t < 0.02:
        return 1.0
    if t < FOOT:
        # concave talus apron: wide at the buried ring, sweeping up and in (scree boulders sit on it)
        u = (t - 0.02) / (FOOT - 0.02)
        return 1.0 - 0.14 * math.sin(u * math.pi / 2)
    if t < 0.22:
        u = (t - FOOT) / (0.22 - FOOT)
        return 0.86 + (under - 0.86) * math.sin(u * math.pi / 2)
    if t < 0.34:
        u = (t - 0.22) / 0.12
        return under + (bulge - under) * math.sin(u * math.pi / 2)
    if t < shoulder:
        u = (t - 0.34) / (shoulder - 0.34)
        return bulge - 0.07 * u
    u = (t - shoulder) / (1.0 - shoulder)
    # rounded, broad eroded shoulder: ends at ~55% of the body (a dome, never a spire or a flat cut)
    return (bulge - 0.07) * (0.55 + 0.45 * math.sqrt(max(0.0, 1.0 - u * u)))


def ring_rock(name, W, L, Hh, crown, seed, segs=64, rings=56, under=0.70, bulge=0.92, shoulder=0.74, ledge=0.035, profile=None, e=0.77, lobes=0.10):
    """Ring-lofted rock. crown(a, along) -> top fraction (0..1] of Hh for azimuth a (along = y/L in -0.5..0.5)."""
    rnd = random.Random(seed)
    off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), rnd.uniform(0, 50)))
    bm = bmesh.new()
    grid = []
    for j in range(rings + 1):
        t = j / rings
        row = []
        for i in range(segs):
            a = i * 2 * math.pi / segs
            sx, sy = superellipse(a, e)
            along = 0.5 * sy
            top = crown(a, along)
            # height of this ring at this azimuth: body compressed under the local crown, skirt untouched
            z = t if t <= FOOT else FOOT + (t - FOOT) * (top - FOOT) / (1 - FOOT)
            r = profile(t) if profile else body_profile(t, under, bulge, shoulder)
            # strata ledges: alternating small steps in the body
            if FOOT < t < shoulder:
                r += ledge * math.sin(t * 38 + seed) * (1 if math.sin(t * 9.3 + seed) > 0 else -0.4)
            # lobes: low-frequency per-azimuth variation (eroded buttresses)
            lobe = noise.noise(Vector((math.cos(a) * 1.3, math.sin(a) * 1.3, t * 1.7)) + off)
            r *= 1.0 + lobes * lobe
            v = bm.verts.new((sx * r * W / 2, sy * r * L / 2, z * Hh))
            row.append(v)
        grid.append(row)
    for j in range(rings):
        for i in range(segs):
            a, b = grid[j][i], grid[j][(i + 1) % segs]
            c, d = grid[j + 1][(i + 1) % segs], grid[j + 1][i]
            bm.faces.new((a, b, c, d))
    # cap: fan to a centre slightly under the highest crown point
    topz = max(v.co.z for v in grid[-1])
    cen = bm.verts.new((0, 0, min(Hh, topz + 0.02 * Hh)))
    for i in range(segs):
        bm.faces.new((grid[-1][i], grid[-1][(i + 1) % segs], cen))
    bottom = bm.verts.new((0, 0, 0))
    for i in range(segs):
        bm.faces.new((grid[0][(i + 1) % segs], grid[0][i], bottom))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def scree(target, W, L, Hh, seed, count=14, rmin=0.18, rmax=0.5):
    """Talus/scree boulders half-buried around the foot (inside the box, z in the skirt band)."""
    rnd = random.Random(seed * 7 + 3)
    parts = []
    for k in range(count):
        a = rnd.uniform(0, 2 * math.pi)
        sx, sy = superellipse(a)
        rr = rnd.uniform(rmin, rmax)
        f = rnd.uniform(0.86, 0.99)
        x = max(-W / 2 + rr, min(W / 2 - rr, sx * f * W / 2))
        y = max(-L / 2 + rr, min(L / 2 - rr, sy * f * L / 2))
        z = rnd.uniform(0.15, 0.55) * FOOT * Hh
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=rr, location=(x, y, z))
        s = bpy.context.active_object
        s.scale = (rnd.uniform(.8, 1.3), rnd.uniform(.8, 1.3), rnd.uniform(.45, .75))
        s.rotation_euler = (rnd.uniform(0, 3), rnd.uniform(0, 3), rnd.uniform(0, 3))
        parts.append(s)
    for s in parts:
        s.select_set(True)
    target.select_set(True)
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.join()
    return target


def erode(ob, seed, voronoi_scale=0.9, voronoi_strength=0.22, cloud_scale=2.4, cloud_strength=0.30, subdiv=1):
    bpy.context.view_layer.objects.active = ob
    if subdiv:
        m = ob.modifiers.new("sub", 'SUBSURF'); m.levels = subdiv; m.render_levels = subdiv
    tv = bpy.data.textures.new(f"vor{seed}", 'VORONOI'); tv.noise_scale = voronoi_scale; tv.distance_metric = 'DISTANCE'
    tv.noise_intensity = 1.0
    d1 = ob.modifiers.new("vor", 'DISPLACE'); d1.texture = tv; d1.strength = -voronoi_strength; d1.mid_level = 0.5
    d1.texture_coords = 'OBJECT'
    tc = bpy.data.textures.new(f"cl{seed}", 'CLOUDS'); tc.noise_scale = cloud_scale; tc.noise_depth = 2
    d2 = ob.modifiers.new("cl", 'DISPLACE'); d2.texture = tc; d2.strength = cloud_strength; d2.mid_level = 0.5
    d2.texture_coords = 'OBJECT'
    emp = bpy.data.objects.new(f"texoff{seed}", None)
    bpy.context.scene.collection.objects.link(emp)
    rnd = random.Random(seed)
    emp.location = (rnd.uniform(-20, 20), rnd.uniform(-20, 20), rnd.uniform(-20, 20))
    d1.texture_coords_object = emp; d2.texture_coords_object = emp
    for mod in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)


def decimate(ob, target_tris):
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if tris > target_tris:
        m = ob.modifiers.new("dec", 'DECIMATE'); m.ratio = target_tris / tris; m.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier="dec")
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def clamp_box(ob, W, L, Hh):
    for v in ob.data.vertices:
        v.co.x = max(-W / 2, min(W / 2, v.co.x))
        v.co.y = max(-L / 2, min(L / 2, v.co.y))
        v.co.z = max(0.0, min(Hh, v.co.z))


def finish_and_export(ob, out_path, W, L, Hh):
    clamp_box(ob, W, L, Hh)
    me = ob.data
    for p in me.polygons:
        p.use_smooth = True
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    # outward-normal sanity: mean dot(normal, v - centroid) must be positive
    cen = sum((v.co for v in me.vertices), Vector()) / len(me.vertices)
    dots = [p.normal.dot(p.center - cen) for p in me.polygons]
    outward = sum(1 for d in dots if d > 0) / len(dots)
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=out_path, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
    tris = len(me.polygons)
    dims = tuple(round(x, 3) for x in ob.dimensions)
    print(f"[grove_rock] {os.path.basename(out_path)} tris={tris} dims={dims} outward={outward:.3f}")
    return tris, outward


def preview(ob, png, size=480):
    """Workbench turnaround still (3/4 view) for the contact sheet."""
    scn = bpy.context.scene
    try:
        scn.render.engine = 'BLENDER_WORKBENCH'
    except TypeError:
        pass
    scn.render.resolution_x = size; scn.render.resolution_y = size
    scn.display.shading.light = 'STUDIO'
    scn.display.shading.color_type = 'SINGLE'
    scn.display.shading.single_color = (0.62, 0.56, 0.48)
    scn.display.shading.show_cavity = True
    world = bpy.data.worlds.new("w"); scn.world = world
    dims = ob.dimensions
    r = max(dims) * 1.9
    cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data)
    scn.collection.objects.link(cam); scn.camera = cam
    cen = Vector((0, 0, dims.z * 0.45))
    cam.location = cen + Vector((r * 1.0, -r * 0.55, r * 0.30))
    cam.rotation_euler = (cen - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scn.render.filepath = png
    bpy.ops.render.render(write_still=True)


def out_dir():
    return os.path.dirname(os.path.abspath(__file__))
