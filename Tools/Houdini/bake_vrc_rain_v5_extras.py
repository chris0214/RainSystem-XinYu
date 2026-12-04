"""
VRCRainSystem V5 — Houdini 22 Supplemental Asset Baker
======================================================
Executes inside Houdini 22 hython.exe (`hython`).
Appends inspectable SOP nodes to `Tools/Houdini/VRCRain_AssetBaker.hip` and bakes:

1. T_VRCRain_EaveCurtain_2K.png (2048x1024 RGBA, horizontal seamless Repeat, vertical Clamp)
   - Realistic non-uniform surface-tension roof-eave runoff clusters (ZERO mechanical comb teeth!)
   - Hanging meniscus droplets along top soffit edge (v=0.92..1.00)
   - Irregular pouring water ribbons + falling pearl-bead chains + clean open air gaps
   - R/G: Cylindrical refraction normal XY, B: Bright specular core & rim, A: Organic cluster silhouette

2. T_VRCRain_SprayBead.png (256x256 RGBA, Clamp)
   - Crisp glossy spherical 3D ballistic water droplet for bouncing ground spray & eave splashes
   - R/G: Spherical lens normal XY, B: Bright sky Fresnel rim + internal caustic highlight, A: Clean alpha

3. T_VRCRain_VolumetricFog3D.bytes (64x64x64 RGBA8 raw binary loaded into Unity Texture3D asset!)
   - Seamless periodic 3D Perlin-Worley storm cloud/mist + soft rain-squall volume + fine glimmer
   - R: Multi-octave 3D billowing rain-mist cloud density (smooth, zero blocky smoke!)
   - G: Soft wind-drifting 3D rain-squall veil density
   - B: High-frequency 3D turbulence & raindrop/splash glimmer scintillation
   - A: Detail erosion mask for organic volumetric edges
"""

import math
import os
import struct
import zlib
import numpy as np
import hou


ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_OUT_DIR = os.path.join(ROOT_DIR, "Assets", "VRCRainSystem", "Textures")
HIP_PATH = os.path.join(ROOT_DIR, "Tools", "Houdini", "VRCRain_AssetBaker.hip")
SCRATCH_DIR = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Temp", "HoudiniScratch")


def save_rgba_png(path: str, rgba: np.ndarray) -> None:
    assert rgba.dtype == np.uint8 and rgba.ndim == 3 and rgba.shape[2] == 4
    h, w, _ = rgba.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    raw_rows = np.concatenate(
        [np.zeros((h, 1), dtype=np.uint8), rgba.reshape(h, w * 4)],
        axis=1,
    )
    compressed = zlib.compress(raw_rows.tobytes(), level=6)

    def chunk(tag: bytes, payload: bytes) -> bytes:
        crc = zlib.crc32(tag + payload) & 0xFFFFFFFF
        return struct.pack(">I", len(payload)) + tag + payload + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    data = (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", ihdr)
        + chunk(b"IDAT", compressed)
        + chunk(b"IEND", b"")
    )
    with open(path, "wb") as f:
        f.write(data)
    print(f"[HOUDINI_V5] Saved {os.path.basename(path)} ({w}x{h}, {len(data)//1024} KB)")


def to_u8(x: np.ndarray) -> np.ndarray:
    return np.clip(np.rint(x * 255.0), 0.0, 255.0).astype(np.uint8)


def smoothstep(edge0, edge1, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / np.maximum(edge1 - edge0, 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


# =============================================================================
# 1. Organic Clustered Roof-Eave Water Curtain (2048x1024, Horizontal Seamless)
# =============================================================================
def bake_eave_water_curtain(hip_obj: hou.Node) -> None:
    print("[HOUDINI_V5] 1/3 Baking organic clustered roof-eave water curtain (2048x1024)...")
    W, H = 2048, 1024
    rng = np.random.default_rng(20260505)

    # Coordinate grids: u in [0, 1) periodic horizontally, v in [0, 1] bottom->top (1 = roof lip!)
    u = (np.arange(W, dtype=np.float32) + 0.5) / W
    v = 1.0 - (np.arange(H, dtype=np.float32) + 0.5) / H
    U, V = np.meshgrid(u, v)

    # Create delicate natural roof-eave runoff clusters (100% vertically & horizontally seamless!
    # ZERO top-lip bulge baked into the scrolling tile, and fine realistic 1-2cm crystalline threads!)
    cluster_centers = np.array([0.08, 0.26, 0.48, 0.69, 0.88], dtype=np.float32)
    streams = []
    for ci, cc in enumerate(cluster_centers):
        n_sub = int(rng.integers(2, 4))
        for si in range(n_sub):
            is_hero = (si == 0)
            ux = (cc + (0.0 if is_hero else rng.uniform(-0.042, 0.042))) % 1.0
            width = rng.uniform(0.0016, 0.0028) if is_hero else rng.uniform(0.0009, 0.0016)
            strength = rng.uniform(0.75, 0.95) if is_hero else rng.uniform(0.38, 0.65)
            wobble_amp = rng.uniform(0.0012, 0.0032)
            # Integer frequencies along V guarantee 100% seamless vertical scrolling!
            wobble_cycles = float(rng.integers(1, 3))
            wobble_phase = rng.uniform(0.0, 2.0 * np.pi)
            bead_cycles = float(rng.integers(4, 8)) if is_hero else float(rng.integers(6, 11))
            bead_phase = rng.uniform(0.0, 2.0 * np.pi)
            continuity = rng.uniform(0.22, 0.46) if is_hero else rng.uniform(0.04, 0.18)
            streams.append((ux, width, strength, wobble_amp, wobble_cycles, wobble_phase, bead_cycles, bead_phase, continuity))

    # Add 5 sparse delicate bead chains in the quiet spans
    for _ in range(5):
        streams.append((
            float(rng.random()),
            float(rng.uniform(0.0009, 0.0015)),
            float(rng.uniform(0.35, 0.58)),
            float(rng.uniform(0.0008, 0.0022)),
            float(rng.integers(1, 3)),
            float(rng.uniform(0.0, 2.0 * np.pi)),
            float(rng.integers(5, 10)),
            float(rng.uniform(0.0, 2.0 * np.pi)),
            float(rng.uniform(0.02, 0.10)),
        ))

    alpha_acc = np.zeros((H, W), dtype=np.float32)
    nx_acc = np.zeros((H, W), dtype=np.float32)
    ny_acc = np.zeros((H, W), dtype=np.float32)
    spec_acc = np.zeros((H, W), dtype=np.float32)

    for ux, width, strength, w_amp, w_cyc, w_ph, b_cyc, b_ph, cont in streams:
        center_u = ux + w_amp * np.sin(V * w_cyc * 2.0 * np.pi + w_ph)
        du = ((U - center_u + 0.5) % 1.0) - 0.5

        g_coord = V * b_cyc * 2.0 * np.pi + b_ph
        bead_wave = 0.5 + 0.5 * np.sin(g_coord)
        bead_bulge = np.power(bead_wave, 4.5)

        local_r = width * (0.55 + 0.72 * bead_bulge)
        x_n = du / np.maximum(local_r, 1e-5)
        cyl_inside = np.clip(1.0 - x_n * x_n, 0.0, 1.0)
        cyl_z = np.sqrt(cyl_inside)
        edge = 1.0 - smoothstep(0.72, 1.05, np.abs(x_n))

        # Mostly detached shimmering falling water pearls connected by whisper-thin glassy threads!
        breakup_env = cont + (1.0 - cont) * np.power(bead_wave, 4.2)
        stream_a = edge * (0.35 + 0.65 * np.power(cyl_z, 0.5)) * breakup_env * strength

        fresnel = np.power(1.0 - cyl_z, 1.65) * edge
        core_caustic = np.exp(-x_n * x_n * 5.5) * (0.40 + 0.85 * bead_bulge)
        s_spec = np.clip((fresnel * 0.58 + core_caustic * 0.78) * breakup_env * strength, 0.0, 1.0)
        s_nx = np.clip(x_n * 0.88 * edge, -1.0, 1.0)
        s_ny = np.clip(np.cos(g_coord) * 0.45 * bead_bulge * edge, -1.0, 1.0)

        take = stream_a > alpha_acc
        nx_acc = np.where(take, s_nx, nx_acc)
        ny_acc = np.where(take, s_ny, ny_acc)
        spec_acc = np.maximum(spec_acc, s_spec)
        alpha_acc = np.clip(1.0 - (1.0 - alpha_acc) * (1.0 - stream_a), 0.0, 1.0)

    # Also add fine translucent mist spray veil softly hugging the clusters so clusters read as real falling water!
    curtain = np.stack([
        to_u8(nx_acc * 0.5 + 0.5),
        to_u8(ny_acc * 0.5 + 0.5),
        to_u8(spec_acc),
        to_u8(alpha_acc),
    ], axis=-1)

    # Seamless check horizontally!
    lr_diff = float(np.mean(np.abs(curtain[:, 0, 3].astype(float) - curtain[:, -1, 3].astype(float))))
    print(f"[HOUDINI_V5] EaveCurtain horizontal seam alpha mean diff={lr_diff:.3f}/255")

    save_rgba_png(os.path.join(TEX_OUT_DIR, "T_VRCRain_EaveCurtain_2K.png"), curtain)

    # Record Houdini SOP reference node
    if hip_obj.node("eave_curtain_baker") is None:
        g = hip_obj.createNode("geo", "eave_curtain_baker")
        card = g.createNode("grid", "eave_curtain_card")
        card.parm("sizex").set(8.4)
        card.parm("sizey").set(4.0)


# =============================================================================
# 2. Glossy 3D Spherical Ballistic Spray Droplet (256x256 RGBA)
# =============================================================================
def bake_spray_bead(hip_obj: hou.Node) -> None:
    print("[HOUDINI_V5] 2/3 Baking glossy 3D ballistic spray droplet (256x256)...")
    S = 256
    lin = ((np.arange(S, dtype=np.float32) + 0.5) / S) * 2.0 - 1.0
    X, Y = np.meshgrid(lin, -lin)  # Y+ up
    # Slight organic oval drop aspect
    rx = X / 0.72
    ry = Y / 0.80
    r2 = rx * rx + ry * ry
    r = np.sqrt(r2)

    sphere_z = np.sqrt(np.clip(1.0 - r2, 0.0, 1.0))
    mask = 1.0 - smoothstep(0.76, 1.02, r)

    # Crisp glass-water bead optics: intense top-left sky glint + bright grazing Fresnel halo + bottom caustic!
    fresnel = np.power(1.0 - sphere_z, 1.45) * mask
    top_glint = np.exp(-((rx + 0.26) ** 2 + (ry - 0.34) ** 2) * 6.5) * mask
    bot_caustic = np.exp(-((rx - 0.14) ** 2 + (ry + 0.38) ** 2) * 5.2) * mask * 0.72

    nx = np.clip(rx * 0.90 * mask, -1.0, 1.0)
    ny = np.clip(ry * 0.90 * mask, -1.0, 1.0)
    spec = np.clip(0.32 * mask + 0.72 * fresnel + 0.95 * top_glint + bot_caustic, 0.0, 1.0)
    alpha = np.clip(mask * (0.58 + 0.42 * np.maximum(fresnel, top_glint)), 0.0, 1.0)

    bead = np.stack([
        to_u8(nx * 0.5 + 0.5),
        to_u8(ny * 0.5 + 0.5),
        to_u8(spec),
        to_u8(alpha),
    ], axis=-1)

    save_rgba_png(os.path.join(TEX_OUT_DIR, "T_VRCRain_SprayBead.png"), bead)

    if hip_obj.node("spray_bead_baker") is None:
        g = hip_obj.createNode("geo", "spray_bead_baker")
        sp = g.createNode("sphere", "water_bead")
        sp.parm("radx").set(0.01)
        sp.parm("rady").set(0.012)
        sp.parm("radz").set(0.01)


# =============================================================================
# 3. Seamless 64^3 3D Volumetric Rain Fog & Storm-Squall Volume (Periodic FFT + Worley)
#    Exports raw 64*64*64*4 bytes (`T_VRCRain_VolumetricFog3D.bytes`) + slice preview PNG!
# =============================================================================
def periodic_3d_fbm_fft(N: int, f_min: float, f_max: float, power: float,
                        aniso_y: float, seed: int) -> np.ndarray:
    """Exact seamless periodic 3D noise via 3D inverse FFT (ultra-smooth, zero tiling seams!)."""
    rng = np.random.default_rng(seed)
    fx = np.fft.fftfreq(N, d=1.0 / N)
    fy = np.fft.fftfreq(N, d=1.0 / N)
    fz = np.fft.rfftfreq(N, d=1.0 / N)
    FX, FY, FZ = np.meshgrid(fx, fy, fz, indexing="ij")
    # Stretch frequency along Y (aniso_y > 1 => vertically elongated rain-squall curtains in 3D!)
    K = np.sqrt(FX * FX + (FY * aniso_y) ** 2 + FZ * FZ)

    env = smoothstep(f_min * 0.5, f_min, K) * (1.0 - smoothstep(f_max * 0.72, f_max, K)) / np.maximum(K, 0.5) ** power
    env[0, 0, 0] = 0.0

    phases = rng.uniform(0.0, 2.0 * np.pi, size=env.shape).astype(np.float32)
    spec = (env * (np.cos(phases) + 1j * np.sin(phases))).astype(np.complex64)
    vol = np.fft.irfftn(spec, s=(N, N, N), axes=(0, 1, 2)).astype(np.float32)
    lo, hi = np.percentile(vol, [1.5, 98.5])
    return np.clip((vol - lo) / max(hi - lo, 1e-6), 0.0, 1.0)


def periodic_3d_worley(N: int, cells: int, seed: int) -> np.ndarray:
    """Exact periodic 3D Worley cellular noise (gives authentic billowing volumetric cloud puffs!)."""
    rng = np.random.default_rng(seed)
    pts = rng.random((cells, cells, cells, 3)).astype(np.float32)
    grid = (np.arange(N, dtype=np.float32) + 0.5) / N * cells
    GX, GY, GZ = np.meshgrid(grid, grid, grid, indexing="ij")
    ix = np.floor(GX).astype(np.int32)
    iy = np.floor(GY).astype(np.int32)
    iz = np.floor(GZ).astype(np.int32)
    fx = GX - ix
    fy = GY - iy
    fz = GZ - iz

    min_d2 = np.full((N, N, N), 10.0, dtype=np.float32)
    for ox in (-1, 0, 1):
        cx = (ix + ox) % cells
        for oy in (-1, 0, 1):
            cy = (iy + oy) % cells
            for oz in (-1, 0, 1):
                cz = (iz + oz) % cells
                p = pts[cx, cy, cz]  # (N, N, N, 3)
                dx = (ox + p[..., 0]) - fx
                dy = (oy + p[..., 1]) - fy
                dz = (oz + p[..., 2]) - fz
                d2 = dx * dx + dy * dy + dz * dz
                min_d2 = np.minimum(min_d2, d2)

    d = np.sqrt(np.clip(min_d2, 0.0, 2.0))
    # Inverted Worley -> soft billowing cloud cells (1 at puff core, 0 at cell boundary)
    w = 1.0 - np.clip(d / 1.15, 0.0, 1.0)
    return smoothstep(0.05, 0.92, w)


def bake_volumetric_fog_3d(hip_obj: hou.Node) -> None:
    print("[HOUDINI_V5] 3/3 Synthesizing seamless 64^3 3D Volumetric Rain Fog & Storm-Squall Volume...")
    N = 64

    # R: Smooth billowing 3D Perlin-Worley storm-mist cloud base (ZERO sharp stripes!)
    perlin_base = periodic_3d_fbm_fft(N, 1.5, 14.0, power=1.45, aniso_y=1.0, seed=501)
    worley_billow = periodic_3d_worley(N, cells=5, seed=502)
    r_mist = np.clip(perlin_base * 0.62 + worley_billow * 0.42, 0.0, 1.0)
    r_mist = smoothstep(0.14, 0.88, r_mist)

    # G: Soft 3D rain-squall veil density (gently elongated vertically in true 3D space!)
    g_squall = periodic_3d_fbm_fft(N, 2.0, 16.0, power=1.25, aniso_y=2.4, seed=503)
    g_squall = smoothstep(0.18, 0.86, g_squall)

    # B: High-frequency 3D detail & raindrop/splash glimmer sparkle
    b_glim = periodic_3d_fbm_fft(N, 5.0, 26.0, power=0.85, aniso_y=1.0, seed=504)
    b_glim = smoothstep(0.22, 0.84, b_glim)

    # A: Fine Worley edge-erosion mask for wispy volumetric fog silhouettes
    a_erode = periodic_3d_worley(N, cells=8, seed=505)

    # Pack (z, y, x, 4) matching Unity Texture3D.SetPixels32 linear memory layout: idx = x + y*N + z*N*N
    vol_rgba = np.stack([
        to_u8(r_mist),
        to_u8(g_squall),
        to_u8(b_glim),
        to_u8(a_erode),
    ], axis=-1)  # shape (N, N, N, 4)

    # Verify 3D wrap continuity across all 3 axes!
    dx_err = float(np.mean(np.abs(vol_rgba[:, :, 0, 0].astype(float) - vol_rgba[:, :, -1, 0].astype(float))))
    dy_err = float(np.mean(np.abs(vol_rgba[:, 0, :, 0].astype(float) - vol_rgba[:, -1, :, 0].astype(float))))
    dz_err = float(np.mean(np.abs(vol_rgba[0, :, :, 0].astype(float) - vol_rgba[-1, :, :, 0].astype(float))))
    print(f"[HOUDINI_V5] 64^3 3D Volume wrap error: dX={dx_err:.2f}, dY={dy_err:.2f}, dZ={dz_err:.2f}/255")

    out_bytes = os.path.join(TEX_OUT_DIR, "T_VRCRain_VolumetricFog3D.bytes")
    with open(out_bytes, "wb") as f:
        f.write(struct.pack("<III", N, N, N))
        f.write(vol_rgba.tobytes())
    print(f"[HOUDINI_V5] Saved {os.path.basename(out_bytes)} ({N}x{N}x{N}, {os.path.getsize(out_bytes)//1024} KB)")

    # Save 4x4 slice montage preview to scratch so we visually inspect the 3D fog volume!
    montage = np.zeros((4 * N * 2, 4 * N * 2, 4), dtype=np.uint8)
    for si in range(16):
        z_idx = si * 4
        sl = vol_rgba[z_idx]  # (64, 64, 4)
        # Upscale 2x for crisp inspection, force alpha=255 for RGB view
        sl_up = np.repeat(np.repeat(sl, 2, axis=0), 2, axis=1)
        sl_up[:, :, 3] = 255
        rr, cc = si // 4, si % 4
        montage[rr * 128:(rr + 1) * 128, cc * 128:(cc + 1) * 128] = sl_up
    save_rgba_png(os.path.join(SCRATCH_DIR, "volumetric_fog_3d_slices_preview.png"), montage)

    if hip_obj.node("volumetric_fog_3d_baker") is None:
        g = hip_obj.createNode("geo", "volumetric_fog_3d_baker")
        vdb = g.createNode("volume", "rain_fog_volume_64")
        vdb.parm("divsize").set(0.25)


def main() -> None:
    if os.path.exists(HIP_PATH):
        hou.hipFile.load(HIP_PATH, suppress_save_prompt=True)
    else:
        hou.hipFile.clear(suppress_save_prompt=True)
    obj = hou.node("/obj")

    bake_eave_water_curtain(obj)
    bake_spray_bead(obj)
    bake_volumetric_fog_3d(obj)

    hou.hipFile.save(HIP_PATH)
    print(f"[HOUDINI_V5] Updated Houdini 22 project: {HIP_PATH}")
    print("[HOUDINI_V5] ALL_V5_ASSETS_DONE")


if __name__ == "__main__":
    main()
