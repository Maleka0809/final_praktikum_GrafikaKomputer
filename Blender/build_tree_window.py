"""
Jendela bundar rumah pohon (desain sendiri). Depan = +Y, atas = +Z, pusat di origin.
  Jendela_Bingkai : cincin kayu tebal + bibir dalam + 8 pasak
  Jendela_Daun    : daun jendela (cincin, kaca, palang silang, gagang) - berengsel di sisi -X
  Jendela_Layar   : cakram datar di belakang kaca (layar portal di Unity)
  blender.exe -b -P build_tree_window.py -- <out_fbx_dir> [<render_png>]
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix, Euler
argv = sys.argv[sys.argv.index("--") + 1:]
FBX_DIR = argv[0]; PNG = argv[1] if len(argv) > 1 else ""
TAU = math.tau
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

def mat(name, color, rough=0.6, metal=0.0, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*color, 1); p.inputs["Roughness"].default_value = rough
    p.inputs["Metallic"].default_value = metal; p.inputs["Alpha"].default_value = alpha
    return m
M = dict(Bingkai=mat("RI_KayuGelap", (0.36, 0.22, 0.12)), Daun=mat("RI_KayuPerabot", (0.66, 0.45, 0.26)),
         Kaca=mat("RI_KacaJendela", (0.7, 0.9, 1.0), 0.05, alpha=0.25), Logam=mat("RI_Tembaga", (0.85, 0.5, 0.25), 0.35, 1.0),
         Layar=mat("RI_LayarJendela", (0.05, 0.08, 0.1)), Kulit=mat("RI_KulitPohon", (0.42, 0.28, 0.17), 0.85))

def torus(bm, R, r, y, seg=48, rseg=12, squash=1.0):
    rings = []
    for i in range(seg):
        a = TAU * i / seg
        c, s = math.cos(a), math.sin(a)
        rings.append([bm.verts.new(((R + r * math.cos(TAU * j / rseg)) * c, y + r * math.sin(TAU * j / rseg) * squash,
                                    (R + r * math.cos(TAU * j / rseg)) * s)) for j in range(rseg)])
    fs = []
    for i in range(seg):
        A, B = rings[i], rings[(i + 1) % seg]
        for j in range(rseg):
            fs.append(bm.faces.new((A[j], B[j], B[(j + 1) % rseg], A[(j + 1) % rseg])))
    return fs

def disk(bm, r, y, depth, seg=48):
    return bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=depth,
                                 matrix=Matrix.Translation((0, y, 0)) @ Euler((math.pi / 2, 0, 0)).to_matrix().to_4x4())["verts"]

def make(name, parts, smooth=True):
    bm = bmesh.new(); mats = []
    for m, fn in parts:
        before = set(bm.faces)
        fn(bm)
        if m not in mats: mats.append(m)
        for f in set(bm.faces) - before: f.material_index = mats.index(m)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    return o

def pegs(bm):
    for k in range(8):
        a = TAU * k / 8 + TAU / 16
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.028,
                                  matrix=Matrix.Translation((0.52 * math.cos(a), 0.075, 0.52 * math.sin(a))))
def collar(bm):
    """Kerah kulit kayu yang 'tumbuh' melingkari jendela: melebar ke belakang dan tertanam ke batang/dinding,
    menutup celah antara bingkai datar dan permukaan batang yang tidak rata. UV silinder (meter) untuk tekstur kulit kayu."""
    seg = 48; rings = []
    prof = ((0.02, 0.56), (-0.04, 0.63), (-0.12, 0.71), (-0.24, 0.8), (-0.42, 0.88))
    for k, (y, r) in enumerate(prof):
        ring = []
        for i in range(seg + 1):
            a = TAU * i / seg
            w = 1.0 + (0.03 * math.sin(5 * a + k) + 0.02 * math.sin(11 * a)) * (k / 4)   # sedikit bergelombang ke belakang
            ring.append(bm.verts.new((r * w * math.cos(a), y, r * w * math.sin(a))))
        rings.append(ring)
    uv = bm.loops.layers.uv.verify()
    for k in range(len(rings) - 1):
        A, B = rings[k], rings[k + 1]
        for i in range(seg):
            f = bm.faces.new((A[i], A[i + 1], B[i + 1], B[i]))
            for l, (ii, kk) in zip(f.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))):
                l[uv].uv = (ii / seg * TAU * 0.7, kk * 0.12)
    bmesh.ops.remove_doubles(bm, verts=[v for r_ in rings for v in r_], dist=1e-5)
make("Jendela_Bingkai", [(M["Bingkai"], lambda bm: torus(bm, 0.53, 0.085, 0.0, squash=0.8)),
                         (M["Kulit"], collar),
                         (M["Bingkai"], lambda bm: torus(bm, 0.455, 0.03, -0.02, rseg=8)),
                         (M["Logam"], pegs)])
def cross(bm):
    for rot in (0, math.pi / 2):
        bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation((0, 0.05, 0)) @ Euler((0, rot, 0)).to_matrix().to_4x4()
                              @ Matrix.Diagonal((0.86, 0.035, 0.035, 1)))
make("Jendela_Daun", [(M["Daun"], lambda bm: torus(bm, 0.44, 0.04, 0.05, rseg=10)),
                      (M["Daun"], cross),
                      (M["Kaca"], lambda bm: disk(bm, 0.43, 0.05, 0.012)),
                      (M["Logam"], lambda bm: bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.04,
                                                                        matrix=Matrix.Translation((0.34, 0.12, 0))))])
def layar(bm):
    vs = [bm.verts.new((0.45 * math.cos(TAU * i / 48), -0.01, 0.45 * math.sin(TAU * i / 48))) for i in range(48)]
    f = bm.faces.new(vs)
    if f.normal.y < 0: f.normal_flip()
make("Jendela_Layar", [(M["Layar"], layar)], smooth=False)
# pastikan normal layar menghadap +Y (depan)
me = bpy.data.objects["Jendela_Layar"].data
if me.polygons[0].normal.y < 0:
    bm = bmesh.new(); bm.from_mesh(me); [f.normal_flip() for f in bm.faces]; bm.to_mesh(me); bm.free()

os.makedirs(FBX_DIR, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(FBX_DIR, "TreeWindow.fbx"), object_types={'MESH'},
                         apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', add_leaf_bones=False)
print("EXPORTED")
if PNG:
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except Exception: pass
    sc.render.resolution_x = sc.render.resolution_y = 600
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.3, 0.4, 0.5, 1)
    l = bpy.data.objects.new("L", bpy.data.lights.new("L", 'SUN')); l.data.energy = 3; l.rotation_euler = (0.9, 0, 0.6); sc.collection.objects.link(l)
    cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
    cam.location = (0.9, 2.2, 0.5); cam.rotation_euler = (Vector((0, 0, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = PNG; bpy.ops.render.render(write_still=True)
