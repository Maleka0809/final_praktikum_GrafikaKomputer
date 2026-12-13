"""
Menormalkan model rumput 3D dari project tim (Assets/Texture/grass.fbx, grass4.fbx) untuk lantai Treedome:
transform diterapkan, tinggi 1 m, pivot di pangkal tengah, object space Y-up (vertex wave Shader Graph
memakai posisi Y object space sebagai tinggi), lalu diekspor ke FBX.

  blender.exe -b -P export_grass.py -- <out_dir> <grass_a.fbx> <grass_b.fbx> ...
"""
import os
import sys
import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT, SRCS = argv[0], argv[1:]
os.makedirs(OUT, exist_ok=True)

for i, src in enumerate(SRCS):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)
    for o in objs:
        mw = o.matrix_world.copy()
        o.parent = None
        o.data.transform(mw)
        o.matrix_world = Matrix.Identity(4)
    if len(objs) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active or objs[0]
    me = o.data
    lo = Vector((min(v.co.x for v in me.vertices), min(v.co.y for v in me.vertices), min(v.co.z for v in me.vertices)))
    hi = Vector((max(v.co.x for v in me.vertices), max(v.co.y for v in me.vertices), max(v.co.z for v in me.vertices)))
    h = hi.z - lo.z
    me.transform(Matrix.Scale(1.0 / h, 4) @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))))
    me.update()
    name = "Rumput_" + "ABCDEFG"[i]
    o.name = me.name = name
    for m in me.materials:
        if m: m.name = "Rumput3D"
    d = o.dimensions
    print("REPORT", name, "verts", len(me.vertices), "polys", len(me.polygons), "dims", tuple(round(x, 3) for x in d))
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, name + ".fbx"), object_types={'MESH'}, use_selection=False,
        apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
        mesh_smooth_type='FACE', add_leaf_bones=False)
print("EXPORTED")
