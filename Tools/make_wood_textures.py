"""
Tekstur kayu buatan sendiri (tileable, 1024 px) untuk interior rumah pohon, menggantikan T_Wood (noise bercorak zebra):
  T_KayuPapan_*  : papan vertikal (8 papan/ulangan), warna tiap papan sedikit beda, serat memanjang searah V,
                   sambungan ujung papan, mata kayu, celah gelap antar papan.
  T_KayuHalus_*  : serat halus untuk perabot (tanpa celah).
Keluaran: _Albedo.png, _Normal.png (OpenGL/Unity, dari height), _MetalSmooth.png (R=0 metallic, A=smoothness).

  python make_wood_textures.py <out_dir>
"""
import sys
import os
import numpy as np
from PIL import Image

OUT = sys.argv[1]
S = 1024
rng = np.random.default_rng(42)
v = np.linspace(0, 1, S, endpoint=False)
U, V = np.meshgrid(v, v)          # U = kolom (x), V = baris (y)


def periodic_noise1d(x, n_terms, base, seed):
    r = np.random.default_rng(seed)
    out = np.zeros_like(x)
    for k in range(1, n_terms + 1):
        f = base * k
        out += r.normal() / k * np.sin(2 * np.pi * (f * x + r.random()))
    return out / np.abs(out).max()


def periodic_noise2d(u, v, n, base, seed):
    r = np.random.default_rng(seed)
    out = np.zeros_like(u)
    for _ in range(n):
        fu, fv = r.integers(1, base + 1), r.integers(1, base + 1)
        out += r.normal() / (fu + fv) * np.sin(2 * np.pi * (fu * u + fv * v + r.random()))
    return out / np.abs(out).max()


def grain(u_local, v, seed, density, drift_amp=1.0):
    """Serat kayu: garis hampir lurus searah V dengan jarak tidak beraturan dan belokan pelan."""
    drift = (periodic_noise1d(v, 3, 1, seed) * 0.06 + periodic_noise2d(u_local, v, 10, 3, seed + 1) * 0.02) * drift_amp
    uu = u_local + drift
    spacing = 1.0 + 0.35 * periodic_noise1d(uu, 8, 2, seed + 2)          # jarak serat tidak sama
    g = 0.5 + 0.5 * np.sin(2 * np.pi * uu * density * spacing)
    g = g ** 4
    fine = periodic_noise2d(uu * 6, v * 0.5, 30, 12, seed + 3) * 0.5 + 0.5
    streak = periodic_noise2d(uu * 3, v * 0.25, 20, 6, seed + 4) * 0.5 + 0.5
    return np.clip(g * 0.55 + fine * 0.2 + streak * 0.25, 0, 1)


def save(name, albedo, height, smooth):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(albedo * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name + "_Albedo.png"))
    hx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    hy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    strength = 6.0
    n = np.dstack([-hx * strength, hy * strength, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(OUT, name + "_Normal.png"))
    ms = np.zeros((S, S, 4), np.uint8)
    ms[..., 3] = np.clip(smooth * 255, 0, 255).astype(np.uint8)
    Image.fromarray(ms, "RGBA").save(os.path.join(OUT, name + "_MetalSmooth.png"))
    print("saved", name)


# ------------------------------------------------------------------ papan
PLANKS = 8
pid = np.floor(U * PLANKS).astype(int)
ul = U * PLANKS - pid                                      # 0..1 di dalam papan
base_cols = np.array([[0.56, 0.37, 0.22], [0.62, 0.42, 0.25], [0.52, 0.34, 0.20], [0.60, 0.40, 0.23],
                      [0.66, 0.46, 0.28], [0.55, 0.36, 0.21], [0.58, 0.39, 0.24], [0.63, 0.43, 0.26]])
rng.shuffle(base_cols)
alb = np.zeros((S, S, 3))
height = np.zeros((S, S))
joints = rng.random(PLANKS)                                # posisi sambungan ujung tiap papan
for p in range(PLANKS):
    m = pid == p
    g = grain(ul + p * 0.37, V, 100 + p, density=rng.uniform(9, 14))
    tone = 0.82 + 0.18 * g
    col = base_cols[p] * (0.9 + 0.1 * periodic_noise1d(V, 4, 1, 300 + p))[..., None] * tone[..., None]
    alb[m] = col[m]
    height[m] = (g * 0.15)[m]
    # sambungan ujung papan
    d = np.abs(((V - joints[p] + 0.5) % 1.0) - 0.5)
    jm = m & (d < 0.0025)
    alb[jm] *= 0.35
    height[jm] -= 0.6
# mata kayu
for _ in range(5):
    cu, cv = rng.random(), rng.random()
    du = ((U - cu + 0.5) % 1) - 0.5
    dv = ((V - cv + 0.5) % 1) - 0.5
    r = np.sqrt((du * 9) ** 2 + (dv * 3.5) ** 2)
    k = np.exp(-(r * 9) ** 2)
    rings = 0.5 + 0.5 * np.sin(r * 90)
    alb *= (1 - 0.45 * k * (0.6 + 0.4 * rings))[..., None]
    height -= k * 0.2
# celah antar papan
edge = np.minimum(ul, 1 - ul)
gap = np.clip(1 - edge / 0.012, 0, 1)
alb *= (1 - 0.75 * gap)[..., None]
height -= gap * 0.8
smooth = 0.32 + 0.1 * (height - height.min()) / (np.ptp(height) + 1e-6) - gap * 0.25
save("T_KayuPapan", alb, height, smooth)

# ------------------------------------------------------------------ kayu halus perabot
g = grain(U, V, 900, density=22.0, drift_amp=0.2)
col = np.array([0.62, 0.43, 0.27]) * (0.85 + 0.15 * g)[..., None]
col *= (0.94 + 0.06 * periodic_noise2d(U, V, 10, 2, 901))[..., None]
save("T_KayuHalus", col, g * 0.12, 0.45 + 0.05 * g)
