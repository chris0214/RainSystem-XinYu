# -*- coding: utf-8 -*-
"""
VRCRainSystem V1.3 — Houdini 22 Clean-Room Demo Rainy Shrub & Botanical Leaf Generator
Exports:
  - `Rain/Assets/VRCRainSystem/Textures/T_VRCRain_DemoFoliageLeaf_A.png` (512x512 RGBA botanical Japanese laurel twig cluster)
  - `Rain/Assets/VRCRainSystem/Textures/T_VRCRain_DemoFoliageLeaf_N.png` (512x512 tangent-space leaf vein normal map)
  - `Rain/Assets/VRCRainSystem/Models/SM_VRCRain_DemoRainShrub.obj`      (ornamental courtyard shrub leaf canopy with curved crossed botanical cards!)
All 100% procedural clean-room original via Houdini 22 + NumPy.
"""

import math
import os
import struct
import zlib
import hou
import numpy as np


OUT_TEX_DIR = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Assets", "VRCRainSystem", "Textures")
OUT_MOD_DIR = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Assets", "VRCRainSystem", "Models")

OUT_LEAF_A = os.path.join(OUT_TEX_DIR, "T_VRCRain_DemoFoliageLeaf_A.png")
OUT_LEAF_N = os.path.join(OUT_TEX_DIR, "T_VRCRain_DemoFoliageLeaf_N.png")
OUT_SHRUB_OBJ = os.path.join(OUT_MOD_DIR, "SM_VRCRain_DemoRainShrub.obj")


def _png_chunk(chunk_type, data):
    chunk = chunk_type + data
    crc = zlib.crc32(chunk) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + chunk + struct.pack(">I", crc)


def write_png_rgba(filepath, img_u8):
    h, w, ch = img_u8.shape
    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    raw = np.empty((h, w * 4 + 1), dtype=np.uint8)
    raw[:, 0] = 0
    raw[:, 1:] = img_u8.reshape(h, w * 4)
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    with open(filepath, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(_png_chunk(b"IHDR", ihdr))
        f.write(_png_chunk(b"IDAT", zlib.compress(raw.tobytes(), level=6)))
        f.write(_png_chunk(b"IEND", b""))


def generate_botanical_leaf_textures(res=512):
    """Generates a crisp 5-leaf Japanese camellia/laurel branchlet Albedo+Alpha and vein Normal map."""
    yy, xx = np.mgrid[0:res, 0:res].astype(np.float32)
    u = xx / float(res - 1)          # 0..1 left->right
    v = 1.0 - yy / float(res - 1)    # 0..1 bottom->top

    col = np.zeros((res, res, 3), dtype=np.float32)
    alpha = np.zeros((res, res), dtype=np.float32)
    height = np.zeros((res, res), dtype=np.float32)

    # Central woody stem curving gently upward
    stem_x = 0.50 + 0.025 * np.sin(v * math.pi * 1.4)
    stem_w = np.where((v > 0.03) & (v < 0.84), 0.011 * (1.0 - 0.55 * v), 0.0)
    stem_d = np.abs(u - stem_x)
    stem_m = np.clip((stem_w - stem_d) / 0.004, 0.0, 1.0)
    col[:, :, 0] = np.where(stem_m > 0.01, 0.24, 0.14)
    col[:, :, 1] = np.where(stem_m > 0.01, 0.21, 0.34)
    col[:, :, 2] = np.where(stem_m > 0.01, 0.13, 0.12)
    alpha = np.maximum(alpha, stem_m)
    height = np.maximum(height, stem_m * 0.22)

    # 7 rich overlapping laurel leaves arranged organically along the branchlet
    leaves = [
        # (cx, cy, angle_deg, length, width, tint_shift)
        (0.50, 0.78,   2.0, 0.22, 0.105,  0.04),
        (0.35, 0.64,  48.0, 0.21, 0.102,  0.00),
        (0.65, 0.62, -46.0, 0.21, 0.100, -0.02),
        (0.32, 0.44,  58.0, 0.23, 0.112, -0.03),
        (0.68, 0.41, -55.0, 0.23, 0.110,  0.02),
        (0.36, 0.24,  64.0, 0.19, 0.095, -0.04),
        (0.64, 0.21, -62.0, 0.19, 0.094, -0.01),
    ]

    for cx, cy, ang_deg, length, width, shift in leaves:
        rad = math.radians(ang_deg)
        ca, sa = math.cos(rad), math.sin(rad)
        dx = u - cx
        dy = v - cy
        # Local leaf frame: ly in [-length, +length] along leaf midrib, lx perpendicular
        lx = dx * ca - dy * sa
        ly = dx * sa + dy * ca

        t = np.clip((ly / length) * 0.5 + 0.5, 0.0, 1.0)  # 0 at base -> 1 at pointed tip
        # Organic pointed elliptical silhouette (camellia/laurel shape)
        half_w = width * np.sin(np.power(t, 0.78) * math.pi) * (1.0 - 0.18 * t)
        in_len = (ly >= -length) & (ly <= length)
        edge_dist = half_w - np.abs(lx)
        l_mask = np.where(in_len, np.clip(edge_dist / 0.006, 0.0, 1.0), 0.0)

        # Midrib groove + angled lateral veins + gentle leaf cupping!
        midrib = np.exp(-((lx / max(width * 0.055, 1e-4)) ** 2))
        vein_arg = (ly * 26.0 - np.abs(lx) * 32.0) * math.pi
        veins = np.power(0.5 + 0.5 * np.sin(vein_arg), 6.0) * np.clip(1.0 - np.abs(lx) / (half_w + 1e-4), 0.0, 1.0)
        cup = np.clip(1.0 - (lx / (half_w + 1e-4)) ** 2, 0.0, 1.0) * 0.55
        leaf_h = (0.35 + cup * 0.45 - midrib * 0.18 + veins * 0.09) * l_mask

        # Rich realistic deep green foliage color (slight lighter midrib & warm/cool leaf variation)
        r_ch = np.clip(0.14 + shift + 0.09 * midrib + 0.04 * t, 0.06, 0.42)
        g_ch = np.clip(0.34 + shift * 1.4 + 0.11 * midrib + 0.06 * t + 0.03 * veins, 0.18, 0.65)
        b_ch = np.clip(0.13 + shift * 0.5 + 0.04 * midrib, 0.05, 0.30)

        blend = l_mask
        col[:, :, 0] = col[:, :, 0] * (1.0 - blend) + r_ch * blend
        col[:, :, 1] = col[:, :, 1] * (1.0 - blend) + g_ch * blend
        col[:, :, 2] = col[:, :, 2] * (1.0 - blend) + b_ch * blend
        alpha = np.maximum(alpha, l_mask)
        height = np.where(l_mask > 0.3, np.maximum(height, leaf_h), height)

    # Clean green color padding outside alpha so mipmaps never get black dark borders!
    out_rgba = np.zeros((res, res, 4), dtype=np.uint8)
    pad_r = np.where(alpha > 0.05, col[:, :, 0], 0.15)
    pad_g = np.where(alpha > 0.05, col[:, :, 1], 0.34)
    pad_b = np.where(alpha > 0.05, col[:, :, 2], 0.13)
    out_rgba[:, :, 0] = np.clip(pad_r * 255.0, 0, 255).astype(np.uint8)
    out_rgba[:, :, 1] = np.clip(pad_g * 255.0, 0, 255).astype(np.uint8)
    out_rgba[:, :, 2] = np.clip(pad_b * 255.0, 0, 255).astype(np.uint8)
    out_rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    write_png_rgba(OUT_LEAF_A, out_rgba)

    # Tangent-space normal map from leaf height field
    gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 12.0
    gy = (np.roll(height, 1, axis=0) - np.roll(height, -1, axis=0)) * 12.0
    nz = np.ones_like(gx)
    inv_l = 1.0 / np.sqrt(gx * gx + gy * gy + nz * nz)
    n_rgba = np.zeros((res, res, 4), dtype=np.uint8)
    n_rgba[:, :, 0] = np.clip((-gx * inv_l * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    n_rgba[:, :, 1] = np.clip((-gy * inv_l * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    n_rgba[:, :, 2] = np.clip((nz * inv_l * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    n_rgba[:, :, 3] = 255
    write_png_rgba(OUT_LEAF_N, n_rgba)
    print(f"[HOUDINI_FOLIAGE] Exported {OUT_LEAF_A} & {OUT_LEAF_N}")


def generate_rain_shrub_obj():
    """Exports a lush 3D multi-branch botanical courtyard shrub (curved leaf cards radiating outward)."""
    verts, uvs, norms, faces = [], [], [], []
    rng = np.random.default_rng(2026)

    # 26 organically angled, slightly curved botanical branchlet cards forming a ~1.1m lush shrub!
    num_cards = 26
    for i in range(num_cards):
        ring = 0 if i < 6 else (1 if i < 16 else 2)
        az = (i * 2.399963) + rng.uniform(-0.18, 0.18)  # golden angle phyllotaxis!
        tilt = [0.28, 0.62, 0.98][ring] + rng.uniform(-0.12, 0.12)
        rad_base = [0.03, 0.08, 0.13][ring]
        y_base = [0.00, -0.02, -0.04][ring]
        card_w = rng.uniform(0.38, 0.54)
        card_h = rng.uniform(0.48, 0.68)

        ca, sa = math.cos(az), math.sin(az)
        # Local basis: out = radial outward, up = tilted along branch, side = tangent
        side = (-sa, 0.0, ca)
        up_dir = (ca * math.sin(tilt), math.cos(tilt), sa * math.sin(tilt))
        out_n = (ca * math.cos(tilt), -math.sin(tilt), sa * math.cos(tilt))
        # Ensure normal faces mostly outward/upward for soft spherical foliage shading!
        ox, oy, oz = ca * rad_base, y_base, sa * rad_base

        # 3x3 curved grid per botanical card so branches droop naturally under rain weight!
        base_v = len(verts) + 1
        for iy in range(3):
            vf = iy / 2.0
            droop = -0.075 * (vf ** 2.2)
            for ix in range(3):
                uf = ix / 2.0
                sx = (uf - 0.5) * card_w
                cup = -0.04 * ((uf - 0.5) * 2.0) ** 2
                px = ox + side[0] * sx + up_dir[0] * (vf * card_h) + out_n[0] * cup
                py = oy + side[1] * sx + up_dir[1] * (vf * card_h) + droop
                pz = oz + side[2] * sx + up_dir[2] * (vf * card_h) + out_n[2] * cup
                # Soft bush-sphere lighting normal (prevents harsh flat-card lighting seams!)
                nx, ny, nz = px, max(0.25, py - 0.12), pz
                nl = max(1e-5, math.sqrt(nx * nx + ny * ny + nz * nz))
                verts.append((px, py, pz))
                norms.append((nx / nl, ny / nl, nz / nl))
                uvs.append((uf, vf))

        for iy in range(2):
            for ix in range(2):
                v00 = base_v + iy * 3 + ix
                v01 = v00 + 1
                v10 = v00 + 3
                v11 = v10 + 1
                faces.append((v00, v01, v11))
                faces.append((v00, v11, v10))

    os.makedirs(os.path.dirname(OUT_SHRUB_OBJ), exist_ok=True)
    with open(OUT_SHRUB_OBJ, "w", encoding="utf-8") as f:
        f.write("# VRCRainSystem V1.3 Clean-Room Courtyard Rain Shrub (Houdini 22)\n")
        f.write("o SM_VRCRain_DemoRainShrub\n")
        for x, y, z in verts:
            f.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
        for u, v in uvs:
            f.write(f"vt {u:.5f} {v:.5f}\n")
        for nx, ny, nz in norms:
            f.write(f"vn {nx:.5f} {ny:.5f} {nz:.5f}\n")
        for a, b, c in faces:
            f.write(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}\n")

    print(f"[HOUDINI_FOLIAGE] Exported {OUT_SHRUB_OBJ}: {len(verts)} verts, {len(faces)} tris")


def main():
    print(f"[HOUDINI_FOLIAGE] Houdini {hou.applicationVersionString()} generating Demo Rain Shrub & Botanical Leaves...")
    generate_botanical_leaf_textures(512)
    generate_rain_shrub_obj()


if __name__ == "__main__":
    main()
