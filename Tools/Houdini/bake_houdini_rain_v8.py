"""
VRCRainSystem V10 — Houdini 22 Garg & Nayar (SIGGRAPH 2006) Photorealistic Rain Streak Baker
============================================================================================
Runs via Houdini 22 hython (`hython`).

Grounded in Garg & Nayar (SIGGRAPH 2006) "Photorealistic Rendering of Rain Streaks":
Real camera/human-eye raindrops during a 1/120s-1/60s exposure are NOT sharp pointed cones
or bowling-pin icicles! They are:
  - Constant razor-slender cylindrical water trails with softly rounded circular shutter caps
    at BOTH ends (soft motion-blur entry & exit — ZERO needle/dart silhouettes!),
  - Modulated along their length by 2-4 high-frequency aerodynamic oblate/prolate oscillation
    glint pulses (~150-260 Hz drop wobble causing authentic photographic brightness ripples!),
  - Optically translucent glass cylinders with crisp cylindrical lens normal gradients (RG) and
    delicate grazing Fresnel + internal refraction highlights (B), NEVER opaque chalk-white bars!

Outputs (1024x1024 RGBA, 4 optical variants side by side):
  - Rain/Assets/VRCRainSystem/Textures/T_VRCRain_StreakAtlas.png
  - Rain/Assets/VRCRainSystem/Textures/T_VRCRain_BokehAtlas.png
"""

import os
import struct
import zlib
import numpy as np
import hou


ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_OUT_DIR = os.path.join(ROOT_DIR, "Assets", "VRCRainSystem", "Textures")
PREVIEW_DIR = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Temp", "HoudiniPreviews")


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
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", compressed) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(data)
    print(f"[HOUDINI_RAIN_V10] Saved {os.path.basename(path)} ({w}x{h}, {len(data)//1024} KB)")


def to_u8(x: np.ndarray) -> np.ndarray:
    return np.clip(np.rint(x * 255.0), 0.0, 255.0).astype(np.uint8)


def smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - e0) / max(e1 - e0, 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def bake_garg_nayar_rain_v10():
    W, H = 1024, 1024
    col_w = W // 4  # 256 px per variant

    focus = np.zeros((H, W, 4), dtype=np.uint8)
    bokeh = np.zeros((H, W, 4), dtype=np.uint8)

    xs = ((np.arange(col_w, dtype=np.float32) + 0.5) / col_w) * 2.0 - 1.0
    ys = 1.0 - (np.arange(H, dtype=np.float32) + 0.5) / H
    X, Y = np.meshgrid(xs, ys)

    # 4 Garg & Nayar Photorealistic Constant-Width Oscillating Rain Streak Variants:
    # (name, y_bot, y_top, radius, osc_cycles, osc_phase, osc_depth, wobble_amp, wobble_cyc, brightness)
    variants = [
        ("gn_hero_osc2",    0.06, 0.94, 0.25, 2.2, 0.4, 0.48, 0.025, 1.5, 0.94),  # Classic 2-pulse oscillating rain streak
        ("gn_short_crisp",  0.22, 0.76, 0.26, 1.4, 1.2, 0.42, 0.015, 1.0, 0.98),  # Crisp shorter fast-shutter droplet streak
        ("gn_wobble_osc3",  0.07, 0.93, 0.24, 3.1, 2.1, 0.56, 0.045, 2.0, 0.92),  # Larger 4mm drop with 3 aerodynamic glint ripples
        ("gn_fine_slender", 0.08, 0.92, 0.19, 2.6, 4.0, 0.36, 0.020, 1.5, 0.84),  # Slender fine mist-rain thread
    ]

    for ci, (name, yb, yt, rad, osc_c, osc_p, osc_d, wob_a, wob_c, bright) in enumerate(variants):
        # Normalized shutter-time coordinate s in [0, 1] along the falling drop trajectory
        s = np.clip((Y - yb) / max(yt - yb, 1e-4), 0.0, 1.0)

        # Gentle lateral aerodynamic oscillation (tiny micro-sway of oblate falling drops)
        cx = wob_a * np.sin(s * wob_c * 2.0 * np.pi + osc_p) * np.sin(s * np.pi)

        # Garg & Nayar key trait #1: CONSTANT slender width with tiny aerodynamic diameter pulsation (+-14%)
        # ZERO sharp needle cone! Smooth rounded hemispherical shutter caps at BOTH ends!
        osc_wave = 0.5 + 0.5 * np.sin(s * osc_c * 2.0 * np.pi + osc_p)
        osc_pulse = np.power(osc_wave, 1.8)
        r_local = rad * (0.90 + 0.18 * osc_wave)

        # Capsule distance (constant-width cylinder + soft circular rounded caps at yb and yt!)
        cap_r_y = 0.036
        y_seg = np.clip(Y, yb + cap_r_y, yt - cap_r_y)
        dx = (X - cx) / np.maximum(r_local, 1e-4)
        dy = (Y - y_seg) / cap_r_y
        dist2 = dx * dx + dy * dy
        dist = np.sqrt(dist2)

        cyl_z = np.sqrt(np.clip(1.0 - dist2, 0.0, 1.0))
        # Soft photographic anti-aliased edge (NEVER razor-cut plastic stick!)
        shape_mask = 1.0 - smoothstep(0.55, 1.04, dist)

        # Soft motion-blur shutter envelope (smooth cosine entry & exit at both ends, gently stronger near bottom head)
        end_fade = smoothstep(0.0, 0.14, s) * (1.0 - smoothstep(0.76, 1.0, s))
        head_bias = 0.72 + 0.28 * (1.0 - s)

        # Garg & Nayar key trait #2: Asymmetric optical refraction brightness ripples along the cylinder!
        # Left/right cylindrical specular asymmetry + internal refraction band + oscillation glints!
        fresnel_edge = np.power(1.0 - cyl_z, 1.40) * shape_mask
        # Subtle off-center caustic stripe (real transparent glass cylinder focuses light slightly off-axis!)
        caustic_band = np.exp(-np.power((dx - 0.22) / 0.42, 2.0)) * shape_mask
        osc_glint = (1.0 - osc_d) + osc_d * (0.35 + 0.95 * osc_pulse)

        # Channel R/G: Smooth true 3D cylindrical lens normal
        nx = np.clip(dx * 0.90 * shape_mask, -1.0, 1.0)
        ny = np.clip((dy * 0.85 + 0.14 * np.cos(s * osc_c * 2.0 * np.pi + osc_p)) * shape_mask, -1.0, 1.0)

        # Channel B: Physical Garg & Nayar optical refraction + oscillation glint energy
        opt_energy = np.clip(
            (fresnel_edge * 0.45 + caustic_band * 0.75) * osc_glint * head_bias * end_fade * bright,
            0.0, 1.0
        )

        # Channel A: Translucent realistic raindrop shutter opacity (softly feathered, oscillating density)
        alpha = np.clip(
            shape_mask * (0.34 + 0.66 * np.power(cyl_z, 0.55)) * end_fade * head_bias * (0.72 + 0.28 * osc_wave),
            0.0, 1.0
        )

        m_valid = (alpha > 0.004).astype(np.float32)
        focus[:, ci * col_w:(ci + 1) * col_w, 0] = to_u8(nx * m_valid * 0.5 + 0.5)
        focus[:, ci * col_w:(ci + 1) * col_w, 1] = to_u8(ny * m_valid * 0.5 + 0.5)
        focus[:, ci * col_w:(ci + 1) * col_w, 2] = to_u8(opt_energy)
        focus[:, ci * col_w:(ci + 1) * col_w, 3] = to_u8(alpha)

        # Matching ultra-soft airy optical aperture bokeh (gentle translucent circle-of-confusion shimmer)
        y_bok = np.clip(Y, yb + 0.10, yt - 0.10)
        dy_b = (Y - y_bok) / 0.19
        dx_b = (X - cx * 0.3) / 0.46
        d_bok = np.sqrt(dx_b * dx_b + dy_b * dy_b)

        gauss = np.exp(-d_bok * d_bok * 3.1)
        soft_disk = 1.0 - smoothstep(0.42, 1.04, d_bok)
        ap_ring = np.exp(-np.power((d_bok - 0.65) / 0.18, 2.0)) * 0.24 * soft_disk
        b_fade = smoothstep(0.0, 0.18, s) * (1.0 - smoothstep(0.78, 1.0, s))

        b_alpha = np.clip((gauss * 0.34 + ap_ring * 0.20) * b_fade, 0.0, 0.42)
        b_energy = np.clip((gauss * 0.38 + ap_ring * 0.70) * b_fade * bright, 0.0, 1.0)
        b_nx = np.clip(dx_b * 0.42 * soft_disk, -1.0, 1.0)
        b_ny = np.clip(dy_b * 0.42 * soft_disk, -1.0, 1.0)
        bm = (b_alpha > 0.004).astype(np.float32)

        bokeh[:, ci * col_w:(ci + 1) * col_w, 0] = to_u8(b_nx * bm * 0.5 + 0.5)
        bokeh[:, ci * col_w:(ci + 1) * col_w, 1] = to_u8(b_ny * bm * 0.5 + 0.5)
        bokeh[:, ci * col_w:(ci + 1) * col_w, 2] = to_u8(b_energy)
        bokeh[:, ci * col_w:(ci + 1) * col_w, 3] = to_u8(b_alpha)

    save_rgba_png(os.path.join(TEX_OUT_DIR, "T_VRCRain_StreakAtlas.png"), focus)
    save_rgba_png(os.path.join(TEX_OUT_DIR, "T_VRCRain_BokehAtlas.png"), bokeh)

    os.makedirs(PREVIEW_DIR, exist_ok=True)
    save_rgba_png(os.path.join(PREVIEW_DIR, "T_VRCRain_StreakAtlas_V10_GargNayar.png"), focus)
    save_rgba_png(os.path.join(PREVIEW_DIR, "T_VRCRain_BokehAtlas_V10.png"), bokeh)
    print(f"[HOUDINI_RAIN_V10] Completed cleanly inside Houdini {hou.applicationVersionString()}!")


if __name__ == "__main__":
    bake_garg_nayar_rain_v10()
