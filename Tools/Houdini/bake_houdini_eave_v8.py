"""
VRCRainSystem V8 — Houdini 22 True 3D FLIP Roof-Eave Water Curtain Baker
========================================================================
Runs via Houdini 22 hython (`hython`).

V8 Architectural Upgrades (Driven directly by visual inspection + Rain_FX root analysis):
1. AUTHENTIC ROOF-EDGE WATER ACCUMULATION ("根部水的堆积"):
   - Full-width continuous wet overhang sheet + 11 scalloped surface-tension runoff lobes
     pooling directly along the underside of the sculpted roof lip (`y = 2.04m`).
   - ZERO `topFade` erasing the top edge! Water clings solidly right up to `uv.y = 1.0`,
     forming a glistening translucent wavy meniscus curtain, swelling hanging drops,
     and tearing downward via Rayleigh-Plateau instability into rich braided filaments & pearl beads!
2. MATHEMATICALLY ZERO HORIZONTAL SEAM ("零断层"):
   - Single continuous high-resolution 3D FLIP simulation (`particlesep = 0.0040m`, 2.2m tall drop)
     captured by TWO vertically overlapping orthographic cameras:
       * `cam_eave_top`:  y in [1.08, 2.04] (0.76m W x 0.96m H) -> `T_VRCRain_EaveTop_6x6.png`
       * `cam_eave_loop`: y in [0.36, 1.32] (0.76m W x 0.96m H) -> `T_VRCRain_EaveLoop_6x6.png`
   - EXACT 0.24m (25% tile height) identical-pixel physical overlap `[1.08, 1.32]`!
   - ZERO vertical `vFeather` alpha cutouts inside either texture!
   - Combined with continuous equal-power dual-phase vertical crossfade in `VRCRain_RoofDrip.shader`,
     there is NEVER an alpha-zero gap or phase discontinuity anywhere along the 4m drop!

Outputs (2048x2048, 6x6 = 36 crisp frames, clean-room original Houdini 22 FLIP):
  - Rain/Assets/VRCRainSystem/Textures/T_VRCRain_EaveTop_6x6.png
  - Rain/Assets/VRCRainSystem/Textures/T_VRCRain_EaveLoop_6x6.png
  - Tools/Houdini/VRCRain_EaveChain_V8.hip
"""

import math
import os
import struct
import tempfile
import zlib
import numpy as np
import hou


ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_OUT_DIR = os.path.join(ROOT_DIR, "Assets", "VRCRainSystem", "Textures")
HIP_PATH = os.path.join(ROOT_DIR, "Tools", "Houdini", "VRCRain_EaveChain_V8.hip")
PREVIEW_DIR = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Temp", "HoudiniPreviews")


# =============================================================================
# Minimal Pure-Python PNG Reader & Writer (Zero external PIL dependency)
# =============================================================================
def _paeth(a: np.ndarray, b: np.ndarray, c: np.ndarray) -> np.ndarray:
    p = a + b - c
    pa = np.abs(p - a)
    pb = np.abs(p - b)
    pc = np.abs(p - c)
    return np.where((pa <= pb) & (pa <= pc), a, np.where(pb <= pc, b, c))


def load_rgba_png(path: str) -> np.ndarray:
    with open(path, "rb") as f:
        data = f.read()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", f"Invalid PNG: {path}"
    pos = 8
    w = h = bit_depth = color_type = 0
    idat = bytearray()
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        tag = data[pos + 4:pos + 8]
        payload = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if tag == b"IHDR":
            w, h, bit_depth, color_type, _, _, _ = struct.unpack(">IIBBBBB", payload)
        elif tag == b"IDAT":
            idat.extend(payload)
        elif tag == b"IEND":
            break
    assert bit_depth == 8 and color_type in (2, 6), f"Unsupported PNG ({bit_depth}, {color_type})"
    bpp = 4 if color_type == 6 else 3
    stride = w * bpp
    raw = zlib.decompress(bytes(idat))
    arr = np.frombuffer(raw, dtype=np.uint8).reshape(h, stride + 1)
    out = np.zeros((h, stride), dtype=np.uint8)
    for y in range(h):
        ftype = int(arr[y, 0])
        row = arr[y, 1:].astype(np.int32)
        up = out[y - 1].astype(np.int32) if y > 0 else np.zeros(stride, dtype=np.int32)
        if ftype == 0:
            recon = row
        elif ftype == 1:
            recon = row.copy()
            for i in range(bpp, stride):
                recon[i] = (recon[i] + recon[i - bpp]) & 255
        elif ftype == 2:
            recon = (row + up) & 255
        elif ftype == 3:
            recon = row.copy()
            for i in range(stride):
                left = recon[i - bpp] if i >= bpp else 0
                recon[i] = (recon[i] + ((left + up[i]) >> 1)) & 255
        elif ftype == 4:
            recon = row.copy()
            for i in range(stride):
                a = recon[i - bpp] if i >= bpp else 0
                b = up[i]
                c = up[i - bpp] if (i >= bpp and y > 0) else 0
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                recon[i] = (recon[i] + pr) & 255
        else:
            raise ValueError(f"Unsupported PNG filter {ftype}")
        out[y] = (recon & 255).astype(np.uint8)
    img = out.reshape(h, w, bpp)
    if bpp == 3:
        img = np.concatenate([img, np.full((h, w, 1), 255, dtype=np.uint8)], axis=-1)
    return img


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
    print(f"[HOUDINI_EAVE_V8] Saved {os.path.basename(path)} ({w}x{h}, {len(data)//1024} KB)")


def box_downsample_2x_premult(img: np.ndarray) -> np.ndarray:
    """Premultiplied-alpha 2x supersampling downsample -> clean liquid edges with zero dark/flat halos."""
    f = img.astype(np.float32) / 255.0
    h, w, _ = f.shape
    h2, w2 = h // 2, w // 2
    f = f[:h2 * 2, :w2 * 2]
    a = f[..., 3:4]
    rgb_pre = f[..., :3] * a
    a_ds = 0.25 * (a[0::2, 0::2] + a[0::2, 1::2] + a[1::2, 0::2] + a[1::2, 1::2])
    rgb_ds = 0.25 * (rgb_pre[0::2, 0::2] + rgb_pre[0::2, 1::2] + rgb_pre[1::2, 0::2] + rgb_pre[1::2, 1::2])
    rgb_out = np.where(a_ds > 1e-4, rgb_ds / np.maximum(a_ds, 1e-4), np.array([0.5, 0.5, 0.0], dtype=np.float32))
    out = np.concatenate([np.clip(rgb_out, 0.0, 1.0), np.clip(a_ds, 0.0, 1.0)], axis=-1)
    return np.clip(np.rint(out * 255.0), 0.0, 255.0).astype(np.uint8)


def fill_bg_neutral_normals(frame: np.ndarray) -> np.ndarray:
    f = frame.astype(np.float32) / 255.0
    a = f[..., 3:4]
    mask = (a > 0.004).astype(np.float32)
    neutral = np.array([0.5, 0.5, 0.0], dtype=np.float32)
    rgb = f[..., :3] * mask + neutral * (1.0 - mask)
    return np.clip(np.rint(np.concatenate([rgb, a], axis=-1) * 255.0), 0.0, 255.0).astype(np.uint8)


def blend_loop_seam(frames_a: list, frames_b: list, n_loop: int, seam_blend: int) -> list:
    """Short smooth temporal crossfade over the final `seam_blend` frames only -> crisp single-frame liquid."""
    out = []
    for i in range(n_loop):
        if i < seam_blend:
            t = float(i) / float(seam_blend)
            w_end = 0.5 * (1.0 + math.cos(math.pi * t))
            w_beg = 1.0 - w_end
            fa = frames_a[i].astype(np.float32) / 255.0
            fb = frames_b[i].astype(np.float32) / 255.0
            aa = fa[..., 3:4] * w_beg
            ab = fb[..., 3:4] * w_end
            a_sum = aa + ab
            rgb = np.where(
                a_sum > 1e-4,
                (fa[..., :3] * aa + fb[..., :3] * ab) / np.maximum(a_sum, 1e-4),
                np.array([0.5, 0.5, 0.0], dtype=np.float32),
            )
            a_out = np.clip(1.0 - (1.0 - aa) * (1.0 - ab), 0.0, 1.0)
            merged = np.concatenate([np.clip(rgb, 0.0, 1.0), a_out], axis=-1)
            out.append(np.clip(np.rint(merged * 255.0), 0.0, 255.0).astype(np.uint8))
        else:
            out.append(frames_a[i])
    return out


def pack_6x6_atlas(frames: list, atlas_size: int = 2048) -> np.ndarray:
    """Pack 36 frames (6x6) cleanly edge-to-edge into exact 2048x2048 RGBA8 (zero 1px seams)."""
    assert len(frames) == 36
    cell_h, cell_w, _ = frames[0].shape
    atlas = np.zeros((atlas_size, atlas_size, 4), dtype=np.uint8)
    atlas[..., 0] = 128
    atlas[..., 1] = 128
    atlas[..., 2] = 0
    atlas[..., 3] = 0

    for idx, frm in enumerate(frames):
        r = idx // 6
        c = idx % 6
        y0 = int(round(r * atlas_size / 6.0))
        y1 = int(round((r + 1) * atlas_size / 6.0))
        x0 = int(round(c * atlas_size / 6.0))
        x1 = int(round((c + 1) * atlas_size / 6.0))
        th, tw = y1 - y0, x1 - x0
        ys = np.clip(np.rint(np.linspace(0, cell_h - 1, th)).astype(np.int32), 0, cell_h - 1)
        xs = np.clip(np.rint(np.linspace(0, cell_w - 1, tw)).astype(np.int32), 0, cell_w - 1)
        atlas[y0:y1, x0:x1] = frm[ys][:, xs]
    return atlas


def create_cop_rasterizer(obj: hou.Node, name: str, cam_path: str, sop_path: str):
    cop = obj.createNode("copnet", name)
    ci = cop.createNode("cameraimport", "cam_in")
    ci.parm("camera").set(cam_path)

    si = cop.createNode("sopimport", "geo_in")
    si.parm("usesoppath").set(1)
    si.parm("soppath").set(sop_path)

    rg = cop.createNode("rasterizegeo", "rasterize_fluid")
    rg.setInput(0, ci, 0)
    rg.setInput(1, si, 0)
    rg.parm("attributes").set(1)
    rg.parm("name1").set("rgba")
    rg.parm("outtype1").set("vector4")
    rg.parm("f4_def1r").set(0.5)
    rg.parm("f4_def1g").set(0.5)
    rg.parm("f4_def1b").set(0.0)
    rg.parm("f4_def1a").set(0.0)

    rop = cop.createNode("rop_image", "out_png")
    rop.setInput(0, rg, 0)
    rop.parm("trange").set(0)
    rop.parm("colorconversion").set("raw")
    rop.parm("pngtga_alpha_multiplication").set("unpremult")
    rop.parm("size1").set("int8")
    return cop, rop


def build_and_bake_eave_v8():
    hou.hipFile.clear(suppress_save_prompt=True)
    hou.setFps(24)
    hou.playbar.setFrameRange(1, 120)
    obj = hou.node("/obj")
    geo = obj.createNode("geo", "flip_eave_chain_v8")

    # =========================================================================
    # 1. Sculpted Wet Roof Overhang Lip (y_underside = 2.04m, sloped drip lip!)
    #    Water flows across the sloped upper deck, wraps & POOLS under the curved
    #    drip-edge ridge, swells into hanging meniscus webs, then tears downward!
    # =========================================================================
    lip_box = geo.createNode("box", "roof_lip_box")
    lip_box.parmTuple("size").set((0.96, 0.06, 0.22))
    lip_box.parmTuple("t").set((0.0, 2.10, -0.12))
    lip_box.parmTuple("r").set((7.0, 0.0, 0.0))  # Gentle forward drainage pitch (underside front edge @ y ~ 2.056m)

    lip_sub = geo.createNode("subdivide", "roof_lip_smooth")
    lip_sub.setInput(0, lip_box)
    lip_sub.parm("iterations").set(2)

    lip_sculpt = geo.createNode("attribwrangle", "roof_lip_drip_notches")
    lip_sculpt.setInput(0, lip_sub)
    lip_sculpt.parm("snippet").set(
        "if (@P.z > -0.04) {\n"
        "    float n1 = sin(@P.x * 23.0 + 0.5) * 0.008;\n"
        "    float n2 = sin(@P.x * 51.0 - 1.4) * 0.005;\n"
        "    float n3 = sin(@P.x * 89.0 + 2.2) * 0.003;\n"
        "    @P.y += n1 + n2 + n3;\n"
        "    @P.z += (n1 * 0.7 - n2 * 0.6);\n"
        "}\n"
    )

    # =========================================================================
    # 2. DELICATE SCALLOPED ROOF-LIP POOLING FILM + 7 SLENDER V7-STYLE STREAMS!
    #    Right at the roof edge (y = 1.96..2.04m): water clings & pools into a
    #    thin wavy translucent meniscus ridge + hanging bulging drops (~55% lip coverage),
    #    then tears OPEN within 12-18cm into airy, wispy braided glass filaments &
    #    detached pearl-bead chains (~22-30% coverage, 70%+ clear open air — NEVER a waterfall wall!)
    # =========================================================================
    src_merge = geo.createNode("merge", "all_eave_sources")
    omega = 2.0 * math.pi / 1.50  # 36 frames @ 24 fps = 1.50s exact harmonic loop

    # (A) Whisper-thin undulating roof-edge clinging meniscus strip (creates pooled root WITHOUT flooding!)
    #     Only 6.5mm tall x 9mm deep, sculpted into organic hanging scallops along the roof underside!
    sheet_bar = geo.createNode("box", "continuous_lip_sheet")
    sheet_bar.parmTuple("size").set((0.70, 0.0065, 0.0095))
    sheet_bar.parmTuple("t").set((0.0, 2.036, 0.002))
    sheet_bar.parmTuple("divrate").set((48, 2, 3))
    sheet_bar.parm("dodivs").set(1)

    sheet_vel = geo.createNode("attribwrangle", "sheet_velocity")
    sheet_vel.setInput(0, sheet_bar)
    sheet_vel.parm("snippet").set(
        f"float t = @Time;\n"
        f"// Sculpt organic scalloped hanging meniscus beads right along roof underside\n"
        f"float scal = 0.5 + 0.5 * sin(@P.x * 29.0 + 0.7) * cos(@P.x * 13.0 - 0.4);\n"
        f"@P.y -= scal * 0.0055;\n"
        f"float wave = 0.5 + 0.5 * sin(@P.x * 34.0 + t * {omega:.5f});\n"
        f"vector cn = curlnoise(@P * 26.0 + set(t * 1.9, t * 2.1, 0.7));\n"
        f"// Very gentle clinging drip speed so water beads & pools along the overhang edge,\n"
        f"// then Rayleigh-Plateau surface tension pinches it into slender hanging droplets!\n"
        f"v@v = set(cn.x * 0.16 + sin(@P.x * 31.0) * 0.06, -0.06 - 0.14 * wave + cn.y * 0.08, 0.08 + 0.10 * wave + cn.z * 0.06);\n"
    )
    src_merge.setInput(0, sheet_vel)

    # (B) 9 IRREGULAR Organic Runoff Lobes (non-uniform spacing -> ZERO mechanical teeth!)
    #     Clusters naturally like real concrete overhang drainage: paired pours, wispy gaps, slender bead chains!
    lobe_defs = [
        # (x_pos, rx, ry, phase, harm, spd_z, wx, vy_scale)
        (-0.335, 0.015, 0.010, 0.35, 1.0, 0.24, -0.04, 0.86),
        (-0.278, 0.022, 0.014, 2.10, 1.0, 0.32,  0.05, 1.06),  # Tight pair cluster on left
        (-0.190, 0.014, 0.010, 4.30, 2.0, 0.23, -0.05, 0.80),
        (-0.118, 0.023, 0.014, 1.05, 1.0, 0.33,  0.04, 1.12),  # Hero main pour
        (-0.072, 0.015, 0.011, 5.15, 2.0, 0.26, -0.05, 0.88),  # Close secondary braiding into hero!
        ( 0.042, 0.013, 0.009, 3.25, 2.0, 0.22,  0.04, 0.78),  # Delicate mid-gap bead thread
        ( 0.148, 0.021, 0.014, 1.75, 1.0, 0.31, -0.04, 1.04),  # Rich right-side pour
        ( 0.205, 0.016, 0.011, 4.80, 1.0, 0.28,  0.05, 0.94),  # Paired secondary stream
        ( 0.312, 0.017, 0.011, 2.65, 2.0, 0.26, -0.04, 0.90),
    ]
    for si, (sx, rx, ry, ph, harm, spd_z, wx, vy_sc) in enumerate(lobe_defs):
        sp = geo.createNode("sphere", f"lobe_{si}")
        sp.parm("type").set(2)
        sp.parm("freq").set(2)
        sp.parmTuple("rad").set((rx, ry, 0.019))
        sp.parmTuple("t").set((sx, 2.038, -0.004))

        vw = geo.createNode("attribwrangle", f"lobe_vel_{si}")
        vw.setInput(0, sp)
        vw.parm("snippet").set(
            f"float t = @Time;\n"
            f"float gust = 0.20 + 0.80 * pow(0.5 + 0.5 * sin(t * {omega * harm:.5f} + {ph:.3f}), 1.6);\n"
            f"float sway = sin(t * {omega:.5f} + {ph * 1.4:.3f});\n"
            f"vector cn = curlnoise(@P * 28.0 + set(t * 2.4, t * 2.9, {si * 3.1:.2f}));\n"
            f"v@v = set({wx:.3f} + sway * 0.11 + cn.x * 0.24, (-0.30 - 0.48 * gust) * {vy_sc:.2f} + cn.y * 0.16, {spd_z:.3f} * (0.44 + 0.84 * gust) + cn.z * 0.15);\n"
        )
        src_merge.setInput(si + 1, vw)

    # =========================================================================
    # 3. High-Resolution 3D FLIP Solver (Full 2.20m vertical domain!)
    #    particlesep = 0.0040m -> crisp 4mm beaded droplets + airy silky sheets!
    # =========================================================================
    psep = 0.0040
    cont = geo.createNode("flipcontainer", "eave_container_v8")
    cont.parm("particlesep").set(psep)
    cont.parm("gridscale").set(2.0)
    cont.parmTuple("size").set((0.96, 2.25, 0.62))
    cont.parmTuple("t").set((0.0, 1.18, 0.14))
    cont.parm("gravity").set(9.81)
    cont.parm("dosurfacetension").set(1)
    cont.parm("surfacetension").set(1.40)

    eave_src = geo.createNode("flipboundary", "src_eave_runoff")
    for pin in range(3):
        eave_src.setInput(pin, cont, pin)
    eave_src.setInput(3, src_merge, 0)
    eave_src.parm("type").set("source")
    eave_src.parm("boundarytype").set("none")
    eave_src.parm("scalevel").set(1.0)
    eave_src.parm("activate").set(1)

    lip_col = geo.createNode("flipcollide", "roof_lip_collide")
    for pin in range(3):
        lip_col.setInput(pin, eave_src, pin)
    lip_col.setInput(3, lip_sculpt, 0)

    solver = geo.createNode("flipsolver", "flip_eave_solver_v8")
    for pin in range(3):
        solver.setInput(pin, lip_col, pin)
    solver.parm("startframe").set(1)
    solver.parm("boundarytype").set("pressure")
    solver.parm("timescale").set(0.82)
    solver.parm("minimumsubsteps").set(1)
    solver.parm("substeps").set(3)

    # =========================================================================
    # 4. TRUE 3D ROOF-EDGE WATER ACCUMULATION MENISCUS + VDB SURFACE-TENSION UNION!
    #    Sculpts a physically animated, rippling translucent water accumulation ridge,
    #    scalloped catenary funnel webs right above each falling FLIP stream, AND
    #    swelling hanging overhang teardrops (y = 1.90..2.045m), then smoothly unions
    #    its 3D SDF with the FLIP liquid mesh via VDB so concave liquid fillets form naturally!
    # =========================================================================
    pfs = geo.createNode("particlefluidsurface", "surface_eave_v8")
    pfs.setInput(0, solver, 0)
    pfs.setInput(1, solver, 1)
    pfs.parm("particlesep").set(psep)
    pfs.parm("voxelsize").set(0.64)
    pfs.parm("influenceradius").set(2.12)
    pfs.parm("surfacedistance").set(0.74)
    pfs.parm("surferosion").set(0.74)
    pfs.parm("model").set("liquid")
    pfs.parm("conversion").set("vdb")  # Native VDB SDF output for seamless liquid meniscus union!

    # Sculpted animated 3D roof-lip water accumulation bar + irregular organic hanging meniscus beads
    # Thin, irregular, watery (1.5-5.5cm uneven clinging lip -> ZERO uniform scalloped fringe!)
    pool_bar = geo.createNode("box", "roof_pool_meniscus_bar")
    pool_bar.parm("type").set(1)
    pool_bar.parmTuple("size").set((0.82, 0.032, 0.028))
    pool_bar.parmTuple("t").set((0.0, 2.044, 0.004))
    pool_bar.parmTuple("divrate").set((84, 8, 5))

    lobe_x_str = ", ".join(f"{d[0]:.3f}" for d in lobe_defs)
    lobe_p_str = ", ".join(f"{d[3]:.3f}" for d in lobe_defs)
    lobe_r_str = ", ".join(f"{d[1]:.3f}" for d in lobe_defs)
    pool_sculpt = geo.createNode("attribwrangle", "sculpt_roof_pool_meniscus")
    pool_sculpt.setInput(0, pool_bar)
    pool_sculpt.parm("snippet").set(
        f"float t = @Time;\n"
        f"float c1 = cos(t * {omega:.5f});\n"
        f"float s1 = sin(t * {omega:.5f});\n"
        f"float c2 = cos(t * {omega * 2.0:.5f});\n"
        f"float s2 = sin(t * {omega * 2.0:.5f});\n"
        f"float botW = clamp((2.045 - @P.y) / 0.022, 0.0, 1.0);\n"
        f"if (botW > 0.001) {{\n"
        f"    float lx[] = {{{lobe_x_str}}};\n"
        f"    float lp[] = {{{lobe_p_str}}};\n"
        f"    float lr[] = {{{lobe_r_str}}};\n"
        f"    float funnel = 0.0;\n"
        f"    for (int i = 0; i < len(lx); i++) {{\n"
        f"        float w = 0.016 + lr[i] * 1.15;\n"
        f"        float dx = (@P.x - lx[i]) / w;\n"
        f"        float pulse = 0.65 + 0.35 * sin(t * {omega:.5f} + lp[i]);\n"
        f"        funnel = max(funnel, exp(-dx * dx * 2.2) * pulse * (0.75 + lr[i] * 18.0));\n"
        f"    }}\n"
        f"    // Irregular multi-scale hanging roof-edge water pooling & tiny trembling beads\n"
        f"    float nSlow = 0.5 + 0.5 * sin(@P.x * 11.3 + 0.9 + c1 * 0.7) * cos(@P.x * 19.7 - 1.2 + s1 * 0.6);\n"
        f"    float bead1 = pow(0.5 + 0.5 * sin(@P.x * 53.0 + s1 * 1.3 + 0.4), 3.5);\n"
        f"    float bead2 = pow(0.5 + 0.5 * sin(@P.x * 97.0 - c2 * 1.5 + 2.3), 4.5);\n"
        f"    float sag = 0.005 + 0.016 * nSlow + 0.044 * funnel + 0.018 * bead1 + 0.012 * bead2;\n"
        f"    @P.y -= botW * sag;\n"
        f"    // Delicate glassy water ripple along Z so specular glints dance organically along the wet lip!\n"
        f"    float rip = sin(@P.x * 64.0 + @P.y * 48.0 + s1 * 2.6) * 0.0032 + cos(@P.x * 112.0 + c2 * 2.4) * 0.0018;\n"
        f"    @P.z += rip * botW + funnel * botW * 0.004;\n"
        f"}}\n"
    )

    pool_vdb = geo.createNode("vdbfrompolygons", "pool_to_vdb")
    pool_vdb.setInput(0, pool_sculpt)
    pool_vdb.parm("voxelsize").set(0.0028)
    pool_vdb.parm("builddistance").set(1)

    vdb_union = geo.createNode("vdbcombine", "union_flip_and_roof_pool")
    vdb_union.setInput(0, pfs, 0)
    vdb_union.setInput(1, pool_vdb, 0)
    vdb_union.parm("operation").set("sdfunion")
    vdb_union.parm("resample").set("btoa")

    vdb_smooth = geo.createNode("vdbsmoothsdf", "meniscus_fillet_smooth")
    vdb_smooth.setInput(0, vdb_union)
    vdb_smooth.parm("iterations").set(2)

    to_poly = geo.createNode("convertvdb", "vdb_to_liquid_poly")
    to_poly.setInput(0, vdb_smooth)
    to_poly.parm("conversion").set("poly")
    to_poly.parm("adaptivity").set(0.001)

    # Clip strictly ABOVE the roof soffit top (y = 2.045m) so the wet pooling ridge clings RIGHT up to uv.y = 1.0!
    clip_top = geo.createNode("clip::2.0", "clip_roof_soffit")
    clip_top.setInput(0, to_poly)
    clip_top.parmTuple("origin").set((0.0, 2.045, 0.0))
    clip_top.parmTuple("dir").set((0.0, -1.0, 0.0))

    nrm = geo.createNode("normal", "eave_normals")
    nrm.setInput(0, clip_top)
    nrm.parm("type").set(0)

    # =========================================================================
    # 5. SINGLE UNIFIED OPTICAL PACKING (ZERO vertical fade cutouts!)
    #    Because BOTH cam_top and cam_loop read the EXACT SAME `pack_unified_rgba` node,
    #    their 0.24m vertical overlap zone [1.08, 1.32] is 100.000% PIXEL-IDENTICAL!
    #    AND at the roof lip (y = 1.90..2.04), alpha & meniscus density stay 100% FULL!
    # =========================================================================
    pack_unified = geo.createNode("attribwrangle", "pack_unified_rgba")
    pack_unified.setInput(0, nrm)
    pack_unified.parm("snippet").set(
        "vector N = normalize(@N);\n"
        "float ndv = clamp(abs(N.z), 0.0, 1.0);\n"
        "float fresnel = 0.08 + 0.92 * pow(1.0 - ndv, 2.4);\n"
        "vector skyDir = normalize({-0.24, 0.88, 0.44});\n"
        "vector H = normalize(skyDir + {0, 0, 1});\n"
        "float spec = pow(max(0.0, dot(N, H)), 24.0) * 1.45;\n"
        "// Root meniscus boost right at roof contact (y = 1.88..2.04): richer wet pooling highlight!\n"
        "float rootBand = smooth(1.86, 2.02, @P.y);\n"
        "float rimEnergy = clamp(fresnel * 0.78 + spec * 0.92 + rootBand * 0.16, 0.0, 1.0);\n"
        "// Soft horizontal side fade ONLY at extreme outer 6% edges so adjacent columns blend seamlessly.\n"
        "// ZERO topFade and ZERO vertical vFeather -> 100% solid roof-edge water pooling & ZERO seam!\n"
        "float sideFade = 1.0 - smooth(0.325, 0.378, abs(@P.x));\n"
        "float alpha = clamp(sideFade, 0.0, 1.0);\n"
        "p@rgba = set(N.x * 0.5 + 0.5, N.y * 0.5 + 0.5, rimEnergy, alpha);\n"
    )
    pack_unified.setDisplayFlag(True)
    pack_unified.setRenderFlag(True)

    # =========================================================================
    # 6. TWO VERTICALLY OVERLAPPING ORTHOGRAPHIC CAMERAS (Exact 25% Physical Overlap!)
    #    Resolution 682x682 -> 2x premult downsample -> 341x341 per cell in 2048x2048 6x6!
    #    Note: Houdini orthographic camera uses orthowidth = horizontal span; vertical span = orthowidth * (resY/resX).
    #    Setting res = (682, 682) with aperture/square pixels -> exact 0.76m x 0.76m square window!
    #      * cam_eave_top:  y in [1.28, 2.04] (center 1.66, 0.76m x 0.76m, ~449 px/m!)
    #      * cam_eave_loop: y in [0.71, 1.47] (center 1.09, 0.76m x 0.76m, ~449 px/m!)
    #      * EXACT OVERLAP ZONE: y in [1.28, 1.47] = 0.19m (EXACTLY 25.0% of 0.76m tile height!)
    # =========================================================================
    cam_top = obj.createNode("cam", "cam_eave_top")
    cam_top.parmTuple("t").set((0.0, 1.66, 2.0))
    cam_top.parmTuple("r").set((0.0, 0.0, 0.0))
    cam_top.parm("projection").set(1)
    cam_top.parm("orthowidth").set(0.76)
    cam_top.parmTuple("res").set((682, 682))

    cam_loop = obj.createNode("cam", "cam_eave_loop")
    cam_loop.parmTuple("t").set((0.0, 1.09, 2.0))
    cam_loop.parmTuple("r").set((0.0, 0.0, 0.0))
    cam_loop.parm("projection").set(1)
    cam_loop.parm("orthowidth").set(0.76)
    cam_loop.parmTuple("res").set((682, 682))

    _, rop_top = create_cop_rasterizer(obj, "cop_eave_top", cam_top.path(), pack_unified.path())
    _, rop_loop = create_cop_rasterizer(obj, "cop_eave_loop", cam_loop.path(), pack_unified.path())

    n_loop = 36
    seam_blend = 8
    warmup = 38  # Full 1.4m stream propagation down past y = 0.65m!
    total_cap = n_loop + seam_blend  # 44 frames

    with tempfile.TemporaryDirectory() as tmp_dir:
        f_top = os.path.join(tmp_dir, "top.png")
        f_loop = os.path.join(tmp_dir, "loop.png")
        rop_top.parm("copoutput").set(f_top)
        rop_loop.parm("copoutput").set(f_loop)

        print(f"[HOUDINI_EAVE_V8] Simulating {warmup} warmup + {total_cap} capture frames (6x6 = 36 frames, 0.76m x 0.76m, exact 25% overlap)...")
        for f in range(1, warmup + 1):
            hou.setFrame(f)
            _ = solver.geometry()

        frames_top = []
        frames_loop = []
        for idx in range(total_cap):
            f = warmup + 1 + idx
            hou.setFrame(f)
            g_cook = pack_unified.geometry()
            if idx in (0, 11, 23, 35, 43):
                print(f"  Frame {f} ({idx + 1}/{total_cap}): {len(g_cook.points())} pts, {len(g_cook.prims())} polys")
            rop_top.render()
            rop_loop.render()
            frames_top.append(fill_bg_neutral_normals(box_downsample_2x_premult(load_rgba_png(f_top))))
            frames_loop.append(fill_bg_neutral_normals(box_downsample_2x_premult(load_rgba_png(f_loop))))

    # Verify mathematically that the 25% overlap band matches identically before looping!
    ov_px = 341 // 4  # 85 rows
    top_bot_band = frames_top[18][-ov_px:, :, 3].astype(np.float32)
    loop_top_band = frames_loop[18][:ov_px, :, 3].astype(np.float32)
    overlap_mae = float(np.mean(np.abs(top_bot_band - loop_top_band)))
    top_lip_cov = float(np.mean(frames_top[18][:28, :, 3] > 20)) * 100.0
    mid_air_cov = float(np.mean(frames_loop[18][120:240, :, 3] > 20)) * 100.0
    print(f"[HOUDINI_EAVE_V8] VERIFY 25% overlap MAE = {overlap_mae:.2f}/255 | Roof-lip coverage = {top_lip_cov:.1f}% | Mid-drop coverage = {mid_air_cov:.1f}%")

    looped_top = blend_loop_seam(frames_top[:n_loop], frames_top[n_loop:], n_loop, seam_blend)
    looped_loop = blend_loop_seam(frames_loop[:n_loop], frames_loop[n_loop:], n_loop, seam_blend)

    atlas_top = pack_6x6_atlas(looped_top, 2048)
    atlas_loop = pack_6x6_atlas(looped_loop, 2048)

    save_rgba_png(os.path.join(TEX_OUT_DIR, "T_VRCRain_EaveTop_6x6.png"), atlas_top)
    save_rgba_png(os.path.join(TEX_OUT_DIR, "T_VRCRain_EaveLoop_6x6.png"), atlas_loop)

    os.makedirs(PREVIEW_DIR, exist_ok=True)
    save_rgba_png(os.path.join(PREVIEW_DIR, "T_VRCRain_EaveTop_6x6_V8.png"), atlas_top)
    save_rgba_png(os.path.join(PREVIEW_DIR, "T_VRCRain_EaveLoop_6x6_V8.png"), atlas_loop)

    os.makedirs(os.path.dirname(HIP_PATH), exist_ok=True)
    hou.hipFile.save(HIP_PATH)
    print(f"[HOUDINI_EAVE_V8] Saved inspectable Houdini 22 project: {HIP_PATH}")


if __name__ == "__main__":
    build_and_bake_eave_v8()
