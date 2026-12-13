"""
Interior rumah pohon (desain sendiri) untuk Treedome.
Ruangan bundar kayu berjari-jari 4 m, tinggi 4.2 m, pusat di origin, lantai Z=0.
Pintu keluar ada di dinding arah -Y (objek terpisah: Interior_PintuKeluar).

  blender.exe -b -P build_tree_interior.py -- <out.blend> <out_fbx_dir> [<render_dir>]
"""
import bpy
import bmesh
import math
import os
import sys
import random
from mathutils import Vector, Matrix, Euler

random.seed(11)
argv = sys.argv[sys.argv.index("--") + 1:]
BLEND_OUT, FBX_DIR = argv[0], argv[1]
RENDER_DIR = argv[2] if len(argv) > 2 else ""
TAU, D = math.tau, math.radians
R, H = 4.0, 4.2

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def mat(name, color, rough=0.7, emit=0.0, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*color, 1)
    p.inputs["Roughness"].default_value = rough
    p.inputs["Metallic"].default_value = metal
    if emit:
        p.inputs["Emission Color"].default_value = (*color, 1)
        p.inputs["Emission Strength"].default_value = emit
    return m

M = {
    "Dinding": mat("RI_DindingKayu", (0.58, 0.40, 0.25), 0.85),
    "Serat": mat("RI_SeratKayu", (0.46, 0.30, 0.18), 0.85),
    "Lantai": mat("RI_LantaiPapan", (0.70, 0.50, 0.30), 0.6),
    "LantaiGelap": mat("RI_LantaiCelah", (0.35, 0.22, 0.12), 0.8),
    "Plafon": mat("RI_Plafon", (0.50, 0.34, 0.20), 0.85),
    "Kayu": mat("RI_KayuPerabot", (0.66, 0.45, 0.26), 0.55),
    "KayuGelap": mat("RI_KayuGelap", (0.36, 0.22, 0.12), 0.6),
    "Kain": mat("RI_KainBiru", (0.22, 0.46, 0.68), 0.9),
    "KainHijau": mat("RI_KainHijau", (0.35, 0.60, 0.35), 0.9),
    "KainKuning": mat("RI_KainKuning", (0.95, 0.78, 0.32), 0.9),
    "Putih": mat("RI_Putih", (0.93, 0.92, 0.88), 0.8),
    "Karpet": mat("RI_Karpet", (0.80, 0.35, 0.25), 0.95),
    "Logam": mat("RI_Logam", (0.25, 0.27, 0.30), 0.35, metal=1.0),
    "Tembaga": mat("RI_Tembaga", (0.85, 0.50, 0.25), 0.35, metal=1.0),
    "Pot": mat("RI_Pot", (0.75, 0.40, 0.25), 0.9),
    "Daun": mat("RI_Daun", (0.28, 0.58, 0.25), 0.8),
    "BukuA": mat("RI_BukuMerah", (0.72, 0.18, 0.15)),
    "BukuB": mat("RI_BukuHijau", (0.20, 0.50, 0.30)),
    "BukuC": mat("RI_BukuBiru", (0.18, 0.30, 0.65)),
    "Pemandangan": mat("RI_JendelaLuar", (0.45, 0.85, 1.0), 0.2, emit=1.5),
    "Lampu": mat("RI_LampuHangat", (1.0, 0.82, 0.5), 0.5, emit=5.0),
    "KulitPohon": mat("RI_KulitPohon", (0.42, 0.28, 0.17), 0.85),
    "Kasur": mat("RI_Kasur", (0.90, 0.86, 0.76), 0.9),
    "Selimut": mat("RI_Selimut", (0.36, 0.55, 0.32), 0.9),
    "Bantal": mat("RI_Bantal", (0.95, 0.93, 0.87), 0.9),
}

coll = bpy.data.collections.new("RumahPohon_Interior")
scene.collection.children.link(coll)

def TRS(loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    return Matrix.Translation(Vector(loc)) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1))

class B:
    def __init__(self):
        self.bm = bmesh.new(); self.mats = []
    def _tag(self, verts, m):
        if m not in self.mats: self.mats.append(m)
        i = self.mats.index(m)
        for f in {f for v in verts for f in v.link_faces}: f.material_index = i
    def box(self, m, size, loc=(0, 0, 0), rot=(0, 0, 0)):
        self._tag(bmesh.ops.create_cube(self.bm, size=1, matrix=TRS(loc, rot, size))["verts"], m)
    def cyl(self, m, r1, r2, depth, loc=(0, 0, 0), rot=(0, 0, 0), seg=16, scale=(1, 1, 1)):
        self._tag(bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1,
                                        radius2=r2, depth=depth, matrix=TRS(loc, rot, scale))["verts"], m)
    def sphere(self, m, r, loc=(0, 0, 0), scale=(1, 1, 1), sub=2):
        self._tag(bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=r, matrix=TRS(loc, (0, 0, 0), scale))["verts"], m)
    def torus(self, m, Rr, r, loc=(0, 0, 0), rot=(0, 0, 0), seg=24, rseg=8):
        mt = TRS(loc, rot); rings = []
        for i in range(seg):
            a = TAU * i / seg
            rings.append([self.bm.verts.new(mt @ Vector(((Rr + r * math.cos(TAU * j / rseg)) * math.cos(a),
                                                          (Rr + r * math.cos(TAU * j / rseg)) * math.sin(a),
                                                          r * math.sin(TAU * j / rseg)))) for j in range(rseg)])
        for i in range(seg):
            for j in range(rseg):
                a, b = rings[i], rings[(i + 1) % seg]
                self.bm.faces.new((a[j], b[j], b[(j + 1) % rseg], a[(j + 1) % rseg]))
        self._tag([v for r_ in rings for v in r_], m)
    def tube(self, m, pts, radii, seg=12, cap=True, wobble=0.0):
        """Tabung organik mengikuti titik-titik (akar/dahan): jari-jari meruncing, sedikit bergelombang."""
        pts = [Vector(p) for p in pts]
        rings = []
        prev_n = None
        for k, p in enumerate(pts):
            tan = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
            if prev_n is None:
                ref = Vector((0, 0, 1)) if abs(tan.z) < 0.9 else Vector((1, 0, 0))
                prev_n = tan.cross(ref).normalized()
            nrm = (prev_n - tan * prev_n.dot(tan)).normalized(); prev_n = nrm
            bi = tan.cross(nrm)
            ring = []
            for j in range(seg):
                a = TAU * j / seg
                rr = radii[k] * (1.0 + wobble * math.sin(3 * a + k * 1.7) + wobble * 0.5 * math.sin(5 * a - k))
                ring.append(self.bm.verts.new(p + (nrm * math.cos(a) + bi * math.sin(a)) * rr))
            rings.append(ring)
        for k in range(len(rings) - 1):
            A_, B_ = rings[k], rings[k + 1]
            for j in range(seg):
                self.bm.faces.new((A_[j], A_[(j + 1) % seg], B_[(j + 1) % seg], B_[j]))
        if cap:
            self.bm.faces.new(list(reversed(rings[0])))
            self.bm.faces.new(rings[-1])
        self._tag([v for r_ in rings for v in r_], m)
    def lathe_blob(self, m, outline_fn, levels, seg=48):
        """Bentuk padat dari cincin-cincin: outline_fn(z, a) -> jari-jari pada sudut a (radian), levels = daftar z."""
        rings = []
        for z, cx, cy in levels:
            rings.append([self.bm.verts.new((cx + outline_fn(z, TAU * j / seg)[0], cy + outline_fn(z, TAU * j / seg)[1], z))
                          for j in range(seg)])
        for k in range(len(rings) - 1):
            A_, B_ = rings[k], rings[k + 1]
            for j in range(seg):
                self.bm.faces.new((A_[j], A_[(j + 1) % seg], B_[(j + 1) % seg], B_[j]))
        self.bm.faces.new(list(reversed(rings[0])))
        self.bm.faces.new(rings[-1])
        self._tag([v for r_ in rings for v in r_], m)
    def box_uv(self, meters_per_tile=1.0):
        """UV proyeksi kotak berskala dunia: 1 unit UV = meters_per_tile meter di semua objek,
        sehingga tiling texture konsisten antar objek (kayu dinding, lantai, perabot)."""
        uv = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                c = l.vert.co
                u, v = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[ax]
                l[uv].uv = (u / meters_per_tile, v / meters_per_tile)
    def obj(self, name, smooth=False, subsurf=0, bevel=True):
        self.bm.normal_update(); self.box_uv()
        me = bpy.data.meshes.new(name); self.bm.to_mesh(me); self.bm.free()
        for m in self.mats: me.materials.append(m)
        # Tepi tumpul (bevel) + normal halus/dikeraskan: perabot tidak terlihat seperti kotak primitif tajam
        for p in me.polygons: p.use_smooth = True
        o = bpy.data.objects.new(name, me); coll.objects.link(o)
        if subsurf:
            # loop penyangga (bevel) lalu subdivision: tepi empuk membulat tapi ukuran tetap
            bv = o.modifiers.new("Bevel", 'BEVEL'); bv.width = 0.045; bv.segments = 2; bv.limit_method = 'NONE'
            ss = o.modifiers.new("Subsurf", 'SUBSURF'); ss.levels = ss.render_levels = subsurf
        if bevel and not subsurf and name not in ("Interior_Dinding",):
            bv = o.modifiers.new("Bevel", 'BEVEL')
            bv.width = 0.012 if name != "Interior_Lantai" else 0.006
            bv.segments = 2
            bv.limit_method = 'ANGLE'
            bv.angle_limit = math.radians(35)
            bv.harden_normals = True
            bv.miter_outer = 'MITER_ARC'
        if not subsurf:
            sm = o.modifiers.new("SmoothByAngle", 'WEIGHTED_NORMAL')
            sm.keep_sharp = True
        return o

def polar(r, a, z=0.0):
    return (r * math.cos(D(a)), r * math.sin(D(a)), z)

def wall_r(z):
    """Jari-jari dinding pada ketinggian z (dinding sedikit miring ke dalam)."""
    return R - (R * 0.1) * z / H

def wall_rot(a):
    """Rotasi supaya sumbu Z lokal menghadap ke dalam ruangan dari dinding di sudut a."""
    return (math.pi / 2, 0, D(a) - math.pi / 2)

# ---------------------------------------------------------------- dinding, lantai, plafon
SEG = 40
b = B()
bot = [b.bm.verts.new(polar(R, 360 * i / SEG, 0)) for i in range(SEG)]
top = [b.bm.verts.new(polar(R * 0.9, 360 * i / SEG, H)) for i in range(SEG)]
for i in range(SEG):
    k = (i + 1) % SEG
    b.bm.faces.new((bot[k], bot[i], top[i], top[k]))      # normal menghadap ke dalam
b._tag(bot + top, M["Dinding"])
for z in (0.12, 1.1, 3.3):                                 # cincin kayu di dinding
    b.torus(M["Serat"], wall_r(z) - 0.02, 0.05, loc=(0, 0, z), seg=SEG, rseg=6)
b.obj("Interior_Dinding")

b = B()
b.cyl(M["LantaiGelap"], R + 0.05, R + 0.05, 0.1, loc=(0, 0, -0.05), seg=SEG)
for k in range(-9, 10):                                    # papan lantai
    x = k * 0.42
    half = math.sqrt(max(R * R - x * x, 0)) - 0.03
    if half > 0.2:
        b.box(M["Lantai"], (0.39, 2 * half, 0.04), loc=(x, 0, 0.02))
b.obj("Interior_Lantai")

b = B()
b.cyl(M["Plafon"], R * 0.9 + 0.05, R * 0.9 + 0.05, 0.12, loc=(0, 0, H + 0.06), seg=SEG)
for k in range(8):                                         # balok plafon
    b.box(M["KayuGelap"], (R * 1.75, 0.16, 0.18), loc=(0, 0, H - 0.1), rot=(0, 0, D(k * 22.5)))
b.cyl(M["KayuGelap"], 0.35, 0.35, 0.25, loc=(0, 0, H - 0.15), seg=16)
b.obj("Interior_Plafon")

# ---------------------------------------------------------------- pintu keluar (dinding -Y)
DA = -90
dp = Vector(polar(wall_r(1.0) - 0.08, DA, 0))
b = B()
b.box(M["Kayu"], (1.2, 0.08, 1.4), loc=(0, 0, 0.72))
b.cyl(M["Kayu"], 0.6, 0.6, 0.08, loc=(0, 0, 1.42), rot=(math.pi / 2, 0, 0), seg=24)
for k in range(5):
    b.box(M["KayuGelap"], (0.03, 0.1, 1.9), loc=(-0.48 + k * 0.24, 0, 0.98))
b.sphere(M["Tembaga"], 0.06, loc=(0.4, 0.08, 0.95))
door = b.obj("Interior_PintuKeluar")
door.location = dp
door.rotation_euler = (0, 0, D(DA + 90))
b = B()
b.torus(M["KayuGelap"], 0.66, 0.09, loc=(0, 0, 1.42), rot=(math.pi / 2, 0, 0), seg=24, rseg=6)
for sx in (-0.66, 0.66):
    b.box(M["KayuGelap"], (0.18, 0.18, 1.42), loc=(sx, 0, 0.71))
frame = b.obj("Interior_BingkaiPintu")
frame.location = dp
frame.rotation_euler = (0, 0, D(DA + 90))

# jendela bundar: satu jendela (TreeWindow.fbx, build_tree_window.py) dipasang di Unity, terlihat dari dalam & luar


# ---------------------------------------------------------------- tempat tidur akar pohon (dinding +Y)
# Ranjang "tumbuh" dari pohon: alas dari kayu batang yang mengembang seperti pangkal pohon, bibir kayu
# membulat, sandaran kepala dari akar-akar yang naik dan melengkung, akar kecil menjalar ke lantai & dinding.
random.seed(7)
BL, BW = 2.3, 1.55                  # panjang (X) & lebar (Y) kasur
bc = Vector((0.0, R - 0.25 - BW / 2 - 0.25, 0.0))
TOP = 0.42                          # tinggi bibir alas
def rrect(hx, hy, a, p=4.0):
    """titik superelips (persegi membulat) pada sudut a."""
    c, s_ = math.cos(a), math.sin(a)
    return (hx * math.copysign(abs(c) ** (2 / p), c), hy * math.copysign(abs(s_) ** (2 / p), s_))

b = B()
def base_outline(z, a):
    flare = 1.0 + 0.22 * max(0.0, 1.0 - z / 0.25) ** 2          # pangkal mengembang seperti akar pohon
    bump = 1.0 + 0.035 * math.sin(7 * a + 1.3) + 0.02 * math.sin(13 * a)
    x, y = rrect(BL / 2 + 0.16, BW / 2 + 0.16, a)
    return (x * flare * bump, y * flare * bump)
b.lathe_blob(M["KulitPohon"], base_outline,
             [(0.0, bc.x, bc.y), (0.05, bc.x, bc.y), (0.14, bc.x, bc.y), (0.26, bc.x, bc.y), (0.36, bc.x, bc.y), (TOP - 0.02, bc.x, bc.y)])
# bibir kayu membulat di sekeliling kasur
rim = []
for k in range(64):
    x, y = rrect(BL / 2 + 0.1, BW / 2 + 0.1, TAU * k / 64)
    rim.append(bc + Vector((x, y, TOP + 0.02 + 0.015 * math.sin(k * 0.9))))
rim.append(rim[0]); rim.append(rim[1])
b.tube(M["KulitPohon"], rim, [0.085] * len(rim), seg=10, cap=False, wobble=0.06)

# sandaran kepala: akar-akar naik dari lantai di ujung kepala (-X), melengkung, bertemu dinding
hx = bc.x - BL / 2 - 0.12
for k, (yo, top, lean, r0) in enumerate(((-0.78, 1.25, 0.10, 0.13), (-0.42, 1.55, 0.0, 0.10), (-0.05, 1.70, -0.05, 0.12),
                                         (0.32, 1.55, 0.0, 0.10), (0.72, 1.30, 0.08, 0.13))):
    y0 = bc.y + yo
    pts, rad = [], []
    n = 12
    for i in range(n + 1):
        t = i / n
        z = top * t
        x = hx - 0.18 * (1 - t) ** 2 + 0.04 * math.sin(t * 5 + k)
        y = y0 + lean * t + 0.05 * math.sin(t * 4 + k * 2)
        if t > 0.75:                                   # ujung melengkung ke dinding belakang
            y += (t - 0.75) * 1.6 * (0.6 if yo < 0 else 1.0)
        pts.append((x, y, z))
        rad.append(r0 * (1.0 - 0.7 * t) + 0.02)
    b.tube(M["KulitPohon"], pts, rad, seg=10, wobble=0.08)
# lengkung atas yang menyatukan akar-akar sandaran (seperti dahan melintang)
arc = []
for i in range(17):
    t = i / 16
    y = bc.y - 0.9 + 1.8 * t
    z = 1.05 + 0.5 * math.sin(math.pi * t)
    arc.append((hx - 0.02 + 0.03 * math.sin(t * 9), y, z))
b.tube(M["KulitPohon"], arc, [0.06 + 0.03 * math.sin(math.pi * i / 16) for i in range(17)], seg=10, wobble=0.07)
# akar kecil menjalar dari alas ke lantai & dinding
for ang, ln in ((200, 0.9), (160, 0.8), (35, 0.7), (-20, 0.6), (95, 0.55), (120, 0.7)):
    a0 = math.radians(ang)
    x, y = rrect(BL / 2 + 0.25, BW / 2 + 0.25, a0)
    p0 = bc + Vector((x, y, 0.12))
    dirv = Vector((math.cos(a0), math.sin(a0), 0))
    pts = [p0 + dirv * ln * t + Vector((0, 0, -0.12 * t + 0.03 * math.sin(t * 6))) +
           dirv.cross(Vector((0, 0, 1))) * 0.12 * math.sin(t * 3.5) for t in [i / 8 for i in range(9)]]
    b.tube(M["KulitPohon"], pts, [0.09 * (1 - 0.8 * i / 8) + 0.01 for i in range(9)], seg=8, wobble=0.1)
# rumpun daun tumbuh di lengkung sandaran & ujung akar (pohonnya "hidup")
for i in range(7):
    t = 0.08 + 0.84 * i / 6
    p = Vector((hx + 0.02, bc.y - 0.9 + 1.8 * t, 1.05 + 0.5 * math.sin(math.pi * t) + 0.08))
    for kk in range(4):
        b.sphere(M["Daun"], random.uniform(0.07, 0.12),
                 loc=p + Vector((random.uniform(-0.1, 0.1), random.uniform(-0.12, 0.12), random.uniform(-0.02, 0.1))),
                 scale=(random.uniform(0.8, 1.2), random.uniform(0.8, 1.2), 0.75), sub=1)
b.obj("Interior_TempatTidur")

# kasur, selimut, bantal: bentuk empuk (subdivision)
b = B()
b.box(M["Kasur"], (BL - 0.06, BW - 0.06, 0.26), loc=bc + Vector((0, 0, TOP + 0.08)))
# selimut: menutupi 2/3 bawah kasur, menjuntai di sisi
b.box(M["Selimut"], (BL * 0.64, BW + 0.04, 0.06), loc=bc + Vector((BL * 0.17, 0, TOP + 0.235)))
b.box(M["Selimut"], (BL * 0.64, 0.05, 0.22), loc=bc + Vector((BL * 0.17, -(BW / 2 + 0.01), TOP + 0.13)))
b.cyl(M["Selimut"], 0.075, 0.075, BW + 0.02, loc=bc + Vector((BL * 0.17 - BL * 0.32, 0, TOP + 0.25)), rot=(math.pi / 2, 0, 0), seg=12)
b.obj("Interior_Kasur", subsurf=1)

b = B()
for yo, tilt in ((-0.33, 7), (0.35, -5)):
    b.box(M["Bantal"], (0.42, 0.62, 0.17), loc=bc + Vector((-BL / 2 + 0.3, yo, TOP + 0.33)), rot=(D(tilt), D(-12), D(tilt * 0.6)))
b.obj("Interior_Bantal", subsurf=2)

b = B()
b.cyl(M["Logam"], 0.015, 0.015, 0.9, loc=(0, 0, H - 0.6), seg=6)
b.cyl(M["Tembaga"], 0.1, 0.45, 0.3, loc=(0, 0, H - 1.15), seg=20)
b.sphere(M["Lampu"], 0.15, loc=(0, 0, H - 1.25))
for a in (45, 135, 225, 315):                                                          # lampu dinding
    p = Vector(polar(wall_r(2.7) - 0.3, a, 2.7))
    b.box(M["KayuGelap"], (0.12, 0.2, 0.25), loc=Vector(polar(wall_r(2.7) - 0.08, a, 2.7)), rot=(0, 0, D(a)))
    b.sphere(M["Lampu"], 0.1, loc=p)
b.obj("Interior_Lampu")

# ---------------------------------------------------------------- simpan & ekspor
bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
os.makedirs(FBX_DIR, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(FBX_DIR, "TreeInterior.fbx"), object_types={'MESH'},
                         apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', add_leaf_bones=False)
print("EXPORTED")

if RENDER_DIR:
    os.makedirs(RENDER_DIR, exist_ok=True)
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: scene.render.engine = eng; break
        except Exception: pass
    scene.render.resolution_x, scene.render.resolution_y = 1280, 960
    scene.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.05, 0.05, 0.06, 1)
    for nme, loc, e in (("L1", (0, 0, H - 1.4), 300), ("L2", (0.5, 2.0, 2.2), 120), ("L3", (-1.5, -1.5, 2.5), 120)):
        ld = bpy.data.lights.new(nme, 'POINT'); ld.energy = e; ld.color = (1, 0.86, 0.65); ld.shadow_soft_size = 0.3
        lo = bpy.data.objects.new(nme, ld); lo.location = loc; scene.collection.objects.link(lo)
    for nme, loc, tgt in (("Cam_Masuk", (0.3, -3.3, 1.6), (0, 1.5, 1.0)), ("Cam_Kasur", (1.6, 0.6, 1.5), (-0.8, 2.8, 0.6))):
        cd = bpy.data.cameras.new(nme); cd.lens = 14
        co = bpy.data.objects.new(nme, cd); co.location = loc
        co.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(co)
        scene.camera = co
        scene.render.filepath = os.path.join(RENDER_DIR, nme + ".png")
        bpy.ops.render.render(write_still=True)
    print("RENDERED")
