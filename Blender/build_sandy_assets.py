"""
Final Project Grafika Komputer - Bikini Bottom
Bagian: Rumah Sandy (Treedome), Jellyfish Fields, dekorasi bawah laut.

Jalankan (tanpa membuka GUI):
  blender.exe -b -P build_sandy_assets.py -- <folder_export_fbx> <file_blend_output>

Script ini membangun semua model dari nol, mengekspor tiap aset sebagai FBX
(skala 1 unit = 1 meter, Apply Transform, Forward -Z, Up Y) supaya langsung
benar ketika di-import ke Unity, lalu menyimpan file .blend berisi semua aset.
"""
import bpy
import bmesh
import math
import os
import sys
import random
from mathutils import Vector, Matrix, noise

random.seed(7)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = argv[0] if len(argv) > 0 else os.path.join(HERE, "Export")
BLEND_OUT = argv[1] if len(argv) > 1 else os.path.join(HERE, "Sandy_JellyfishFields.blend")
os.makedirs(OUT_DIR, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ---------------------------------------------------------------------------
# Material (nama sama persis dengan material URP di Unity -> di-remap otomatis)
# ---------------------------------------------------------------------------
MATS = {
    # name: (base color RGBA, metallic, roughness, emission strength)
    "M_Glass":         ((0.70, 0.95, 1.00, 0.20), 0.0, 0.05, 0.0),
    "M_DomeMetal":     ((0.55, 0.60, 0.66, 1.0), 1.0, 0.30, 0.0),
    "M_Metal":         ((0.62, 0.62, 0.64, 1.0), 1.0, 0.25, 0.0),
    "M_Wood":          ((0.42, 0.26, 0.14, 1.0), 0.0, 0.75, 0.0),
    "M_WoodPlank":     ((0.66, 0.45, 0.26, 1.0), 0.0, 0.65, 0.0),
    "M_Leaves":        ((0.22, 0.58, 0.20, 1.0), 0.0, 0.60, 0.0),
    "M_Grass":         ((0.34, 0.70, 0.24, 1.0), 0.0, 0.85, 0.0),
    "M_HillGrass":     ((0.42, 0.78, 0.30, 1.0), 0.0, 0.85, 0.0),
    "M_Bulb":          ((1.00, 0.88, 0.50, 1.0), 0.0, 0.20, 3.0),
    "M_Red":           ((0.85, 0.12, 0.10, 1.0), 0.0, 0.40, 0.0),
    "M_JellyPink":     ((1.00, 0.45, 0.78, 1.0), 0.0, 0.25, 1.0),
    "M_JellyTentacle": ((0.95, 0.65, 0.88, 1.0), 0.0, 0.30, 0.5),
    "M_SignBoard":     ((0.96, 0.55, 0.72, 1.0), 0.0, 0.70, 0.0),
    "M_SignText":      ((0.12, 0.42, 0.14, 1.0), 0.0, 0.60, 0.0),
    "M_Rock":          ((0.46, 0.44, 0.41, 1.0), 0.0, 0.85, 0.0),
    "M_Coral":         ((1.00, 0.46, 0.36, 1.0), 0.0, 0.70, 0.0),
    "M_Seaweed":       ((0.20, 0.55, 0.26, 1.0), 0.0, 0.60, 0.0),
    "M_FlowerBlue":    ((0.45, 0.80, 1.00, 1.0), 0.0, 0.80, 0.3),
}


def make_materials():
    for name, (col, metal, rough, emis) in MATS.items():
        m = bpy.data.materials.new(name)
        m.diffuse_color = col
        m.metallic = metal
        m.roughness = rough
        try:
            if m.node_tree is None:
                m.use_nodes = True
            bsdf = m.node_tree.nodes.get("Principled BSDF")
            if bsdf:
                bsdf.inputs["Base Color"].default_value = col
                bsdf.inputs["Metallic"].default_value = metal
                bsdf.inputs["Roughness"].default_value = rough
                bsdf.inputs["Alpha"].default_value = col[3]
                if emis > 0:
                    bsdf.inputs["Emission Color"].default_value = col
                    bsdf.inputs["Emission Strength"].default_value = emis
        except Exception as e:  # node API berbeda antar versi -> warna viewport tetap ada
            print("material node warning", name, e)


make_materials()

# ---------------------------------------------------------------------------
# Helper
# ---------------------------------------------------------------------------
COLLS = {}


def begin(name):
    coll = bpy.data.collections.new(name)
    scene.collection.children.link(coll)
    COLLS[name] = coll
    bpy.context.view_layer.active_layer_collection = \
        bpy.context.view_layer.layer_collection.children[name]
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


def finish(o, name, material, smooth=False):
    apply_mods(o)
    apply_all(o)
    o.name = name
    o.data.name = name + "_Mesh"
    if material:
        o.data.materials.clear()
        o.data.materials.append(bpy.data.materials[material])
    for p in o.data.polygons:
        p.use_smooth = smooth
    return o


def set_mat(o, material):
    o.data.materials.clear()
    o.data.materials.append(bpy.data.materials[material])
    return o


def join(objs, name):
    select_only(objs)
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    o.data.name = name + "_Mesh"
    return o


def set_origin(o, point):
    """Pindahkan pivot objek ke titik world 'point' (mesh tetap di tempat)."""
    point = Vector(point)
    o.data.transform(Matrix.Translation(-point))
    o.location = point


def cyl(r, depth, loc, rot=(0, 0, 0), verts=16, mat=None, name="Cyl"):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth,
                                        location=loc, rotation=rot)
    o = bpy.context.active_object
    if mat:
        set_mat(o, mat)
    o.name = name
    return o


def cube(size, loc, rot=(0, 0, 0), mat=None, name="Cube"):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.scale = size
    apply_all(o)
    if mat:
        set_mat(o, mat)
    o.name = name
    return o


def cyl_between(a, b, r, mat, verts=10):
    a, b = Vector(a), Vector(b)
    d = b - a
    rot = d.to_track_quat('Z', 'Y').to_euler()
    return cyl(r, d.length, (a + b) / 2, rot, verts, mat)


def bm_edit(o, fn):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    fn(bm)
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()


def noisy_displace(o, amount, freq=1.0, seed=0.0):
    off = Vector((seed, seed * 1.7, seed * 2.3))
    o.data.calc_normals_split() if hasattr(o.data, "calc_normals_split") else None
    for v in o.data.vertices:
        n = noise.noise(v.co * freq + off)
        v.co += v.normal * n * amount


# ===========================================================================
# 1. RUMAH SANDY - kubah kaca (Treedome)
# ===========================================================================
R = 9.0          # radius kubah (m)
DOOR_Z = 1.5     # tinggi sumbu lorong airlock
DOOR_R = 1.6     # radius lorong airlock
begin("SandyDome")

# -- kaca kubah (setengah bola) dengan lubang untuk lorong pintu di sisi -Y
bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=R)
glass = bpy.context.active_object


def cut_dome(bm, hole_r):
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.001], context='VERTS')
    doomed = []
    for f in bm.faces:
        c = f.calc_center_median()
        if c.y < 0 and math.hypot(c.x, c.z - DOOR_Z) < hole_r:
            doomed.append(f)
    bmesh.ops.delete(bm, geom=doomed, context='FACES')


bm_edit(glass, lambda bm: cut_dome(bm, DOOR_R + 0.05))
finish(glass, "DomeGlass", "M_Glass", smooth=True)

# -- rangka logam kubah (wireframe dari sphere low-poly)
bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=R + 0.03)
frame = bpy.context.active_object
bm_edit(frame, lambda bm: cut_dome(bm, DOOR_R + 0.8))
wf = frame.modifiers.new("Wire", 'WIREFRAME')
wf.thickness = 0.12
finish(frame, "DomeFrame", "M_DomeMetal", smooth=False)

# -- cincin dasar kubah
bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=0.3, major_segments=96,
                                 minor_segments=12, location=(0, 0, 0.1))
ring = bpy.context.active_object
bm_edit(ring, lambda bm: bmesh.ops.delete(
    bm, geom=[v for v in bm.verts if v.co.y < 0 and abs(v.co.x) < DOOR_R + 0.1], context='VERTS'))
finish(ring, "DomeBaseRing", "M_DomeMetal", smooth=True)

# -- tanah berumput di dalam kubah
g = cyl(R - 0.05, 0.1, (0, 0, 0.05), verts=64)
finish(g, "DomeGround", "M_Grass")

# -- lorong airlock (tabung logam)
t_start, t_end = -(R - 0.6), -(R + 2.2)
tun = cyl(DOOR_R, abs(t_end - t_start), (0, (t_start + t_end) / 2, DOOR_Z),
          rot=(math.radians(90), 0, 0), verts=32)
bm_edit(tun, lambda bm: bmesh.ops.delete(
    bm, geom=[f for f in bm.faces if len(f.verts) > 4], context='FACES_ONLY'))
sol = tun.modifiers.new("Solid", 'SOLIDIFY')
sol.thickness = 0.15
sol.offset = 1.0
finish(tun, "AirlockTunnel", "M_DomeMetal", smooth=True)

floor = cube((DOOR_R * 1.7, abs(t_end - t_start), 0.1), (0, (t_start + t_end) / 2, 0.05))
finish(floor, "AirlockFloor", "M_Metal")

# -- pintu hatch bundar (pivot di engsel supaya bisa dibuka-tutup di Unity)
hy = t_end - 0.06
hatch = cyl(DOOR_R - 0.05, 0.1, (0, hy, DOOR_Z), rot=(math.radians(90), 0, 0), verts=32,
            mat="M_Metal")
bpy.ops.mesh.primitive_torus_add(major_radius=0.5, minor_radius=0.06, location=(0, hy - 0.15, DOOR_Z),
                                 rotation=(math.radians(90), 0, 0))
wheel = set_mat(bpy.context.active_object, "M_Red")
sp1 = cube((1.0, 0.06, 0.08), (0, hy - 0.15, DOOR_Z), mat="M_Red")
sp2 = cube((0.08, 0.06, 1.0), (0, hy - 0.15, DOOR_Z), mat="M_Red")
for o in (hatch, wheel, sp1, sp2):
    apply_all(o)
hatch = join([hatch, wheel, sp1, sp2], "AirlockHatch")
for p in hatch.data.polygons:
    p.use_smooth = True
set_origin(hatch, (DOOR_R - 0.05, hy, DOOR_Z))

# ===========================================================================
# 2. POHON BESAR + RUMAH POHON SEDERHANA
# ===========================================================================
begin("SandyTree")
trunk = cyl(0.8, 6.0, (0, 0, 3.0), verts=20)
apply_all(trunk)


def taper(bm):
    for v in bm.verts:
        k = 1.0 - 0.35 * (v.co.z / 6.0)
        v.co.x *= k
        v.co.y *= k


bm_edit(trunk, taper)
parts = [trunk]
for ang, h in ((20, 4.2), (140, 4.6), (260, 4.0)):
    a = math.radians(ang)
    tip = (math.cos(a) * 2.4, math.sin(a) * 2.4, h + 1.4)
    b = cyl_between((0, 0, h), tip, 0.22, None)
    apply_all(b)
    parts.append(b)
# akar
for ang in (45, 165, 285):
    a = math.radians(ang)
    rt = cyl_between((0, 0, 0.9), (math.cos(a) * 1.5, math.sin(a) * 1.5, 0.0), 0.28, None)
    apply_all(rt)
    parts.append(rt)
trunk = join(parts, "TreeTrunk")
set_mat(trunk, "M_Wood")
for p in trunk.data.polygons:
    p.use_smooth = True

lumps = [(0, 0, 6.5, 1.8), (1.9, 0.6, 5.6, 1.7), (-1.8, 0.4, 5.7, 1.7),
         (0.3, 1.9, 5.6, 1.6), (0.2, -1.8, 5.7, 1.6)]
cp = []
for i, (x, y, z, r) in enumerate(lumps):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=r, location=(x, y, z))
    o = bpy.context.active_object
    apply_all(o)
    noisy_displace(o, 0.25, freq=1.3, seed=i * 3.1)
    cp.append(o)
canopy = join(cp, "TreeCanopy")
set_mat(canopy, "M_Leaves")
for p in canopy.data.polygons:
    p.use_smooth = True

plat = cyl(2.4, 0.2, (0, 0, 2.6), verts=32)
finish(plat, "TreeHousePlatform", "M_WoodPlank")

hut = cube((1.4, 1.4, 1.3), (1.35, -0.9, 3.35), mat="M_WoodPlank")
bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=1.25, depth=0.8, location=(1.35, -0.9, 4.4),
                                rotation=(0, 0, math.radians(45)))
roof = set_mat(bpy.context.active_object, "M_Wood")
apply_all(roof)
door = cube((0.5, 0.05, 0.8), (1.35, -1.62, 3.1), mat="M_Wood")
hut = join([hut, roof, door], "TreeHut")

rails = [cube((0.08, 0.08, 2.7), (x, -2.5, 1.35)) for x in (-0.35, 0.35)]
rungs = [cube((0.7, 0.06, 0.06), (0, -2.5, z)) for z in [0.3 + i * 0.4 for i in range(6)]]
ladder = join(rails + rungs, "TreeLadder")
set_mat(ladder, "M_WoodPlank")

# ===========================================================================
# 3. LAMPU TAMAN + SAKELAR
# ===========================================================================
begin("SandyLamp")
pole = cyl(0.07, 2.6, (0, 0, 1.3), mat="M_Metal")
base = cyl(0.25, 0.1, (0, 0, 0.05), verts=20, mat="M_Metal")
bpy.ops.mesh.primitive_cone_add(vertices=20, radius1=0.4, radius2=0.08, depth=0.3, location=(0, 0, 2.95))
shade = set_mat(bpy.context.active_object, "M_Metal")
for o in (pole, base, shade):
    apply_all(o)
lamp = join([pole, base, shade], "LampPole")
for p in lamp.data.polygons:
    p.use_smooth = True
bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=10, radius=0.22, location=(0, 0, 2.62))
finish(bpy.context.active_object, "LampBulb", "M_Bulb", smooth=True)

begin("SandySwitch")
post = cube((0.08, 0.08, 1.0), (0, 0, 0.5))
panel = cube((0.32, 0.1, 0.45), (0, 0, 1.2))
body = join([post, panel], "SwitchBody")
set_mat(body, "M_Metal")
lever = cube((0.06, 0.06, 0.22), (0, -0.09, 1.3), mat="M_Red")
knob = cube((0.1, 0.1, 0.06), (0, -0.09, 1.42), mat="M_Red")
lever = join([lever, knob], "SwitchLever")
set_origin(lever, (0, -0.09, 1.2))

# ===========================================================================
# 4. JELLYFISH FIELDS
# ===========================================================================
begin("Jellyfish")
bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=0.5)
bell = bpy.context.active_object
bm_edit(bell, lambda bm: bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.001],
                                          context='VERTS'))
bell.scale = (1, 1, 0.75)
finish(bell, "JellyBell", "M_JellyPink", smooth=True)
tents = []
for i in range(4):
    a = math.radians(45 + i * 90)
    x, y = math.cos(a) * 0.22, math.sin(a) * 0.22
    pts = [Vector((x + math.sin(k * 0.9 + i) * 0.06, y, -k * 0.12)) for k in range(9)]
    for k in range(len(pts) - 1):
        seg = cyl_between(pts[k], pts[k + 1], 0.03, None, verts=6)
        apply_all(seg)
        tents.append(seg)
t = join(tents, "JellyTentacles")
set_mat(t, "M_JellyTentacle")

begin("JellyfishSign")
posts = join([cube((0.15, 0.15, 2.8), (x, 0, 1.4)) for x in (-1.4, 1.4)], "SignPosts")
set_mat(posts, "M_Wood")
board = cube((3.4, 0.12, 1.4), (0, 0, 2.25), mat="M_SignBoard")
board.name = "SignBoard"
curve = bpy.data.curves.new("SignTextCurve", 'FONT')
curve.body = "JELLYFISH\nFIELDS"
curve.align_x = 'CENTER'
curve.align_y = 'CENTER'
curve.size = 0.5
curve.extrude = 0.02
txt_obj = bpy.data.objects.new("SignTextTmp", curve)
COLLS["JellyfishSign"].objects.link(txt_obj)
txt_obj.location = (0, -0.09, 2.25)
txt_obj.rotation_euler = (math.radians(90), 0, 0)
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
tmesh = bpy.data.meshes.new_from_object(txt_obj.evaluated_get(dg))
text = bpy.data.objects.new("SignText", tmesh)
COLLS["JellyfishSign"].objects.link(text)
text.matrix_world = txt_obj.matrix_world.copy()
bpy.data.objects.remove(txt_obj)
apply_all(text)
set_mat(text, "M_SignText")

begin("JellyfishHill")
bpy.ops.mesh.primitive_grid_add(x_subdivisions=90, y_subdivisions=64, size=1)
hill = bpy.context.active_object
hill.scale = (70, 50, 1)
apply_all(hill)
for v in hill.data.vertices:
    x, y = v.co.x, v.co.y
    h = 7.0 * math.exp(-((x - 5) / 20) ** 2 - ((y + 3) / 13) ** 2)
    h += 3.0 * math.exp(-((x + 18) / 10) ** 2 - ((y - 8) / 9) ** 2)
    h += noise.noise(Vector((x * 0.08, y * 0.08, 0.5))) * 0.5
    edge = min(1.0, (35 - abs(x)) / 6.0, (25 - abs(y)) / 6.0)
    v.co.z = h * max(0.0, edge) - 0.25
finish(hill, "JellyHill", "M_HillGrass", smooth=True)

# ===========================================================================
# 5. DEKORASI BAWAH LAUT
# ===========================================================================
begin("Rock")
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1.0)
rock = bpy.context.active_object
rock.scale = (1.25, 1.0, 0.7)
apply_all(rock)
noisy_displace(rock, 0.28, freq=1.6, seed=4.2)
rock.data.transform(Matrix.Translation((0, 0, 0.45)))
finish(rock, "Rock", "M_Rock", smooth=True)

begin("Coral")
cparts = []


def coral_branch(p, d, length, r, depth):
    end = p + d.normalized() * length
    seg = cyl_between(p, end, r, None, verts=8)
    apply_all(seg)
    cparts.append(seg)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=6, radius=r * 1.25, location=end)
    s = bpy.context.active_object
    apply_all(s)
    cparts.append(s)
    if depth > 0:
        for k in range(2 if depth < 2 else 3):
            nd = d.normalized() + Vector((random.uniform(-0.9, 0.9), random.uniform(-0.9, 0.9),
                                          random.uniform(0.2, 0.6)))
            coral_branch(end, nd, length * 0.72, r * 0.75, depth - 1)


coral_branch(Vector((0, 0, 0)), Vector((0, 0, 1)), 0.9, 0.16, 3)
coral = join(cparts, "Coral")
set_mat(coral, "M_Coral")
for p in coral.data.polygons:
    p.use_smooth = True

begin("Seaweed")


def ribbon(bm, ox, oy, phase, height, segs=18, w=0.28):
    prev = None
    for i in range(segs + 1):
        t = i / segs
        z = t * height
        bx = ox + math.sin(t * 5.0 + phase) * 0.25 * t
        tw = t * 2.5 + phase
        dx, dy = math.cos(tw) * w * (1 - 0.6 * t) / 2, math.sin(tw) * w * (1 - 0.6 * t) / 2
        a = bm.verts.new((bx - dx, oy - dy, z))
        b = bm.verts.new((bx + dx, oy + dy, z))
        if prev:
            bm.faces.new((prev[0], prev[1], b, a))
        prev = (a, b)


me = bpy.data.meshes.new("Seaweed_Mesh")
bm = bmesh.new()
for i, (ox, oy, h) in enumerate(((0, 0, 3.4), (0.3, 0.15, 2.6), (-0.25, 0.2, 2.9), (0.1, -0.3, 2.2))):
    ribbon(bm, ox, oy, i * 1.3, h)
bm.to_mesh(me)
bm.free()
sw = bpy.data.objects.new("Seaweed", me)
COLLS["Seaweed"].objects.link(sw)
set_mat(sw, "M_Seaweed")
for p in sw.data.polygons:
    p.use_smooth = True
uv = sw.data.uv_layers.new(name="UVMap")

begin("GrassTuft")
me = bpy.data.meshes.new("GrassTuft_Mesh")
bm = bmesh.new()
for i in range(7):
    a = i / 7 * math.tau + random.uniform(-0.3, 0.3)
    r = random.uniform(0.05, 0.25)
    cx, cy = math.cos(a) * r, math.sin(a) * r
    h = random.uniform(0.35, 0.7)
    lean = random.uniform(0.05, 0.2)
    ax, ay = math.cos(a + 1.57) * 0.04, math.sin(a + 1.57) * 0.04
    v1 = bm.verts.new((cx - ax, cy - ay, 0))
    v2 = bm.verts.new((cx + ax, cy + ay, 0))
    v3 = bm.verts.new((cx + math.cos(a) * lean, cy + math.sin(a) * lean, h))
    bm.faces.new((v1, v2, v3))
bm.to_mesh(me)
bm.free()
gt = bpy.data.objects.new("GrassTuft", me)
COLLS["GrassTuft"].objects.link(gt)
set_mat(gt, "M_Grass")

begin("SkyFlower")
me = bpy.data.meshes.new("SkyFlower_Mesh")
bm = bmesh.new()
N = 120
ring_pts = []
for i in range(N):
    th = i / N * math.tau
    r = 0.55 + 0.45 * abs(math.cos(2.5 * th)) ** 0.6
    ring_pts.append(bm.verts.new((math.cos(th) * r, 0, math.sin(th) * r)))
center = bm.verts.new((0, 0, 0))
for i in range(N):
    bm.faces.new((center, ring_pts[(i + 1) % N], ring_pts[i]))
bm.to_mesh(me)
bm.free()
fl = bpy.data.objects.new("SkyFlower", me)
COLLS["SkyFlower"].objects.link(fl)
fl.data.uv_layers.new(name="UVMap")
sol = fl.modifiers.new("Solid", 'SOLIDIFY')
sol.thickness = 0.04
apply_mods(fl)
set_mat(fl, "M_FlowerBlue")

# ---------------------------------------------------------------------------
# UV otomatis untuk mesh yang belum punya UV yang layak (Smart UV Project)
# ---------------------------------------------------------------------------
NEED_SMART_UV = ["DomeGround", "AirlockFloor", "TreeTrunk", "TreeHousePlatform", "TreeHut",
                 "TreeLadder", "Rock", "SignPosts", "SignBoard", "Coral"]
for n in NEED_SMART_UV:
    o = bpy.data.objects.get(n)
    if not o:
        continue
    try:
        select_only([o])
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
        bpy.ops.object.mode_set(mode='OBJECT')
    except Exception as e:
        print("UV warning", n, e)
        try:
            bpy.ops.object.mode_set(mode='OBJECT')
        except Exception:
            pass

# ---------------------------------------------------------------------------
# Export FBX per aset
# ---------------------------------------------------------------------------
exported = []
for cname, coll in COLLS.items():
    objs = [o for o in coll.objects if o.type == 'MESH']
    select_only(objs)
    path = os.path.join(OUT_DIR, cname + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
        bake_anim=False, use_tspace=True)
    exported.append(path)

# ---------------------------------------------------------------------------
# Tata letak preview di file .blend (tidak memengaruhi FBX yang sudah diekspor)
# ---------------------------------------------------------------------------
LAYOUT = {
    "SandyDome": (0, 0, 0), "SandyTree": (0, 0, 0), "SandyLamp": (-4, -4, 0),
    "SandySwitch": (2.4, -7.0, 0), "Jellyfish": (38, 6, 6), "JellyfishSign": (22, -12, 0),
    "JellyfishHill": (45, 5, 0), "Rock": (14, -6, 0), "Coral": (12, 3, 0),
    "Seaweed": (-12, 4, 0), "GrassTuft": (20, -10, 0), "SkyFlower": (0, 40, 14),
}
for cname, off in LAYOUT.items():
    for o in COLLS[cname].objects:
        o.location = o.location + Vector(off)
COLLS["SkyFlower"].objects[0].scale = (6, 6, 6)

# kamera + cahaya untuk preview render
cam_data = bpy.data.cameras.new("PreviewCam")
cam = bpy.data.objects.new("PreviewCam", cam_data)
scene.collection.objects.link(cam)
cam.location = (8, -55, 26)
cam.rotation_euler = (math.radians(68), 0, math.radians(8))
cam_data.lens = 30
scene.camera = cam
sun_data = bpy.data.lights.new("Sun", 'SUN')
sun_data.energy = 3.0
sun = bpy.data.objects.new("Sun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(45), 0, math.radians(30))

bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
print("EXPORTED:", exported)
print("BLEND:", BLEND_OUT)
