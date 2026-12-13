"""
Import model Sketchfab "Sandys Treedome From BFBBR" (CC-BY-4.0, kredit di bawah) ke Blender,
dirapikan untuk Unity: buang skybox/terrain, skala ke meter, pusat kubah di origin,
lantai di Z=0, nama objek rapi, kaca kubah transparan. Lalu simpan .blend + ekspor FBX.

Kredit: This work is based on "Sandys Treedome From BFBBR"
(https://sketchfab.com/3d-models/sandys-treedome-from-bfbbr-7f12999f2da64fcbbe49c133a9507099)
by SMF Features Developed From Cheryl Hill (https://sketchfab.com/cherylhill28)
licensed under CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)

  blender.exe -b -P import_treedome.py -- <scene.gltf> <out.blend> <out_fbx_dir> [<render.png>]
"""
import bpy
import os
import sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, BLEND_OUT, FBX_DIR = argv[0], argv[1], argv[2]
RENDER = argv[3] if len(argv) > 3 else ""
DOME_DIAMETER_M = 24.0   # diameter kubah di Unity (meter)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)

# 1. Buang yang tidak dipakai
for o in list(bpy.data.objects):
    if o.type == 'MESH' and ("skybox" in o.name or "_DELETE" in o.name):
        bpy.data.objects.remove(o, do_unlink=True)

# 2. Lepas hierarki (simpan posisi dunia), hapus empty
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
for o in meshes:
    mw = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = mw
for o in list(bpy.data.objects):
    if o.type != 'MESH':
        bpy.data.objects.remove(o, do_unlink=True)

# 3. Terapkan transform ke mesh
for o in meshes:
    o.data = o.data.copy() if o.data.users > 1 else o.data
    o.data.transform(o.matrix_world)
    o.matrix_world = Matrix.Identity(4)

def bounds(objs):
    lo = Vector((1e18,) * 3); hi = Vector((-1e18,) * 3)
    for o in objs:
        for v in o.data.vertices:
            lo = Vector(map(min, lo, v.co)); hi = Vector(map(max, hi, v.co))
    return lo, hi

dome = next(o for o in meshes if "GlassDome" in o.name)
floor = next(o for o in meshes if "Floor" in o.name)
dlo, dhi = bounds([dome])
flo, fhi = bounds([floor])
scale = DOME_DIAMETER_M / max(dhi.x - dlo.x, dhi.y - dlo.y)
center = Vector(((dlo.x + dhi.x) / 2, (dlo.y + dhi.y) / 2, fhi.z))   # atas lantai = Z 0
M = Matrix.Scale(scale, 4) @ Matrix.Translation(-center)
for o in meshes:
    o.data.transform(M)
    o.data.update()

# 4. Nama rapi
NAMES = {
    "GlassDome": "Treedome_KubahKaca", "DomeRim_01": "Treedome_CincinKubah_1", "DomeRim_02": "Treedome_CincinKubah_2",
    "STH_Door.mo_MI_STH_Door_03": "Treedome_PintuAirlock_Lantai", "STH_Door.mo_MI_STH_Door_0": "Treedome_PintuAirlock",
    "Door_02": "Treedome_PintuPohon", "Floor": "Treedome_LantaiRumput", "FountainWater": "Treedome_AirMancur_Air",
    "MI_STH_Fountain_0": "Treedome_AirMancur", "Stump": "Treedome_Tunggul",
    "bench.mo.001": "Treedome_Bangku_2", "bench.mo_": "Treedome_Bangku_1", "STH_Table.mo": "Treedome_MejaPiknik",
    "TreeLeaves": "Treedome_DaunPohon", "STH_Tree.mo": "Treedome_BatangPohon", "Wheel": "Treedome_RodaLari",
}
for o in meshes:
    for key, new in NAMES.items():
        if key in o.name:
            o.name = new
            o.data.name = new
            break

# 4b. Pisahkan daun pintu airlock (dalam & luar) dari bingkainya supaya bisa dibuka-tutup di Unity.
#     Mesh airlock = 2 pintu oval (bingkai + 2 lapis daun + roda putar + baut). Bagian lepas (loose part)
#     yang pusatnya berada di dalam elips daun pintu (lebar ~2 m, tinggi ~3.9 m) dianggap daun pintu.
def split_airlock():
    import bmesh
    o = next(x for x in meshes if x.name == "Treedome_PintuAirlock")
    me = o.data
    n = len(me.vertices)
    parent = list(range(n))
    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    def union(a, b):
        a, b = find(a), find(b)
        if a != b: parent[a] = b
    first = {}
    for v in me.vertices:   # verteks di posisi sama = satu bagian (file glTF tidak di-merge)
        k = (round(v.co.x / 5e-4), round(v.co.y / 5e-4), round(v.co.z / 5e-4))
        if k in first: union(v.index, first[k])
        else: first[k] = v.index
    for e in me.edges: union(e.vertices[0], e.vertices[1])
    groups = {}
    for v in me.vertices: groups.setdefault(find(v.index), []).append(v.index)
    parts = []
    for idx in groups.values():
        cs = [me.vertices[i].co for i in idx]
        lo = Vector((min(c.x for c in cs), min(c.y for c in cs), min(c.z for c in cs)))
        hi = Vector((max(c.x for c in cs), max(c.y for c in cs), max(c.z for c in cs)))
        parts.append((idx, (lo + hi) / 2, hi - lo))
    frames = sorted([p for p in parts if max(p[2].x, p[2].y) > 2.6], key=lambda p: p[1].xy.length)
    inner_c, outer_c = frames[0][1], frames[-1][1]
    axis = (outer_c.xy - inner_c.xy).normalized()
    side = Vector((-axis.y, axis.x))
    leaves = [p for p in parts if 1.8 < p[2].z < 4.2 and max(p[2].x, p[2].y) < 2.4]
    zc = sum(p[1].z for p in leaves) / max(1, len(leaves))
    half_t = (outer_c.xy - inner_c.xy).length / 2
    sel = {"Dalam": set(), "Luar": set()}
    for idx, c, size in parts:
        if max(size.x, size.y) > 2.6: continue                      # bingkai
        lat = abs((c.xy - inner_c.xy).dot(side))
        if (lat / 1.0) ** 2 + ((c.z - zc) / 1.85) ** 2 >= 1.0: continue   # baut bingkai di luar elips daun
        t = (c.xy - inner_c.xy).dot(axis)
        sel["Dalam" if t < half_t else "Luar"].update(idx)
    # vertex group tetap ikut saat mesh dipisah -> pilih per grup lalu separate
    for label, vset in sel.items():
        vg = o.vertex_groups.new(name="Daun" + label)
        vg.add(sorted(vset), 1.0, 'REPLACE')
    for label in sel:
        if not sel[label]: continue
        bpy.ops.object.select_all(action='DESELECT')
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='DESELECT')
        o.vertex_groups.active_index = o.vertex_groups["Daun" + label].index
        bpy.ops.object.vertex_group_select()
        bpy.ops.mesh.separate(type='SELECTED')
        bpy.ops.object.mode_set(mode='OBJECT')
        new = next(x for x in bpy.context.selected_objects if x != o)
        new.name = new.data.name = "Treedome_PintuAirlock_Daun" + label
        new.vertex_groups.clear()
        meshes.append(new)
        print("REPORT airlock daun", label, len(new.data.polygons), "faces")
    o.vertex_groups.clear()

split_airlock()

# ---------------------------------------------------------------------------------------------
# 4c. Utilitas: bagian lepas (loose parts) + pisah sekumpulan verteks menjadi objek baru
import bmesh, math

def loose_parts(o):
    me = o.data
    parent = list(range(len(me.vertices)))
    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    first = {}
    for v in me.vertices:
        k = (round(v.co.x / 5e-4), round(v.co.y / 5e-4), round(v.co.z / 5e-4))
        if k in first: parent[find(v.index)] = find(first[k])
        else: first[k] = v.index
    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b: parent[a] = b
    groups = {}
    for v in me.vertices: groups.setdefault(find(v.index), []).append(v.index)
    out = []
    for idx in groups.values():
        cs = [me.vertices[i].co.copy() for i in idx]
        lo = Vector((min(c.x for c in cs), min(c.y for c in cs), min(c.z for c in cs)))
        hi = Vector((max(c.x for c in cs), max(c.y for c in cs), max(c.z for c in cs)))
        out.append({"idx": idx, "lo": lo, "hi": hi, "c": (lo + hi) / 2, "size": hi - lo, "co": cs})
    return out

def separate_verts(o, vset, new_name):
    vg = o.vertex_groups.new(name="SEP")
    vg.add(sorted(vset), 1.0, 'REPLACE')
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='DESELECT')
    o.vertex_groups.active_index = vg.index
    bpy.ops.object.vertex_group_select()
    bpy.ops.mesh.separate(type='SELECTED')
    bpy.ops.object.mode_set(mode='OBJECT')
    new = next(x for x in bpy.context.selected_objects if x != o)
    new.name = new.data.name = new_name
    new.vertex_groups.clear(); o.vertex_groups.clear()
    meshes.append(new)
    return new

# 4d. Roda lari: pisahkan bagian yang berputar (2 cincin, jari-jari, anak tangga) dari dudukan & alas
def split_wheel():
    o = next(x for x in meshes if x.name == "Treedome_RodaLari")
    parts = loose_parts(o)
    rings = sorted(parts, key=lambda p: -max(p["size"]))[:2]
    d = rings[1]["c"] - rings[0]["c"]
    ax = max(range(3), key=lambda i: abs(d[i]))                 # sumbu putar (sumbu sempit cincin)
    o1, o2 = [i for i in range(3) if i != ax]
    cen = (rings[0]["c"] + rings[1]["c"]) / 2
    R = max(rings[0]["size"][o1], rings[0]["size"][o2]) / 2
    amin = min(r["lo"][ax] for r in rings) - 0.12
    amax = max(r["hi"][ax] for r in rings) + 0.12
    spin = set()
    for p in parts:
        if p["lo"][ax] < amin or p["hi"][ax] > amax: continue      # tiang & poros dudukan
        if max(math.hypot(c[o1] - cen[o1], c[o2] - cen[o2]) for c in p["co"]) > R + 0.06: continue   # alas
        spin.update(p["idx"])
    w = separate_verts(o, spin, "Treedome_RodaLari_Putar")
    print("REPORT roda putar faces", len(w.data.polygons), "dudukan faces", len(o.data.polygons), "sumbu", "XYZ"[ax], "R", round(R, 2))

split_wheel()

# 4e. Daun pintu airlock dibuat ulang: aslinya hanya 2 pelat tipis berjarak 0.39 m tanpa sisi (terlihat gepeng saat
#     berayun). Diganti pintu padat dengan tepi membulat (bevel), list timbul, jendela bundar berkaca + bingkai kuningan,
#     roda katup di kedua sisi, dan baut keliling. Garis luar mengikuti pelat asli (pas dengan bingkai).
def mat_simple(name, col, metal, rough, alpha=1.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    pb = m.node_tree.nodes["Principled BSDF"]
    pb.inputs["Base Color"].default_value = (*col, 1)
    pb.inputs["Metallic"].default_value = metal
    pb.inputs["Roughness"].default_value = rough
    pb.inputs["Alpha"].default_value = alpha
    return m

MAT_CAT = mat_simple("Airlock_Cat", (0.22, 0.38, 0.46), 0.55, 0.38)
MAT_KUN = mat_simple("Airlock_Kuningan", (0.86, 0.62, 0.3), 1.0, 0.28)
MAT_KACA = mat_simple("Airlock_Kaca", (0.7, 0.9, 1.0), 0.0, 0.05, 0.25)

def hull2d(pts):
    pts = sorted(set(pts))
    def cross(o, a, b): return (a[0]-o[0])*(b[1]-o[1]) - (a[1]-o[1])*(b[0]-o[0])
    lo, hi = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(hi) >= 2 and cross(hi[-2], hi[-1], p) <= 0: hi.pop()
        hi.append(p)
    return lo[:-1] + hi[:-1]

def resample(poly, n):
    """Titik merata sepanjang keliling poligon tertutup (supaya bevel & pipa halus)."""
    segs = [(poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly))]
    lens = [math.dist(a, b) for a, b in segs]
    total = sum(lens); out = []
    for k in range(n):
        t = total * k / n
        for (a, b), L in zip(segs, lens):
            if t <= L or (a, b) == segs[-1]:
                f = t / L if L > 0 else 0
                out.append((a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f)); break
            t -= L
    return out

def smooth_poly(poly, it=3):
    for _ in range(it):
        poly = [((poly[i-1][0] + 2*poly[i][0] + poly[(i+1) % len(poly)][0]) / 4,
                 (poly[i-1][1] + 2*poly[i][1] + poly[(i+1) % len(poly)][1]) / 4) for i in range(len(poly))]
    return poly

def inset(poly, d):
    cu = sum(p[0] for p in poly) / len(poly); cw = sum(p[1] for p in poly) / len(poly)
    out = []
    n = len(poly)
    for i in range(n):
        a, b, c = poly[i-1], poly[i], poly[(i+1) % n]
        tx, ty = c[0] - a[0], c[1] - a[1]
        L = math.hypot(tx, ty) or 1
        nx, ny = ty / L, -tx / L
        if (cu - b[0]) * nx + (cw - b[1]) * ny < 0: nx, ny = -nx, -ny   # normal ke dalam
        out.append((b[0] + nx * d, b[1] + ny * d))
    return out

def rebuild_leaf(name):
    L = next(x for x in meshes if x.name == name)
    parts = loose_parts(L)
    plates = sorted(parts, key=lambda p: -p["size"].z)[:2]
    c1, c2 = plates[0]["c"], plates[1]["c"]
    a = Vector((c2.x - c1.x, c2.y - c1.y, 0)).normalized()
    sep = abs((c2 - c1).dot(a))
    s = Vector((-a.y, a.x, 0))
    O = Vector(((c1.x + c2.x) / 2, (c1.y + c2.y) / 2, 0))
    pts = [(round((v - O).dot(s), 4), round(v.z, 4)) for p in plates for v in p["co"]]
    outline = smooth_poly(resample(hull2d(pts), 96), 2)
    outline = inset(outline, 0.01)
    umin = min(p[0] for p in outline); umax = max(p[0] for p in outline)
    wmin = min(p[1] for p in outline); wmax = max(p[1] for p in outline)
    H = wmax - wmin
    T = sep + 0.06
    def W(u, t, w): return O + s * u + a * t + Vector((0, 0, w))

    # --- daun pintu padat
    bm = bmesh.new()
    top = [bm.verts.new(W(u, T / 2, w)) for u, w in outline]
    bot = [bm.verts.new(W(u, -T / 2, w)) for u, w in outline]
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((top[i], top[j], bot[j], bot[i]))
    bm.faces.new(top); bm.faces.new(list(reversed(bot)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name + "_slab"); bm.to_mesh(me); bm.free()
    for pl in me.polygons: pl.use_smooth = True
    slab = bpy.data.objects.new(name + "_slab", me); bpy.context.scene.collection.objects.link(slab)
    me.materials.append(MAT_CAT)
    # lubang jendela bundar
    win_w = wmin + 0.68 * H
    win_r = min(0.42, (umax - umin) * 0.2)
    cut_me = bpy.data.meshes.new("cut")
    bmc = bmesh.new()
    bmesh.ops.create_cone(bmc, cap_ends=True, segments=48, radius1=win_r, radius2=win_r, depth=T * 3,
                          matrix=Matrix.Translation(W(0, 0, win_w)) @ a.to_track_quat('Z', 'Y').to_matrix().to_4x4())
    bmc.to_mesh(cut_me); bmc.free()
    cutter = bpy.data.objects.new("cut", cut_me); bpy.context.scene.collection.objects.link(cutter)
    bo = slab.modifiers.new("Jendela", 'BOOLEAN'); bo.object = cutter; bo.operation = 'DIFFERENCE'; bo.solver = 'EXACT'
    bv = slab.modifiers.new("Bevel", 'BEVEL'); bv.width = 0.05; bv.segments = 4
    bv.limit_method = 'ANGLE'; bv.angle_limit = math.radians(40); bv.harden_normals = True
    slab.modifiers.new("WN", 'WEIGHTED_NORMAL').keep_sharp = True
    dg = bpy.context.evaluated_depsgraph_get()
    final = bpy.data.meshes.new_from_object(slab.evaluated_get(dg), depsgraph=dg)
    bpy.data.objects.remove(slab, do_unlink=True); bpy.data.objects.remove(cutter, do_unlink=True)

    # --- detail
    bm = bmesh.new()
    mats = [MAT_CAT, MAT_KUN, MAT_KACA]
    def tag(vs, mi):
        for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
    def tube_path(path2d, t, r, mi, seg=10):
        pts3 = [W(u, t, w) for u, w in path2d]
        rings = []
        m = len(pts3)
        for i in range(m):
            tan = (pts3[(i + 1) % m] - pts3[i - 1]).normalized()
            nrm = tan.cross(a).normalized()
            rings.append([bm.verts.new(pts3[i] + (nrm * math.cos(2 * math.pi * k / seg) + a * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
        for i in range(m):
            A, B = rings[i], rings[(i + 1) % m]
            for k in range(seg):
                bm.faces.new((A[k], B[k], B[(k + 1) % seg], A[(k + 1) % seg]))
        tag([v for rr in rings for v in rr], mi)
    def circle(cu, cw, R, n=48): return [(cu + R * math.cos(2 * math.pi * i / n), cw + R * math.sin(2 * math.pi * i / n)) for i in range(n)]
    def mat4(loc, z_axis):
        return Matrix.Translation(loc) @ z_axis.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    for side in (1, -1):
        tf = side * T / 2
        tube_path(inset(outline, 0.16), tf, 0.028, 0)                       # list timbul mengikuti bentuk pintu
        tube_path(circle(0, win_w, win_r + 0.05), tf, 0.055, 1, 12)          # bingkai jendela kuningan
        for i in range(10):                                                  # baut bingkai jendela
            ang = 2 * math.pi * i / 10
            vs = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.03,
                                           matrix=mat4(W((win_r + 0.15) * math.cos(ang), tf, win_w + (win_r + 0.15) * math.sin(ang)), a))["verts"]
            tag(vs, 1)
        for (u, w) in resample(inset(outline, 0.075), 22):                   # baut keliling pintu
            vs = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.038,
                                           matrix=mat4(W(u, tf, w), a) @ Matrix.Diagonal((1, 1, 0.6, 1)))["verts"]
            tag(vs, 1)
        # roda katup
        vw = wmin + 0.36 * H
        tw = tf + side * 0.13
        tube_path(circle(0, vw, 0.34, 40), tw, 0.035, 1, 10)
        vs = bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=0.08, radius2=0.08, depth=0.28,
                                   matrix=mat4(W(0, tf + side * 0.1, vw), a))["verts"]; tag(vs, 1)
        for k in range(4):
            ang = math.pi / 4 + k * math.pi / 2
            p0 = W(0, tw, vw); p1 = W(0.34 * math.cos(ang), tw, vw + 0.34 * math.sin(ang))
            vs = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.022, radius2=0.022, depth=(p1 - p0).length,
                                       matrix=mat4((p0 + p1) / 2, (p1 - p0).normalized()))["verts"]; tag(vs, 1)
    # selongsong jendela + kaca
    vs = bmesh.ops.create_cone(bm, cap_ends=False, segments=48, radius1=win_r + 0.005, radius2=win_r + 0.005, depth=T + 0.04,
                               matrix=mat4(W(0, 0, win_w), a))["verts"]; tag(vs, 1)
    vs = bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=win_r, radius2=win_r, depth=0.03,
                               matrix=mat4(W(0, 0, win_w), a))["verts"]; tag(vs, 2)
    dm = bpy.data.meshes.new(name + "_detail"); bm.to_mesh(dm); bm.free()
    for pl in dm.polygons: pl.use_smooth = True
    # gabung slab + detail ke mesh daun pintu
    old = L.data
    L.data = final
    L.data.name = name
    L.data.materials.clear()
    for m in mats: L.data.materials.append(m)
    bm = bmesh.new(); bm.from_mesh(L.data)
    for f in bm.faces: f.material_index = 0
    tmp = bmesh.new(); tmp.from_mesh(dm)
    off = len(bm.verts)
    vmap = [bm.verts.new(v.co) for v in tmp.verts]
    for f in tmp.faces:
        nf = bm.faces.new([vmap[v.index] for v in f.verts]); nf.material_index = f.material_index; nf.smooth = True
    tmp.free()
    bm.to_mesh(L.data); bm.free()
    bpy.data.meshes.remove(dm); bpy.data.meshes.remove(old)
    print("REPORT pintu baru", name, "faces", len(L.data.polygons), "tebal", round(T, 2), "lebar", round(umax - umin, 2), "tinggi", round(H, 2))

for nm in ("Treedome_PintuAirlock_DaunDalam", "Treedome_PintuAirlock_DaunLuar"):
    rebuild_leaf(nm)

# 4f. Pintu rumah pohon dibuat ulang: aslinya 1 panel tipis satu sisi (dari belakang tidak dirender -> pintu
#     "hilang" saat terbuka) dan pendek. Sekarang: papan kayu padat tebal 9 cm, 25% lebih tinggi, tepi membulat,
#     alur papan, 2 engsel/pita besi, gagang. Plus mesh datar "Treedome_PintuPohon_Lubang" (bentuk pintu) untuk portal.
MAT_BESI = mat_simple("PintuPohon_Besi", (0.16, 0.15, 0.14), 1.0, 0.45)
MAT_LUBANG = mat_simple("PintuPohon_Lubang", (0.02, 0.015, 0.01), 0.0, 1.0)

def box_uv_mesh(me, scale=1.0):
    bm = bmesh.new(); bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            c = l.vert.co
            u, v = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[ax]
            l[uv].uv = (u * scale, v * scale)
    bm.to_mesh(me); bm.free()

def rebuild_tree_door():
    D_ = next(x for x in meshes if x.name == "Treedome_PintuPohon")
    trunk = next(x for x in meshes if x.name == "Treedome_BatangPohon")
    parts = loose_parts(D_)
    panel = max(parts, key=lambda p: max(p["size"]))
    knob = [p for p in parts if p is not panel]
    me = D_.data
    pidx = set(panel["idx"])
    nrm = Vector()
    for pl in me.polygons:
        if all(v in pidx for v in pl.vertices): nrm += pl.normal * pl.area
    tc = sum((Vector(c) for c in trunk.bound_box), Vector()) / 8
    nrm.z = 0; nrm.normalize()
    if nrm.dot(panel["c"] - Vector((tc.x, tc.y, panel["c"].z))) < 0: nrm = -nrm      # normal keluar batang
    sd = Vector((-nrm.y, nrm.x, 0))
    O = Vector((panel["c"].x, panel["c"].y, 0))
    pts = [(round((v - O).dot(sd), 4), round(v.z, 4)) for v in panel["co"]]
    outline = smooth_poly(resample(hull2d(pts), 80), 2)
    wmin = min(q[1] for q in outline)
    outline = [(u, wmin + (w - wmin) * 1.25) for u, w in outline]                    # 25% lebih tinggi
    umin = min(q[0] for q in outline); umax = max(q[0] for q in outline)
    wmax = max(q[1] for q in outline); Hd = wmax - wmin
    pd = (panel["c"] - O).dot(nrm)
    T = 0.09
    def W(u, t, w): return O + sd * u + nrm * (pd + t) + Vector((0, 0, w))
    bm = bmesh.new()
    f_ = [bm.verts.new(W(u, T, w)) for u, w in outline]
    b_ = [bm.verts.new(W(u, 0.004, w)) for u, w in outline]
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((f_[i], f_[j], b_[j], b_[i]))
    bm.faces.new(f_); bm.faces.new(list(reversed(b_)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me2 = bpy.data.meshes.new("pp_slab"); bm.to_mesh(me2); bm.free()
    for pl in me2.polygons: pl.use_smooth = True
    slab = bpy.data.objects.new("pp_slab", me2); bpy.context.scene.collection.objects.link(slab)
    bv = slab.modifiers.new("Bevel", 'BEVEL'); bv.width = 0.025; bv.segments = 3
    bv.limit_method = 'ANGLE'; bv.angle_limit = math.radians(40); bv.harden_normals = True
    dg = bpy.context.evaluated_depsgraph_get()
    final = bpy.data.meshes.new_from_object(slab.evaluated_get(dg), depsgraph=dg)
    bpy.data.objects.remove(slab, do_unlink=True)
    # detail: alur papan (gelap), pita besi, gagang
    bm = bmesh.new(); bm.from_mesh(final)
    for f in bm.faces: f.material_index = 0
    def boxp(u, w, du, dw, t0, t1, mi):
        c = W(u, (t0 + t1) / 2, w)
        m = Matrix.Translation(c) @ nrm.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        vs = bmesh.ops.create_cube(bm, size=1, matrix=m @ Matrix.Diagonal((du, dw, t1 - t0, 1)))["verts"]
        # create_cube memakai sumbu lokal: x = arah sisi, y = atas? -> susun ulang lewat matriks basis
        for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
        return vs
    def basis_box(u, w, du, dw, t0, t1, mi):
        cen = W(u, (t0 + t1) / 2, w)
        M3 = Matrix((sd, Vector((0, 0, 1)), nrm)).transposed()          # kolom: sisi, atas, normal
        m = Matrix.Translation(cen) @ M3.to_4x4() @ Matrix.Diagonal((du, dw, t1 - t0, 1))
        vs = bmesh.ops.create_cube(bm, size=1, matrix=m)["verts"]
        for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
    width = umax - umin
    for k in range(1, 4):                                                # alur antar papan
        u = umin + width * k / 4
        basis_box(u, wmin + Hd * 0.47, 0.018, Hd * 0.86, T - 0.004, T + 0.003, 2)
    for wf in (0.22, 0.72):                                              # pita besi
        basis_box((umin + umax) / 2, wmin + Hd * wf, width * 0.92, 0.07, T, T + 0.014, 1)
        for uf in (0.12, 0.5, 0.88):                                     # paku pita
            vs = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.018,
                                           matrix=Matrix.Translation(W(umin + width * uf, T + 0.016, wmin + Hd * wf)))["verts"]
            for f in {f for v in vs for f in v.link_faces}: f.material_index = 1
    # gagang cincin di sisi bebas (berlawanan engsel; engsel dipilih di Unity pada sisi -sd)
    gu = umax - width * 0.14; gw = wmin + Hd * 0.48
    for t in (T + 0.03, -0.03):
        tube = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.035, radius2=0.035, depth=0.06,
                                     matrix=Matrix.Translation(W(gu, (t + (T if t > 0 else 0)) / 2, gw)) @ nrm.to_track_quat('Z', 'Y').to_matrix().to_4x4())["verts"]
        for f in {f for v in tube for f in v.link_faces}: f.material_index = 1
        ring = []
        for i in range(16):
            ang = 2 * math.pi * i / 16
            ring.append(W(gu, t, gw - 0.07) + (sd * math.cos(ang) + Vector((0, 0, 1)) * math.sin(ang)) * 0.06)
        rings = []
        for i in range(16):
            tan = (ring[(i + 1) % 16] - ring[i - 1]).normalized()
            nn = tan.cross(nrm).normalized()
            rings.append([bm.verts.new(ring[i] + (nn * math.cos(2 * math.pi * k / 8) + nrm * math.sin(2 * math.pi * k / 8)) * 0.012) for k in range(8)])
        for i in range(16):
            A_, B_ = rings[i], rings[(i + 1) % 16]
            for k in range(8):
                f = bm.faces.new((A_[k], B_[k], B_[(k + 1) % 8], A_[(k + 1) % 8])); f.material_index = 1; f.smooth = True
    bm.to_mesh(final); bm.free()
    old = D_.data
    D_.data = final
    final.name = "Treedome_PintuPohon"
    final.materials.clear()
    for m in (bpy.data.materials["MI_STH_Door_02"], MAT_BESI, MAT_LUBANG): final.materials.append(m)
    for pl in final.polygons:
        if pl.material_index == 2: pl.material_index = 1 if False else 2
    box_uv_mesh(final, 1.0)
    bpy.data.meshes.remove(old)
    # mesh lubang portal: bidang datar bentuk pintu, 2 cm di belakang permukaan pintu
    bm = bmesh.new()
    vs = [bm.verts.new(W(u, -0.02, w)) for u, w in outline]
    bm.faces.new(vs)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    hm = bpy.data.meshes.new("Treedome_PintuPohon_Lubang"); bm.to_mesh(hm); bm.free()
    hm.materials.append(MAT_LUBANG)
    ho = bpy.data.objects.new("Treedome_PintuPohon_Lubang", hm)
    D_.users_collection[0].objects.link(ho) if D_.users_collection else bpy.context.scene.collection.objects.link(ho)
    meshes.append(ho)
    print("REPORT pintu pohon baru lebar %.2f tinggi %.2f tebal %.2f" % (width, Hd, T))

rebuild_tree_door()

# 5. Material kaca kubah transparan (aslinya material grid)
glass = bpy.data.materials.new("Treedome_Kaca")
glass.use_nodes = True
p = glass.node_tree.nodes["Principled BSDF"]
p.inputs["Base Color"].default_value = (0.75, 0.95, 1.0, 1)
p.inputs["Roughness"].default_value = 0.03
p.inputs["Alpha"].default_value = 0.15
for attr, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
    try: setattr(glass, attr, val)
    except Exception: pass
glass.use_backface_culling = False
dome.data.materials.clear()
dome.data.materials.append(glass)

# Daun: file Sketchfab tidak menyertakan tekstur daun -> material hijau dua sisi
leaves = next(o for o in meshes if o.name == "Treedome_DaunPohon")
lm = bpy.data.materials.new("Treedome_Daun")
lm.use_nodes = True
lp = lm.node_tree.nodes["Principled BSDF"]
lp.inputs["Base Color"].default_value = (0.20, 0.50, 0.16, 1)
lp.inputs["Roughness"].default_value = 0.8
lm.use_backface_culling = False
leaves.data.materials.clear()
leaves.data.materials.append(lm)

# LOD1 (optimasi): salinan batang & daun yang disederhanakan (Decimate 25%)
for base in ("Treedome_BatangPohon", "Treedome_DaunPohon"):
    src = next(o for o in meshes if o.name == base)
    lod = src.copy()
    lod.data = src.data.copy()
    lod.name = lod.data.name = base + "_LOD1"
    bpy.context.scene.collection.objects.link(lod)
    dec = lod.modifiers.new("LOD1", 'DECIMATE')
    dec.ratio = 0.25
    meshes.append(lod)

coll = bpy.data.collections.new("Treedome")
bpy.context.scene.collection.children.link(coll)
for o in meshes:
    for c in list(o.users_collection):
        c.objects.unlink(o)
    coll.objects.link(o)

report = {o.name: [round(x, 2) for x in o.dimensions] for o in meshes}
lo, hi = bounds([dome])
print("REPORT scale=%.5f dome_bounds=%s %s" % (scale, tuple(round(x, 2) for x in lo), tuple(round(x, 2) for x in hi)))
for k, v in sorted(report.items()):
    print("REPORT", k, v)

# 6. Simpan .blend (tekstur dikemas di dalam file)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

# 7. Ekspor FBX untuk Unity (tekstur ikut di-embed)
os.makedirs(FBX_DIR, exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=os.path.join(FBX_DIR, "Treedome.fbx"), object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
    mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='COPY', embed_textures=False)
print("EXPORTED")

# 8. Render pratinjau
if RENDER:
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = 1280, 960
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.1, 0.5, 0.75, 1)
    sd = bpy.data.lights.new("Sun", 'SUN'); sd.energy = 4
    so = bpy.data.objects.new("Sun", sd); so.rotation_euler = (0.7, 0.2, 0.6); sc.collection.objects.link(so)
    cd = bpy.data.cameras.new("Cam"); cd.lens = 28
    co = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(co)
    co.location = (16, -22, 8)
    co.rotation_euler = (Vector((0, 0, 4)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = co
    sc.render.filepath = RENDER
    bpy.ops.render.render(write_still=True)
    print("RENDERED")
