import bpy, bmesh, math, sys
d = r"C:\Users\pontu\AppData\Local\Temp\claude\9519414f725d5b3e\3743353a-b185-4c21-b7a5-1f560abfbe9e\scratchpad"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=d + r"\r2.obj", forward_axis='NEGATIVE_Z', up_axis='Y')
ob = bpy.context.selected_objects[0]
me = ob.data
bm = bmesh.new(); bm.from_mesh(me)
print("before v", len(bm.verts), "f", len(bm.faces))
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(1.0), use_dissolve_boundaries=False, verts=bm.verts, edges=bm.edges)
bmesh.ops.dissolve_degenerate(bm, dist=0.0005, edges=bm.edges)
bmesh.ops.triangulate(bm, faces=bm.faces, quad_method='BEAUTY', ngon_method='BEAUTY')
print("after v", len(bm.verts), "tris", len(bm.faces))
bm.to_mesh(me); bm.free()
bpy.ops.wm.obj_export(filepath=d + r"\r3.obj", forward_axis='NEGATIVE_Z', up_axis='Y', export_selected_objects=False, export_normals=False, export_uv=False, export_materials=False, apply_modifiers=False)
