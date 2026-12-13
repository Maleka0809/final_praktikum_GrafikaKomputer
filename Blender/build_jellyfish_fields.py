"""
Final Project Grafika Komputer - Bikini Bottom
Aset Jellyfish Fields (versi referensi Ethan Clark "Jellyfish Fields - Houdini"
+ gaya karang/rumput dari project tim final_praktikum_GrafikaKomputer).

Jalankan (tanpa GUI):
  blender.exe -b -P build_jellyfish_fields.py -- <sign.glb> <folder_export_fbx> <file_blend_output> <preview.png> <jellyfish.glb>

Isi:
  JF_Sign          papan "Jellyfish Fields" (model Sketchfab CC-BY, dirapikan: berdiri tegak, menghadap -Y, tinggi 3 m)
  JF_Jellyfish     ubur-ubur (model Sketchfab CC-BY "Jellyfish - Spongebob bfbbr" oleh romyblox, pose di-bake)
  JF_CoralArch     lengkungan karang ungu berpori (tinggi)
  JF_CoralRing     cincin karang ungu setengah terkubur
  JF_CoralRock     batu karang ungu bengkok
  JF_CoralBoulder  bongkah karang kecil (tempat anemon)
  JF_CoralBranch   karang bercabang halus (gaya CORAL_SPONGEBOB tim)
  JF_Anemone       anemon putih berbintik merah dengan mahkota
  JF_Urchin        bulu babi hitam kecil
  JF_GrassClump    rumpun rumput tinggi tertiup arus (gaya grass4 tim)
  JF_Flower        bunga putih kecil
  JF_TerraceHill   bukit bertingkat: atas rumput, sisi tebing tanah bergaris
Skala: 1 unit = 1 meter (skala manusia). Unity memperbesar 8x seperti aset lain.
"""
import bpy
import bmesh
import math
import os
import sys
import random
from mathutils import Vector, Matrix, noise

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
SIGN_GLB = argv[0]
OUT_DIR = argv[1] if len(argv) > 1 else os.path.join(HERE, "Export", "JellyfishFields")
BLEND_OUT = argv[2] if len(argv) > 2 else os.path.join(HERE, "JellyfishFields_Referensi.blend")
PREVIEW = argv[3] if len(argv) > 3 else None
os.makedirs(OUT_DIR, exist_ok=True)

random.seed(2026)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'

# nama material = nama material URP di Unity (di-remap otomatis saat import)
MATS = {
    "M_JF_Sign":         (1.0, 1.0, 1.0, 1.0),
    "M_JF_Coral":        (0.55, 0.34, 0.86, 1.0),
    "M_JF_CoralPink":    (0.98, 0.45, 0.85, 1.0),
    "M_JF_AnemoneBody":  (0.95, 0.93, 0.92, 1.0),
    "M_JF_AnemoneSpot":  (0.80, 0.08, 0.12, 1.0),
    "M_JF_AnemoneCrown": (0.72, 0.55, 0.95, 1.0),
    "M_JF_Urchin":       (0.05, 0.04, 0.06, 1.0),
    "M_JF_GrassBlade":   (0.30, 0.78, 0.18, 1.0),
    "M_JF_FlowerWhite":  (0.97, 0.97, 0.95, 1.0),
    "M_JF_FlowerCenter": (1.00, 0.78, 0.15, 1.0),
    "M_JF_TerraceGrass": (0.36, 0.80, 0.22, 1.0),
    "M_JF_Cliff":        (0.45, 0.30, 0.20, 1.0),
}
for n, c in MATS.items():
    m = bpy.data.materials.new(n)
    m.diffuse_color = c
    try:
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = c
    except Exception:
        pass

COLLS = {}


def begin(name):
    coll = bpy.data.collections.new(name)
    scene.collection.children.link(coll)
    COLLS[name] = coll
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection.children[name]
    return coll


def select_only(objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


def apply_all(o):
    select_only([o])
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def apply_mods(o):
    select_only([o])
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def set_mat(o, name):
    o.data.materials.clear()
    o.data.materials.append(bpy.data.materials[name])
    return o


def join(objs, name):
    select_only(objs)
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    o.data.name = name + "_Mesh"
    return o


def smooth(o, on=True):
    for p in o.data.polygons:
        p.use_smooth = on


def link_new(name, mesh):
    o = bpy.data.objects.new(name, mesh)
    bpy.context.view_layer.active_layer_collection.collection.objects.link(o)
    return o


def displace_normal(o, amount, freq, seed=0.0):
    off = Vector((seed, seed * 1.37, seed * 2.11))
    for v in o.data.vertices:
        v.co += v.normal * noise.noise(v.co * freq + off) * amount
    o.data.update()


def decimate_to(o, faces):
    n = len(o.data.polygons)
    if n > faces:
        m = o.modifiers.new("Dec", 'DECIMATE')
        m.ratio = faces / n
        apply_mods(o)


def smart_uv(o):
    select_only([o])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')


# ---------------------------------------------------------------------------
# Metaball: cara membuat bentuk karang organik (bola-bola yang menyatu).
# Elemen negatif membuat lubang/pori seperti batu karang di referensi.
# ---------------------------------------------------------------------------
def metaball_mesh(name, balls, resolution, threshold=0.6):
    """balls: list (pos, radius, negative). Dikonversi ke mesh."""
    mb = bpy.data.metaballs.new(name + "_MB")
    mb.resolution = resolution
    mb.render_resolution = resolution
    mb.threshold = threshold
    for pos, rad, neg in balls:
        e = mb.elements.new(type='BALL')
        e.co = Vector(pos)
        e.radius = rad
        e.stiffness = 2.0
        e.use_negative = neg
    o = link_new(name, mb)
    select_only([o])
    bpy.context.view_layer.update()
    bpy.ops.object.convert(target='MESH')
    o = bpy.context.view_layer.objects.active
    o.name = name
    o.data.name = name + "_Mesh"
    # metaball "Elemen induk" tersisa diabaikan; buang sisa data metaball
    for d in list(bpy.data.metaballs):
        if d.users == 0:
            bpy.data.metaballs.remove(d)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bm.to_mesh(o.data)
    bm.free()
    return o


def sample_path(points, step):
    out = []
    for a, b in zip(points[:-1], points[1:]):
        a, b = Vector(a), Vector(b)
        n = max(1, int((b - a).length / step))
        for i in range(n):
            out.append(a.lerp(b, i / n))
    out.append(Vector(points[-1]))
    return out


def catmull(points, per_seg=10):
    """Kurva halus Catmull-Rom melalui titik-titik."""
    P = [Vector(p) for p in points]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(per_seg):
            t = k / per_seg
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(P[-2])
    return out


def porous_tube(curve, radius_fn, pits, pit_r, seed, lump=0.25):
    """Bola-bola sepanjang kurva (tabung organik) + bola negatif di permukaan (pori)."""
    rnd = random.Random(seed)
    balls = []
    n = len(curve)
    for i, p in enumerate(curve):
        t = i / max(1, n - 1)
        r = radius_fn(t) * (1.0 + lump * noise.noise(p * 0.9 + Vector((seed, 0, 0))))
        balls.append((p, r, False))
    for _ in range(pits):
        i = rnd.randrange(n)
        t = i / max(1, n - 1)
        p = curve[i]
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized()
        r = radius_fn(t)
        balls.append((p + d * r * rnd.uniform(0.85, 1.0), rnd.uniform(*pit_r) * r, True))
    return balls


# ===========================================================================
# 1. PAPAN JELLYFISH FIELDS (model Sketchfab yang dikirim)
# ===========================================================================
begin("JF_Sign")
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=SIGN_GLB)
new = [o for o in bpy.data.objects if o not in before]
meshes = [o for o in new if o.type == 'MESH']
for o in meshes:
    mw = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = mw
for o in new:
    if o.type != 'MESH':
        bpy.data.objects.remove(o)
for o in meshes:
    for c in list(o.users_collection):
        c.objects.unlink(o)
    COLLS["JF_Sign"].objects.link(o)
sign = join(meshes, "JF_Sign") if len(meshes) > 1 else meshes[0]
sign.name = "JF_Sign"
sign.data.name = "JF_Sign_Mesh"
apply_all(sign)


def bbox(o):
    xs = [v.co for v in o.data.vertices]
    mn = Vector((min(v.x for v in xs), min(v.y for v in xs), min(v.z for v in xs)))
    mx = Vector((max(v.x for v in xs), max(v.y for v in xs), max(v.z for v in xs)))
    return mn, mx


# a) sumbu terpanjang -> Z (tiang tegak)
mn, mx = bbox(sign)
d = mx - mn
if d.y >= d.x and d.y >= d.z:
    sign.data.transform(Matrix.Rotation(math.radians(90), 4, 'X'))
elif d.x >= d.y and d.x >= d.z:
    sign.data.transform(Matrix.Rotation(math.radians(-90), 4, 'Y'))


# b) papan (bagian lebar) harus di atas, tiang di bawah
def spread(o, lo, hi):
    mn, mx = bbox(o)
    h = mx.z - mn.z
    vs = [v.co for v in o.data.vertices if mn.z + lo * h <= v.co.z <= mn.z + hi * h]
    if not vs:
        return 0.0
    return max(max(v.x for v in vs) - min(v.x for v in vs), max(v.y for v in vs) - min(v.y for v in vs))


if spread(sign, 0.0, 0.25) > spread(sign, 0.75, 1.0):
    sign.data.transform(Matrix.Rotation(math.radians(180), 4, 'X'))

# c) arah tulisan: rata-rata normal face yang UV-nya ada di area tulisan texture -> diputar menghadap -Y
uvl = sign.data.uv_layers.active
acc = Vector((0, 0, 0))
for p in sign.data.polygons:
    uv = Vector((0, 0))
    for li in p.loop_indices:
        uv += uvl.data[li].uv
    uv /= len(p.loop_indices)
    if 0.30 < uv.x < 1.0 and 0.28 < uv.y < 0.72:
        acc += p.normal * p.area
acc.z = 0
if acc.length > 1e-6:
    ang = math.atan2(acc.y, acc.x)          # arah sekarang
    target = -math.pi / 2                   # -Y
    sign.data.transform(Matrix.Rotation(target - ang, 4, 'Z'))
print("SIGN facing vector", tuple(round(v, 3) for v in acc))

# d) tinggi 3 m, pivot di dasar tiang
mn, mx = bbox(sign)
s = 3.0 / (mx.z - mn.z)
sign.data.transform(Matrix.Scale(s, 4))
mn, mx = bbox(sign)
low = [v.co for v in sign.data.vertices if v.co.z < mn.z + 0.08 * (mx.z - mn.z)]
cx = sum(v.x for v in low) / len(low)
cy = sum(v.y for v in low) / len(low)
sign.data.transform(Matrix.Translation((-cx, -cy, -mn.z)))
orig = sign.data.materials[0] if sign.data.materials else None
if orig:
    bpy.data.materials.remove(bpy.data.materials["M_JF_Sign"])
    orig.name = "M_JF_Sign"
else:
    sign.data.materials.append(bpy.data.materials["M_JF_Sign"])
mn, mx = bbox(sign)
print("SIGN bounds", tuple(round(v, 2) for v in mn), tuple(round(v, 2) for v in mx))

# ===========================================================================
# 1b. UBUR-UBUR (model Sketchfab CC-BY "Jellyfish - Spongebob bfbbr", romyblox)
#     Mesh ber-armature tanpa animasi -> pose di-bake jadi mesh statis; gerak melayang
#     dilakukan script JellyfishFloat di Unity. Tinggi 1.3 m, pivot di tengah.
# ===========================================================================
JELLY_GLB = argv[4] if len(argv) > 4 else None
if JELLY_GLB:
    begin("JF_Jellyfish")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=JELLY_GLB)
    new = [o for o in bpy.data.objects if o not in before]
    body = max((o for o in new if o.type == 'MESH' and o.data.materials), key=lambda o: len(o.data.polygons))
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(body.evaluated_get(dg))     # pose armature ikut ter-bake
    me.transform(body.matrix_world)
    for o in new:
        bpy.data.objects.remove(o)
    jelly = link_new("JF_Jellyfish", me)
    me.name = "JF_Jellyfish_Mesh"
    mn, mx = bbox(jelly)
    d = mx - mn
    if d.y > d.z and d.y >= d.x:
        me.transform(Matrix.Rotation(math.radians(90), 4, 'X'))
    if spread(jelly, 0.0, 0.3) > spread(jelly, 0.7, 1.0):            # kubah (lebar) harus di atas
        me.transform(Matrix.Rotation(math.radians(180), 4, 'X'))
    mn, mx = bbox(jelly)
    me.transform(Matrix.Scale(1.3 / (mx.z - mn.z), 4))
    mn, mx = bbox(jelly)
    me.transform(Matrix.Translation(-(mn + mx) / 2))
    jelly.data.materials[0].name = "M_JF_Jellyfish"
    smooth(jelly)

# ===========================================================================
# 2. KARANG UNGU BERPORI (referensi Ethan Clark)
# ===========================================================================
begin("JF_CoralArch")      # lengkungan tinggi, kaki tebal
curve = catmull([(0, 0, -0.8), (0.2, 0.1, 2.0), (0.6, 0, 4.4), (1.8, -0.2, 5.6), (3.2, 0, 4.9), (3.9, 0.2, 2.6), (4.1, 0, -0.6)], 12)
rf = lambda t: 1.05 - 0.45 * math.sin(math.pi * t) + 0.25 * max(0.0, 0.3 - t) * 3
o = metaball_mesh("JF_CoralArch", porous_tube(curve, rf, 140, (0.25, 0.55), 11), 0.11)
decimate_to(o, 14000)
displace_normal(o, 0.06, 2.2, 3.0)
smooth(o); set_mat(o, "M_JF_Coral"); smart_uv(o)

begin("JF_CoralRing")      # cincin besar, sisi bawah terkubur
curve = [Vector((3.0 * math.cos(a), 0.25 * math.sin(2 * a), 2.0 + 2.6 * math.sin(a))) for a in [i / 80 * 2 * math.pi for i in range(81)]]
rf = lambda t: 1.25 + 0.35 * math.sin(t * 2 * math.pi * 3 + 1.0)
o = metaball_mesh("JF_CoralRing", porous_tube(curve, rf, 170, (0.25, 0.55), 23, lump=0.3), 0.13)
decimate_to(o, 14000)
displace_normal(o, 0.07, 2.0, 5.0)
smooth(o); set_mat(o, "M_JF_Coral"); smart_uv(o)

begin("JF_CoralRock")      # batu bengkok di tengah referensi
curve = catmull([(0, 0, -0.6), (0.25, 0, 1.4), (0.9, 0.1, 2.6), (2.1, -0.1, 2.5), (3.2, 0, 1.2), (3.6, 0.1, -0.4)], 10)
rf = lambda t: 1.0 + 0.35 * math.sin(t * math.pi * 2.3)
o = metaball_mesh("JF_CoralRock", porous_tube(curve, rf, 110, (0.25, 0.6), 37, lump=0.35), 0.12)
decimate_to(o, 10000)
displace_normal(o, 0.06, 2.4, 7.0)
smooth(o); set_mat(o, "M_JF_Coral"); smart_uv(o)

begin("JF_CoralBoulder")   # bongkah kecil (alas anemon)
rnd = random.Random(5)
balls = [(Vector((rnd.uniform(-0.9, 0.9), rnd.uniform(-0.7, 0.7), rnd.uniform(0.0, 0.7))), rnd.uniform(0.7, 1.0), False) for _ in range(9)]
for _ in range(45):
    d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0.0, 1))).normalized()
    balls.append((d * rnd.uniform(1.15, 1.35) + Vector((0, 0, 0.3)), rnd.uniform(0.2, 0.4), True))
o = metaball_mesh("JF_CoralBoulder", balls, 0.09)
o.data.transform(Matrix.Scale(1.0, 4))
decimate_to(o, 6000)
displace_normal(o, 0.05, 2.6, 9.0)
smooth(o); set_mat(o, "M_JF_Coral"); smart_uv(o)

# ===========================================================================
# 3. KARANG BERCABANG HALUS (gaya CORAL_SPONGEBOB milik tim)
# ===========================================================================
begin("JF_CoralBranch")
rnd = random.Random(77)
balls = []


def branch(p, direction, length, r, depth):
    end = p + direction.normalized() * length
    for q in sample_path([p, end], r * 0.45):
        balls.append((q, r, False))
    balls.append((end, r * 1.35, False))        # ujung membulat
    if depth == 0:
        return
    for k in range(rnd.choice([2, 2, 3])):
        side = rnd.uniform(-1.0, 1.0)
        nd = Vector((direction.x + side * 0.9, direction.y + rnd.uniform(-0.15, 0.15), direction.z + 0.35)).normalized()
        branch(end, nd, length * rnd.uniform(0.6, 0.8), r * 0.82, depth - 1)


balls.append((Vector((0, 0, 0.05)), 0.55, False))
for k in range(4):
    a = -0.9 + k * 0.6 + rnd.uniform(-0.15, 0.15)
    branch(Vector((0, 0, 0.1)), Vector((math.sin(a), rnd.uniform(-0.2, 0.2), math.cos(a) * 1.2)), 0.8, 0.22, 2)
o = metaball_mesh("JF_CoralBranch", balls, 0.05, threshold=0.5)
decimate_to(o, 9000)
smooth(o); set_mat(o, "M_JF_CoralPink"); smart_uv(o)

# ===========================================================================
# 4. ANEMON (badan putih berbintik merah + mahkota), BULU BABI
# ===========================================================================
begin("JF_Anemone")
body = metaball_mesh("AnemBody", [(Vector((0, 0, z)), 0.26 + 0.05 * math.sin(z * 4), False) for z in [i * 0.08 for i in range(10)]], 0.035)
set_mat(body, "M_JF_AnemoneBody")
crown_balls = [(Vector((0, 0, 0.86)), 0.2, False)]
for k in range(5):
    a = k / 5 * 2 * math.pi
    for t in (0.12, 0.24, 0.36, 0.46):
        crown_balls.append((Vector((math.cos(a) * t, math.sin(a) * t, 0.9 + 0.25 * t)), 0.14 - 0.06 * t, False))
crown = metaball_mesh("AnemCrown", crown_balls, 0.03)
set_mat(crown, "M_JF_AnemoneCrown")
spots = []
rnd = random.Random(3)
for k in range(9):
    a = rnd.uniform(0, 2 * math.pi)
    z = rnd.uniform(0.12, 0.65)
    r = 0.27 + 0.05 * math.sin(z * 4)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=rnd.uniform(0.06, 0.09))
    sp = bpy.context.active_object
    nrm = Vector((math.cos(a), math.sin(a), 0))
    sp.data.transform(Matrix.Translation(nrm * r + Vector((0, 0, z))) @ nrm.to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Diagonal((1, 1, 0.4, 1)))
    set_mat(sp, "M_JF_AnemoneSpot")
    spots.append(sp)
o = join([body, crown] + spots, "JF_Anemone")
smooth(o); smart_uv(o)

begin("JF_Urchin")
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.16, location=(0, 0, 0.12))
core = bpy.context.active_object
parts = [core]
for v in list(core.data.vertices):
    n = v.co.normalized()
    if n.z < -0.6:
        continue
    bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=0.025, radius2=0.0, depth=0.22,
                                    location=Vector((0, 0, 0.12)) + n * 0.24,
                                    rotation=n.to_track_quat('Z', 'Y').to_euler())
    parts.append(bpy.context.active_object)
o = join(parts, "JF_Urchin")
set_mat(o, "M_JF_Urchin")

# ===========================================================================
# 5. RUMPUT TINGGI TERTIUP ARUS (gaya grass4 milik tim: helai runcing melengkung)
# ===========================================================================
begin("JF_GrassClump")
bm = bmesh.new()
uv_layer = bm.loops.layers.uv.new("UVMap")
rnd = random.Random(9)
MAX_H = 0.0
for b in range(26):
    ang = rnd.uniform(0, 2 * math.pi)
    rad = rnd.uniform(0.0, 0.35)
    base = Vector((math.cos(ang) * rad, math.sin(ang) * rad, -0.05))
    h = rnd.uniform(0.7, 1.6)
    w = rnd.uniform(0.07, 0.12)
    yaw = rnd.uniform(0, 2 * math.pi)
    lean = Vector((1.0, 0.25, 0)).normalized() * rnd.uniform(0.35, 0.75) + Vector((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2), 0))
    side = Vector((math.cos(yaw), math.sin(yaw), 0))
    segs = 6
    rows = []
    for i in range(segs + 1):
        t = i / segs
        c = base + Vector((0, 0, h * t)) + lean * h * t * t
        c.z -= h * 0.25 * t * t * lean.length      # ujung merunduk
        hw = w * (1.0 - t) ** 0.8 * (1.0 if t < 1 else 0.0) + 0.002
        fold = Vector((0, 0, 0)) if t == 1 else Vector((-side.y, side.x, 0)) * hw * 0.35
        rows.append([bm.verts.new(c - side * hw), bm.verts.new(c + fold), bm.verts.new(c + side * hw)])
        MAX_H = max(MAX_H, c.z)
    for i in range(segs):
        for j in range(2):
            f = bm.faces.new((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]))
            for loop in f.loops:
                vi = [rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]].index(loop.vert)
                u = (j + (1 if vi in (1, 2) else 0)) / 2
                v = (i + (1 if vi in (2, 3) else 0)) / segs
                loop[uv_layer].uv = (u, v)
me = bpy.data.meshes.new("JF_GrassClump_Mesh")
bm.to_mesh(me)
bm.free()
o = link_new("JF_GrassClump", me)
set_mat(o, "M_JF_GrassBlade")
smooth(o)
print("GRASS max height", round(MAX_H, 3))

begin("JF_Flower")
parts = []
for k in range(5):
    a = k / 5 * 2 * math.pi
    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=5, radius=0.06,
                                         location=(math.cos(a) * 0.07, math.sin(a) * 0.07, 0.05))
    pt = bpy.context.active_object
    pt.scale = (1.4, 0.75, 0.25)
    pt.rotation_euler = (0, 0, a)
    apply_all(pt)
    set_mat(pt, "M_JF_FlowerWhite")
    parts.append(pt)
bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=0.035, location=(0, 0, 0.065))
c = bpy.context.active_object
set_mat(c, "M_JF_FlowerCenter")
parts.append(c)
o = join(parts, "JF_Flower")
smooth(o)

# ===========================================================================
# 6. BUKIT BERTINGKAT (atas rumput, sisi tebing bergaris vertikal)
# ===========================================================================
begin("JF_TerraceHill")
bm = bmesh.new()
uvl = bm.loops.layers.uv.new("UVMap")
N = 96


def tier(cx, cy, a, b, z0, z1, seed):
    def rad(th):
        return 1.0 + 0.13 * noise.noise(Vector((math.cos(th) * 1.3 + seed, math.sin(th) * 1.3, seed)))

    rows = 7
    ring = []
    for r in range(rows + 1):
        t = r / rows
        z = z0 + (z1 - z0) * t
        row = []
        for i in range(N):
            th = i / N * 2 * math.pi
            k = rad(th)
            stria = 0.18 * noise.noise(Vector((th * 9.0 + seed, z * 0.25, seed * 2)))       # garis vertikal tebing
            bulge = 0.12 * math.sin(t * math.pi)
            x = cx + math.cos(th) * (a * k + stria + bulge)
            y = cy + math.sin(th) * (b * k + stria + bulge)
            row.append(bm.verts.new((x, y, z)))
        ring.append(row)
    perim = sum((ring[0][i].co - ring[0][(i + 1) % N].co).length for i in range(N))
    for r in range(rows):
        for i in range(N):
            j = (i + 1) % N
            f = bm.faces.new((ring[r][i], ring[r][j], ring[r + 1][j], ring[r + 1][i]))
            f.material_index = 1
            for loop in f.loops:
                vv = loop.vert
                col = i if vv in (ring[r][i], ring[r + 1][i]) else i + 1
                loop[uvl].uv = (col / N * perim / 5.0, (vv.co.z - z0) / 5.0)
    # bibir rumput (sedikit membulat) + tutup atas
    top = ring[-1]
    lip = []
    for i in range(N):
        v = top[i].co
        dirv = Vector((v.x - cx, v.y - cy, 0))
        lip.append(bm.verts.new(v - dirv * 0.06 + Vector((0, 0, 0.25))))
    centre = bm.verts.new((cx, cy, z1 + 0.45))
    for i in range(N):
        j = (i + 1) % N
        f1 = bm.faces.new((top[i], top[j], lip[j], lip[i]))
        f2 = bm.faces.new((lip[i], lip[j], centre))
        for f in (f1, f2):
            f.material_index = 0
            for loop in f.loops:
                loop[uvl].uv = (loop.vert.co.x / 6.0, loop.vert.co.y / 6.0)


tier(0.0, 0.0, 12.0, 8.0, -1.5, 3.0, 1.3)
tier(2.0, 1.5, 7.0, 4.8, 2.4, 5.6, 4.7)
me = bpy.data.meshes.new("JF_TerraceHill_Mesh")
bm.to_mesh(me)
bm.free()
o = link_new("JF_TerraceHill", me)
o.data.materials.append(bpy.data.materials["M_JF_TerraceGrass"])
o.data.materials.append(bpy.data.materials["M_JF_Cliff"])
bm = bmesh.new()
bm.from_mesh(o.data)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(o.data)
bm.free()
smooth(o)

# ---------------------------------------------------------------------------
# Export FBX per aset (Forward -Z, Up Y, Apply Transform: sama dengan aset lain)
# ---------------------------------------------------------------------------
for cname, coll in COLLS.items():
    objs = [ob for ob in coll.objects if ob.type == 'MESH']
    for ob in objs:
        print("ASSET", cname, ob.name, len(ob.data.polygons), "faces", tuple(round(v, 2) for v in ob.dimensions))
    select_only(objs)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT_DIR, cname + ".fbx"), use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
        bake_anim=False, use_tspace=True, path_mode='STRIP')

# ---------------------------------------------------------------------------
# Tata letak preview (meniru komposisi referensi)
# ---------------------------------------------------------------------------
LAYOUT = {
    "JF_TerraceHill": (-14, 26, 0, 0), "JF_CoralArch": (-6, 22, 0, 0.3), "JF_CoralRing": (16, 22, 0, 0.2),
    "JF_CoralRock": (2, 6, 0, -0.5), "JF_CoralBoulder": (12, 2, 0, 0), "JF_Anemone": (12, 2, 1.4, 0),
    "JF_Urchin": (3, 5, 2.9, 0), "JF_CoralBranch": (-4, 4, 0, 0), "JF_Sign": (-8, -1, 0, 0.35),
    "JF_GrassClump": (-6, -2, 0, 0), "JF_Flower": (6, -2, 0, 0),
}
for cname, (x, y, z, rot) in LAYOUT.items():
    for ob in COLLS[cname].objects:
        ob.location = (x, y, z)
        ob.rotation_euler = (0, 0, rot)
COLLS["JF_CoralArch"].objects[0].scale = (1.3, 1.3, 1.3)
if "JF_Jellyfish" in COLLS:
    for k, (x, y, z) in enumerate([(4, 14, 6.5), (7, 16, 5.2), (5.5, 18, 7.5)]):
        ob = COLLS["JF_Jellyfish"].objects[0]
        if k:
            ob = ob.copy()
            COLLS["JF_Jellyfish"].objects.link(ob)
        ob.location = (x, y, z)
        ob.scale = (1.6, 1.6, 1.6)
COLLS["JF_Flower"].objects[0].scale = (4, 4, 4)
bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 20, 0))
ground = bpy.context.active_object
ground.name = "PreviewGround"
gm = bpy.data.materials.new("PreviewGround")
gm.diffuse_color = (0.3, 0.7, 0.2, 1)
gm.use_nodes = True
gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.3, 0.7, 0.2, 1)
ground.data.materials.append(gm)

cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
scene.collection.objects.link(cam)
cam.location = (0, -16, 4)
cam.rotation_euler = (math.radians(83), 0, 0)
cam.data.lens = 24
scene.camera = cam
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
sun.data.energy = 3.5
sun.rotation_euler = (math.radians(50), 0, math.radians(35))
scene.collection.objects.link(sun)
w = bpy.data.worlds.new("World")
scene.world = w
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.78, 0.95, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.9

scene.view_settings.view_transform = 'Standard'
bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
if PREVIEW:
    scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
print("DONE")
