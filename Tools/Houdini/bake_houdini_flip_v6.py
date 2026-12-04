"""
VRCRainSystem V6.1 — REAL Houdini 22 FLIP Fluid + ParticleFluidSurface + Copernicus Baker
==========================================================================================
Refined after visual inspection of V6.0 raw FLIP renders:
1. T_VRCRain_FlipSplash_8x4.png (2048x1024, 8x4 = 32 frames @ 256x256, 2x supersampled)
   - High-Weber shallow-puddle FLIP impact: razor-thin delicate flaring liquid crown +
     crisp flying spray droplets + clean rebound jet (ZERO thick volcano mound!).
   - Uses geometry v@v (boundarytype='none') so asymmetric curl velocity creates natural
     scalloped tendrils and detaching droplets; tighter clip + wider framing (zero border touch!).

2. T_VRCRain_FlipEave_8x4.png   (2048x2048, 8x4 = 32 seamless looping frames @ 256x512)
   - REAL 3D FLIP rainwater spilling over a physically notched, sloped roof-eave lip collider!
   - Turbulent pulsing sheet runoff (boundarytype='none' preserving full VEX curlnoise v@v)
     breaks via gravity + surface tension into lacy organic ribbons, varying heavy & fine
     pouring streams, twisting threads, and falling droplet chains — ZERO stiff parallel pipes!

3. Tools/Houdini/VRCRain_FLIP_V6.hip — full inspectable Houdini 22 FLIP scene!
"""

import os
import struct
import sys
import tempfile
import zlib
import numpy as np
import hou


ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_OUT_DIR = os.path.join(ROOT_DIR, "Assets", "VRCRainSystem", "Textures")
HIP_OUT_PATH = os.path.join(ROOT_DIR, "Tools", "Houdini", "VRCRain_FLIP_V6.hip")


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
    print(f"[HOUDINI_FLIP] Saved {os.path.basename(path)} ({w}x{h}, {len(data)//1024} KB)")


def load_rgba_png(path: str) -> np.ndarray:
    """Lossless RGBA8/RGBA16 PNG decoder for Copernicus rop_image outputs."""
    data = open(path, "rb").read()
    pos = 8
    idat = b""
    w = h = bit_depth = color_type = 0
    while pos < len(data):
        ln = struct.unpack(">I", data[pos:pos + 4])[0]
        tag = data[pos + 4:pos + 8]
        payload = data[pos + 8:pos + 8 + ln]
        if tag == b"IHDR":
            w, h, bit_depth, color_type = struct.unpack(">IIBB", payload[:10])
        elif tag == b"IDAT":
            idat += payload
        pos += 12 + ln

    raw = zlib.decompress(idat)
    ch = 4 if color_type == 6 else (3 if color_type == 2 else 1)
    bpp = ch * (bit_depth // 8)
    stride = w * bpp
    buf = np.frombuffer(raw, dtype=np.uint8).reshape(h, stride + 1)
    out = np.zeros((h, stride), dtype=np.uint8)
    for y in range(h):
        ftype = int(buf[y, 0])
        row = buf[y, 1:].astype(np.int32)
        if ftype == 0:
            recon = row
        elif ftype == 1:
            recon = row.copy()
            for i in range(bpp, stride):
                recon[i] = (recon[i] + recon[i - bpp]) & 255
        elif ftype == 2:
            prev = out[y - 1].astype(np.int32) if y > 0 else np.zeros(stride, dtype=np.int32)
            recon = (row + prev) & 255
        elif ftype == 3:
            prev = out[y - 1].astype(np.int32) if y > 0 else np.zeros(stride, dtype=np.int32)
            recon = row.copy()
            for i in range(stride):
                left = recon[i - bpp] if i >= bpp else 0
                recon[i] = (recon[i] + ((left + prev[i]) >> 1)) & 255
        elif ftype == 4:
            prev = out[y - 1].astype(np.int32) if y > 0 else np.zeros(stride, dtype=np.int32)
            recon = row.copy()
            for i in range(stride):
                a = recon[i - bpp] if i >= bpp else 0
                b = prev[i]
                c = prev[i - bpp] if i >= bpp else 0
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                recon[i] = (recon[i] + pr) & 255
        else:
            recon = row
        out[y] = recon.astype(np.uint8)

    if bit_depth == 16:
        arr = out.view(">u2").reshape(h, w, ch)
        arr = (arr >> 8).astype(np.uint8)
    else:
        arr = out.reshape(h, w, ch)
    if ch == 3:
        arr = np.concatenate([arr, np.full((h, w, 1), 255, dtype=np.uint8)], axis=-1)
    return arr


def downsample_2x_premult(img: np.ndarray) -> np.ndarray:
    """2x anti-aliased box downsample preserving crisp alpha-weighted normals & rim specular."""
    f = img.astype(np.float32) / 255.0
    a = f[..., 3:4]
    rgb_pre = f[..., :3] * a
    a_ds = 0.25 * (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2])
    rgb_pre_ds = 0.25 * (rgb_pre[0::2, 0::2] + rgb_pre[1::2, 0::2] + rgb_pre[0::2, 1::2] + rgb_pre[1::2, 1::2])
    rgb_ds = np.where(a_ds > 1e-4, rgb_pre_ds / np.maximum(a_ds, 1e-4), np.array([0.5, 0.5, 0.0], dtype=np.float32))
    out = np.concatenate([np.clip(rgb_ds, 0.0, 1.0), np.clip(a_ds, 0.0, 1.0)], axis=-1)
    return np.clip(np.rint(out * 255.0), 0, 255).astype(np.uint8)


def create_cop_rasterizer(obj: hou.Node, name: str, cam_path: str, sop_path: str):
    """Creates a Houdini 22 Copernicus 3D mesh rasterizer outputting linear raw RGBA."""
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


# =============================================================================
# SIMULATION 1: DELICATE HIGH-WEBER 3D HOUDINI FLIP RAINDROP SPLASH CROWN
# =============================================================================
def simulate_and_bake_flip_splash(obj: hou.Node, tmp_dir: str) -> None:
    print("[HOUDINI_FLIP] 1/2 Building DELICATE High-Weber 3D FLIP Ground Raindrop Splash...")
    geo = obj.createNode("geo", "flip_ground_splash")

    # Fine particlesep=0.0036 + shallow 2cm puddle -> crisp delicate thin crown + spraying droplets!
    psep = 0.0036
    cont = geo.createNode("flipcontainer", "splash_container")
    cont.parm("particlesep").set(psep)
    cont.parm("gridscale").set(2.0)
    cont.parmTuple("size").set((0.44, 0.34, 0.44))
    cont.parmTuple("t").set((0.0, 0.17, 0.0))
    cont.parm("gravity").set(9.81)
    cont.parm("dosurfacetension").set(1)
    cont.parm("surfacetension").set(0.35)

    # Shallow 2.0cm puddle film (y = 0.002..0.022) -> prevents thick volcano mound!
    pool_box = geo.createNode("box", "puddle_pool")
    pool_box.parmTuple("size").set((0.40, 0.020, 0.40))
    pool_box.parmTuple("t").set((0.0, 0.012, 0.0))

    pool_src = geo.createNode("flipboundary", "src_puddle")
    for pin in range(3):
        pool_src.setInput(pin, cont, pin)
    pool_src.setInput(3, pool_box, 0)
    pool_src.parm("type").set("source")
    pool_src.parm("boundarytype").set("none")
    pool_src.parm("activate").setExpression("$F == 1")

    # Crisp fast raindrop (rad=0.0155m) with symmetric high-speed impact + subtle scalloped radial curl!
    drop_sp = geo.createNode("sphere", "falling_raindrop")
    drop_sp.parm("type").set(2)
    drop_sp.parm("freq").set(3)
    drop_sp.parmTuple("rad").set((0.0155, 0.0175, 0.0155))
    drop_sp.parmTuple("t").set((0.0, 0.036, 0.0))

    drop_vel = geo.createNode("attribwrangle", "drop_impact_vel")
    drop_vel.setInput(0, drop_sp)
    drop_vel.parm("snippet").set(
        "float ang = atan2(@P.z, @P.x);\n"
        "float scallop = 1.0 + 0.16 * sin(ang * 7.0 + 0.4) + 0.10 * cos(ang * 11.0 - 1.1);\n"
        "vector radDir = normalize(set(@P.x, 0.0, @P.z) + {1e-5, 0, 0});\n"
        "vector cn = curlnoise(@P * 85.0 + {2.1, 0.7, 3.4});\n"
        "v@v = set(radDir.x * 1.35 * scallop + cn.x * 0.45, -10.8 + cn.y * 0.6, radDir.z * 1.35 * scallop + cn.z * 0.45);\n"
    )

    drop_src = geo.createNode("flipboundary", "src_raindrop")
    for pin in range(3):
        drop_src.setInput(pin, pool_src, pin)
    drop_src.setInput(3, drop_vel, 0)
    drop_src.parm("type").set("source")
    drop_src.parm("boundarytype").set("none")  # Preserve exact VEX v@v!
    drop_src.parm("scalevel").set(1.0)
    drop_src.parm("activate").setExpression("$F == 1")

    # Solid collision basin
    basin_parts = geo.createNode("merge", "basin_collider_geo")
    col_defs = [
        ("col_floor", (0.50, 0.04, 0.50), (0.0, -0.018, 0.0)),
        ("col_wall_px", (0.04, 0.14, 0.50), (0.22, 0.05, 0.0)),
        ("col_wall_nx", (0.04, 0.14, 0.50), (-0.22, 0.05, 0.0)),
        ("col_wall_pz", (0.50, 0.14, 0.04), (0.0, 0.05, 0.22)),
        ("col_wall_nz", (0.50, 0.14, 0.04), (0.0, 0.05, -0.22)),
    ]
    for ci, (cname, csize, cpos) in enumerate(col_defs):
        cb = geo.createNode("box", cname)
        cb.parmTuple("size").set(csize)
        cb.parmTuple("t").set(cpos)
        basin_parts.setInput(ci, cb)

    col_node = geo.createNode("flipcollide", "basin_collide")
    for pin in range(3):
        col_node.setInput(pin, drop_src, pin)
    col_node.setInput(3, basin_parts, 0)

    # Real FLIP Fluid Solver!
    solver = geo.createNode("flipsolver", "flip_splash_solver")
    for pin in range(3):
        solver.setInput(pin, col_node, pin)
    solver.parm("startframe").set(1)
    solver.parm("boundarytype").set("velocity")
    solver.parm("timescale").set(0.32)
    solver.parm("minimumsubsteps").set(2)
    solver.parm("substeps").set(4)

    # Delicate thin-sheet liquid surfacing (tight radius + high erosion -> crisp thin crown & droplets!)
    pfs = geo.createNode("particlefluidsurface", "surface_splash")
    pfs.setInput(0, solver, 0)
    pfs.setInput(1, solver, 1)
    pfs.parm("particlesep").set(psep)
    pfs.parm("voxelsize").set(0.62)
    pfs.parm("influenceradius").set(1.98)
    pfs.parm("surfacedistance").set(0.72)
    pfs.parm("surferosion").set(0.84)
    pfs.parm("model").set("liquid")
    pfs.parm("conversion").set("poly")

    # Clip cleanly above the 2.2cm resting puddle surface (y=0.0285m removes all heavy flat base bulge!)
    clip = geo.createNode("clip::2.0", "clip_above_puddle")
    clip.setInput(0, pfs)
    clip.parmTuple("origin").set((0.0, 0.0285, 0.0))
    clip.parmTuple("dir").set((0.0, 1.0, 0.0))

    nrm = geo.createNode("normal", "compute_normals")
    nrm.setInput(0, clip)
    nrm.parm("type").set(0)

    pack = geo.createNode("attribwrangle", "pack_water_rgba")
    pack.setInput(0, nrm)
    pack.parm("snippet").set(
        "vector camPos = {0.0, 0.195, 0.50};\n"
        "vector target = {0.0, 0.095, 0.0};\n"
        "vector camFwd = normalize(target - camPos);\n"
        "vector camRight = normalize(cross(camFwd, {0, 1, 0}));\n"
        "vector camUp = normalize(cross(camRight, camFwd));\n"
        "vector N = normalize(@N);\n"
        "float nx = dot(N, camRight);\n"
        "float ny = dot(N, camUp);\n"
        "float nz = dot(N, -camFwd);\n"
        "float ndv = clamp(abs(nz), 0.0, 1.0);\n"
        "float fresnel = 0.06 + 0.94 * pow(1.0 - ndv, 2.7);\n"
        "vector skyDir = normalize({-0.26, 0.91, 0.32});\n"
        "vector H = normalize(skyDir - camFwd);\n"
        "float spec = pow(max(0.0, dot(N, H)), 28.0) * 1.40;\n"
        "float baseFade = smooth(0.0285, 0.040, @P.y);\n"
        "float rad = length(set(@P.x, 0.0, @P.z));\n"
        "float edgeFade = 1.0 - smooth(0.140, 0.172, rad);\n"
        "float rimEnergy = clamp(fresnel * 0.84 + spec * 0.96, 0.0, 1.0);\n"
        "float alpha = clamp(baseFade * edgeFade, 0.0, 1.0);\n"
        "p@rgba = set(nx * 0.5 + 0.5, ny * 0.5 + 0.5, rimEnergy, alpha);\n"
    )
    pack.setDisplayFlag(True)
    pack.setRenderFlag(True)

    # Wider orthographic camera (orthowidth=0.34) -> ZERO cropping on edges!
    cam = obj.createNode("cam", "cam_flip_splash")
    cam.parmTuple("t").set((0.0, 0.195, 0.50))
    cam.parmTuple("r").set((-11.3, 0.0, 0.0))
    cam.parm("projection").set(1)
    cam.parm("orthowidth").set(0.34)
    cam.parmTuple("res").set((512, 512))

    _, rop = create_cop_rasterizer(obj, "cop_splash_baker", cam.path(), pack.path())

    cols, rows = 8, 4
    cell = 256
    atlas = np.zeros((rows * cell, cols * cell, 4), dtype=np.uint8)
    frame_png = os.path.join(tmp_dir, "splash_frame.png")
    rop.parm("copoutput").set(frame_png)

    # Capture frames 2..33 (32 crisp high-speed frames!)
    for idx in range(cols * rows):
        f = 2 + idx
        hou.setFrame(f)
        g_cook = pack.geometry()
        if idx in (0, 5, 12, 20, 27, 31):
            bb = g_cook.boundingBox() if len(g_cook.points()) > 0 else None
            max_y = bb.maxvec()[1] if bb else 0.0
            print(f"[HOUDINI_FLIP] Splash frame {f:2d} (idx {idx:2d}): {len(g_cook.points()):6d} pts, {len(g_cook.prims()):6d} polys, maxY={max_y:.4f}")
        rop.render()
        hi = load_rgba_png(frame_png)
        lo = downsample_2x_premult(hi)
        # Clean gradual dissipate over final 6 frames so splash melts gracefully back into puddle!
        if idx >= 26:
            fade = (32 - idx) / 6.0
            fade = fade * fade * (3.0 - 2.0 * fade)
            lo = lo.copy()
            lo[..., 3] = np.clip(np.rint(lo[..., 3].astype(np.float32) * fade), 0, 255).astype(np.uint8)
        rr, cc = idx // cols, idx % cols
        atlas[rr * cell:(rr + 1) * cell, cc * cell:(cc + 1) * cell] = lo

    out_path = os.path.join(TEX_OUT_DIR, "T_VRCRain_FlipSplash_8x4.png")
    save_rgba_png(out_path, atlas)


# =============================================================================
# SIMULATION 2: SLENDER DELICATE 3D HOUDINI FLIP ROOF-EAVE RUNOFF STREAMS!
# (Realistic 1.2-2.8cm roof-edge pouring threads & breaking pearl droplet chains —
#  ZERO thick Niagara-Falls fire hoses!)
# =============================================================================
def simulate_and_bake_flip_eave(obj: hou.Node, tmp_dir: str) -> None:
    print("[HOUDINI_FLIP] 2/2 Building SLENDER Delicate 3D FLIP Roof-Eave Runoff Streams...")
    geo = obj.createNode("geo", "flip_eave_stream")

    # 1. Subtle notched roof drip-lip collider (thin realistic architectural overhang edge)
    lip_grid = geo.createNode("box", "roof_lip_raw")
    lip_grid.parmTuple("size").set((1.15, 0.024, 0.16))
    lip_grid.parmTuple("divrate").set((48, 2, 8))
    lip_grid.parm("dodivs").set(1)
    lip_grid.parmTuple("t").set((0.0, 2.66, -0.08))

    lip_sculpt = geo.createNode("attribwrangle", "sculpt_notched_lip")
    lip_sculpt.setInput(0, lip_grid)
    lip_sculpt.parm("snippet").set(
        "float z01 = clamp((@P.z + 0.16) / 0.16, 0.0, 1.0);\n"
        "@P.y -= z01 * 0.042;\n"
        "float ch = 0.008 * sin(@P.x * 16.0 + 0.4) + 0.006 * cos(@P.x * 31.0 - 0.9);\n"
        "@P.y += ch * z01;\n"
        "if (z01 > 0.78) { @P.z += 0.014 * sin(@P.x * 24.0 + 0.6); }\n"
    )

    # 2. Slender realistic roof drip spouts & fine breaking threads (rad = 0.009..0.017m!)
    # Exact 32-frame harmonic period omega = 2*pi / (32 / 24s) for seamless organic pulsing!
    omega = 2.0 * 3.14159265 / (32.0 / 24.0)
    src_merge = geo.createNode("merge", "merge_runoff_spouts")
    # 6 uneven natural drip points clustered organically (varied thickness from hairline trickle to slender stream)
    spout_defs = [
        # (x_pos, rad_x, rad_y, phase, harm, spd_z, wind_x)
        (-0.36, 0.014, 0.012, 0.00, 1.0, 0.36, 0.07),
        (-0.23, 0.009, 0.009, 2.25, 2.0, 0.24, 0.04),
        (-0.07, 0.018, 0.014, 1.10, 1.0, 0.44, 0.09),
        ( 0.04, 0.010, 0.010, 4.15, 2.0, 0.28, 0.05),
        ( 0.21, 0.015, 0.012, 2.75, 1.0, 0.38, 0.08),
        ( 0.35, 0.011, 0.010, 5.10, 2.0, 0.30, 0.06),
    ]
    for si, (sx, rx, ry, ph, harm, spd_z, wx) in enumerate(spout_defs):
        sp = geo.createNode("sphere", f"runoff_spout_{si}")
        sp.parm("type").set(2)
        sp.parm("freq").set(2)
        sp.parmTuple("rad").set((rx, ry, 0.022))
        sp.parmTuple("t").set((sx, 2.70, -0.07))

        vw = geo.createNode("attribwrangle", f"runoff_vel_{si}")
        vw.setInput(0, sp)
        vw.parm("snippet").set(
            f"float t = @Time;\n"
            f"// Strong pulsing modulation makes streams pinch into graceful pearl droplet chains!\n"
            f"float gust = 0.20 + 0.80 * pow(0.5 + 0.5 * sin(t * {omega * harm:.5f} + {ph:.3f}), 1.6);\n"
            f"float sway = sin(t * {omega:.5f} + {ph * 1.3:.3f});\n"
            f"vector cn = curlnoise(@P * 22.0 + set(t * 2.4, t * 3.1, {si * 2.7:.2f}));\n"
            f"v@v = set({wx:.3f} + sway * 0.14 + cn.x * 0.26, -0.45 - 0.55 * gust + cn.y * 0.22, {spd_z:.3f} * (0.45 + 0.80 * gust) + cn.z * 0.18);\n"
        )
        src_merge.setInput(si, vw)

    # 3. High-resolution slender FLIP Container (particlesep=0.0056 + strong surface tension -> crisp fine beads!)
    psep = 0.0056
    cont = geo.createNode("flipcontainer", "eave_container")
    cont.parm("particlesep").set(psep)
    cont.parm("gridscale").set(2.0)
    cont.parmTuple("size").set((1.45, 2.95, 0.85))
    cont.parmTuple("t").set((0.04, 1.46, 0.16))
    cont.parm("gravity").set(9.81)
    cont.parm("dosurfacetension").set(1)
    cont.parm("surfacetension").set(1.35)  # Strong Rayleigh-Plateau pinching into glistening falling droplets!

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

    # 4. Real FLIP Fluid Solver!
    solver = geo.createNode("flipsolver", "flip_eave_solver")
    for pin in range(3):
        solver.setInput(pin, lip_col, pin)
    solver.parm("startframe").set(1)
    solver.parm("boundarytype").set("pressure")
    solver.parm("timescale").set(0.85)
    solver.parm("minimumsubsteps").set(1)
    solver.parm("substeps").set(3)

    # 5. Delicate Thin Liquid Surface (tight erosion preserves slender threads & tiny detached droplets!)
    pfs = geo.createNode("particlefluidsurface", "surface_eave")
    pfs.setInput(0, solver, 0)
    pfs.setInput(1, solver, 1)
    pfs.parm("particlesep").set(psep)
    pfs.parm("voxelsize").set(0.65)
    pfs.parm("influenceradius").set(2.00)
    pfs.parm("surfacedistance").set(0.72)
    pfs.parm("surferosion").set(0.82)
    pfs.parm("model").set("liquid")
    pfs.parm("conversion").set("poly")

    # Clip cleanly just below the notched roof lip underside (y=2.58m)
    clip_top = geo.createNode("clip::2.0", "clip_below_roof")
    clip_top.setInput(0, pfs)
    clip_top.parmTuple("origin").set((0.0, 2.58, 0.0))
    clip_top.parmTuple("dir").set((0.0, -1.0, 0.0))

    nrm = geo.createNode("normal", "eave_normals")
    nrm.setInput(0, clip_top)
    nrm.parm("type").set(0)

    pack = geo.createNode("attribwrangle", "pack_eave_rgba")
    pack.setInput(0, nrm)
    pack.parm("snippet").set(
        "vector N = normalize(@N);\n"
        "float nx = N.x;\n"
        "float ny = N.y;\n"
        "float nz = N.z;\n"
        "float ndv = clamp(abs(nz), 0.0, 1.0);\n"
        "float fresnel = 0.06 + 0.94 * pow(1.0 - ndv, 2.8);\n"
        "vector skyDir = normalize({-0.25, 0.88, 0.42});\n"
        "vector H = normalize(skyDir + {0, 0, 1});\n"
        "float spec = pow(max(0.0, dot(N, H)), 30.0) * 1.35;\n"
        "float topFade = 1.0 - smooth(2.46, 2.58, @P.y);\n"
        "float botFade = smooth(0.12, 0.40, @P.y);\n"
        "float sideFade = 1.0 - smooth(0.46, 0.56, abs(@P.x - 0.04));\n"
        "float rimEnergy = clamp(fresnel * 0.78 + spec * 0.95, 0.0, 1.0);\n"
        "float alpha = clamp(topFade * botFade * sideFade, 0.0, 1.0);\n"
        "p@rgba = set(nx * 0.5 + 0.5, ny * 0.5 + 0.5, rimEnergy, alpha);\n"
    )
    pack.setDisplayFlag(True)
    pack.setRenderFlag(True)

    # Orthographic camera framing 1.18m wide x 2.36m tall delicate pouring threads (1:2 aspect -> 256x512 cell)
    cam = obj.createNode("cam", "cam_flip_eave")
    cam.parmTuple("t").set((0.04, 1.40, 3.0))
    cam.parmTuple("r").set((0.0, 0.0, 0.0))
    cam.parm("projection").set(1)
    cam.parm("orthowidth").set(1.18)
    cam.parmTuple("res").set((512, 1024))

    _, rop = create_cop_rasterizer(obj, "cop_eave_baker", cam.path(), pack.path())

    cols, rows = 8, 4
    n_loop = cols * rows
    seam_blend = 8
    cell_w, cell_h = 256, 512
    frame_png = os.path.join(tmp_dir, "eave_frame.png")
    rop.parm("copoutput").set(frame_png)

    warmup = 44
    total_cap = n_loop + seam_blend
    print(f"[HOUDINI_FLIP] Simulating {warmup} warmup + {total_cap} capture frames for sharp seamless 32-frame loop...")
    for f in range(1, warmup + 1):
        hou.setFrame(f)
        _ = solver.geometry()

    frames_raw = []
    for idx in range(total_cap):
        f = warmup + 1 + idx
        hou.setFrame(f)
        g_cook = pack.geometry()
        if idx in (0, 10, 20, 31, 39):
            print(f"[HOUDINI_FLIP] Eave frame {f:2d} (idx {idx:2d}): {len(g_cook.points()):6d} pts, {len(g_cook.prims()):6d} polys")
        rop.render()
        hi = load_rgba_png(frame_png)
        frames_raw.append(downsample_2x_premult(hi))

    atlas = np.zeros((rows * cell_h, cols * cell_w, 4), dtype=np.uint8)
    for i in range(n_loop):
        if i < seam_blend:
            t = i / float(seam_blend)
            w = t * t * (3.0 - 2.0 * t)
            a_img = frames_raw[i].astype(np.float32) / 255.0
            b_img = frames_raw[i + n_loop].astype(np.float32) / 255.0
            aa = a_img[..., 3:4] * w
            ba = b_img[..., 3:4] * (1.0 - w)
            out_a = np.clip(aa + ba, 0.0, 1.0)
            out_rgb = np.where(
                out_a > 1e-4,
                (a_img[..., :3] * aa + b_img[..., :3] * ba) / np.maximum(out_a, 1e-4),
                np.array([0.5, 0.5, 0.0], dtype=np.float32),
            )
            frame_out = np.clip(np.rint(np.concatenate([out_rgb, out_a], axis=-1) * 255.0), 0, 255).astype(np.uint8)
        else:
            frame_out = frames_raw[i]

        rr, cc = i // cols, i % cols
        atlas[rr * cell_h:(rr + 1) * cell_h, cc * cell_w:(cc + 1) * cell_w] = frame_out

    out_path = os.path.join(TEX_OUT_DIR, "T_VRCRain_FlipEave_8x4.png")
    save_rgba_png(out_path, atlas)


def main() -> None:
    eave_only = "--eave-only" in sys.argv
    hou.hipFile.clear(suppress_save_prompt=True)
    hou.playbar.setFrameRange(1, 120)
    obj = hou.node("/obj")

    with tempfile.TemporaryDirectory() as tmp_dir:
        if not eave_only:
            simulate_and_bake_flip_splash(obj, tmp_dir)
        simulate_and_bake_flip_eave(obj, tmp_dir)

    if not eave_only:
        os.makedirs(os.path.dirname(HIP_OUT_PATH), exist_ok=True)
        hou.hipFile.save(HIP_OUT_PATH)
        print(f"[HOUDINI_FLIP] Saved real Houdini 22 FLIP scene: {HIP_OUT_PATH}")
    print("[HOUDINI_FLIP] ALL_FLIP_BAKES_DONE")


if __name__ == "__main__":
    main()
