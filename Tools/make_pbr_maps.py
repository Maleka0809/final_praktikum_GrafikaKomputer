"""Membuat peta PBR buatan sendiri untuk aset Treedome (poin 3 Material & Texturing).

1. Dari tekstur baseColor Sketchfab (hanya punya warna) dibuat:
   - <nama>_normal.png      : normal map dari tinggi semu (luminance diblur) dengan operator Sobel
   - <nama>_metalsmooth.png : R = metallic, A = smoothness (format _MetallicGlossMap URP Lit)
2. Dari tekstur eksternal CC0 sandy_gravel_02 (diff + displacement 4K) dibuat versi 1K:
   - T_Gravel_Albedo.png, T_Gravel_Normal.png (dari displacement), T_Gravel_Height.png, T_Gravel_MetalSmooth.png

Pemakaian: python make_pbr_maps.py <folder Assets>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ASSETS = Path(sys.argv[1] if len(sys.argv) > 1 else "../UnityProject_Gabungan/Assets")
TEX = ASSETS / "_BikiniBottom/Models/Treedome/Textures"
OUT = ASSETS / "_BikiniBottom/Textures/Treedome"
OUT.mkdir(parents=True, exist_ok=True)

# nama -> (kekuatan normal, metallic, smoothness dasar, rentang variasi smoothness, blur tinggi)
SPEC = {
    "MI_STH_Tree":          (6.0, 0.0, 0.18, 0.12, 1.2),   # kulit kayu: kasar
    "MI_STH_stump":         (5.0, 0.0, 0.15, 0.10, 1.2),
    "MI_STH_TableBench":    (3.0, 0.0, 0.30, 0.10, 1.0),   # kayu dipernis tipis
    "MI_STH_Door":          (2.5, 0.85, 0.55, 0.15, 1.0),  # airlock logam
    "MI_STH_Door_03":       (2.5, 0.85, 0.50, 0.15, 1.0),
    "MI_STH_Rim_01":        (2.0, 0.90, 0.60, 0.12, 1.0),  # cincin kubah logam
    "MI_STH_Rim_02":        (2.0, 0.90, 0.60, 0.12, 1.0),
    "MI_SYHouse_Wheel_01":  (2.0, 0.70, 0.55, 0.15, 1.0),  # roda lari: logam dicat
    "WorldGridMaterial.001": (3.0, 0.0, 0.12, 0.08, 1.5),  # rumput lantai
}


def luminance(rgb):
    return (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0


def normal_from_height(h, strength):
    # Sobel, wrap (tekstur bisa diulang)
    def sh(a, dy, dx):
        return np.roll(np.roll(a, dy, 0), dx, 1)
    gx = (sh(h, -1, -1) + 2 * sh(h, 0, -1) + sh(h, 1, -1)) - (sh(h, -1, 1) + 2 * sh(h, 0, 1) + sh(h, 1, 1))
    gy = (sh(h, -1, -1) + 2 * sh(h, -1, 0) + sh(h, -1, 1)) - (sh(h, 1, -1) + 2 * sh(h, 1, 0) + sh(h, 1, 1))
    nx, ny, nz = gx * strength, -gy * strength, np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / ln, ny / ln, nz / ln], -1)
    return Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8), "RGB")


def metal_smooth(h, metallic, smooth, var):
    s = np.clip(smooth + (h - h.mean()) * var * 2.0, 0, 1)
    out = np.zeros(h.shape + (4,), np.uint8)
    out[..., 0] = int(metallic * 255)
    out[..., 1] = int(metallic * 255)
    out[..., 2] = int(metallic * 255)
    out[..., 3] = (s * 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


for name, (strength, metallic, smooth, var, blur) in SPEC.items():
    src = TEX / f"{name}_baseColor.png"
    if not src.exists():
        print("lewati (tidak ada)", src)
        continue
    im = Image.open(src).convert("RGB")
    if im.width > 1024:
        im = im.resize((1024, 1024), Image.LANCZOS)   # peta detail cukup 1K
    h_img = Image.fromarray((luminance(np.asarray(im, np.float32)) * 255).astype(np.uint8), "L")
    h_img = h_img.filter(ImageFilter.GaussianBlur(blur))
    h = np.asarray(h_img, np.float32) / 255.0
    base = name.replace(".", "_")
    normal_from_height(h, strength).save(OUT / f"{base}_normal.png")
    metal_smooth(h, metallic, smooth, var).save(OUT / f"{base}_metalsmooth.png")
    print("ok", base)

# --- tekstur eksternal CC0 (Poly Haven: sandy_gravel_02)
ext = ASSETS / "Texture"
diff, disp = ext / "sandy_gravel_02_diff_4k.jpg", ext / "sandy_gravel_02_disp_4k.png"
if diff.exists() and disp.exists():
    Image.open(diff).convert("RGB").resize((1024, 1024), Image.LANCZOS).save(OUT / "T_Gravel_Albedo.png")
    d = np.asarray(Image.open(disp), np.float32)
    d = (d - d.min()) / max(1e-6, d.max() - d.min())
    d_img = Image.fromarray((d * 255).astype(np.uint8), "L").resize((1024, 1024), Image.LANCZOS)
    d_img.save(OUT / "T_Gravel_Height.png")
    h = np.asarray(d_img, np.float32) / 255.0
    normal_from_height(h, 4.0).save(OUT / "T_Gravel_Normal.png")
    metal_smooth(h, 0.0, 0.12, 0.15).save(OUT / "T_Gravel_MetalSmooth.png")
    print("ok gravel")
