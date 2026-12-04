"""B5b-2 joined collar surround: ONE rock per door collar (cliff + bridge + cliff), so the N/S skyline reads as one eroded
mass instead of a row of separate stones. Run:  blender -b --factory-startup --python CollarSurround.py

Unlike the other pieces this one is modelled in REAL METRES in room space (Unity places it without normalising):
  x across the doorway (-9.5..9.5), y depth (+y = outward, away from the room centre, -1.25..1.25 around the collar line),
  z up from -0.6 (buried under the ridge ground) to ~14.6.
The doorway opening |x| < 2.9, z < 4.05 is cut by a boolean and kept clear (door head 3.92 m).
Every vertex stays inside the union of the old B5b-1f boxes (two cliff boxes x 2.9..9.5, depth 2.5; bridge box |x| < 3.1,
depth -0.4..+1.2, z >= 4.05), so the existing box colliders still bound the visible rock (camera clipping rule).
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector
import grove_rock_lib as G
import grove_pieces as P

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "CollarSurround.fbx")
BASE = -0.6

G.reset()
parts = []
# Two cliffs (rounded crowns stepping down outward) and the bridge mass above the door; the voxel remesh fuses them.
for xs, seed in ((-1, 211), (1, 223)):
    crown = (lambda s: (lambda a, al: 0.93 + 0.05 * math.cos(math.pi * al) + P.jitter(s, 0.05)(a)))(seed)
    ob = G.ring_rock(f"cliff{xs}", 2.5, 7.4, 12.6 - BASE, crown, seed, segs=40, rings=34, under=0.80, bulge=0.95,
                     shoulder=0.72, ledge=0.03, lobes=0.12)
    ob.rotation_euler.z = math.pi / 2          # ring_rock: x = width (depth here), y = length (across here)
    ob.location = (xs * 6.0, 0, BASE)
    parts.append(ob)
crown = lambda a, al: 0.96 + P.jitter(301, 0.05)(a)
br = G.ring_rock("bridge", 1.7, 8.4, 8.6, crown, 301, segs=40, rings=26, under=0.9, bulge=0.97, shoulder=0.70, ledge=0.03, lobes=0.10)
br.rotation_euler.z = math.pi / 2
br.location = (0, 0.4, 3.9)
parts.append(br)
# One long crown mass across the whole collar: the skyline is this single rounded ridge (gentle swell, no notches).
cap_crown = lambda a, al: 0.86 + 0.08 * math.cos(2.2 * math.pi * al + 0.6) + 0.05 * math.cos(5.1 * math.pi * al) + P.jitter(337, 0.04)(a)
cap = G.ring_rock("cap", 2.3, 18.8, 6.6, cap_crown, 337, segs=48, rings=26, under=0.9, bulge=0.97, shoulder=0.62, ledge=0.03, lobes=0.08)
cap.rotation_euler.z = math.pi / 2
cap.location = (0, 0.15, 8.3)
parts.append(cap)
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active
ob.name = "CollarSurround"
m = ob.modifiers.new("vox", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = 0.16
bpy.ops.object.modifier_apply(modifier="vox"); print("[dbg] after remesh", len(ob.data.polygons), tuple(ob.dimensions))
m = ob.modifiers.new("sm", 'SMOOTH'); m.iterations = 4; m.factor = 0.6
bpy.ops.object.modifier_apply(modifier="sm")
G.erode(ob, 233, voronoi_scale=1.3, voronoi_strength=0.24, cloud_scale=2.8, cloud_strength=0.34, subdiv=0)
print("[dbg] decimated", G.decimate(ob, 7000))

# Doorway cut (boolean, exact) with a small margin; the clamp below then pins the reveal faces to the box.
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, (BASE - 1 + 4.05) / 2))
cut = bpy.context.active_object
cut.scale = (5.8, 6.0, 4.05 - (BASE - 1))
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bpy.context.view_layer.objects.active = ob
b = ob.modifiers.new("cut", 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = cut; solvers = [i.identifier for i in bpy.types.BooleanModifier.bl_rna.properties["solver"].enum_items]
before = [v.co.copy() for v in ob.data.vertices]
bm0 = bmesh.new(); bm0.from_mesh(ob.data)
for solver in [x for x in ("MANIFOLD", "EXACT", "FLOAT", "FAST") if x in solvers]:
    b.solver = solver
    bpy.ops.object.modifier_apply(modifier="cut")
    print("[dbg] boolean", solver, len(ob.data.polygons))
    if len(ob.data.polygons) > 1000:
        break
    bm0.to_mesh(ob.data)
    b = ob.modifiers.new("cut", 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = cut
bpy.data.objects.remove(cut, do_unlink=True)

# Over the doorway the bridge box is only -0.4..+1.2 deep: compress the depth there (keeps the relief, no planar
# clamp face), blending back to the full cliff depth over 1 m on each side.
for v in ob.data.vertices:
    c = v.co
    w = max(0.0, min(1.0, 4.1 - abs(c.x))) * P.ss(3.55, 4.05, c.z)
    if w > 0:
        k = (c.y + 1.25) / 2.5
        c.y = (1 - w) * c.y + w * (-0.4 + k * 1.6)
    c.x = max(-9.5, min(9.5, c.x))
    c.z = max(BASE, min(14.9, c.z))
    if abs(c.x) < 3.1 and c.z >= 4.05:
        c.y = max(-0.4, min(1.2, c.y))
    else:
        c.y = max(-1.25, min(1.25, c.y))
        if abs(c.x) < 2.9 and c.z < 4.05:   # never inside the doorway
            c.x = math.copysign(2.9, c.x if c.x != 0 else 1)
            c.y = max(-0.4, min(1.2, c.y))

me = ob.data
for p in me.polygons:
    p.use_smooth = True
bm = bmesh.new(); bm.from_mesh(me)
bmesh.ops.triangulate(bm, faces=bm.faces)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()
for o in bpy.context.scene.objects:
    o.select_set(o == ob)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
inside = sum(1 for v in me.vertices if abs(v.co.x) < 2.89 and v.co.z < 4.04)
print(f"[grove_rock] CollarSurround tris={len(me.polygons)} dims={tuple(round(x, 2) for x in ob.dimensions)} doorway_verts={inside}")
G.preview(ob, OUT.replace(".fbx", "_preview.png"))
