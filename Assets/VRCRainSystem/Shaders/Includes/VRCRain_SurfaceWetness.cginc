#ifndef VRCRAIN_SURFACE_WETNESS_INCLUDED
#define VRCRAIN_SURFACE_WETNESS_INCLUDED

#include "VRCRain_Common.cginc"
#include "VRCRain_RippleSync.cginc"

struct VRCRainSurfaceInputs
{
    float3 worldPos;
    float2 localUV;
    float3 worldTangent;
    float3 worldBitangent;
    float3 worldGeomNormal;
    float3 worldViewDir;

    float localRainFallback;
    float localWetnessFallback;
    float localPuddleFallback;
    float useRoofOcclusion;
    float useLocalUV;

    // Puddle & Ripple settings
    float puddleScale;
    float puddleCoverage;
    float puddleSharpness;
    float slopeCutoff;
    float slopeFalloff;
    float wetDarkening;
    float wetSmoothness;
    float puddleSmoothness;
    float puddleFlatten;
    float3 puddleTint;
    float puddleTintStrength;

    float rippleTiling;
    float rippleSpeed;
    float rippleStrength;
    float rippleCrestHighlight;
    float footRippleStrength;
    float windRippleTiling;
    float windRippleSpeed;
    float windRippleStrength;

    // Wall / Sloped Drips settings
    float enableWallDrips;
    float dripDensity;
    float flowLayerBias;
    float dripScale;
    float dripAspect;
    float dripSpeed;
    float dripStrength;
    float dripTrailDarken;
    float dripTrailGloss;
    float dripSlopeStart;
};

// =============================================================================
// Continuous Analytical Multi-Layer Voronoi Raindrop Ripples (100% Synced!)
// Uses VRCRain_EvalRippleCellState() shared with VRCRain_Splash.shader so every
// expanding concentric puddle ripple ring spawns at the EXACT sub-millimeter
// center & exact millisecond of its matching 3D Houdini FLIP splash crown!
// =============================================================================
inline void VRCRain_EvalAnalyticalRippleLayer(
    float2 uv,
    float timeVal,
    float rainRate,
    float seedOffset,
    float radiusWarpNoise,
    out float2 slopeOut,
    out float impactFlashOut)
{
    slopeOut = float2(0.0, 0.0);
    impactFlashOut = 0.0;

    float2 cellId = floor(uv);
    float2 cellF  = frac(uv);

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 neighbor = float2((float)x, (float)y);
            float2 id = cellId + neighbor;

            float2 dropInCell;
            float life, ampSeed, active, randSeed;
            VRCRain_EvalRippleCellState(id, timeVal, rainRate, seedOffset, dropInCell, life, ampSeed, active, randSeed);

            if (active < 0.5)
            {
                continue;
            }

            float2 dropCenter = neighbor + dropInCell;
            float2 delta = cellF - dropCenter;
            float distSq = dot(delta, delta);

            // Early reject outside maximum physical wave radius (0.48 cell units -> 100% seamless!)
            if (distSq > 0.2304)
            {
                continue;
            }

            float r = sqrt(distSq);

            // Physical decelerating capillary wavefront radius r0(t) with tiny organic radius wobble
            // (never shifts dropCenter, preserving 100% dead-center alignment with 3D FLIP splash crown!)
            float maxR = lerp(0.32, 0.45, ampSeed);
            float r0 = pow(life, 0.78) * maxR + radiusWarpNoise * 0.008 * life;
            float d = r - r0;

            // Narrow, delicate Gaussian wave packet (1 crisp leading crest + 1-2 fine trailing ripples)
            float packetWidth = lerp(0.024, 0.056, life);
            float invW = 1.0 / packetWidth;
            float dNorm = d * invW;
            if (abs(dNorm) > 2.6)
            {
                continue;
            }

            float env = exp(-dNorm * dNorm);
            float waveK = lerp(74.0, 54.0, life);
            float phase = d * waveK;

            // Exact analytical radial slope d/dr [ cos(k*d) * exp(-(d/w)^2) ]
            float radialSlope = (-sin(phase) - (2.0 * dNorm / (waveK * packetWidth)) * cos(phase)) * env;

            float fadeIn     = smoothstep(0.0, 0.055, life);
            float fadeOut    = pow(saturate(1.0 - life), 1.55);
            float centerSafe = smoothstep(0.002, 0.024, r);
            float borderSafe = 1.0 - smoothstep(0.36, 0.47, r);
            float amp        = lerp(0.65, 1.15, ampSeed) * fadeIn * fadeOut * centerSafe * borderSafe;

            float2 radialDir = (r > 1e-4) ? (delta / r) : float2(0.0, 0.0);
            slopeOut += radialDir * (radialSlope * amp);

            // Pinpoint bright glint right under the freshly erupting FLIP splash crown
            float impactDot = (1.0 - smoothstep(0.0, 0.040, r)) * (1.0 - smoothstep(0.0, 0.16, life));
            impactFlashOut = max(impactFlashOut, impactDot * ampSeed);
        }
    }
}

// =============================================================================
// V10.1 Photorealistic Architectural Wall & Fascia Flowing Water Rivulets!
// 100% PBR (zero flat emission, zero polka dots!), real-world mm/cm scale,
// strictly downward stick-slip gravity flow (dY/dt <= -0.17 < 0 everywhere),
// =============================================================================
// V1.3.3 Houdini 22 Seamless 5-Layer Flow + Optical Flow Motion Array Engine
// Uses 64-frame time-folded Houdini Flow 2DArray (R=Nx, G=Ny, B=Wipe, A=Height) paired with
// 1K Optical Flow Motion Array (_FlowMotionArray, sharing sampler_FlowRainArray for ZERO extra
// D3D11 sampler slots on 4-splat Terrains!) + Constant-Vector 4-Cardinal Downhill Projection.
// =============================================================================
UNITY_DECLARE_TEX2DARRAY(_FlowRainArray);
UNITY_DECLARE_TEX2DARRAY_NOSAMPLER(_FlowMotionArray);
half _FlowMotionScale;

static const float kVRCRainFlowFPS[5] = { 10.5, 13.5, 16.5, 20.0, 24.0 };
static const float kVRCRainFlowMaxMotionUV[5] = { 0.04, 0.06, 0.10, 0.13, 0.22 };

inline half4 VRCRain_SampleFlowArrayGrad(float2 atlasUV, float sliceIdx, float2 gdx, float2 gdy)
{
#if defined(SHADER_API_D3D11) || defined(SHADER_API_D3D12) || defined(SHADER_API_VULKAN) || defined(SHADER_API_METAL) || defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    return _FlowRainArray.SampleGrad(sampler_FlowRainArray, float3(atlasUV, sliceIdx), gdx, gdy);
#else
    return UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowRainArray, float3(atlasUV, sliceIdx), 0.0);
#endif
}

inline half4 VRCRain_SampleFlowMotionGrad(float2 atlasUV, float sliceIdx, float2 gdx, float2 gdy)
{
#if defined(SHADER_API_D3D11) || defined(SHADER_API_D3D12) || defined(SHADER_API_VULKAN) || defined(SHADER_API_METAL) || defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    return _FlowMotionArray.SampleGrad(sampler_FlowRainArray, float3(atlasUV, sliceIdx), gdx, gdy);
#else
    return UNITY_SAMPLE_TEX2DARRAY_SAMPLER_LOD(_FlowMotionArray, _FlowRainArray, float3(atlasUV, sliceIdx), 0.0);
#endif
}

inline half4 VRCRain_SampleSeamlessFlowSlice(
    float2 uv, float2 dUVx, float2 dUVy, int sliceIdx, float speedMult)
{
    const float COLS = 8.0;
    const float ROWS = 8.0;
    const float INV_GRID = 0.125;

    int clampedIdx = clamp(sliceIdx, 0, 4);
    float cycleFreq = max(kVRCRainFlowFPS[clampedIdx] * speedMult, 0.04) / 64.0;
    float exactFrame = frac(_Time.y * cycleFreq + (float)clampedIdx * 0.19) * 64.0;
    float f0 = fmod(floor(exactFrame), 64.0);
    float c0 = fmod(f0, COLS);
    float r0 = (ROWS - 1.0) - floor(f0 * INV_GRID);

    float2 gdx = dUVx * INV_GRID;
    float2 gdy = dUVy * INV_GRID;
    half4 res = half4(0.5, 0.5, 0.0, 0.0);

    #if !defined(_VRCRAIN_QUALITY_LITE)
        if (VRCRain_GetQualityTier() < 1.5)
        {
            float fBlend = frac(exactFrame);
            float f1 = fmod(f0 + 1.0, 64.0);
            float c1 = fmod(f1, COLS);
            float r1 = (ROWS - 1.0) - floor(f1 * INV_GRID);

            float2 uv0 = uv;
            float2 uv1 = uv;
            if (_FlowMotionScale > 0.001h)
            {
                float2 mvLocal = frac(uv) * 0.992 + 0.004;
                half4 mvRaw = VRCRain_SampleFlowMotionGrad((mvLocal + float2(c0, r0)) * INV_GRID, (float)clampedIdx, gdx, gdy);
                float moveGate = smoothstep(0.08, 0.35, (float)mvRaw.b);
                float2 motionUV = ((float2(mvRaw.rg) - (128.0 / 255.0)) * (255.0 / 127.0))
                                * (kVRCRainFlowMaxMotionUV[clampedIdx] * (float)_FlowMotionScale * moveGate);
                uv0 = uv - motionUV * fBlend;
                uv1 = uv + motionUV * (1.0 - fBlend);
            }

            float2 localUV0 = frac(uv0) * 0.996 + 0.002;
            float2 localUV1 = frac(uv1) * 0.996 + 0.002;
            half4 s0 = VRCRain_SampleFlowArrayGrad((localUV0 + float2(c0, r0)) * INV_GRID, (float)clampedIdx, gdx, gdy);
            half4 s1 = VRCRain_SampleFlowArrayGrad((localUV1 + float2(c1, r1)) * INV_GRID, (float)clampedIdx, gdx, gdy);
            res = lerp(s0, s1, (half)fBlend);
        }
        else
    #endif
        {
            float2 localUV = frac(uv) * 0.996 + 0.002;
            res = VRCRain_SampleFlowArrayGrad((localUV + float2(c0, r0)) * INV_GRID, (float)clampedIdx, gdx, gdy);
        }
    return res;
}

inline void VRCRain_EvalHoudiniFlowArray(
    float2 uv,
    float2 dUVx,
    float2 dUVy,
    float rainRate,
    float dripDensity,
    float flowLayerBias,
    float speedMult,
    out float2 normalXY,
    out float dropMask,
    out float wipeMask)
{
    normalXY = float2(0.0, 0.0);
    dropMask = 0.0;
    wipeMask = 0.0;

    float effDensity = saturate(rainRate * max(0.0, dripDensity));
    if (effDensity <= 0.005)
    {
        return;
    }

    float layerPos = clamp(effDensity * 4.0 + flowLayerBias, 0.0, 4.0);
    int sliceA = (int)floor(layerPos);
    int sliceB = min(sliceA + 1, 4);
    float blendW = frac(layerPos);

    half4 pA = VRCRain_SampleSeamlessFlowSlice(uv, dUVx, dUVy, sliceA, speedMult);
    half4 packed = pA;

    #if !defined(_VRCRAIN_QUALITY_LITE)
        if (blendW > 0.02 && sliceB > sliceA && VRCRain_GetQualityTier() < 1.5)
        {
            half4 pB = VRCRain_SampleSeamlessFlowSlice(uv + float2(0.17, 0.31), dUVx, dUVy, sliceB, speedMult);
            float2 nA = (pA.rg * 2.0 - 1.0) * (1.0 - blendW);
            float2 nB = (pB.rg * 2.0 - 1.0) * blendW;
            packed.rg = (half2)((nA + nB) * 0.5 + 0.5);
            packed.b  = lerp(pA.b, pB.b, (half)blendW);
            packed.a  = lerp(pA.a, pB.a, (half)blendW);
        }
    #endif

    float overBoost = saturate(dripDensity - 1.0);
    float dropLo = lerp(0.14, 0.03, saturate(dripDensity * 0.68));
    float dropHi = dropLo + lerp(0.20, 0.14, overBoost);
    float fadeIn = smoothstep(0.0, 0.16, effDensity);

    dropMask = smoothstep(dropLo, dropHi, (float)packed.a) * fadeIn;
    wipeMask = saturate(max(dropMask, (float)packed.b * lerp(0.55, 1.05, saturate(dripDensity * 0.72)))) * fadeIn;
    normalXY = ((float2)packed.rg * 2.0 - 1.0) * (dropMask * lerp(1.25, 1.75, overBoost));
}

inline half3 VRCRain_PerturbWorldToTangent(half3 baseTangentNormal, float3 worldDelta, float3 T, float3 B)
{
    half2 tbDelta = half2(dot(worldDelta, T), dot(worldDelta, B));
    return normalize(half3(baseTangentNormal.xy + tbDelta, baseTangentNormal.z));
}

inline void VRCRain_ApplyWetnessAndPuddles(
    VRCRainSurfaceInputs inp,
    sampler2D puddleMaskTex,
    sampler2D windNormalTex,
    inout half3 albedo,
    inout half3 tangentNormal,
    inout half metallic,
    inout half smoothness,
    out half3 rippleSparkleEmission)
{
    rippleSparkleEmission = half3(0.0, 0.0, 0.0);

    bool isLocalMode = (inp.useLocalUV > 0.5);
    float2 basePlanarCoord = isLocalMode ? (inp.localUV * 5.0) : inp.worldPos.xz;
    float2 dPlanarX = ddx(basePlanarCoord);
    float2 dPlanarY = ddy(basePlanarCoord);

    float3 dWPx = ddx(inp.worldPos);
    float3 dWPy = ddy(inp.worldPos);
    float2 dLocalX = ddx(inp.localUV);
    float2 dLocalY = ddy(inp.localUV);

    float3 N = normalize(inp.worldGeomNormal);
    // Surface wetness, puddles & slope flow respect static building roofs ONLY (carrying an umbrella never blow-dries wet streets!)
    float buildingExp = (inp.useRoofOcclusion > 0.5) ? VRCRain_SampleBuildingRoofNormal(inp.worldPos, N) : 1.0;
    float umbExp = (inp.useRoofOcclusion > 0.5) ? VRCRain_SampleUmbrellaExposure(inp.worldPos) : 1.0;

    float rainRate       = VRCRain_GetIntensity(inp.localRainFallback) * buildingExp;
    float rippleRainRate = rainRate * umbExp; // Umbrella gently pauses active raindrop impacts under canopy without drying the puddle!
    float wetness        = VRCRain_GetWetness(inp.localWetnessFallback) * buildingExp;
    float puddleLevel    = VRCRain_GetPuddleLevel(inp.localPuddleFallback) * buildingExp;

    if (wetness <= 0.001 && puddleLevel <= 0.001)
    {
        return;
    }

    float3 T = normalize(inp.worldTangent);
    float3 B = normalize(inp.worldBitangent);
    float3 V = normalize(inp.worldViewDir);

    // 1. Organic puddle basin mask (clean shoreline contrast between damp stone & glassy pools)
    float4 pMask = tex2Dgrad(
        puddleMaskTex,
        basePlanarCoord * inp.puddleScale,
        dPlanarX * inp.puddleScale,
        dPlanarY * inp.puddleScale);

    float upMask = saturate((N.y - inp.slopeCutoff) / max(0.02, inp.slopeFalloff));
    // Steep ramps & pitched roofs (> 18 deg) shed water into downhill runoff instead of pooling deep flat puddles!
    float flatPoolMask = smoothstep(0.91, 0.975, N.y);
    float basin = (pMask.r * 0.84 + pMask.a * 0.16) * upMask * flatPoolMask;
    float threshold = 1.0 - saturate(puddleLevel * inp.puddleCoverage);
    float puddleMask = saturate((basin - threshold) * inp.puddleSharpness) * step(0.005, puddleLevel);

    // 2. Porous darkening (Lagarde PBR wetness: damp stone gets richly darker; puddles are calm dark mirrors)
    float dampMask = saturate(wetness * (0.72 + 0.28 * pMask.a));
    float porousFactor = 1.0 - metallic * 0.85;
    albedo *= lerp(1.0, inp.wetDarkening, dampMask * porousFactor);
    albedo = lerp(albedo, albedo * 0.60 + inp.puddleTint * 0.40, puddleMask * inp.puddleTintStrength);

    // Calm mirror water flattens underlying asphalt/stone micro-bump inside puddles
    tangentNormal = normalize(lerp(tangentNormal, half3(0.0, 0.0, 1.0), puddleMask * saturate(inp.puddleFlatten)));

    // 3. Synchronized Continuous Analytical Multi-Layer Voronoi Raindrop Ripples!
    float3 worldWaterDelta = float3(0.0, 0.0, 0.0);
    half2 localTangentWaterDelta = half2(0.0, 0.0);
    float totalImpactFlash = 0.0;

    if (rippleRainRate > 0.005 && puddleMask > 0.01)
    {
        float pixelFootprint = max(length(dPlanarX), length(dPlanarY));
        float aaPrimary   = 1.0 - smoothstep(0.025, 0.16, pixelFootprint * inp.rippleTiling);
        float aaSecondary = 1.0 - smoothstep(0.018, 0.11, pixelFootprint * inp.rippleTiling * VRCRAIN_L2_SCALE);
        float aaStorm     = 1.0 - smoothstep(0.014, 0.085, pixelFootprint * inp.rippleTiling * VRCRAIN_L3_SCALE);

        float radWarp = (pMask.g * 2.0 - 1.0);
        float tBase = _Time.y * inp.rippleSpeed;
        float densMul = VRCRain_GetRainDensityMul(1.0);
        float qTier = VRCRain_GetQualityTier();

        // Layer 1: Primary crisp raindrop rings (EXACT cell grid synced to GroundSplash Mode 3 & 4!)
        float2 uv1 = basePlanarCoord * inp.rippleTiling;
        float2 slope1;
        float impact1;
        VRCRain_EvalAnalyticalRippleLayer(uv1, tBase, rippleRainRate, VRCRAIN_L1_SEED, radWarp, slope1, impact1);
        float2 ripSlope = slope1 * (inp.rippleStrength * aaPrimary);
        totalImpactFlash = impact1 * aaPrimary;

        #if !defined(_VRCRAIN_QUALITY_LITE)
            if (qTier < 1.5)
            {
                // Layer 2: Rotated 37 deg finer secondary droplets (EXACT cell grid synced to GroundSplash Layer 2!)
                float2 uv2 = VRCRain_Rot37(basePlanarCoord) * (inp.rippleTiling * VRCRAIN_L2_SCALE) + VRCRAIN_L2_OFFSET;

                float2 slope2Rot;
                float impact2;
                VRCRain_EvalAnalyticalRippleLayer(
                    uv2, tBase * VRCRAIN_L2_SPEED_MUL, rippleRainRate * 0.90, VRCRAIN_L2_SEED, -radWarp, slope2Rot, impact2);

                float2 slope2 = VRCRain_InvRot37(slope2Rot);
                ripSlope += slope2 * (inp.rippleStrength * 0.64 * aaSecondary);
                totalImpactFlash = max(totalImpactFlash, impact2 * 0.80 * aaSecondary);

                // Layer 3: High-Density Torrential Storm micro-ripples (Ultra tier only; scales with rainDensityMultiplier!)
                float l3Rate = (qTier < 0.5) ? saturate((rippleRainRate * densMul - 0.60) * 0.90) : 0.0;
                if (l3Rate > 0.02 && aaStorm > 0.02)
                {
                    float2 uv3 = VRCRain_Rot71(basePlanarCoord) * (inp.rippleTiling * VRCRAIN_L3_SCALE) + VRCRAIN_L3_OFFSET;
                    float2 slope3Rot;
                    float impact3;
                    VRCRain_EvalAnalyticalRippleLayer(
                        uv3, tBase * VRCRAIN_L3_SPEED_MUL, l3Rate, VRCRAIN_L3_SEED, radWarp * 0.7, slope3Rot, impact3);
                    float2 slope3 = VRCRain_InvRot71(slope3Rot);
                    ripSlope += slope3 * (inp.rippleStrength * 0.46 * aaStorm * l3Rate);
                    totalImpactFlash = max(totalImpactFlash, impact3 * 0.68 * aaStorm * l3Rate);
                }
            }
        #endif

        float slopeLen = length(ripSlope);
        if (slopeLen > 0.55)
        {
            ripSlope *= (0.55 / slopeLen);
        }

        float rippleSurfaceWeight = puddleMask * saturate(rippleRainRate * 1.15);
        if (isLocalMode)
        {
            localTangentWaterDelta += (half2)(ripSlope * rippleSurfaceWeight);
        }
        else
        {
            worldWaterDelta.xz += ripSlope * rippleSurfaceWeight;
        }

        float NdotV = saturate(dot(N, V));
        float grazing = 0.25 + 0.75 * pow(1.0 - NdotV, 2.5);
        float3 skyTint = VRCRain_GetSkyTint(float3(0.78, 0.86, 0.96));
        float flashPwr = 0.0;
        float3 flashTint = VRCRain_EvalStormLightning(reflect(-V, N), flashPwr);
        float glint = (pow(saturate(totalImpactFlash), 2.2) * 0.95 + saturate(slopeLen * 1.4) * 0.14) * puddleMask;
        rippleSparkleEmission = (half3)((skyTint + flashTint * 0.45) * (glint * inp.rippleCrestHighlight * saturate(rippleRainRate) * grazing));
    }

    // 3b. Avatar Footstep Puddle Ripples (6 concurrent walking/running expanding pure-PBR wave wakes!)
    if (puddleMask > 0.03 && inp.footRippleStrength > 0.005)
    {
        float2 footSlopeXZ;
        float footCrest;
        VRCRain_EvalFootstepRipples(inp.worldPos, footSlopeXZ, footCrest);
        if (dot(footSlopeXZ, footSlopeXZ) > 1e-6)
        {
            worldWaterDelta.xz += footSlopeXZ * (puddleMask * 0.48 * inp.footRippleStrength);
            float footGrazing = 0.18 + 0.82 * pow(1.0 - saturate(dot(N, V)), 2.5);
            float3 skyTintF = VRCRain_GetSkyTint(float3(0.80, 0.88, 0.98));
            rippleSparkleEmission += (half3)(skyTintF * (footCrest * puddleMask * footGrazing * 0.045 * inp.footRippleStrength));
        }
    }

    // 3c. Optional Ultra-Subtle Micro Surface Tension (defaults to 0.0 for mirror-clean puddles)
    if (puddleMask > 0.02 && inp.windRippleStrength > 0.001)
    {
        float3 windVel = VRCRain_GetWindVelocity(float3(1.2, 0.0, 0.5));
        float windLen = length(windVel.xz);
        float2 windDir = (windLen > 0.01) ? (windVel.xz / windLen) : float2(0.8, 0.6);
        float windSpd = _Time.y * inp.windRippleSpeed * (0.25 + 0.14 * min(windLen, 6.0));
        float gustScale = saturate(0.25 + windLen * 0.12);

        float2 wGx = dPlanarX * inp.windRippleTiling;
        float2 wGy = dPlanarY * inp.windRippleTiling;
        float2 wUV1 = basePlanarCoord * inp.windRippleTiling - windDir * windSpd;
        half3 wn1 = UnpackNormal(tex2Dgrad(windNormalTex, wUV1, wGx, wGy));
        float2 wind2D = wn1.xy * (inp.windRippleStrength * gustScale * puddleMask);

        if (isLocalMode)
        {
            localTangentWaterDelta += (half2)wind2D;
        }
        else
        {
            worldWaterDelta.xz += wind2D;
        }
    }

    // 4. V1.3.5 RainWindow Houdini 5-Layer Flow + Optical Flow 2DArray for Terrains, Slopes & Vertical Walls!
    // Constant-Vector 4-Cardinal Downhill Projection eliminates ALL reverse-flow bugs while exposing full density/tier/aspect/gloss control!
    float dripWetBoost = 0.0;
    if (inp.enableWallDrips > 0.5 && inp.dripDensity > 0.005 && wetness > 0.02)
    {
        float slopeLo = max(0.005, inp.dripSlopeStart * 0.35);
        float slopeHi = max(slopeLo + 0.04, inp.dripSlopeStart + 0.06);
        float runoffMask = smoothstep(slopeLo, slopeHi, 1.0 - N.y) * smoothstep(-0.35, -0.05, N.y);
        float flowSpeed = clamp(inp.dripSpeed * 3.8, 0.25, 2.5);
        float flowScale = max(0.25, inp.dripScale * 0.82);
        float aspectSqrt = sqrt(clamp(inp.dripAspect, 0.25, 4.0));
        float2 scaleUV = float2(flowScale * aspectSqrt, flowScale / aspectSqrt);
        float trailDarkFactor = 1.0 - saturate(inp.dripTrailDarken);

        if (runoffMask > 0.01)
        {
            if (isLocalMode)
            {
                float2 lScale = scaleUV * 2.2;
                float2 lUV = inp.localUV * lScale;
                float2 nLoc;
                float dLoc, wLoc;
                VRCRain_EvalHoudiniFlowArray(lUV, dLocalX * lScale, dLocalY * lScale, rainRate, inp.dripDensity, inp.flowLayerBias, flowSpeed, nLoc, dLoc, wLoc);

                albedo *= lerp(1.0, trailDarkFactor, wLoc * runoffMask * wetness * porousFactor);
                localTangentWaterDelta += (half2)(nLoc * (runoffMask * wetness * inp.dripStrength * 0.95));
                dripWetBoost = max(dripWetBoost, saturate(dLoc * 0.98 + wLoc * 0.88) * runoffMask * wetness);
            }
            else
            {
                float horizLen2 = N.x * N.x + N.z * N.z;
                if (horizLen2 > 1e-4)
                {
                    // Smooth ridge-free weights (Nx=0 -> wX=0, Nz=0 -> wZ=0 -> ZERO seam across any mountain crest!)
                    float wX = (N.x * N.x) / horizLen2;
                    float wZ = 1.0 - wX;

                    float3 deltaX = float3(0.0, 0.0, 0.0), deltaZ = float3(0.0, 0.0, 0.0);
                    float dX = 0.0, trX = 0.0, dZ = 0.0, trZ = 0.0;

                    // East/West Cardinal Downhill Branch: dv_up/ds_down in [-1.0, -0.65] -> ALWAYS DOWNHILL!
                    if (wX > 0.02)
                    {
                        float sX = (N.x >= 0.0) ? 1.0 : -1.0;
                        float2 uvX  = float2(sX * inp.worldPos.z, -sX * inp.worldPos.x * 0.65 + inp.worldPos.y * 0.76) * scaleUV;
                        float2 dUx  = float2(sX * dWPx.z,         -sX * dWPx.x * 0.65         + dWPx.y * 0.76) * scaleUV;
                        float2 dUy  = float2(sX * dWPy.z,         -sX * dWPy.x * 0.65         + dWPy.y * 0.76) * scaleUV;
                        float2 nX;
                        VRCRain_EvalHoudiniFlowArray(uvX, dUx, dUy, rainRate, inp.dripDensity, inp.flowLayerBias, flowSpeed, nX, dX, trX);
                        float3 U_X = float3(0.0, 0.0, sX);
                        float3 V_X = normalize(float3(-sX * N.y, max(1e-4, abs(N.x)), 0.0));
                        deltaX = U_X * nX.x + V_X * nX.y;
                    }

                    // North/South Cardinal Downhill Branch: strictly constant world vectors -> ZERO reverse flow even 10km from origin!
                    if (wZ > 0.02)
                    {
                        float sZ = (N.z >= 0.0) ? 1.0 : -1.0;
                        float2 uvZ  = float2(-sZ * inp.worldPos.x, -sZ * inp.worldPos.z * 0.65 + inp.worldPos.y * 0.76) * scaleUV + float2(0.37, 0.19);
                        float2 dUxZ = float2(-sZ * dWPx.x,         -sZ * dWPx.z * 0.65         + dWPx.y * 0.76) * scaleUV;
                        float2 dUyZ = float2(-sZ * dWPy.x,         -sZ * dWPy.z * 0.65         + dWPy.y * 0.76) * scaleUV;
                        float2 nZ;
                        VRCRain_EvalHoudiniFlowArray(uvZ, dUxZ, dUyZ, rainRate, inp.dripDensity, inp.flowLayerBias, flowSpeed, nZ, dZ, trZ);
                        float3 U_Z = float3(-sZ, 0.0, 0.0);
                        float3 V_Z = normalize(float3(0.0, max(1e-4, abs(N.z)), -sZ * N.y));
                        deltaZ = U_Z * nZ.x + V_Z * nZ.y;
                    }

                    float totalDrops = dX * wX + dZ * wZ;
                    float totalTrails = trX * wX + trZ * wZ;

                    // Pure Houdini 5-layer Flow wipe/droplet masks (avoids extra sampler register on 4-splat Terrains!)
                    albedo *= lerp(1.0, trailDarkFactor, saturate(totalTrails * 0.92) * runoffMask * wetness * porousFactor);
                    worldWaterDelta += (deltaX * wX + deltaZ * wZ) * (runoffMask * wetness * inp.dripStrength * 1.15);
                    dripWetBoost = max(dripWetBoost, saturate(totalDrops * 0.98 + totalTrails * 0.88) * runoffMask * wetness);
                }
            }
        }
    }

    tangentNormal = normalize(half3(tangentNormal.xy + localTangentWaterDelta, tangentNormal.z));
    tangentNormal = VRCRain_PerturbWorldToTangent(tangentNormal, worldWaterDelta, T, B);

    // 5. Realistic artist-tunable smoothness progression (dry matte -> damp wet -> glossy flowing rivulets -> mirror puddle!)
    half dampSmooth = lerp(smoothness, max(smoothness, (half)inp.wetSmoothness), dampMask * 0.78h);
    half wallSmooth = lerp(dampSmooth, max(dampSmooth, (half)inp.dripTrailGloss), (half)dripWetBoost);
    smoothness = lerp(wallSmooth, max(wallSmooth, (half)inp.puddleSmoothness), puddleMask);
}

#endif // VRCRAIN_SURFACE_WETNESS_INCLUDED
