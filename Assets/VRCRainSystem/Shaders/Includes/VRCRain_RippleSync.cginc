#ifndef VRCRAIN_RIPPLE_SYNC_INCLUDED
#define VRCRAIN_RIPPLE_SYNC_INCLUDED

// =============================================================================
// Shared Deterministic Multi-Layer Voronoi Raindrop Generator
// Guarantees 100.00% mathematical lockstep synchronization (position + birth time)
// between analytical puddle ripples (LitWetSurface) and 3D FLIP splashes + beads!
// =============================================================================

// Exact unit-length 37-degree & 71-degree rotation constants (cos^2 + sin^2 = 1.0000000)
#define VRCRAIN_ROT37_C 0.79863551
#define VRCRAIN_ROT37_S 0.60181502
#define VRCRAIN_ROT71_C 0.32556815
#define VRCRAIN_ROT71_S 0.94551858

#define VRCRAIN_L2_SCALE 1.58
#define VRCRAIN_L2_OFFSET float2(7.41, 3.89)
#define VRCRAIN_L1_SEED 11.3
#define VRCRAIN_L2_SEED 53.7
#define VRCRAIN_L2_SPEED_MUL 1.28

// Layer 3: High-Density Torrential Storm Micro-Ripples & Splashes (scales in smoothly with rainDensityMultiplier!)
#define VRCRAIN_L3_SCALE 2.24
#define VRCRAIN_L3_OFFSET float2(13.73, 9.17)
#define VRCRAIN_L3_SEED 97.1
#define VRCRAIN_L3_SPEED_MUL 1.56

inline float2 VRCRain_Rot37(float2 p)
{
    return float2(
        p.x * VRCRAIN_ROT37_C - p.y * VRCRAIN_ROT37_S,
        p.x * VRCRAIN_ROT37_S + p.y * VRCRAIN_ROT37_C);
}

inline float2 VRCRain_InvRot37(float2 p)
{
    return float2(
        p.x * VRCRAIN_ROT37_C + p.y * VRCRAIN_ROT37_S,
       -p.x * VRCRAIN_ROT37_S + p.y * VRCRAIN_ROT37_C);
}

inline float2 VRCRain_Rot71(float2 p)
{
    return float2(
        p.x * VRCRAIN_ROT71_C - p.y * VRCRAIN_ROT71_S,
        p.x * VRCRAIN_ROT71_S + p.y * VRCRAIN_ROT71_C);
}

inline float2 VRCRain_InvRot71(float2 p)
{
    return float2(
        p.x * VRCRAIN_ROT71_C + p.y * VRCRAIN_ROT71_S,
       -p.x * VRCRAIN_ROT71_S + p.y * VRCRAIN_ROT71_C);
}

// Fast stateless 2D -> 4D hash (identical in vertex & fragment stages!)
inline float4 VRCRain_Hash42(float2 p)
{
    float4 p4 = frac(float4(p.xyxy) * float4(0.1031, 0.1030, 0.0973, 0.1099));
    p4 += dot(p4, p4.wzxy + 33.33);
    return frac((p4.xxyz + p4.yzzw) * p4.zywx);
}

// Evaluates exact deterministic impact state for a single integer Voronoi cell `id`.
// Couples directly to BOTH rainRate AND global rainDensityMultiplier (0.2..4.0x) so ground splashes
// and puddle ripples scale 1:1 with torrential storm rain density!
inline void VRCRain_EvalRippleCellState(
    float2 id,
    float timeVal,
    float rainRate,
    float seedOffset,
    out float2 dropCenterInCell,
    out float life,
    out float ampSeed,
    out float active,
    out float randSeed)
{
    float densMul = VRCRain_GetRainDensityMul(1.0);
    float4 baseH = VRCRain_Hash42(id + seedOffset);
    float cycleSpeed = lerp(0.82, 1.22, baseH.x);
    float rawT = timeVal * cycleSpeed + baseH.y * 7.13;
    float cycleIdx = floor(rawT);
    float cycleFrac = frac(rawT);

    // Duty cycle expands smoothly with rain density (calm mirror gaps in light rain -> rapid storm impacts!)
    float activeSpan = lerp(0.68, 0.90, saturate((rainRate * densMul - 0.35) * 0.65));
    float4 h = VRCRain_Hash42(id + float2(cycleIdx * 17.31, cycleIdx * 31.17) + seedOffset);
    float densityFactor = lerp(0.55, 1.48, saturate((densMul - 0.20) / 2.40));
    float spawnProb = saturate(rainRate * densityFactor * 0.92 + 0.03);

    active = (cycleFrac < activeSpan && h.z <= spawnProb) ? 1.0 : 0.0;
    life = saturate(cycleFrac / activeSpan);
    dropCenterInCell = lerp(0.14, 0.86, h.xy);
    ampSeed = h.w;
    randSeed = frac(h.x * 13.37 + h.y * 29.11 + h.w * 7.19);
}

#endif // VRCRAIN_RIPPLE_SYNC_INCLUDED
