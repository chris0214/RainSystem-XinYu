# -*- coding: utf-8 -*-
"""
VRCRainSystem V1.3.1 — Houdini 22 Kinematically Accurate Foldable Clear Vinyl Umbrella Builder
Exports:
  1. Static Open OBJs under `Rain/Assets/VRCRainSystem/Models/`:
     - `SM_VRCRain_ClearUmbrella_Canopy.obj`     (8-panel scalloped PVC dome with 1:1 apex-to-rim UVs)
     - `SM_VRCRain_ClearUmbrella_ShaftHandle.obj`(rigid steel shaft, crown cap, ferrule & smooth hemispherical-tip J-hook!)
     - `SM_VRCRain_ClearUmbrella_Ribs.obj`       (sliding runner collar, 8 curved ribs, 8 stretchers & white rim piping)
     - `SM_VRCRain_ClearUmbrella_RimCurtain.obj` (8-rib-tip hanging raindrop drip sheet)
  2. Exact Vertex-Matched Multi-Frame Morph Data (Open=0%, Mid-Arc=50%, Sleek-Folded=100%) under
     `Rain/Assets/VRCRainSystem/Editor/Data/` (Editor-only, excluded from VRChat builds!) baked by
     VRCRainSystemBuilder into native Unity Mesh BlendShapes (`Mesh_VRCRain_UmbrellaCanopy_Morph.asset`
     & `Mesh_VRCRain_UmbrellaRibs_Morph.asset`) with TRUE 4-bar linkage runner sliding & constant rib length!
"""

import math
import os
import struct
import hou


OUT_CANOPY_OBJ = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Assets", "VRCRainSystem", "Models", "SM_VRCRain_ClearUmbrella_Canopy.obj")
OUT_SHAFT_OBJ = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Assets", "VRCRainSystem", "Models", "SM_VRCRain_ClearUmbrella_ShaftHandle.obj")
OUT_RIBS_OBJ = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Assets", "VRCRainSystem", "Models", "SM_VRCRain_ClearUmbrella_Ribs.obj")
OUT_RIM_CURTAIN_OBJ = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Assets", "VRCRainSystem", "Models", "SM_VRCRain_ClearUmbrella_RimCurtain.obj")

OUT_CANOPY_MORPH = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Tools", "Houdini", "out_morphs", "VRCRain_UmbrellaCanopy_Morph.bytes")
OUT_RIBS_MORPH = os.path.join(os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")), "Tools", "Houdini", "out_morphs", "VRCRain_UmbrellaRibs_Morph.bytes")

NUM_RIBS = 8
RIM_RADIUS = 0.58
APEX_Y = 0.84
DROP_H = 0.22
RN_MIN = 0.018
RIB_HINGE_RN = 0.48
RUNNER_OPEN_Y = 0.576


def v_sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def v_dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def v_norm(a):
    l = math.sqrt(v_dot(a, a))
    if l < 1e-8:
        return (0.0, 1.0, 0.0)
    return (a[0] / l, a[1] / l, a[2] / l)


# =============================================================================
# Constant-Arc-Length Kinematic Umbrella Rib Tables (Open=0.0, Mid=0.5, Folded=1.0)
# =============================================================================
def _build_rib_kinematic_tables(samples=240):
    """
    Precomputes exact constant-arc-length rib (r, y) curves for:
      - Open   (fold_t = 0.0): exact V1.2 Japanese scalloped clear dome
      - Mid    (fold_t = 0.5): true hinge swing arc (~45 deg) preserving exact physical rib length
      - Folded (fold_t = 1.0): sleek slim vertical closed umbrella wrapping down to y ~ 0.215m!
    """
    rns = [RN_MIN + (1.0 - RN_MIN) * (i / float(samples)) for i in range(samples + 1)]

    # Open pose exact curve & cumulative physical arc length s(rn)
    open_ry = [(rn * RIM_RADIUS, APEX_Y - DROP_H * (rn ** 1.72)) for rn in rns]
    s_cum = [0.0]
    ds_list = []
    alpha_open = []
    for i in range(samples):
        dr = open_ry[i + 1][0] - open_ry[i][0]
        dy = open_ry[i + 1][1] - open_ry[i][1]
        ds = math.sqrt(dr * dr + dy * dy)
        ds_list.append(ds)
        s_cum.append(s_cum[-1] + ds)
        alpha_open.append(math.atan2(dr, -dy))  # angle from straight down (-Y)

    total_len = s_cum[-1]  # ~0.620m exact physical rib length!

    # Folded pose (fold_t = 1.0): sleek tapered slim umbrella hanging straight down from crown notch
    # r goes from 0.011m at top crown -> ~0.016m mid waist -> ~0.0215m neatly gathered rib tips at y ~ 0.215m
    fold_ry = [(0.0110, 0.8360)]
    alpha_fold = []
    for i in range(samples):
        u1 = s_cum[i + 1] / total_len
        r_target = 0.0110 + 0.0105 * (u1 ** 0.78) - 0.0018 * (math.sin(u1 * math.pi) ** 2)
        dr = r_target - fold_ry[-1][0]
        ds = ds_list[i]
        dy = -math.sqrt(max(1e-8, ds * ds - dr * dr))
        fold_ry.append((r_target, fold_ry[-1][1] + dy))
        alpha_fold.append(math.atan2(dr, -dy))

    # Mid-swing pose (fold_t = 0.5): true constant-arc-length circular swing halfway between open & folded!
    mid_ry = [(0.0110, 0.8380)]
    for i in range(samples):
        a_mid = 0.50 * alpha_open[i] + 0.50 * alpha_fold[i]
        ds = ds_list[i]
        dr = ds * math.sin(a_mid)
        dy = -ds * math.cos(a_mid)
        mid_ry.append((mid_ry[-1][0] + dr, mid_ry[-1][1] + dy))

    return rns, s_cum, total_len, open_ry, mid_ry, fold_ry


_RNS, _S_CUM, _RIB_LEN, _OPEN_RY, _MID_RY, _FOLD_RY = _build_rib_kinematic_tables()


def _sample_table_ry(table, rn: float):
    t = max(0.0, min(1.0, (rn - RN_MIN) / (1.0 - RN_MIN)))
    fidx = t * (len(table) - 1)
    i0 = int(math.floor(fidx))
    i1 = min(len(table) - 1, i0 + 1)
    frac = fidx - i0
    r = table[i0][0] * (1.0 - frac) + table[i1][0] * frac
    y = table[i0][1] * (1.0 - frac) + table[i1][1] * frac
    return r, y


def rib_ry_pose(rn: float, pose: str):
    if pose == "open":
        return _sample_table_ry(_OPEN_RY, rn)
    elif pose == "mid":
        return _sample_table_ry(_MID_RY, rn)
    return _sample_table_ry(_FOLD_RY, rn)


def runner_y_for_pose(pose: str):
    """Exact 4-bar linkage solver keeping all 8 inner stretcher struts rigid constant length!"""
    r0, y0 = rib_ry_pose(RIB_HINGE_RN, "open")
    r_flange = 0.012
    l_strut = math.sqrt((r0 - r_flange) ** 2 + (y0 - RUNNER_OPEN_Y) ** 2)
    rp, yp = rib_ry_pose(RIB_HINGE_RN, pose)
    dr = max(0.0, rp - r_flange)
    dy = math.sqrt(max(0.0004, l_strut * l_strut - dr * dr))
    return yp - dy


def canopy_point_pose(panel_u: float, r_norm: float, pose: str):
    """Evaluates 3D position on the 8-panel PVC canopy in Open, Mid-Swing, or Sleek Folded pose."""
    ang = (panel_u / NUM_RIBS) * 2.0 * math.pi
    panel_frac = panel_u - math.floor(panel_u)
    between = math.sin(panel_frac * math.pi)  # 0 at ribs, 1 at gore center
    u_arc = max(0.0, min(1.0, (r_norm - RN_MIN) / (1.0 - RN_MIN)))

    if pose == "open":
        rad_scale = 1.0 - 0.020 * between * (r_norm ** 1.6)
        r = r_norm * RIM_RADIUS * rad_scale
        y = APEX_Y - DROP_H * (r_norm ** 1.72) + 0.013 * between * (r_norm ** 2.2)
        return (r * math.cos(ang), y, r * math.sin(ang))

    r_rib, y_rib = rib_ry_pose(r_norm, pose)
    if pose == "mid":
        # Soft unfurling PVC pleats billowing gently between swinging ribs (zero claws!)
        pleat_r = 0.014 * (between ** 0.85) * (u_arc ** 0.85)
        r = r_rib + 0.0020 + pleat_r
        y = y_rib + 0.008 * between * (u_arc ** 1.4)
        return (r * math.cos(ang), y, r * math.sin(ang))

    # Folded pose: sleek slim closed Japanese clear umbrella (radius ~1.3cm top -> ~2.9cm bottom, neat 8-lobe pleats!)
    # Subtle soft cinch waist near u=0.68 like a neatly gathered umbrella, zero flared bell/trumpet!
    waist = 1.0 - 0.14 * math.exp(-((u_arc - 0.68) / 0.24) ** 2)
    pleat_lobe = 0.0072 * (between ** 0.80) * (u_arc ** 0.78) * waist
    r = (r_rib + 0.0022) + pleat_lobe
    y = y_rib + 0.0045 * between * (u_arc ** 1.6)
    return (r * math.cos(ang), y, r * math.sin(ang))


def canopy_normal_pose(panel_u: float, r_norm: float, pose: str):
    """Outward analytic finite-difference normal on the canopy at any pose (guarantees outward winding!)."""
    p = canopy_point_pose(panel_u, r_norm, pose)
    r2 = min(1.0, r_norm + 0.008) if r_norm < 0.99 else max(RN_MIN, r_norm - 0.008)
    s_r = 1.0 if r2 > r_norm else -1.0
    p_r = canopy_point_pose(panel_u, r2, pose)
    p_u = canopy_point_pose(panel_u + 0.008, r_norm, pose)
    dr = ((p_r[0] - p[0]) * s_r, (p_r[1] - p[1]) * s_r, (p_r[2] - p[2]) * s_r)
    du = v_sub(p_u, p)
    n = v_norm(v_cross(du, dr))
    # Verify normal points outward radially (dot with radial vector > 0; or upward at open apex)
    rad_out = (p[0], 0.0 if pose == "folded" else 0.35, p[2])
    if v_dot(n, rad_out) < 0.0:
        n = (-n[0], -n[1], -n[2])
    return n


def add_tube_bishop(
    verts,
    uvs,
    norms,
    faces,
    pts,
    radii,
    sides=12,
    cap_start=True,
    cap_end=True,
    closed=False,
    fixed_bx=None,
    rounded_end_cap=False,
):
    """
    Sweeps a smooth, GUARANTEED ZERO-TWIST circular tube using either:
      - fixed_bx (exact twist-free planar frame for morphing radial ribs & stretchers!),
      - holonomy-free World-UP frame for closed horizontal loops, or
      - Bishop Parallel Transport for arbitrary 3D curves (like the J-hook handle!).
    Optional rounded_end_cap adds a silky 5-ring hemispherical molded dome cap at the tube end!
    """
    n_pts = len(pts)
    assert n_pts >= 2

    tangents = []
    for i in range(n_pts):
        if closed:
            p_prev = pts[(i - 1) % n_pts]
            p_next = pts[(i + 1) % n_pts]
            t = v_norm(v_sub(p_next, p_prev))
        elif i == 0:
            t = v_norm(v_sub(pts[1], pts[0]))
        elif i == n_pts - 1:
            t = v_norm(v_sub(pts[-1], pts[-2]))
        else:
            t = v_norm(v_sub(pts[i + 1], pts[i - 1]))
        tangents.append(t)

    frames = []
    if fixed_bx is not None:
        # Morph-safe planar frame: bx is strictly orthogonal to every tangent across ALL fold angles!
        for i in range(n_pts):
            ti = tangents[i]
            d = v_dot(fixed_bx, ti)
            bx_i = v_norm((fixed_bx[0] - d * ti[0], fixed_bx[1] - d * ti[1], fixed_bx[2] - d * ti[2]))
            by_i = v_norm(v_cross(ti, bx_i))
            frames.append((bx_i, by_i))
    elif closed:
        for i in range(n_pts):
            ti = tangents[i]
            up = (0.0, 1.0, 0.0)
            bx_i = v_norm((up[0] - v_dot(up, ti) * ti[0], up[1] - v_dot(up, ti) * ti[1], up[2] - v_dot(up, ti) * ti[2]))
            by_i = v_norm(v_cross(ti, bx_i))
            frames.append((bx_i, by_i))
    else:
        t0 = tangents[0]
        ref = (0.0, 0.0, 1.0) if abs(t0[2]) < 0.85 else (1.0, 0.0, 0.0)
        proj0 = (ref[0] - v_dot(ref, t0) * t0[0], ref[1] - v_dot(ref, t0) * t0[1], ref[2] - v_dot(ref, t0) * t0[2])
        bx = v_norm(proj0)
        by = v_norm(v_cross(t0, bx))
        frames.append((bx, by))
        for i in range(1, n_pts):
            ti = tangents[i]
            d = v_dot(bx, ti)
            bx_cand = (bx[0] - d * ti[0], bx[1] - d * ti[1], bx[2] - d * ti[2])
            if math.sqrt(v_dot(bx_cand, bx_cand)) < 1e-5:
                alt = (0.0, 0.0, 1.0) if abs(ti[2]) < 0.85 else (1.0, 0.0, 0.0)
                bx_cand = (alt[0] - v_dot(alt, ti) * ti[0], alt[1] - v_dot(alt, ti) * ti[1], alt[2] - v_dot(alt, ti) * ti[2])
            new_bx = v_norm(bx_cand)
            if v_dot(new_bx, bx) < 0.0:
                new_bx = (-new_bx[0], -new_bx[1], -new_bx[2])
            assert v_dot(new_bx, bx) > 0.5, f"Tube twist detected at ring {i}: dot={v_dot(new_bx, bx):.3f}"
            new_by = v_norm(v_cross(ti, new_bx))
            bx, by = new_bx, new_by
            frames.append((bx, by))

    base_v = len(verts) + 1
    for i in range(n_pts):
        p = pts[i]
        bxi, byi = frames[i]
        rad = radii[i] if isinstance(radii, (list, tuple)) else radii
        v_coord = i / max(1, n_pts - 1)
        for s in range(sides):
            a = (s / float(sides)) * 2.0 * math.pi
            ca, sa = math.cos(a), math.sin(a)
            nx = bxi[0] * ca + byi[0] * sa
            ny = bxi[1] * ca + byi[1] * sa
            nz = bxi[2] * ca + byi[2] * sa
            verts.append((p[0] + nx * rad, p[1] + ny * rad, p[2] + nz * rad))
            norms.append((nx, ny, nz))
            uvs.append((s / float(sides), v_coord))

    seg_count = n_pts if closed else (n_pts - 1)
    for i in range(seg_count):
        r0 = base_v + i * sides
        r1 = base_v + ((i + 1) % n_pts) * sides
        for s in range(sides):
            sn = (s + 1) % sides
            v00, v01 = r0 + s, r0 + sn
            v10, v11 = r1 + s, r1 + sn
            faces.append((v00, v01, v11))
            faces.append((v00, v11, v10))

    if not closed and cap_start:
        c_idx = len(verts) + 1
        t_start = tangents[0]
        p0 = pts[0]
        r0_val = radii[0] if isinstance(radii, (list, tuple)) else radii
        verts.append((p0[0] - t_start[0] * r0_val * 0.45, p0[1] - t_start[1] * r0_val * 0.45, p0[2] - t_start[2] * r0_val * 0.45))
        norms.append((-t_start[0], -t_start[1], -t_start[2]))
        uvs.append((0.5, 0.0))
        r0 = base_v
        for s in range(sides):
            sn = (s + 1) % sides
            faces.append((c_idx, r0 + sn, r0 + s))

    if not closed and rounded_end_cap:
        # Smooth 5-ring hemispherical molded dome cap (zero flat-cut edge on J-hook handle tip!)
        t_end = tangents[-1]
        pe = pts[-1]
        bxe, bye = frames[-1]
        re_val = radii[-1] if isinstance(radii, (list, tuple)) else radii
        prev_ring = base_v + (n_pts - 1) * sides
        hemi_rings = 5
        for hr in range(1, hemi_rings):
            phi = (hr / float(hemi_rings)) * (math.pi * 0.5)
            cphi = math.cos(phi)
            sphi = math.sin(phi)
            cur_ring = len(verts) + 1
            for s in range(sides):
                a = (s / float(sides)) * 2.0 * math.pi
                ca, sa = math.cos(a), math.sin(a)
                rx = bxe[0] * ca + bye[0] * sa
                ry = bxe[1] * ca + bye[1] * sa
                rz = bxe[2] * ca + bye[2] * sa
                nx = rx * cphi + t_end[0] * sphi
                ny = ry * cphi + t_end[1] * sphi
                nz = rz * cphi + t_end[2] * sphi
                verts.append((pe[0] + nx * re_val, pe[1] + ny * re_val, pe[2] + nz * re_val))
                norms.append((nx, ny, nz))
                uvs.append((s / float(sides), 1.0))
            for s in range(sides):
                sn = (s + 1) % sides
                v00, v01 = prev_ring + s, prev_ring + sn
                v10, v11 = cur_ring + s, cur_ring + sn
                faces.append((v00, v01, v11))
                faces.append((v00, v11, v10))
            prev_ring = cur_ring

        pole_idx = len(verts) + 1
        verts.append((pe[0] + t_end[0] * re_val, pe[1] + t_end[1] * re_val, pe[2] + t_end[2] * re_val))
        norms.append((t_end[0], t_end[1], t_end[2]))
        uvs.append((0.5, 1.0))
        for s in range(sides):
            sn = (s + 1) % sides
            faces.append((pole_idx, prev_ring + s, prev_ring + sn))
    elif not closed and cap_end:
        c_idx = len(verts) + 1
        t_end = tangents[-1]
        pe = pts[-1]
        re_val = radii[-1] if isinstance(radii, (list, tuple)) else radii
        verts.append((pe[0] + t_end[0] * re_val * 0.45, pe[1] + t_end[1] * re_val * 0.45, pe[2] + t_end[2] * re_val * 0.45))
        norms.append((t_end[0], t_end[1], t_end[2]))
        uvs.append((0.5, 1.0))
        re = base_v + (n_pts - 1) * sides
        for s in range(sides):
            sn = (s + 1) % sides
            faces.append((c_idx, re + s, re + sn))


def add_lathe_y(verts, uvs, norms, faces, profile_yr, sides=16):
    """Revolves a clean (y, radius) profile around the Y axis (guaranteed smooth cylinder/collar/ferrule)."""
    n_rings = len(profile_yr)
    base_v = len(verts) + 1
    for i in range(n_rings):
        y, rad = profile_yr[i]
        if i == 0:
            dy = profile_yr[1][0] - y
            dr = profile_yr[1][1] - rad
        elif i == n_rings - 1:
            dy = y - profile_yr[-2][0]
            dr = rad - profile_yr[-2][1]
        else:
            dy = profile_yr[i + 1][0] - profile_yr[i - 1][0]
            dr = profile_yr[i + 1][1] - profile_yr[i - 1][1]
        nl = math.sqrt(dy * dy + dr * dr)
        nr, ny = (dy / nl, -dr / nl) if nl > 1e-7 else (1.0, 0.0)
        v_coord = i / max(1, n_rings - 1)
        for s in range(sides):
            a = (s / float(sides)) * 2.0 * math.pi
            ca, sa = math.cos(a), math.sin(a)
            verts.append((rad * ca, y, rad * sa))
            norms.append((nr * ca, ny, nr * sa))
            uvs.append((s / float(sides), v_coord))

    for i in range(n_rings - 1):
        r0 = base_v + i * sides
        r1 = base_v + (i + 1) * sides
        for s in range(sides):
            sn = (s + 1) % sides
            v00, v01 = r0 + s, r0 + sn
            v10, v11 = r1 + s, r1 + sn
            faces.append((v00, v10, v11))
            faces.append((v00, v11, v01))


def verify_outward_winding(name, verts, norms, faces):
    flipped = 0
    for a, b, c in faces:
        pa, pb, pc = verts[a - 1], verts[b - 1], verts[c - 1]
        fn = v_cross(v_sub(pb, pa), v_sub(pc, pa))
        fl = math.sqrt(v_dot(fn, fn))
        if fl < 1e-12:
            continue
        na, nb, nc = norms[a - 1], norms[b - 1], norms[c - 1]
        avg_n = (na[0] + nb[0] + nc[0], na[1] + nb[1] + nc[1], na[2] + nb[2] + nc[2])
        if v_dot(fn, avg_n) < 0.0:
            flipped += 1
    assert flipped == 0, f"[{name}] Detected {flipped} inward-facing / twisted faces!"
    print(f"[HOUDINI_UMBRELLA] Winding check PASSED for {name}: 0/{len(faces)} flipped faces!")


def write_single_obj(out_path, obj_name, verts, uvs, norms, faces):
    verify_outward_winding(obj_name, verts, norms, faces)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with open(out_path, "w", encoding="utf-8") as f:
        f.write(f"# VRCRainSystem V1.3.1 Kinematic Foldable Japanese Clear Vinyl Umbrella ({obj_name}, Houdini 22)\n")
        f.write(f"o {obj_name}\n")
        for x, y, z in verts:
            f.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
        for u, v in uvs:
            f.write(f"vt {u:.5f} {v:.5f}\n")
        for nx, ny, nz in norms:
            f.write(f"vn {nx:.5f} {ny:.5f} {nz:.5f}\n")
        for a, b, c in faces:
            f.write(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}\n")


def write_unity_morph_binary(out_path, open_data, mid_data, fold_data):
    """
    Writes exact vertex-matched Unity left-handed morph data (.bytes):
      Header: magic "VRCM" (4B), uint32 vCount, uint32 tCount
      Open Pos (vCount*3f), Open Norm (vCount*3f), UVs (vCount*2f), Tris (tCount*3i)
      Mid  Pos (vCount*3f), Mid  Norm (vCount*3f)
      Fold Pos (vCount*3f), Fold Norm (vCount*3f)
    Matches Unity's OBJ left-handed conversion (flip X -> -X, flip triangle winding a,c,b)!
    """
    v_open, uv_open, n_open, f_open = open_data
    v_mid, _, n_mid, f_mid = mid_data
    v_fold, _, n_fold, f_fold = fold_data

    assert len(v_open) == len(v_mid) == len(v_fold), "Morph vertex count mismatch!"
    assert len(f_open) == len(f_mid) == len(f_fold), "Morph triangle count mismatch!"

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with open(out_path, "wb") as f:
        f.write(b"VRCM")
        f.write(struct.pack("<II", len(v_open), len(f_open)))
        for x, y, z in v_open:
            f.write(struct.pack("<fff", -x, y, z))
        for nx, ny, nz in n_open:
            f.write(struct.pack("<fff", -nx, ny, nz))
        for u, v in uv_open:
            f.write(struct.pack("<ff", u, v))
        for a, b, c in f_open:
            # Flip winding (a, c, b) to preserve exact outward normals after X -> -X mirror!
            f.write(struct.pack("<iii", a - 1, c - 1, b - 1))
        for x, y, z in v_mid:
            f.write(struct.pack("<fff", -x, y, z))
        for nx, ny, nz in n_mid:
            f.write(struct.pack("<fff", -nx, ny, nz))
        for x, y, z in v_fold:
            f.write(struct.pack("<fff", -x, y, z))
        for nx, ny, nz in n_fold:
            f.write(struct.pack("<fff", -nx, ny, nz))
    print(f"[HOUDINI_UMBRELLA] Exported morph binary {os.path.basename(out_path)}: {len(v_open)} verts, {len(f_open)} tris (3 poses)")


def build_canopy_pose(pose: str):
    c_verts, c_uvs, c_norms, canopy_faces = [], [], [], []
    sub_u = 8
    rings = 16
    panel_rim_width = 2.0 * RIM_RADIUS * math.sin(math.pi / NUM_RIBS)
    panel_arc_len = 0.64
    uv_width_at_rim = panel_rim_width / panel_arc_len

    for k in range(NUM_RIBS):
        base_v = len(c_verts) + 1
        u_panel_center = k * 0.73 + 0.35
        for ri in range(rings + 1):
            r_norm = RN_MIN + (1.0 - RN_MIN) * (ri / float(rings))
            v_uv = 0.01 + 0.98 * (1.0 - (ri / float(rings)))
            local_w = max(0.015, r_norm * uv_width_at_rim)
            for ui in range(sub_u + 1):
                panel_frac = ui / float(sub_u)
                panel_u = k + panel_frac
                p = canopy_point_pose(panel_u, r_norm, pose)
                n = canopy_normal_pose(panel_u, r_norm, pose)
                u_uv = u_panel_center + (panel_frac - 0.5) * local_w
                c_verts.append(p)
                c_norms.append(n)
                c_uvs.append((u_uv, v_uv))

        stride = sub_u + 1
        for ri in range(rings):
            for ui in range(sub_u):
                v00 = base_v + ri * stride + ui
                v01 = v00 + 1
                v10 = v00 + stride
                v11 = v10 + 1
                canopy_faces.append((v00, v01, v11))
                canopy_faces.append((v00, v11, v10))

    verify_outward_winding(f"Canopy_{pose}", c_verts, c_norms, canopy_faces)
    return c_verts, c_uvs, c_norms, canopy_faces


def build_ribs_pose(pose: str):
    b_verts, b_uvs, b_norms, ribs_faces = [], [], [], []

    # 1. Sliding runner collar translates cleanly along shaft via exact 4-bar linkage!
    y_run = runner_y_for_pose(pose)
    dy_run = y_run - RUNNER_OPEN_Y
    runner_profile = [
        (0.534 + dy_run, 0.0056),
        (0.538 + dy_run, 0.0102),
        (0.548 + dy_run, 0.0112),
        (0.566 + dy_run, 0.0112),
        (0.572 + dy_run, 0.0138),  # Stretcher hinge flange
        (0.582 + dy_run, 0.0138),
        (0.588 + dy_run, 0.0095),
        (0.592 + dy_run, 0.0056),
    ]
    add_lathe_y(b_verts, b_uvs, b_norms, ribs_faces, runner_profile, sides=16)

    # 2. 8 Smooth Constant-Length Ribs + 8 Rigid Stretcher Struts (zero twist via fixed radial plane normal!)
    for k in range(NUM_RIBS):
        ang = (k / float(NUM_RIBS)) * 2.0 * math.pi
        ca, sa = math.cos(ang), math.sin(ang)
        side_k = (-sa, 0.0, ca)  # Strictly orthogonal to radial rib plane at ALL fold angles!

        rib_pts = []
        rib_rads = []
        for s in range(15):
            rn = RN_MIN + (1.0 - RN_MIN) * (s / 14.0)
            rr, ry = rib_ry_pose(rn, pose)
            # Inset slightly underneath the PVC canopy (radially inward when folded, vertically below when open)
            if pose == "open":
                rib_pts.append((rr * ca, ry - 0.0042, rr * sa))
            elif pose == "mid":
                rib_pts.append(((rr - 0.0022) * ca, ry - 0.0026, (rr - 0.0022) * sa))
            else:
                rib_pts.append((rr * ca, ry, rr * sa))
            rib_rads.append(0.0023 if s < 14 else 0.0038)
        add_tube_bishop(b_verts, b_uvs, b_norms, ribs_faces, rib_pts, rib_rads, sides=8, cap_start=True, cap_end=True, fixed_bx=side_k)

        # Inner stretcher strut from sliding runner flange to mid-rib hinge (exact constant length!)
        rm, ym = rib_ry_pose(RIB_HINGE_RN, pose)
        p_start = (ca * 0.012, y_run, sa * 0.012)
        if pose == "open":
            p_end = (rm * ca, ym - 0.0055, rm * sa)
        elif pose == "mid":
            p_end = ((rm - 0.0026) * ca, ym - 0.0032, (rm - 0.0026) * sa)
        else:
            p_end = ((rm - 0.0018) * ca, ym, (rm - 0.0018) * sa)
        strut_pts = [
            p_start,
            ((p_start[0] + p_end[0]) * 0.5, (p_start[1] + p_end[1]) * 0.5, (p_start[2] + p_end[2]) * 0.5),
            p_end,
        ]
        add_tube_bishop(b_verts, b_uvs, b_norms, ribs_faces, strut_pts, 0.0019, sides=8, cap_start=True, cap_end=True, fixed_bx=side_k)

    # 3. Sleek closed 3D scalloped white piping trim hugging the exact canopy rim across all 3 poses!
    rim_pts = []
    rim_steps = NUM_RIBS * 10
    for i in range(rim_steps):
        panel_u = (i / float(rim_steps)) * NUM_RIBS
        px, py, pz = canopy_point_pose(panel_u, 1.0, pose)
        rim_pts.append((px, py, pz))
    piping_rad = 0.0036 if pose == "open" else (0.0028 if pose == "mid" else 0.0022)
    add_tube_bishop(b_verts, b_uvs, b_norms, ribs_faces, rim_pts, piping_rad, sides=8, cap_start=False, cap_end=False, closed=True)

    verify_outward_winding(f"Ribs_{pose}", b_verts, b_norms, ribs_faces)
    return b_verts, b_uvs, b_norms, ribs_faces


def build_umbrella_obj():
    print(f"[HOUDINI_UMBRELLA] Houdini {hou.applicationVersionString()} generating V1.3.1 Kinematic Foldable Umbrella...")
    print(f"  -> Exact Rib Arc Length = {_RIB_LEN:.4f}m | Runner Y: Open={runner_y_for_pose('open'):.3f}m -> Mid={runner_y_for_pose('mid'):.3f}m -> Folded={runner_y_for_pose('folded'):.3f}m")
    rf, yf = rib_ry_pose(1.0, "folded")
    print(f"  -> Folded Rib Tip: r={rf*100:.2f}cm, y={yf:.3f}m (sleekly gathered down the shaft!)")

    # 1. Build 3 exact-topology poses for Canopy & Ribs -> Morph Binaries + Static Open OBJs
    canopy_open = build_canopy_pose("open")
    canopy_mid = build_canopy_pose("mid")
    canopy_fold = build_canopy_pose("folded")

    ribs_open = build_ribs_pose("open")
    ribs_mid = build_ribs_pose("mid")
    ribs_fold = build_ribs_pose("folded")

    write_single_obj(OUT_CANOPY_OBJ, "SM_VRCRain_ClearUmbrella_Canopy", *canopy_open)
    write_single_obj(OUT_RIBS_OBJ, "SM_VRCRain_ClearUmbrella_Ribs", *ribs_open)
    write_unity_morph_binary(OUT_CANOPY_MORPH, canopy_open, canopy_mid, canopy_fold)
    write_unity_morph_binary(OUT_RIBS_MORPH, ribs_open, ribs_mid, ribs_fold)

    # 2. Rigid Steel Shaft, Top Crown Cap, Ferrule & Smooth Hemispherical-Tip Matte-White J-Hook Handle
    s_verts, s_uvs, s_norms, shaft_faces = [], [], [], []
    shaft_profile = [
        (0.045, 0.0056),
        (0.055, 0.0056),
        (0.500, 0.0052),
        (0.818, 0.0052),
        (0.822, 0.0125),  # Upper crown notch ring
        (0.838, 0.0125),
        (0.844, 0.0145),  # Waterproof top cap washer over canopy apex
        (0.854, 0.0110),
        (0.865, 0.0055),  # Tapered ferrule tip
        (0.905, 0.0036),
        (0.916, 0.0020),
        (0.920, 0.0002),
    ]
    add_lathe_y(s_verts, s_uvs, s_norms, shaft_faces, shaft_profile, sides=16)

    collar_profile = [
        (0.036, 0.0108),
        (0.044, 0.0114),
        (0.056, 0.0106),
        (0.062, 0.0058),
    ]
    add_lathe_y(s_verts, s_uvs, s_norms, shaft_faces, collar_profile, sides=16)

    handle_pts = [
        (0.0, 0.044, 0.0),
        (0.0, 0.010, 0.0),
        (0.0, -0.025, 0.0),
        (0.0, -0.055, 0.0),
    ]
    hook_r = 0.046
    hook_cy = -0.055
    for s in range(1, 25):
        theta = (s / 24.0) * math.pi
        hx = hook_r * (1.0 - math.cos(theta))
        hy = hook_cy - hook_r * math.sin(theta)
        handle_pts.append((hx, hy, 0.0))
    handle_pts.append((hook_r * 2.0, hook_cy + 0.016, 0.0))
    handle_pts.append((hook_r * 2.0, hook_cy + 0.030, 0.0))
    # Silky smooth 5-ring hemispherical molded end cap on the J-hook tip!
    add_tube_bishop(s_verts, s_uvs, s_norms, shaft_faces, handle_pts, 0.0104, sides=16, cap_start=True, cap_end=False, rounded_end_cap=True)
    write_single_obj(OUT_SHAFT_OBJ, "SM_VRCRain_ClearUmbrella_ShaftHandle", s_verts, s_uvs, s_norms, shaft_faces)

    # 3. Scalloped 3D Umbrella Rim Water Curtain Skirt (Open Pose World-Gravity Drips)
    r_verts, r_uvs, r_norms, rim_faces = [], [], [], []
    rim_u_steps = NUM_RIBS * 12
    rim_v_rings = 12
    preview_drop_m = 1.15
    r_base = 1
    for vi in range(rim_v_rings + 1):
        hang01 = vi / float(rim_v_rings)
        for ui in range(rim_u_steps + 1):
            panel_u = (ui / float(rim_u_steps)) * NUM_RIBS
            rx, ry, rz = canopy_point_pose(panel_u, 1.0, "open")
            rad_l = max(1e-5, math.sqrt(rx * rx + rz * rz))
            out_n = (rx / rad_l, 0.0, rz / rad_l)
            r_verts.append((rx * 0.996, ry - 0.002 - hang01 * preview_drop_m, rz * 0.996))
            r_norms.append(out_n)
            r_uvs.append((panel_u, hang01))

    r_stride = rim_u_steps + 1
    for vi in range(rim_v_rings):
        for ui in range(rim_u_steps):
            v00 = r_base + vi * r_stride + ui
            v01 = v00 + 1
            v10 = v00 + r_stride
            v11 = v10 + 1
            rim_faces.append((v00, v01, v11))
            rim_faces.append((v00, v11, v10))

    write_single_obj(OUT_RIM_CURTAIN_OBJ, "SM_VRCRain_ClearUmbrella_RimCurtain", r_verts, r_uvs, r_norms, rim_faces)
    print("[HOUDINI_UMBRELLA] V1.3.1 Kinematic Foldable Umbrella export COMPLETE!")


if __name__ == "__main__":
    build_umbrella_obj()
