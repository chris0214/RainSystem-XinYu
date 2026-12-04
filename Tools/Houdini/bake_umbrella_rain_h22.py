# -*- coding: utf-8 -*-
"""
VRCRainSystem V1.3.3 — Dedicated Houdini 22 Curved Hydrophobic PVC Umbrella Rain Baker
Inspired by the RainWindow V3 Houdini 22 5-tier Solver + VDB raymarch & optical flow pipeline,
time-folded 64-frame seamless Solver SOP + VDB SDF raymarch RGBA packing pipeline,
physically specialized for a curved Japanese clear PVC umbrella canopy:
  1. Curved Dome Slope Gravity:
       - Top apex (y = +0.5, slope ~10 deg): dense sparkling hydrophobic PVC bead clusters that cling & coalesce.
       - Mid dome (y =  0.0, slope ~26 deg): stick-slip breakaway runs accelerating smoothly down the curve.
       - Lower rim (y = -0.5, slope ~42 deg): brisk converging water threads pouring off the scalloped rim
         directly into the 3D Umbrella Rim Water Curtain!
  2. Hydrophobic PVC Bead Optics:
       - Higher contact angle (plumper spherical dome height, sharper normal curvature) than flat glass,
       - Snappier beaded capillary trails (sparkling micro-bead necklaces behind sliding drops).
  3. Exact Unity 2022.3 Native Texture2DArray Output:
       - `Rain/Assets/VRCRainSystem/Textures/T_VRCRain_UmbrellaFlowArray_2K.png` (2048 x 10240, 1 col x 5 rows)
       - `Rain/Assets/VRCRainSystem/Textures/T_VRCRain_UmbrellaImpact_2K.png`    (2048 x 2048, 8x8 macro PVC splashes)
       100% drop-in compatible with the user's `VRChat/RainWindow/TransparentGrabPass` shader!
"""

import os
import struct
import sys
import time
import zlib
import hou
import numpy as np


_REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_TEX_DIR = (
    os.path.join(_REPO_ROOT, "Rain", "Assets", "VRCRainSystem", "Textures")
    if os.path.isdir(os.path.join(_REPO_ROOT, "Rain", "Assets"))
    else os.path.join(_REPO_ROOT, "Assets", "VRCRainSystem", "Textures")
)
OUT_FLOW_ARRAY_PNG = os.path.join(OUT_TEX_DIR, "T_VRCRain_UmbrellaFlowArray_2K.png")
OUT_MOTION_ARRAY_PNG = os.path.join(OUT_TEX_DIR, "T_VRCRain_UmbrellaMotionArray_1K.png")
OUT_IMPACT_PNG = os.path.join(OUT_TEX_DIR, "T_VRCRain_UmbrellaImpact_2K.png")

# Must match kFlowMaxMotionUV[5] in VRCRain_CanopyCore.cginc!
MOTION_FRAME_RES = 128  # 8x8 frames * 128 = 1024x1024 per slice -> 1024x5120 (1x5 Texture2DArray)
UMBRELLA_TIER_MAX_MOTION_UV = {
    "UmbL1_MistBeads": 0.04,
    "UmbL2_LightBeads": 0.06,
    "UmbL3_SteadyRuns": 0.10,
    "UmbL4_HeavyPVC": 0.13,
    "UmbL5_StormCascade": 0.22,
}

FLOW_NODE_NAME = "VRCRain_UmbrellaPVC_FlowBaker"
IMPACT_NODE_NAME = "VRCRain_UmbrellaPVC_ImpactBaker"


def _png_chunk(chunk_type, data):
    chunk = chunk_type + data
    crc = zlib.crc32(chunk) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + chunk + struct.pack(">I", crc)


def write_png_rgba(filepath, img_u8):
    """Write (H, W, 4) uint8 numpy array as standard lossless RGBA PNG."""
    h, w, ch = img_u8.shape
    assert ch == 4
    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    raw_rows = np.empty((h, w * 4 + 1), dtype=np.uint8)
    raw_rows[:, 0] = 0
    raw_rows[:, 1:] = img_u8.reshape(h, w * 4)
    compressed = zlib.compress(raw_rows.tobytes(), level=6)
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    with open(filepath, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(_png_chunk(b"IHDR", ihdr))
        f.write(_png_chunk(b"IDAT", compressed))
        f.write(_png_chunk(b"IEND", b""))


def f32_to_u8_rgba(arr_f32):
    return np.clip(np.rint(arr_f32 * 255.0), 0, 255).astype(np.uint8)


# ============================================================================
# PART 1: Umbrella Curved-Dome Hydrophobic PVC Seamless Flow VEX Kernels
# ============================================================================

VEX_UMBRELLA_SPAWN = r"""
// Time-Folded Seamless Spawner for Curved Umbrella Vinyl Dome (Run Over: Detail)
// Spawns strictly in [1..loop_sim_frames] so sim[t] + sim[t + loop_len] is 100% seamless!
// Domain: x in [-0.5, 0.5] (periodic gore wrap), y in [-0.5 (rim), +0.5 (apex)].

int loop_len = chi("loop_sim_frames");
if (@Frame < 1 || @Frame > loop_len)
    return;

float rate = chf("spawn_rate");
float seed = chf("seed") + @Frame * 29.31;
float drop_scale = chf("drop_scale");
float flow_bias = chf("flow_bias");

float r_frac = rand(seed * 3.7);
int count = int(floor(rate)) + (r_frac < frac(rate) ? 1 : 0);

for (int i = 0; i < count; i++)
{
    float s = seed + i * 37.19;
    float r1 = rand(s + 1.1);
    float r2 = rand(s + 2.3);
    float r3 = rand(s + 3.7);
    float r4 = rand(s + 5.9);
    float r5 = rand(s + 8.3);

    // Slight upper/mid bias since drops fall from above and slide downward toward rim (y = -0.5)
    float y_pos = lerp(-0.46, 0.48, pow(r2, 0.86));
    vector pos = set(r1 - 0.5, y_pos, 0.0);

    // Natural organic rain clustering across vinyl film
    float cl = noise(pos * 3.6 + set(chf("seed"), 1.7, 0.0));
    if (r4 > clamp(cl * 1.50, 0.22, 0.98))
        continue;

    int pt = addpoint(0, pos);
    // Mix of crisp hydrophobic jewel micro-beads & heavier breakaway drops
    float is_bead = (r5 < lerp(0.55, 0.30, flow_bias)) ? 1.0 : 0.0;
    float sp = pow(r3, lerp(2.1, 1.25, flow_bias));
    float rad = (is_bead > 0.5)
        ? (lerp(0.0032, 0.0068, r3) * drop_scale)
        : (lerp(0.0052, 0.0128, sp) * drop_scale);

    float mass_val = rad * rad * rad * 1000000.0;
    // Slope factor: 0.24 near shallow apex -> 1.0 near steep rim
    float slope01 = clamp((0.5 - y_pos), 0.0, 1.0);
    float slope_sin = lerp(0.24, 1.0, pow(slope01, 0.72));
    vector init_v = set(0.0, -lerp(0.0, 0.055, flow_bias * r4 * slope_sin), 0.0);

    float id_val = lerp(0.15, 1.0, rand(s * 17.3 + 0.5));
    float max_a = lerp(float(loop_len) * 0.50, float(loop_len) - 12.0, r4);

    setpointattrib(0, "pscale", pt, rad);
    setpointattrib(0, "base_pscale", pt, rad);
    setpointattrib(0, "mass", pt, mass_val);
    setpointattrib(0, "v", pt, init_v);
    setpointattrib(0, "id_rand", pt, id_val);
    setpointattrib(0, "is_trail", pt, 0);
    setpointattrib(0, "is_wipe", pt, 0);
    setpointattrib(0, "is_filament", pt, 0);
    setpointattrib(0, "age", pt, 0.0);
    setpointattrib(0, "max_age", pt, max_a);
    setpointattrib(0, "born_frame", pt, float(@Frame));
    setpointattrib(0, "slide_accum", pt, 0.0);
}
"""

VEX_UMBRELLA_PHYSICS = r"""
// Curved Hydrophobic PVC Umbrella Dome Physics (Run Over: Points, inside Solver SOP)
// - Gravity scales organically with true umbrella dome curvature: sin(theta(y)) from apex (+0.5) to rim (-0.5)
// - Hydrophobic PVC stick-slip: drops bead up near apex, coalesce, then dart down curved panels leaving
//   glistening necklaces of micro-beads and crisp narrow wiped tracks!
// - Drops exiting rim (y < -0.52) drain cleanly off the umbrella edge (feeding the 3D Rim Water Curtain).

float dt = 1.0 / 24.0;
int loop_len = chi("loop_sim_frames");
float gravity = chf("gravity");
float friction_mass = chf("friction_threshold");
float wiggle_amp = chf("wiggle_strength");
float coalesce_mult = chf("coalesce_mult");
float wipe_fade_frames = chf("trail_fade_frames");
float filament_life = chf("filament_life");
float filament_scale = chf("filament_scale");
float drop_scale = chf("drop_scale");

f@age += 1.0;

// Hard seamless loop boundary guard
float global_life = @Frame - f@born_frame;
float hard_cap = float(loop_len) - 4.0;
float hard_fade = 1.0 - smooth(hard_cap - 12.0, hard_cap, global_life);
if (global_life >= hard_cap || hard_fade <= 0.01)
{
    removepoint(0, @ptnum);
    return;
}

// 1. Wipe-only mist-clearing tracks on PVC
if (i@is_wipe == 1)
{
    float lf = f@age / max(wipe_fade_frames, 4.0);
    if (lf >= 1.0 || f@pscale < 0.0012)
    {
        removepoint(0, @ptnum);
        return;
    }
    f@pscale *= lerp(0.990, 0.92, lf) * lerp(0.85, 1.0, hard_fade);
    return;
}

// 2. Crisp narrow hydrophobic capillary filament behind darting runs (breaks up into beads fast!)
if (i@is_filament == 1)
{
    float lf = f@age / max(filament_life, 3.0);
    if (lf >= 1.0 || f@pscale < 0.0010)
    {
        removepoint(0, @ptnum);
        return;
    }
    // Plateau-Rayleigh capillary instability pinch -> organic beaded streak on PVC!
    float pinch = 0.78 + 0.22 * sin(@P.y * 260.0 + f@id_rand * 14.0);
    f@pscale *= lerp(0.940, 0.80, lf) * pinch * lerp(0.85, 1.0, hard_fade);
    return;
}

// 3. Shed hydrophobic micro-beads clinging along path
if (i@is_trail == 1)
{
    float remain = 1.0 - f@age / max(f@max_age, 12.0);
    if (remain <= 0.02 || f@pscale < 0.0013)
    {
        removepoint(0, @ptnum);
        return;
    }
    f@pscale *= 0.995 * lerp(0.88, 1.0, hard_fade);
}

// 4. Coalescence & Track Attraction
float search_r = max(f@pscale * coalesce_mult, 0.015);
int handle = pcopen(0, "P", @P, search_r, 10);
float gained_mass = 0.0;
vector gained_mom = set(0.0, 0.0, 0.0);
int absorbed = 0;

float best_track_dist = 0.032;
vector track_pull = set(0.0, 0.0, 0.0);

while (pciterate(handle))
{
    int opt = -1;
    pcimport(handle, "point.number", opt);
    if (opt == @ptnum || opt < 0) continue;

    vector opos = point(0, "P", opt);
    int owipe = point(0, "is_wipe", opt);
    int ofil = point(0, "is_filament", opt);

    if (owipe == 1)
    {
        float oage = point(0, "age", opt);
        vector diff = opos - @P;
        if (oage > 2.5 && diff.y < -0.004 && diff.y > -0.034 && abs(diff.x) < 0.026)
        {
            float td = length(diff);
            if (td < best_track_dist)
            {
                best_track_dist = td;
                track_pull = set(diff.x, 0.0, 0.0);
            }
        }
        continue;
    }
    if (ofil == 1) continue;

    float omass = point(0, "mass", opt);
    float orad  = point(0, "pscale", opt);
    vector ovel = point(0, "v", opt);

    float dist = length(@P - opos);
    if (dist > (f@pscale + orad) * 0.96)
        continue;

    int i_win = (f@mass > omass) || (abs(f@mass - omass) < 1e-6 && @ptnum > opt);
    if (i_win)
    {
        gained_mass += omass * 0.90;
        gained_mom += ovel * omass * 0.50;
    }
    else
    {
        absorbed = 1;
        break;
    }
}
pcclose(handle);

if (absorbed == 1)
{
    removepoint(0, @ptnum);
    return;
}

if (gained_mass > 0.0)
{
    float max_rad = 0.0132 * drop_scale;
    float max_m = max_rad * max_rad * max_rad * 1000000.0;
    float new_mass = min(f@mass + gained_mass, max_m);
    v@v = (v@v * f@mass + gained_mom) / max(new_mass, 1e-5);
    f@mass = new_mass;
    f@base_pscale = pow(f@mass / 1000000.0, 1.0 / 3.0);
    i@is_trail = 0;
}

// Smooth birth & death envelope + clean rim runoff fade at y = -0.50
if (i@is_trail == 0)
{
    float birth_env = smooth(0.0, 4.5, f@age);
    float death_env = 1.0 - smooth(f@max_age - 12.0, f@max_age, f@age);
    float rim_exit_env = smooth(-0.54, -0.49, @P.y);
    float env = birth_env * death_env * hard_fade * rim_exit_env;
    if (f@age >= f@max_age || @P.y <= -0.535 || env <= 0.02)
    {
        removepoint(0, @ptnum);
        return;
    }
    f@pscale = max(0.0016, f@base_pscale * env);
}

// 5. True Umbrella Dome Slope-Dependent Hydrophobic Stick-Slip Physics!
vector old_pos = @P;

if (i@is_trail == 0)
{
    // Curved dome slope increases smoothly from apex (y=+0.5, ~10 deg) to steep scalloped rim (y=-0.5, ~42 deg)
    float r_dome = clamp(0.5 - @P.y, 0.0, 1.0);
    float slope_sin = lerp(0.26, 1.18, pow(r_dome, 0.72));

    float pvc_drag = noise(@P * 13.0 + set(4.3, 8.1, 0.0));
    // Higher pinning friction near flat apex so fat sparkling beads collect near the crown!
    float local_thresh = (friction_mass / max(slope_sin, 0.25)) * lerp(0.48, 1.65, pvc_drag);
    float cur_spd = length(v@v);

    if (f@mass > local_thresh || cur_spd > 0.012)
    {
        float excess = max(0.0, f@mass - local_thresh * 0.40);
        float acc_y = -gravity * slope_sin * clamp(excess * 1.35, 0.16, 2.25);

        float n1 = (noise(@P * 10.5 + set(13.7, 5.1, 0.0)) - 0.5) * 2.0;
        float n2 = (noise(@P * 26.0 + set(3.4, 21.3, 0.0)) - 0.5) * 2.0;
        float n3 = (noise(@P * 54.0 + set(8.1, 2.9, 0.0)) - 0.5) * 2.0;
        float lat = (n1 * 0.52 + n2 * 0.32 + n3 * 0.16) * wiggle_amp * gravity * 1.25;
        lat += track_pull.x * 26.0 * gravity;

        v@v += set(lat, acc_y, 0.0) * dt;
        float drag = lerp(0.78, 0.91, clamp(f@mass / (local_thresh * 2.2), 0.0, 1.0));
        v@v *= drag;
        v@v.y = min(v@v.y, -0.005 * slope_sin);
        v@v.x = clamp(v@v.x, -abs(v@v.y) * 0.95, abs(v@v.y) * 0.95);

        vector step_vec = v@v * dt;
        float step_dist = length(step_vec);

        if (step_dist > 0.0005 && hard_fade > 0.25)
        {
            f@slide_accum += step_dist;
            int substeps = clamp(int(ceil(step_dist / max(f@pscale * 0.45, 0.0018))), 1, 6);
            for (int k = 0; k < substeps; k++)
            {
                float fk = float(k) / float(substeps);
                vector spos = old_pos + step_vec * fk;

                int wpt = addpoint(0, spos);
                setpointattrib(0, "pscale", wpt, f@pscale * 0.92);
                setpointattrib(0, "is_wipe", wpt, 1);
                setpointattrib(0, "is_trail", wpt, 0);
                setpointattrib(0, "is_filament", wpt, 0);
                setpointattrib(0, "age", wpt, 0.0);
                setpointattrib(0, "born_frame", wpt, f@born_frame);
                setpointattrib(0, "id_rand", wpt, f@id_rand);

                if (filament_scale > 0.05)
                {
                    int fpt = addpoint(0, spos);
                    float f_rad = clamp(f@pscale * filament_scale, 0.0019, 0.0044);
                    setpointattrib(0, "pscale", fpt, f_rad);
                    setpointattrib(0, "is_wipe", fpt, 0);
                    setpointattrib(0, "is_trail", fpt, 0);
                    setpointattrib(0, "is_filament", fpt, 1);
                    setpointattrib(0, "age", fpt, 0.0);
                    setpointattrib(0, "born_frame", fpt, f@born_frame);
                    setpointattrib(0, "id_rand", fpt, f@id_rand);
                }
            }

            // Hydrophobic PVC sheds more distinct round micro-beads along darting tracks!
            float r_int = rand(@ptnum * 7.3 + @Frame);
            float shed_interval = f@pscale * lerp(2.1, 4.6, r_int);
            if (f@slide_accum > shed_interval && f@mass > local_thresh * 0.32)
            {
                f@slide_accum = 0.0;
                float r_s = rand(@ptnum * 13.1 + @Frame * 0.7);
                float shed_rad = clamp(f@pscale * lerp(0.30, 0.50, r_s), 0.0018, 0.0046);
                float shed_mass = shed_rad * shed_rad * shed_rad * 1000000.0;
                f@mass = max(0.015, f@mass - shed_mass * 0.35);
                f@base_pscale = pow(f@mass / 1000000.0, 1.0 / 3.0);

                float r_jx = rand(@Frame + @ptnum);
                vector tpos = old_pos + set((r_jx - 0.5) * f@pscale * 0.22, 0.0, 0.0);
                int tpt = addpoint(0, tpos);
                float t_max_age = lerp(28.0, 66.0, rand(@ptnum * 3.9 + @Frame));
                setpointattrib(0, "pscale", tpt, shed_rad);
                setpointattrib(0, "base_pscale", tpt, shed_rad);
                setpointattrib(0, "mass", tpt, shed_mass);
                setpointattrib(0, "v", tpt, set(0.0, 0.0, 0.0));
                setpointattrib(0, "is_trail", tpt, 1);
                setpointattrib(0, "is_wipe", tpt, 0);
                setpointattrib(0, "is_filament", tpt, 0);
                setpointattrib(0, "age", tpt, 0.0);
                setpointattrib(0, "max_age", tpt, t_max_age);
                setpointattrib(0, "born_frame", tpt, f@born_frame);
                setpointattrib(0, "id_rand", tpt, f@id_rand);
            }
        }
        else if (f@mass < local_thresh * 0.72)
        {
            v@v = set(0.0, 0.0, 0.0);
        }
    }
    else
    {
        v@v = set(0.0, 0.0, 0.0);
    }
}

// 6. Advance: Seamless X Wrap (across gore width), Natural Rim Exit at Y < -0.535!
@P += v@v * dt;
@P.z = 0.0;
if (@P.x > 0.5)  @P.x -= 1.0;
if (@P.x < -0.5) @P.x += 1.0;
"""

VEX_UMBRELLA_TILE_X = r"""
// Seamless horizontal wrapping (X only — Y is true Apex-to-Rim dome gradient!)
float margin = 0.048;
vector p = @P;
if (p.x < -0.5 + margin)
{
    int np = addpoint(0, p + set(1.0, 0.0, 0.0));
    setpointattrib(0, "pscale", np, f@pscale);
    setpointattrib(0, "v", np, v@v);
    setpointattrib(0, "id_rand", np, f@id_rand);
    setpointattrib(0, "is_trail", np, i@is_trail);
    setpointattrib(0, "is_wipe", np, i@is_wipe);
    setpointattrib(0, "is_filament", np, i@is_filament);
}
else if (p.x > 0.5 - margin)
{
    int np = addpoint(0, p + set(-1.0, 0.0, 0.0));
    setpointattrib(0, "pscale", np, f@pscale);
    setpointattrib(0, "v", np, v@v);
    setpointattrib(0, "id_rand", np, f@id_rand);
    setpointattrib(0, "is_trail", np, i@is_trail);
    setpointattrib(0, "is_wipe", np, i@is_wipe);
    setpointattrib(0, "is_filament", np, i@is_filament);
}
"""

VEX_UMBRELLA_SHAPE = r"""
// High contact-angle hydrophobic PVC bead shaping (plumper jewel domes & crisp teardrop heads!)
float spd = length(v@v);
if (i@is_wipe == 0)
{
    if (i@is_filament == 1)
    {
        @P.z = f@pscale * 0.16;
    }
    else
    {
        // Plumper ~88-deg contact angle on hydrophobic PVC vs flatter glass
        @P.z = f@pscale * 0.34;
        if (spd <= 0.014 && f@pscale > 0.0036)
        {
            float ang = rand(f@id_rand * 31.7 + 1.3) * 6.2831853;
            vector off = set(cos(ang), sin(ang) * 0.72 - 0.18, 0.0) * f@pscale * 0.22;
            int sub = addpoint(0, @P + off);
            setpointattrib(0, "pscale", sub, f@pscale * lerp(0.68, 0.85, rand(f@id_rand * 17.3)));
            setpointattrib(0, "id_rand", sub, f@id_rand);
        }
        else if (spd > 0.014)
        {
            vector dir = normalize(v@v);
            int tail1 = addpoint(0, @P - dir * f@pscale * 0.52);
            setpointattrib(0, "pscale", tail1, f@pscale * 0.70);
            setpointattrib(0, "id_rand", tail1, f@id_rand);
        }
    }
}
"""

VEX_BAKE_FLOW_PACKED_RGBA = r"""
// Exact RainWindow V3 Single-Texture Packed RGBA Format:
// R = Tangent Normal Nx, G = Tangent Normal Ny, B = Soft Feathered WipeMask, A = Liquid Height/Alpha
float n_strength = chf("normal_strength");
float max_z = 0.028;
vector p = set(@P.x, @P.y, max_z);

int hit = 0;
float d = 1.0;

for (int step = 0; step < 22; step++)
{
    d = volumesample(1, 0, p);
    if (d <= 0.00018)
    {
        hit = 1;
        break;
    }
    p.z -= max(d * 0.90, 0.0003);
    if (p.z <= 0.00008)
        break;
}

float out_nx = 0.5;
float out_ny = 0.5;
float out_a  = 0.0;

if (hit == 1 && p.z > 0.00008)
{
    vector grad = volumegradient(1, 0, p);
    float glen = length(grad);
    vector N = (glen > 1e-6) ? (grad / glen) : set(0.0, 0.0, 1.0);
    N.x *= n_strength;
    N.y *= n_strength;
    N.z = max(N.z, 0.08);
    N = normalize(N);

    out_nx = clamp(N.x * 0.5 + 0.5, 0.0, 1.0);
    out_ny = clamp(N.y * 0.5 + 0.5, 0.0, 1.0);

    float edge_aa = smooth(0.00008, 0.00090, p.z);
    float dome_h  = clamp(p.z / 0.0125, 0.0, 1.0);
    out_a = edge_aa * lerp(0.22, 1.0, dome_h);
}

float wd = volumesample(2, 0, set(@P.x, @P.y, 0.0008));
float wipe_soft = 1.0 - smooth(-0.0020, 0.0052, wd);
float out_b = max(smooth(0.02, 0.14, out_a), wipe_soft);

p@bake_rgba = set(out_nx, out_ny, out_b, out_a);
"""


# ============================================================================
# PART 2: Hydrophobic PVC Umbrella Impact Splash VEX Kernels (4 x 16 = 64 Frames)
# ============================================================================

VEX_UMBRELLA_IMPACT_POINTS = r"""
// Flexible Hydrophobic PVC Umbrella Single-Drop Impact Splash (Run Over: Detail)
// Bouncier elastic recoil + tighter spherical crown beads + crisp satellite micro-beads on taut PVC!
int variant = chi("variant");
int lf = chi("local_frame");
float t = float(lf) / 15.0;
float seed = float(variant) * 51.3 + 29.1;

int num_sats = (variant == 0) ? 5 : ((variant == 1) ? 6 : ((variant == 2) ? 7 : 4));
float energy = (variant == 2) ? 1.15 : ((variant == 3) ? 0.86 : 1.0);
vector graze_dir = (variant == 1) ? normalize(set(0.26, -0.96, 0.0)) : set(0.0, -1.0, 0.0);

float expand_env = smooth(0.0, 0.10, t) * (1.0 - smooth(0.18, 0.42, t));
float settle_env = smooth(0.26, 0.54, t);
// Flexible PVC vinyl imparts lively damped harmonic bead oscillation!
float wobble = exp(-t * 5.2) * sin(t * 30.0) * smooth(0.04, 0.16, t);

float core_r = (0.098 * energy) * (0.50 + 0.50 * smooth(0.0, 0.08, t));
core_r *= (1.0 + 0.46 * expand_env + 0.16 * wobble);
// Higher hydrophobic PVC contact-angle bead height!
float core_z = lerp(0.028, 0.078, settle_env) * (1.0 - 0.38 * expand_env - 0.16 * wobble);
float sag_y = -0.018 * smooth(0.40, 1.0, t);

int c0 = addpoint(0, set(0.0, sag_y, core_z * 0.46));
setpointattrib(0, "pscale", c0, core_r * 0.90);
setpointattrib(0, "splash_energy", c0, expand_env * 0.50);

for (int k = 0; k < 4; k++)
{
    float ang = (float(k) / 4.0) * 6.2831853 + rand(seed + k * 7.1) * 0.65;
    float lobe_spread = core_r * lerp(0.18, 0.30, rand(seed + k * 13.3 + 1.0)) * (1.0 + 0.40 * expand_env);
    vector lpos = set(cos(ang), sin(ang), 0.0) * lobe_spread;
    lpos.y += sag_y;
    lpos += graze_dir * (0.012 * settle_env);
    lpos.z = core_z * lerp(0.28, 0.44, settle_env);
    int lp = addpoint(0, lpos);
    setpointattrib(0, "pscale", lp, core_r * lerp(0.44, 0.60, rand(seed + k * 19.7)));
    setpointattrib(0, "splash_energy", lp, expand_env * 0.58);
}

// Fine splash starburst fingers on impact (frames 1..5)
float jet_env = smooth(0.02, 0.08, t) * (1.0 - smooth(0.20, 0.42, t));
if (jet_env > 0.03)
{
    int num_jets = 8 + variant * 2;
    for (int j = 0; j < num_jets; j++)
    {
        float ja = (float(j) / float(num_jets)) * 6.2831853 + (rand(seed + j * 11.7) - 0.5) * 0.58;
        if (variant == 1) ja = lerp(ja, atan2(graze_dir.y, graze_dir.x), 0.35);
        float max_reach = lerp(0.16, 0.36, pow(rand(seed + j * 17.9), 0.82)) * energy;
        float tip_dist = lerp(core_r * 0.80, max_reach, smooth(0.02, 0.28, t));

        for (int seg = 0; seg < 4; seg++)
        {
            float fs = float(seg + 1) / 4.0;
            float seg_d = lerp(core_r * 0.64, tip_dist, fs);
            float a_curl = ja + (rand(seed + j * 23.1 + seg * 3.7) - 0.5) * 0.12 * fs;
            vector jpos = set(cos(a_curl), sin(a_curl), 0.0) * seg_d;
            jpos.z = lerp(0.024, 0.012, fs) * jet_env;
            float jrad = lerp(0.022, 0.011, fs) * jet_env * lerp(0.80, 1.25, rand(seed + j * 5.3 + seg));
            int jp = addpoint(0, jpos);
            setpointattrib(0, "pscale", jp, jrad);
            setpointattrib(0, "splash_energy", jp, jet_env * lerp(0.68, 1.0, fs));
        }
    }
}

// Sparkling spherical satellite beads bouncing out onto PVC film!
float fly_prog = smooth(0.03, 0.32, t);
float sat_appear = smooth(0.03, 0.11, t);
if (sat_appear > 0.01)
{
    for (int s = 0; s < num_sats; s++)
    {
        float sa = (float(s) / float(num_sats)) * 6.2831853 + (rand(seed + s * 29.3) - 0.5) * 0.88;
        float cur_dist = lerp(core_r * 0.92, lerp(0.19, 0.39, rand(seed + s * 41.7)) * energy, sqrt(fly_prog));
        float srad = lerp(0.016, 0.033, pow(rand(seed + s * 53.1), 1.30)) * sat_appear;
        vector spos = set(cos(sa) * cur_dist, sin(sa) * cur_dist, srad * 0.58);
        int sp = addpoint(0, spos);
        setpointattrib(0, "pscale", sp, srad);
        setpointattrib(0, "splash_energy", sp, jet_env * 0.88);
    }
    for (int m = 0; m < 5; m++)
    {
        float ma = rand(seed + m * 71.3 + 4.1) * 6.2831853;
        float cur_md = lerp(core_r * 0.88, lerp(0.15, 0.35, rand(seed + m * 83.7)) * energy, sqrt(fly_prog));
        float mrad = lerp(0.012, 0.021, rand(seed + m * 97.1)) * sat_appear;
        int mp = addpoint(0, set(cos(ma) * cur_md, sin(ma) * cur_md, mrad * 0.56));
        setpointattrib(0, "pscale", mp, mrad);
        setpointattrib(0, "splash_energy", mp, jet_env * 0.75);
    }
}
"""

VEX_BAKE_IMPACT_PACKED_RGBA = r"""
float n_strength = chf("normal_strength");
float max_z = 0.17;
vector p = set(@P.x, @P.y, max_z);

int hit = 0;
float d = 1.0;

for (int step = 0; step < 32; step++)
{
    d = volumesample(1, 0, p);
    if (d <= 0.0003)
    {
        hit = 1;
        break;
    }
    p.z -= max(d * 0.88, 0.0008);
    if (p.z <= 0.0003)
        break;
}

float out_nx = 0.5;
float out_ny = 0.5;
float out_b  = 0.0;
float out_a  = 0.0;

float border_safe = 1.0 - smooth(0.42, 0.48, length(set(@P.x, @P.y, 0.0)));
if (hit == 1 && p.z > 0.0003 && border_safe > 0.01)
{
    vector grad = volumegradient(1, 0, p);
    float glen = length(grad);
    vector N = (glen > 1e-6) ? (grad / glen) : set(0.0, 0.0, 1.0);
    N.x *= n_strength;
    N.y *= n_strength;
    N.z = max(N.z, 0.08);
    N = normalize(N);

    out_nx = clamp(N.x * 0.5 + 0.5, 0.0, 1.0);
    out_ny = clamp(N.y * 0.5 + 0.5, 0.0, 1.0);

    float edge_aa = smooth(0.0003, 0.0032, p.z) * border_safe;
    float dome_h = clamp(p.z / 0.056, 0.0, 1.0);
    out_a = edge_aa * lerp(0.24, 1.0, dome_h);

    float rim_slope = clamp(length(set(N.x, N.y, 0.0)), 0.0, 1.0);
    int np = nearpoint(2, set(@P.x, @P.y, 0.0));
    float se = (np >= 0) ? point(2, "splash_energy", np) : 0.0;
    out_b = clamp(se * edge_aa * smooth(0.12, 0.58, rim_slope), 0.0, 1.0);
}

p@bake_rgba = set(out_nx, out_ny, out_b, out_a);
"""


def _create_wrangle(parent, name, run_over, snippet, inputs=()):
    w = parent.createNode("attribwrangle", name)
    w.parm("class").set(run_over)
    w.parm("snippet").set(snippet.strip())
    for idx, src in enumerate(inputs):
        if src is not None:
            w.setInput(idx, src)
    return w


def build_umbrella_flow_baker():
    obj = hou.node("/obj")
    old = obj.node(FLOW_NODE_NAME)
    if old is not None:
        old.destroy()

    geo = obj.createNode("geo", FLOW_NODE_NAME)
    for c in geo.children():
        c.destroy()

    ptg = geo.parmTemplateGroup()
    folder = hou.FolderParmTemplate("umb_flow_ctrl", "Umbrella PVC Flow Baker")
    folder.addParmTemplate(hou.IntParmTemplate("loop_sim_frames", "Loop Sim Frames", 1, default_value=(128,), min=32, max=256))
    folder.addParmTemplate(hou.IntParmTemplate("frame_step", "Frame Step", 1, default_value=(2,), min=1, max=4))
    folder.addParmTemplate(hou.IntParmTemplate("frame_res", "2K Frame Res", 1, default_value=(256,), min=128, max=512))
    folder.addParmTemplate(hou.FloatParmTemplate("spawn_rate", "Spawn Rate", 1, default_value=(4.5,), min=0.2, max=30.0))
    folder.addParmTemplate(hou.FloatParmTemplate("flow_bias", "Flow Bias", 1, default_value=(0.5,), min=0.0, max=1.0))
    folder.addParmTemplate(hou.FloatParmTemplate("drop_scale", "Drop Scale", 1, default_value=(1.08,), min=0.4, max=2.0))
    folder.addParmTemplate(hou.FloatParmTemplate("gravity", "Gravity", 1, default_value=(1.25,), min=0.1, max=5.0))
    folder.addParmTemplate(hou.FloatParmTemplate("friction_threshold", "Friction Mass", 1, default_value=(0.48,), min=0.05, max=3.0))
    folder.addParmTemplate(hou.FloatParmTemplate("wiggle_strength", "Wiggle", 1, default_value=(1.45,), min=0.0, max=4.0))
    folder.addParmTemplate(hou.FloatParmTemplate("coalesce_mult", "Coalesce Mult", 1, default_value=(2.25,), min=1.0, max=4.0))
    folder.addParmTemplate(hou.FloatParmTemplate("trail_fade_frames", "Wipe Fade Frames", 1, default_value=(28.0,), min=6.0, max=90.0))
    folder.addParmTemplate(hou.FloatParmTemplate("filament_life", "Filament Life", 1, default_value=(14.0,), min=4.0, max=45.0))
    folder.addParmTemplate(hou.FloatParmTemplate("filament_scale", "Filament Width", 1, default_value=(0.45,), min=0.0, max=1.0))
    folder.addParmTemplate(hou.FloatParmTemplate("vdb_voxel", "VDB Voxel", 1, default_value=(0.0022,), min=0.001, max=0.005))
    folder.addParmTemplate(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1, default_value=(1.42,), min=0.2, max=3.0))
    folder.addParmTemplate(hou.FloatParmTemplate("seed", "Seed", 1, default_value=(701.0,), min=0.0, max=9999.0))
    ptg.insertBefore(ptg.entries()[0], folder)
    geo.setParmTemplateGroup(ptg)

    empty_src = geo.createNode("null", "EMPTY_START")
    solver = geo.createNode("solver", "flow_solver")
    solver.setInput(0, empty_src)
    s_net = solver.node("d/s")
    prev_frame = s_net.node("Prev_Frame") or s_net.node("prev_frame") or next(c for c in s_net.children() if "prev" in c.name().lower())
    out_solver = s_net.node("OUT") or s_net.node("output0") or next(c for c in s_net.children() if c.type().name() == "output")

    spawn_w = _create_wrangle(s_net, "spawn_umb_loop", 0, VEX_UMBRELLA_SPAWN, (prev_frame,))
    for pname, is_int in [("loop_sim_frames", True), ("spawn_rate", False), ("seed", False), ("drop_scale", False), ("flow_bias", False)]:
        tpl = hou.IntParmTemplate(pname, pname, 1) if is_int else hou.FloatParmTemplate(pname, pname, 1)
        spawn_w.addSpareParmTuple(tpl)
        spawn_w.parm(pname).setExpression(f'ch("../../../../{pname}")')

    phys_w = _create_wrangle(s_net, "step_umb_physics", 2, VEX_UMBRELLA_PHYSICS, (spawn_w,))
    for pname, is_int in [
        ("loop_sim_frames", True), ("gravity", False), ("friction_threshold", False),
        ("wiggle_strength", False), ("coalesce_mult", False), ("trail_fade_frames", False),
        ("filament_life", False), ("filament_scale", False), ("drop_scale", False),
    ]:
        tpl = hou.IntParmTemplate(pname, pname, 1) if is_int else hou.FloatParmTemplate(pname, pname, 1)
        phys_w.addSpareParmTuple(tpl)
        phys_w.parm(pname).setExpression(f'ch("../../../../{pname}")')

    out_solver.setInput(0, phys_w)
    phys_w.setDisplayFlag(True)
    phys_w.setRenderFlag(True)

    stash_folded = geo.createNode("stash", "STASH_FOLDED_POINTS")
    stash_folded.setInput(0, solver)

    tile_w = _create_wrangle(geo, "tile_x_only", 2, VEX_UMBRELLA_TILE_X, (stash_folded,))

    split_drops = geo.createNode("blast", "keep_water")
    split_drops.setInput(0, tile_w)
    split_drops.parm("group").set("@is_wipe=1")
    split_drops.parm("grouptype").set(3)

    shape_w = _create_wrangle(geo, "shape_pvc_beads", 2, VEX_UMBRELLA_SHAPE, (split_drops,))
    vdb_drops = geo.createNode("vdbfromparticles", "vdb_water")
    vdb_drops.setInput(0, shape_w)
    vdb_drops.parm("voxelsize").setExpression('ch("../vdb_voxel")')
    if vdb_drops.parm("usepscale") is not None:
        vdb_drops.parm("usepscale").set(1)
    smooth_drops = geo.createNode("vdbsmoothsdf", "smooth_water")
    smooth_drops.setInput(0, vdb_drops)
    if smooth_drops.parm("iterations") is not None:
        smooth_drops.parm("iterations").set(1)
    out_drop_vdb = geo.createNode("null", "OUT_DROP_VDB")
    out_drop_vdb.setInput(0, smooth_drops)

    split_wipe = geo.createNode("blast", "keep_wipe")
    split_wipe.setInput(0, tile_w)
    split_wipe.parm("group").set("@is_wipe=1")
    split_wipe.parm("grouptype").set(3)
    split_wipe.parm("negate").set(1)

    vdb_wipe = geo.createNode("vdbfromparticles", "vdb_wipe")
    vdb_wipe.setInput(0, split_wipe)
    vdb_wipe.parm("voxelsize").setExpression('ch("../vdb_voxel") * 1.65')
    if vdb_wipe.parm("usepscale") is not None:
        vdb_wipe.parm("usepscale").set(1)
    smooth_wipe = geo.createNode("vdbsmoothsdf", "smooth_wipe")
    smooth_wipe.setInput(0, vdb_wipe)
    if smooth_wipe.parm("iterations") is not None:
        smooth_wipe.parm("iterations").set(2)
    out_wipe_vdb = geo.createNode("null", "OUT_WIPE_VDB")
    out_wipe_vdb.setInput(0, smooth_wipe)

    bake_grid = geo.createNode("grid", "bake_grid")
    bake_grid.parm("orient").set("xy")
    bake_grid.parm("sizex").set(1.0)
    bake_grid.parm("sizey").set(1.0)
    bake_grid.parm("rows").setExpression('ch("../frame_res")')
    bake_grid.parm("cols").setExpression('ch("../frame_res")')

    bake_w = _create_wrangle(geo, "bake_packed_rgba", 2, VEX_BAKE_FLOW_PACKED_RGBA, (bake_grid, out_drop_vdb, out_wipe_vdb))
    bake_w.addSpareParmTuple(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1))
    bake_w.parm("normal_strength").setExpression('ch("../normal_strength")')

    out_bake = geo.createNode("null", "OUT_BAKE_GRID")
    out_bake.setInput(0, bake_w)
    out_bake.setDisplayFlag(True)
    out_bake.setRenderFlag(True)
    return geo


def build_umbrella_impact_baker():
    obj = hou.node("/obj")
    old = obj.node(IMPACT_NODE_NAME)
    if old is not None:
        old.destroy()

    geo = obj.createNode("geo", IMPACT_NODE_NAME)
    for c in geo.children():
        c.destroy()

    ptg = geo.parmTemplateGroup()
    folder = hou.FolderParmTemplate("umb_imp_ctrl", "Umbrella PVC Impact Baker")
    folder.addParmTemplate(hou.IntParmTemplate("variant", "Variant", 1, default_value=(0,), min=0, max=3))
    folder.addParmTemplate(hou.IntParmTemplate("local_frame", "Local Frame", 1, default_value=(2,), min=0, max=15))
    folder.addParmTemplate(hou.IntParmTemplate("frame_res", "Frame Res", 1, default_value=(256,), min=128, max=512))
    folder.addParmTemplate(hou.FloatParmTemplate("vdb_voxel", "VDB Voxel", 1, default_value=(0.0034,), min=0.0015, max=0.015))
    folder.addParmTemplate(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1, default_value=(1.48,), min=0.2, max=3.0))
    ptg.insertBefore(ptg.entries()[0], folder)
    geo.setParmTemplateGroup(ptg)

    pts_w = _create_wrangle(geo, "gen_umb_impacts", 0, VEX_UMBRELLA_IMPACT_POINTS)
    for pname in ["variant", "local_frame"]:
        pts_w.addSpareParmTuple(hou.IntParmTemplate(pname, pname, 1))
        pts_w.parm(pname).setExpression(f'ch("../{pname}")')

    vdb_imp = geo.createNode("vdbfromparticles", "vdb_impact")
    vdb_imp.setInput(0, pts_w)
    vdb_imp.parm("voxelsize").setExpression('ch("../vdb_voxel")')
    if vdb_imp.parm("usepscale") is not None:
        vdb_imp.parm("usepscale").set(1)
    if vdb_imp.parm("halfbandvoxels") is not None:
        vdb_imp.parm("halfbandvoxels").set(3.0)

    smooth_imp = geo.createNode("vdbsmoothsdf", "smooth_impact")
    smooth_imp.setInput(0, vdb_imp)
    if smooth_imp.parm("iterations") is not None:
        smooth_imp.parm("iterations").set(1)

    bake_grid = geo.createNode("grid", "impact_bake_grid")
    bake_grid.parm("orient").set("xy")
    bake_grid.parm("sizex").set(1.0)
    bake_grid.parm("sizey").set(1.0)
    bake_grid.parm("rows").setExpression('ch("../frame_res")')
    bake_grid.parm("cols").setExpression('ch("../frame_res")')

    bake_w = _create_wrangle(geo, "bake_impact_rgba", 2, VEX_BAKE_IMPACT_PACKED_RGBA, (bake_grid, smooth_imp, pts_w))
    bake_w.addSpareParmTuple(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1))
    bake_w.parm("normal_strength").setExpression('ch("../normal_strength")')

    out_bake = geo.createNode("null", "OUT_IMPACT_BAKE")
    out_bake.setInput(0, bake_w)
    return geo


# 5 Curated Hydrophobic PVC Umbrella Tiers (Mist Beads -> Torrential Curved-Dome Runoff)
UMBRELLA_TIERS = [
    ("UmbL1_MistBeads", {
        "spawn_rate": 2.4, "flow_bias": 0.22, "drop_scale": 1.02, "gravity": 0.72,
        "friction_threshold": 0.56, "wiggle_strength": 1.15, "coalesce_mult": 2.20,
        "trail_fade_frames": 24.0, "filament_life": 10.0, "filament_scale": 0.34,
        "vdb_voxel": 0.0022, "normal_strength": 1.38, "seed": 711.0
    }),
    ("UmbL2_LightBeads", {
        "spawn_rate": 3.8, "flow_bias": 0.38, "drop_scale": 1.06, "gravity": 0.98,
        "friction_threshold": 0.44, "wiggle_strength": 1.32, "coalesce_mult": 2.24,
        "trail_fade_frames": 26.0, "filament_life": 12.0, "filament_scale": 0.40,
        "vdb_voxel": 0.0022, "normal_strength": 1.40, "seed": 722.0
    }),
    ("UmbL3_SteadyRuns", {
        "spawn_rate": 5.6, "flow_bias": 0.56, "drop_scale": 1.10, "gravity": 1.28,
        "friction_threshold": 0.34, "wiggle_strength": 1.48, "coalesce_mult": 2.28,
        "trail_fade_frames": 28.0, "filament_life": 15.0, "filament_scale": 0.46,
        "vdb_voxel": 0.0022, "normal_strength": 1.42, "seed": 733.0
    }),
    ("UmbL4_HeavyPVC", {
        "spawn_rate": 8.0, "flow_bias": 0.75, "drop_scale": 1.14, "gravity": 1.62,
        "friction_threshold": 0.26, "wiggle_strength": 1.65, "coalesce_mult": 2.32,
        "trail_fade_frames": 26.0, "filament_life": 17.0, "filament_scale": 0.52,
        "vdb_voxel": 0.0022, "normal_strength": 1.45, "seed": 744.0
    }),
    ("UmbL5_StormCascade", {
        "spawn_rate": 11.2, "flow_bias": 0.92, "drop_scale": 1.18, "gravity": 2.02,
        "friction_threshold": 0.19, "wiggle_strength": 1.82, "coalesce_mult": 2.36,
        "trail_fade_frames": 24.0, "filament_life": 19.0, "filament_scale": 0.56,
        "vdb_voxel": 0.0022, "normal_strength": 1.48, "seed": 755.0
    }),
]


def _extract_moving_particles(g):
    """Extracts main non-wipe, non-trail, non-filament droplets with deterministic tracking keys."""
    n = len(g.points())
    if n == 0:
        return np.zeros((0, 3), dtype=np.float32), np.zeros(0, dtype=np.float32), np.zeros((0, 3), dtype=np.float32), []
    p = np.frombuffer(g.pointFloatAttribValuesAsString("P"), dtype=np.float32).reshape((-1, 3))
    pscale = np.frombuffer(g.pointFloatAttribValuesAsString("pscale"), dtype=np.float32)
    vel = np.frombuffer(g.pointFloatAttribValuesAsString("v"), dtype=np.float32).reshape((-1, 3))
    is_wipe = np.frombuffer(g.pointIntAttribValuesAsString("is_wipe"), dtype=np.int32)
    is_trail = np.frombuffer(g.pointIntAttribValuesAsString("is_trail"), dtype=np.int32)
    is_fil = np.frombuffer(g.pointIntAttribValuesAsString("is_filament"), dtype=np.int32)
    born = np.frombuffer(g.pointFloatAttribValuesAsString("born_frame"), dtype=np.float32)
    idr = np.frombuffer(g.pointFloatAttribValuesAsString("id_rand"), dtype=np.float32)

    keep = (is_wipe == 0) & (is_trail == 0) & (is_fil == 0)
    idx = np.nonzero(keep)[0]
    keys = [(int(round(float(born[i]))), int(round(float(idr[i]) * 1000000.0))) for i in idx]
    return p[idx], pscale[idx], vel[idx], keys


def _rasterize_umbrella_motion_frame(g_now_a, g_now_b, g_next_a, g_next_b, step, res_mv=MOTION_FRAME_RES, max_mv=0.22):
    """
    Rasterizes exact per-frame forward UV displacement (dx, dy) along each moving PVC umbrella
    droplet's swept capsule [P_now, P_next] (periodic X across gore width, non-periodic apex->rim Y).
    Zero-bias 8-bit encoding matching VRCRainWindow v1.0.2 / VRCRain_CanopyCore.cginc:
      R = round(128 + (dx / max_mv) * 127), G = round(128 + (dy / max_mv) * 127), B = moving mask, A = 255.
    """
    mv_dx = np.zeros((res_mv, res_mv), dtype=np.float32)
    mv_dy = np.zeros((res_mv, res_mv), dtype=np.float32)
    mv_mask = np.zeros((res_mv, res_mv), dtype=np.float32)

    records = []
    max_abs_disp = 0.0
    dt_out = float(step) / 24.0

    for g_now, g_next in ((g_now_a, g_next_a), (g_now_b, g_next_b)):
        if g_now is None:
            continue
        p_now, rad_now, v_now, keys_now = _extract_moving_particles(g_now)
        if len(keys_now) == 0:
            continue

        next_lookup = {}
        if g_next is not None:
            p_next, _, _, keys_next = _extract_moving_particles(g_next)
            for idx_n, kn in enumerate(keys_next):
                next_lookup[kn] = (float(p_next[idx_n, 0]), float(p_next[idx_n, 1]))

        for idx, k in enumerate(keys_now):
            px = float(p_now[idx, 0])
            py = float(p_now[idx, 1])
            pr = float(rad_now[idx])
            if k in next_lookup:
                nx, ny = next_lookup[k]
                dx = nx - px
                dy = ny - py
                dx -= round(dx)  # Periodic horizontal wrap only (Y is true apex->rim dome!)
                # Reject impossible >0.25/frame teleports (fallback to exact physics velocity)
                if abs(dx) > 0.25 or abs(dy) > 0.25:
                    dx = float(v_now[idx, 0]) * dt_out
                    dy = float(v_now[idx, 1]) * dt_out
            else:
                dx = float(v_now[idx, 0]) * dt_out
                dy = float(v_now[idx, 1]) * dt_out

            spd2 = dx * dx + dy * dy
            if spd2 > 1.6e-7:
                max_abs_disp = max(max_abs_disp, abs(dx), abs(dy))
                records.append((spd2, px, py, pr, dx, dy))

    records.sort(key=lambda item: item[0])
    coords_x = (np.arange(res_mv, dtype=np.float32) + 0.5) / float(res_mv) - 0.5
    coords_y = 0.5 - (np.arange(res_mv, dtype=np.float32) + 0.5) / float(res_mv)

    for _, px, py, pr, dx, dy in records:
        cap_r = max(pr * 1.60, 0.013)
        tail_back = pr * 0.75
        seg_len = float(np.hypot(dx, dy))
        ux = dx / max(seg_len, 1e-6)
        uy = dy / max(seg_len, 1e-6)

        ax = px - ux * tail_back
        ay = py - uy * tail_back
        bx = px + dx
        by = py + dy
        abx = bx - ax
        aby = by - ay
        ab_len2 = max(abx * abx + aby * aby, 1e-9)

        min_x = min(ax, bx) - cap_r
        max_x = max(ax, bx) + cap_r
        ox_list = [0.0]
        if min_x < -0.5:
            ox_list.append(1.0)
        if max_x > 0.5:
            ox_list.append(-1.0)

        r2 = cap_r * cap_r
        for ox in ox_list:
            sax = ax + ox
            sbx = bx + ox
            x0 = max(0, int(np.floor((min(sax, sbx) - cap_r + 0.5) * res_mv)))
            x1 = min(res_mv, int(np.ceil((max(sax, sbx) + cap_r + 0.5) * res_mv)) + 1)
            y0 = max(0, int(np.floor((0.5 - (max(ay, by) + cap_r)) * res_mv)))
            y1 = min(res_mv, int(np.ceil((0.5 - (min(ay, by) - cap_r)) * res_mv)) + 1)
            if x0 >= x1 or y0 >= y1:
                continue

            gx = coords_x[x0:x1][None, :]
            gy = coords_y[y0:y1][:, None]
            apx = gx - sax
            apy = gy - ay
            t = np.clip((apx * abx + apy * aby) / ab_len2, 0.0, 1.0)
            cx = sax + abx * t
            cy = ay + aby * t
            dist2 = (gx - cx) ** 2 + (gy - cy) ** 2
            hit = dist2 <= r2
            if np.any(hit):
                sub_dx = mv_dx[y0:y1, x0:x1]
                sub_dy = mv_dy[y0:y1, x0:x1]
                sub_m = mv_mask[y0:y1, x0:x1]
                sub_dx[hit] = dx
                sub_dy[hit] = dy
                sub_m[hit] = 1.0

    out_u8 = np.empty((res_mv, res_mv, 4), dtype=np.uint8)
    out_u8[:, :, 0] = np.clip(np.rint(128.0 + (mv_dx / max_mv) * 127.0), 1, 255).astype(np.uint8)
    out_u8[:, :, 1] = np.clip(np.rint(128.0 + (mv_dy / max_mv) * 127.0), 1, 255).astype(np.uint8)
    out_u8[:, :, 2] = np.clip(np.rint(mv_mask * 255.0), 0, 255).astype(np.uint8)
    out_u8[:, :, 3] = 255
    return out_u8, max_abs_disp


def bake_flow_slice(geo, tier_name, params, motion_only=False):
    for k, v in params.items():
        if geo.parm(k) is not None:
            geo.parm(k).set(v)

    loop_len = geo.parm("loop_sim_frames").evalAsInt()  # 128
    step = geo.parm("frame_step").evalAsInt()           # 2
    res = geo.parm("frame_res").evalAsInt()             # 256 -> 2048x2048 per slice
    res_mv = MOTION_FRAME_RES                           # 128 -> 1024x1024 per slice
    max_mv = UMBRELLA_TIER_MAX_MOTION_UV.get(tier_name, 0.22)
    cols, rows = 8, 8
    total_frames = cols * rows

    solver = geo.node("flow_solver")
    stash = geo.node("STASH_FOLDED_POINTS")
    bake_sop = geo.node("OUT_BAKE_GRID")

    dop = solver.node("d")
    if dop is not None and dop.parm("resimulate") is not None:
        dop.parm("resimulate").pressButton()

    sim_cache = {}
    for f in range(1, loop_len * 2 + 1):
        hou.setFrame(f)
        g = solver.geometry()
        if (f - 1) % step == 0:
            sim_cache[f] = g.freeze()

    atlas_f32 = None if motion_only else np.zeros((rows * res, cols * res, 4), dtype=np.float32)
    motion_u8 = np.zeros((rows * res_mv, cols * res_mv, 4), dtype=np.uint8)
    ix = iy = None
    cov_drop = 0.0
    peak_disp = 0.0

    for k in range(total_frames):
        fa = 1 + k * step
        fb = 1 + loop_len + k * step
        fa_next = fa + step
        fb_next = fb + step

        c, r = k % cols, k // cols
        mv_frame, f_disp = _rasterize_umbrella_motion_frame(
            sim_cache.get(fa), sim_cache.get(fb),
            sim_cache.get(fa_next), sim_cache.get(fb_next),
            step, res_mv=res_mv, max_mv=max_mv,
        )
        peak_disp = max(peak_disp, f_disp)
        motion_u8[r * res_mv:(r + 1) * res_mv, c * res_mv:(c + 1) * res_mv, :] = mv_frame

        if not motion_only:
            merged = hou.Geometry()
            if fa in sim_cache:
                merged.merge(sim_cache[fa])
            if fb in sim_cache:
                merged.merge(sim_cache[fb])

            stash.parm("stash").set(merged)
            g_bake = bake_sop.geometry()
            if ix is None:
                p_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("P"), dtype=np.float32).reshape((-1, 3))
                ix = np.clip(np.rint((p_buf[:, 0] + 0.5) * (res - 1)).astype(np.int32), 0, res - 1)
                iy = np.clip(np.rint((0.5 - p_buf[:, 1]) * (res - 1)).astype(np.int32), 0, res - 1)

            rgba_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("bake_rgba"), dtype=np.float32).reshape((-1, 4))
            cov_drop += float((rgba_buf[:, 3] > 0.06).mean())
            frame_f32 = np.empty((res, res, 4), dtype=np.float32)
            frame_f32[iy, ix] = rgba_buf
            atlas_f32[r * res:(r + 1) * res, c * res:(c + 1) * res, :] = frame_f32

    mv_cov = float((motion_u8[:, :, 2] > 20).mean())
    if motion_only:
        print(f"[HOUDINI_UMB_RAIN] {tier_name} [MOTION]: peak_disp={peak_disp:.4f}/{max_mv:.2f}, moving_cov={mv_cov:.4f}", flush=True)
        return None, motion_u8

    f0 = atlas_f32[0:res, 0:res, 3]
    f63 = atlas_f32[7 * res:8 * res, 7 * res:8 * res, 3]
    loop_diff = float(np.abs(f63 - f0).mean())
    print(f"[HOUDINI_UMB_RAIN] {tier_name}: avg_drop_cov={cov_drop / total_frames:.4f}, seamless_loop_diff(f63->f0)={loop_diff:.5f}, peak_disp={peak_disp:.4f}/{max_mv:.2f}", flush=True)
    return f32_to_u8_rgba(atlas_f32), motion_u8


def bake_impact_sheet(geo):
    res = geo.parm("frame_res").evalAsInt()
    cols, rows = 8, 8
    bake_sop = geo.node("OUT_IMPACT_BAKE")
    atlas_f32 = np.zeros((rows * res, cols * res, 4), dtype=np.float32)
    ix = iy = None

    for variant in range(4):
        geo.parm("variant").set(variant)
        for lf in range(16):
            geo.parm("local_frame").set(lf)
            g_bake = bake_sop.geometry()
            if ix is None:
                p_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("P"), dtype=np.float32).reshape((-1, 3))
                ix = np.clip(np.rint((p_buf[:, 0] + 0.5) * (res - 1)).astype(np.int32), 0, res - 1)
                iy = np.clip(np.rint((0.5 - p_buf[:, 1]) * (res - 1)).astype(np.int32), 0, res - 1)
            rgba_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("bake_rgba"), dtype=np.float32).reshape((-1, 4))
            frame_f32 = np.empty((res, res, 4), dtype=np.float32)
            frame_f32[iy, ix] = rgba_buf
            idx = variant * 16 + lf
            c, r = idx % cols, idx // cols
            atlas_f32[r * res:(r + 1) * res, c * res:(c + 1) * res, :] = frame_f32

    print(f"[HOUDINI_UMB_RAIN] ImpactSheet: max_splash_B={float(atlas_f32[:,:,2].max()):.3f}, max_alpha_A={float(atlas_f32[:,:,3].max()):.3f}", flush=True)
    return f32_to_u8_rgba(atlas_f32)


def main():
    t0 = time.time()
    motion_only = "--motion-only" in sys.argv
    print(f"[HOUDINI_UMB_RAIN] Starting Houdini {hou.applicationVersionString()} Dedicated Curved-PVC Umbrella Rain Bake (motion_only={motion_only})...", flush=True)
    flow_geo = build_umbrella_flow_baker()

    slices_u8 = []
    motion_slices_u8 = []
    for tier_name, params in UMBRELLA_TIERS:
        f_u8, m_u8 = bake_flow_slice(flow_geo, tier_name, params, motion_only=motion_only)
        if f_u8 is not None:
            slices_u8.append(f_u8)
        motion_slices_u8.append(m_u8)

    # Concatenate vertically into Unity 2022.3 native 1x5 Texture2DArray sheets
    motion_2darray = np.concatenate(motion_slices_u8, axis=0)
    write_png_rgba(OUT_MOTION_ARRAY_PNG, motion_2darray)
    mb_mv = os.path.getsize(OUT_MOTION_ARRAY_PNG) / (1024.0 * 1024.0)
    print(f"[HOUDINI_UMB_RAIN] Wrote {OUT_MOTION_ARRAY_PNG} ({motion_2darray.shape[1]}x{motion_2darray.shape[0]}, 1x5 Motion Texture2DArray, {mb_mv:.2f} MB)", flush=True)

    if not motion_only:
        sheet_2darray = np.concatenate(slices_u8, axis=0)
        write_png_rgba(OUT_FLOW_ARRAY_PNG, sheet_2darray)
        mb_flow = os.path.getsize(OUT_FLOW_ARRAY_PNG) / (1024.0 * 1024.0)
        print(f"[HOUDINI_UMB_RAIN] Wrote {OUT_FLOW_ARRAY_PNG} ({sheet_2darray.shape[1]}x{sheet_2darray.shape[0]}, 1x5 Texture2DArray, {mb_flow:.2f} MB)", flush=True)

        imp_geo = build_umbrella_impact_baker()
        imp_u8 = bake_impact_sheet(imp_geo)
        write_png_rgba(OUT_IMPACT_PNG, imp_u8)
        mb_imp = os.path.getsize(OUT_IMPACT_PNG) / (1024.0 * 1024.0)
        print(f"[HOUDINI_UMB_RAIN] Wrote {OUT_IMPACT_PNG} ({imp_u8.shape[1]}x{imp_u8.shape[0]}, {mb_imp:.2f} MB)", flush=True)

    print(f"[HOUDINI_UMB_RAIN] ALL DONE in {time.time() - t0:.1f}s!", flush=True)


if __name__ == "__main__":
    main()
