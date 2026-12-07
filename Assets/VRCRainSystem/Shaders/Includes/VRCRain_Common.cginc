#ifndef VRCRAIN_COMMON_INCLUDED
#define VRCRAIN_COMMON_INCLUDED

#include "UnityCG.cginc"

// ============================================================================
// VRChat Global Weather Uniforms (MUST start with _Udon for VRCShader API!)
// ============================================================================
// x: rainIntensity (0..1), y: wetness (0..1), z: puddleDepth (0..1), w: controllerActive (0 or 1)
float4 _UdonVRCRain_Params;

// xyz: world-space wind velocity (m/s), w: scalar wind strength multiplier
float4 _UdonVRCRain_Wind;

// rgb: sky / volumetric-cloud ambient tint, a: backlight transmission boost
float4 _UdonVRCRain_SkyTint;

// CloudSky / CloudSkyLite Synchronized Storm Lightning:
// xyz: unit world direction toward active bolt, w: current flash intensity (0..2.5; < 0 enables standalone shader clock)
float4 _UdonVRCRain_Lightning;
// rgb: ionized plasma tint, a: rain density master multiplier (0.2..4.0, 0 = default 1.0)
float4 _UdonVRCRain_LightningColor;

// Local per-player runtime quality tier (0 = Ultra, 1 = Balanced / No-Grab, 2 = VR Lite / Fast)
float _UdonVRCRain_QualityTier;

// Avatar Footstep Puddle Ripple Ring Buffer (6 concurrent steps: xyz = worldPos, w = ageSec, < 0 inactive)
float4 _UdonVRCRain_Foot0;
float4 _UdonVRCRain_Foot1;
float4 _UdonVRCRain_Foot2;
float4 _UdonVRCRain_Foot3;
float4 _UdonVRCRain_Foot4;
float4 _UdonVRCRain_Foot5;

// Dynamic Handheld Umbrella Shelter Cones (up to 4 moving umbrellas: xyz = canopy rim center WS, w = shelterRadiusMeters, <= 0 inactive)
float4 _UdonVRCRain_Umbrella0;
float4 _UdonVRCRain_Umbrella1;
float4 _UdonVRCRain_Umbrella2;
float4 _UdonVRCRain_Umbrella3;

// Dynamic Multiplayer Avatar Interaction (up to 6 nearest players' head/shoulder domes + local player left/right hands!)
// xyz = worldPos of head/shoulder dome (or hand palm), w = radiusMeters (<= 0 inactive)
float4 _UdonVRCRain_Avatar0;
float4 _UdonVRCRain_Avatar1;
float4 _UdonVRCRain_Avatar2;
float4 _UdonVRCRain_Avatar3;
float4 _UdonVRCRain_Avatar4;
float4 _UdonVRCRain_Avatar5;
float4 _UdonVRCRain_HandL;
float4 _UdonVRCRain_HandR;
// x: curtainPartingStrength (m), y: contactSplashRim (0..2), z: avatarRainShieldHeight (m), w: enabledFlag (0 or 1)
float4 _UdonVRCRain_AvatarParams;

// x: snapped camX, y: camTopY, z: snapped camZ, w: invOrthoDiameter (1 / (2*orthoSize), 0 = disabled)
float4 _UdonVRCRain_OccOrigin;

// x: nearClip, y: farClip, z: surfaceBias, w: verticalSoftness
float4 _UdonVRCRain_OccRange;

// Non-stereo 2D depth RenderTexture from overhead orthographic camera
sampler2D_float _UdonVRCRain_OccDepthTex;
float4 _UdonVRCRain_OccDepthTex_TexelSize;

// ============================================================================
// Safe Accessors (gracefully fall back to local defaults if controller absent)
// ============================================================================
inline float VRCRain_GetIntensity(float localFallback)
{
    return (_UdonVRCRain_Params.w > 0.5) ? saturate(_UdonVRCRain_Params.x) : localFallback;
}

inline float VRCRain_GetWetness(float localFallback)
{
    return (_UdonVRCRain_Params.w > 0.5) ? saturate(_UdonVRCRain_Params.y) : localFallback;
}

inline float VRCRain_GetPuddleLevel(float localFallback)
{
    return (_UdonVRCRain_Params.w > 0.5) ? saturate(_UdonVRCRain_Params.z) : localFallback;
}

inline float3 VRCRain_GetWindVelocity(float3 localFallback)
{
    return (_UdonVRCRain_Params.w > 0.5) ? _UdonVRCRain_Wind.xyz : localFallback;
}

inline float3 VRCRain_GetSkyTint(float3 localFallback)
{
    return (_UdonVRCRain_Params.w > 0.5) ? _UdonVRCRain_SkyTint.rgb : localFallback;
}

inline float VRCRain_GetBacklightBoost(float localFallback)
{
    return (_UdonVRCRain_Params.w > 0.5) ? _UdonVRCRain_SkyTint.a : localFallback;
}

inline float VRCRain_GetRainDensityMul(float localFallback)
{
    return (_UdonVRCRain_LightningColor.a > 0.01) ? _UdonVRCRain_LightningColor.a : localFallback;
}

inline float VRCRain_GetQualityTier()
{
    return (_UdonVRCRain_Params.w > 0.5) ? _UdonVRCRain_QualityTier : 0.0;
}

// Exact CloudSkyStormLightning.cginc multi-stroke restrike waveform (leader + main return stroke + dart restrikes!)
inline float VRCRain_LightningHash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

inline float VRCRain_EvalRestrikeEnvelope(float phase01, float seed)
{
    const float activeWin = 0.30;
    if (phase01 <= 0.0 || phase01 >= activeWin) return 0.0;
    float u = phase01 / activeWin;
    float r = VRCRain_LightningHash11(seed * 29.7 + 3.1);
    float s0 = smoothstep(0.14, 0.20, u) * exp(-max(u - 0.20, 0.0) * 26.0) * 0.42;
    float s1 = smoothstep(0.53, 0.595, u) * exp(-max(u - 0.595, 0.0) * 14.5);
    float s2 = smoothstep(0.75, 0.78, u) * exp(-max(u - 0.78, 0.0) * 28.0) * lerp(0.55, 0.85, r);
    float s3 = (r > 0.32) ? (smoothstep(0.88, 0.905, u) * exp(-max(u - 0.905, 0.0) * 32.0) * 0.48) : 0.0;
    return saturate(max(max(s0, s1), max(s2, s3)));
}

// Returns active directional storm lightning radiance (synced 1:1 with chris0214/CloudSky & CloudSkyLite!)
inline float3 VRCRain_EvalStormLightning(float3 refDir, out float flashPower)
{
    float3 plasma = (dot(_UdonVRCRain_LightningColor.rgb, float3(1, 1, 1)) > 0.05)
        ? _UdonVRCRain_LightningColor.rgb
        : float3(0.74, 0.86, 1.0);

    float pwr = max(0.0, _UdonVRCRain_Lightning.w);
    float3 dir = _UdonVRCRain_Lightning.xyz;
    float dirLen = length(dir);
    float3 flashDir = (dirLen > 0.01) ? (dir / dirLen) : float3(0.25, 0.45, 0.85);

    // If controller hasn't pushed an explicit pulse, allow deterministic CloudSky-synced Edit-Mode flashes when w < -0.5
    if (_UdonVRCRain_Lightning.w < -0.5)
    {
        float rain = VRCRain_GetIntensity(0.0);
        float stormGate = smoothstep(0.75, 0.98, rain);
        if (stormGate > 0.01)
        {
            float freq = 0.16;
            float clock0 = max(_Time.y, 0.0) * freq + 13.18;
            float id0 = floor(clock0);
            float p0 = VRCRain_EvalRestrikeEnvelope(clock0 - id0, id0 + 11.0);
            float az0 = frac(id0 * 0.61803399) * 6.2831853;
            pwr = p0 * stormGate * 1.35;
            flashDir = normalize(float3(sin(az0), 0.38, cos(az0)));
        }
    }

    flashPower = pwr;
    if (pwr <= 0.002) return float3(0.0, 0.0, 0.0);

    float dirWeight = 0.32 + 0.68 * pow(saturate(dot(normalize(refDir), flashDir) * 0.5 + 0.5), 2.6);
    return plasma * (pwr * dirWeight);
}

// Single footstep concentric expanding puddle ripple wave packet (footData.w = age in seconds, < 0 inactive!)
inline void VRCRain_AddSingleFootRipple(float3 worldPos, float4 footData, inout float2 slopeXZ, inout float crest)
{
    float age = footData.w;
    if (age <= 0.002 || age >= 2.20) return;
    if (abs(worldPos.y - footData.y) > 0.45) return;

    float2 delta = worldPos.xz - footData.xz;
    float r = length(delta);
    if (r < 0.015 || r > 1.85) return;

    float angWarp = sin(atan2(delta.y, delta.x) * 3.0 + footData.x * 5.1) * 0.012;
    float waveFront = 0.08 + age * 0.80;
    float distFromFront = (r + angWarp) - waveFront;
    float env = exp(-distFromFront * distFromFront * 34.0);
    float decay = (1.0 - smoothstep(0.18, 2.20, age)) * smoothstep(0.0, 0.04, age);
    float wAmp = env * decay * 0.84;
    if (wAmp <= 0.002) return;

    float phase = distFromFront * 35.0;
    float radialSlope = cos(phase) * wAmp;
    slopeXZ += (delta / r) * radialSlope;
    // Razor-thin wave crest peak only (prevents milky white bullseye bands!)
    crest = max(crest, pow(saturate(sin(phase)), 6.0) * wAmp);
}

inline void VRCRain_EvalFootstepRipples(float3 worldPos, out float2 footSlopeXZ, out float footCrest)
{
    footSlopeXZ = float2(0.0, 0.0);
    footCrest = 0.0;
    VRCRain_AddSingleFootRipple(worldPos, _UdonVRCRain_Foot0, footSlopeXZ, footCrest);
    VRCRain_AddSingleFootRipple(worldPos, _UdonVRCRain_Foot1, footSlopeXZ, footCrest);
    VRCRain_AddSingleFootRipple(worldPos, _UdonVRCRain_Foot2, footSlopeXZ, footCrest);
    VRCRain_AddSingleFootRipple(worldPos, _UdonVRCRain_Foot3, footSlopeXZ, footCrest);
    VRCRain_AddSingleFootRipple(worldPos, _UdonVRCRain_Foot4, footSlopeXZ, footCrest);
    VRCRain_AddSingleFootRipple(worldPos, _UdonVRCRain_Foot5, footSlopeXZ, footCrest);
}

// ============================================================================
// Internal Depth Tap Helper (handles Reversed-Z cleanly)
// ============================================================================
inline float VRCRain_DecodeOccDepthToTopY(float2 uv, out float validHit)
{
    float rawDepth = tex2Dlod(_UdonVRCRain_OccDepthTex, float4(saturate(uv), 0.0, 0.0)).r;

    #if defined(UNITY_REVERSED_Z)
        float lin01 = 1.0 - rawDepth;
    #else
        float lin01 = rawDepth;
    #endif

    if (lin01 >= 0.998)
    {
        validHit = 0.0;
        return -99999.0;
    }

    validHit = 1.0;
    float distFromCam = lerp(_UdonVRCRain_OccRange.x, _UdonVRCRain_OccRange.y, lin01);
    return _UdonVRCRain_OccOrigin.y - distFromCam;
}

// ============================================================================
// Overhead Exposed Surface Height Lookup (used by Vertex-Snapped Ground Splashes!)
// Returns 1.0 when a solid open-sky surface exists under worldXZ (outputs surfaceY).
// Automatically snaps onto plazas, ramps, AND rooftops — NEVER onto sheltered indoor floors!
// ============================================================================
inline float VRCRain_SampleOverheadSurfaceY(float2 worldXZ, out float surfaceY)
{
    surfaceY = 0.0;
    float invDiam = _UdonVRCRain_OccOrigin.w;
    if (invDiam <= 1e-5)
    {
        return 0.0;
    }

    float2 uv;
    uv.x = (worldXZ.x - _UdonVRCRain_OccOrigin.x) * invDiam + 0.5;
    uv.y = (worldXZ.y - _UdonVRCRain_OccOrigin.z) * invDiam + 0.5;

    float2 edgeDist = min(uv, 1.0 - uv);
    float boundsMask = step(0.015, min(edgeDist.x, edgeDist.y));
    if (boundsMask <= 0.5)
    {
        return 0.0;
    }

    float validHit = 0.0;
    float topY = VRCRain_DecodeOccDepthToTopY(uv, validHit);
    surfaceY = topY;
    return validHit * boundsMask;
}

// ============================================================================
// Overhead Height-Depth Roof Occlusion (with Horizontal Normal Bias + Soft 4-Tap Edge!)
// Returns 1.0 when exposed to open sky, 0.0 when sheltered under a roof/ceiling.
// ============================================================================
inline float VRCRain_EvalSingleOccExposure(float2 uv, float worldY, float bias, float softness)
{
    float validHit = 0.0;
    float roofTopY = VRCRain_DecodeOccDepthToTopY(uv, validHit);
    if (validHit < 0.5)
    {
        return 1.0;
    }
    return saturate((worldY - (roofTopY - bias - softness)) / softness);
}

// ============================================================================
// Dynamic Moving Umbrella Shelter Shield (up to 4 VRChat Pickup Umbrellas!)
// Returns 1.0 when exposed, 0.0 when sheltered underneath an active umbrella canopy.
// Wind-shifts the dry rain shadow slightly downwind so shelter feels 100% physically grounded!
// ============================================================================
inline float VRCRain_EvalSingleUmbrellaShelter(float3 worldPos, float4 umb, float2 windXZ)
{
    if (umb.w <= 0.02) return 1.0;
    float dy = umb.y - worldPos.y;
    // Only shelters volume BELOW the umbrella canopy (leaves top vinyl surface exposed to rain!)
    if (dy < -0.10 || dy > 4.2) return 1.0;

    float2 shadowCenter = umb.xz + windXZ * (clamp(dy, 0.0, 3.2) * 0.042);
    float r = length(worldPos.xz - shadowCenter);
    float radialOut = smoothstep(umb.w * 0.84, umb.w * 1.05, r);
    float topOut = smoothstep(-0.02, 0.14, -dy);
    return max(radialOut, topOut);
}

inline float VRCRain_SampleUmbrellaExposure(float3 worldPos)
{
    float2 windXZ = VRCRain_GetWindVelocity(float3(0.0, 0.0, 0.0)).xz;
    float e = 1.0;
    e = min(e, VRCRain_EvalSingleUmbrellaShelter(worldPos, _UdonVRCRain_Umbrella0, windXZ));
    e = min(e, VRCRain_EvalSingleUmbrellaShelter(worldPos, _UdonVRCRain_Umbrella1, windXZ));
    e = min(e, VRCRain_EvalSingleUmbrellaShelter(worldPos, _UdonVRCRain_Umbrella2, windXZ));
    e = min(e, VRCRain_EvalSingleUmbrellaShelter(worldPos, _UdonVRCRain_Umbrella3, windXZ));
    return e;
}

// ============================================================================
// Dynamic Multiplayer Avatar Head/Shoulders + Local Hands Rain & Eave-Curtain Interaction!
// - Air rain (RainStreak, ParallaxRainShells, Splash): shields player torso/legs cleanly
//   below head/shoulders & hands without ever blow-drying wet streets under the player's feet!
// - Roof Eave Curtain (RoofEaveDrip): cuts off water stream below head/shoulders/hands/umbrellas,
//   smoothly parts & bends streams around both sides, and adds a shimmering contact splash rim!
// ============================================================================
inline float VRCRain_EvalSingleAvatarAirRain(float3 worldPos, float4 av, float2 windXZ, float maxDropH)
{
    if (av.w <= 0.02) return 1.0;
    float R = av.w;
    float dy = av.y - worldPos.y;
    if (dy < -R * 0.55 || dy > maxDropH) return 1.0;

    float2 shadowCenter = av.xz + windXZ * (clamp(dy, 0.0, maxDropH) * 0.042);
    float r = length(worldPos.xz - shadowCenter);
    float radialOut = smoothstep(R * 0.72, R * 1.15, r);
    float topOut = smoothstep(-0.04, R * 0.45, -dy);
    return max(radialOut, topOut);
}

inline float VRCRain_SampleAvatarAirExposure(float3 worldPos)
{
    if (_UdonVRCRain_AvatarParams.w < 0.5) return 1.0;
    float2 windXZ = VRCRain_GetWindVelocity(float3(0.0, 0.0, 0.0)).xz;
    float dropH = (_UdonVRCRain_AvatarParams.z > 0.2) ? _UdonVRCRain_AvatarParams.z : 2.15;
    float e = 1.0;
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_Avatar0, windXZ, dropH));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_Avatar1, windXZ, dropH));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_Avatar2, windXZ, dropH));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_Avatar3, windXZ, dropH));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_Avatar4, windXZ, dropH));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_Avatar5, windXZ, dropH));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_HandL,   windXZ, 1.55));
    e = min(e, VRCRain_EvalSingleAvatarAirRain(worldPos, _UdonVRCRain_HandR,   windXZ, 1.55));
    return e;
}

inline void VRCRain_EvalSingleCurtainBlocker(
    float3 worldPos,
    float3 tangentWS,
    float2 windXZ,
    float4 blk,
    float partStrength,
    float maxTrailH,
    inout float cutVis,
    inout float uDeflect,
    inout float contactRim,
    inout float3 vertPush)
{
    if (blk.w <= 0.02) return;
    float R = blk.w;
    float dy = blk.y - worldPos.y;
    if (dy < -R * 1.15 || dy > maxTrailH) return;

    float2 shadowCenter = blk.xz + windXZ * (clamp(dy, 0.0, maxTrailH) * 0.042);
    float2 dXZ = worldPos.xz - shadowCenter;
    float r = length(dXZ);
    if (r > R * 2.4) return;

    // Curved crown silhouette (follows rounded head/shoulders, hand palm, or umbrella dome!)
    float rn = saturate(r / max(R, 1e-4));
    float domeLift = sqrt(saturate(1.0 - rn * rn)) * (R * 0.48);
    float relBelowCrown = (blk.y + domeLift) - worldPos.y;

    // 1. Clean water-curtain cutoff gap directly beneath the blocker
    float gapR = R * (0.94 + saturate(dy / max(1.0, maxTrailH)) * 0.14);
    float radialKeep = smoothstep(gapR * 0.72, gapR * 1.16, r);
    float topKeep = 1.0 - smoothstep(-0.04, 0.11, relBelowCrown);
    cutVis = min(cutVis, max(radialKeep, topKeep));

    // 2. Smooth lateral parting along curtain tangent + gentle 3D deflection bow around obstacle
    float belowEnv = smoothstep(-R * 0.55, 0.14, relBelowCrown) * (1.0 - smoothstep(maxTrailH * 0.55, maxTrailH, dy));
    float sideEnv = exp(-pow(r / max(R * 1.18, 0.05), 2.0)) * belowEnv;
    float2 tXZ = tangentWS.xz;
    float tLen = length(tXZ);
    float2 tDir = (tLen > 1e-4) ? (tXZ / tLen) : float2(1.0, 0.0);
    float sideSign = dot(dXZ, tDir) / max(r, 0.04);
    uDeflect -= sideSign * sideEnv * partStrength;

    float2 outDirXZ = (r > 1e-4) ? (dXZ / r) : float2(0.0, 1.0);
    float pushProfile = exp(-pow(r / max(R * 1.10, 0.05), 2.0))
                      * smoothstep(-R * 0.45, 0.12, relBelowCrown)
                      * (1.0 - smoothstep(0.35, 1.65, dy));
    vertPush.xz += outDirXZ * (pushProfile * R * 0.40);

    // 3. Shimmering splash/mist impact rim along the top curved contact arc!
    float crownBand = exp(-pow(relBelowCrown / max(0.055, R * 0.28), 2.0));
    float crownRad = 1.0 - smoothstep(R * 0.65, R * 1.18, r);
    contactRim = max(contactRim, crownBand * crownRad);
}

inline void VRCRain_EvalAvatarCurtainInteraction(
    float3 worldPos,
    float3 tangentWS,
    float2 windXZ,
    out float cutVis,
    out float uDeflect,
    out float contactRim,
    out float3 vertPush)
{
    cutVis = 1.0;
    uDeflect = 0.0;
    contactRim = 0.0;
    vertPush = float3(0.0, 0.0, 0.0);

    float partStr = (_UdonVRCRain_AvatarParams.w > 0.5) ? _UdonVRCRain_AvatarParams.x : 0.20;

    // 1. Handheld Umbrellas ALWAYS part & block roof eave curtains!
    VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Umbrella0, partStr * 1.35, 3.8, cutVis, uDeflect, contactRim, vertPush);
    VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Umbrella1, partStr * 1.35, 3.8, cutVis, uDeflect, contactRim, vertPush);
    VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Umbrella2, partStr * 1.35, 3.8, cutVis, uDeflect, contactRim, vertPush);
    VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Umbrella3, partStr * 1.35, 3.8, cutVis, uDeflect, contactRim, vertPush);

    // 2. Multiplayer Avatar Head/Shoulders + Local Player Hands!
    if (_UdonVRCRain_AvatarParams.w > 0.5)
    {
        float dropH = (_UdonVRCRain_AvatarParams.z > 0.2) ? _UdonVRCRain_AvatarParams.z : 2.35;
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Avatar0, partStr, dropH, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Avatar1, partStr, dropH, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Avatar2, partStr, dropH, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Avatar3, partStr, dropH, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Avatar4, partStr, dropH, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_Avatar5, partStr, dropH, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_HandL,   partStr * 0.90, 2.2, cutVis, uDeflect, contactRim, vertPush);
        VRCRain_EvalSingleCurtainBlocker(worldPos, tangentWS, windXZ, _UdonVRCRain_HandR,   partStr * 0.90, 2.2, cutVis, uDeflect, contactRim, vertPush);
    }

    uDeflect = clamp(uDeflect, -0.35, 0.35);
}

// Building-roof-only exposure with 4-tap PCF & vertical wall normal bias (ignores umbrellas so holding an umbrella
// never falsely blow-dries soaked outdoor streets, puddles, walls, terrain, or shrubs!).
inline float VRCRain_SampleBuildingRoofNormal(float3 worldPos, float3 worldNormal)
{
    float invDiam = _UdonVRCRain_OccOrigin.w;
    if (invDiam <= 1e-5)
    {
        return 1.0;
    }

    float horizFactor = saturate(1.0 - abs(worldNormal.y));
    float2 horizN = worldNormal.xz;
    float horizLen = length(horizN);
    float2 normBiasXZ = (horizLen > 1e-4) ? ((horizN / max(horizLen, 1e-5)) * (horizFactor * 0.24)) : float2(0.0, 0.0);

    float2 uv;
    uv.x = (worldPos.x + normBiasXZ.x - _UdonVRCRain_OccOrigin.x) * invDiam + 0.5;
    uv.y = (worldPos.z + normBiasXZ.y - _UdonVRCRain_OccOrigin.z) * invDiam + 0.5;

    float2 edgeDist = min(uv, 1.0 - uv);
    float boundsFade = saturate(min(edgeDist.x, edgeDist.y) * 16.0);
    if (boundsFade <= 0.001)
    {
        return 1.0;
    }

    // Only upward-facing rooftops/ramps need full surfaceBias (0.24m) to prevent self-shadowing;
    // interior walls & ceiling undersides under thin roofs use tight bias so they stay 100% dry!
    float upWeight = smoothstep(0.15, 0.55, worldNormal.y);
    float bias     = lerp(0.02, max(0.05, _UdonVRCRain_OccRange.z), upWeight);
    float softness = lerp(0.10, max(0.05, _UdonVRCRain_OccRange.w), upWeight);

    float2 texel = (_UdonVRCRain_OccDepthTex_TexelSize.x > 1e-5)
        ? (_UdonVRCRain_OccDepthTex_TexelSize.xy * 1.15)
        : float2(1.0 / 512.0, 1.0 / 512.0);

    float e0 = VRCRain_EvalSingleOccExposure(uv + float2(-texel.x, -texel.y), worldPos.y, bias, softness);
    float e1 = VRCRain_EvalSingleOccExposure(uv + float2( texel.x, -texel.y), worldPos.y, bias, softness);
    float e2 = VRCRain_EvalSingleOccExposure(uv + float2(-texel.x,  texel.y), worldPos.y, bias, softness);
    float e3 = VRCRain_EvalSingleOccExposure(uv + float2( texel.x,  texel.y), worldPos.y, bias, softness);
    float exposed = (e0 + e1 + e2 + e3) * 0.25;

    return lerp(1.0, exposed, boundsFade);
}

// ============================================================================
// Strict Zero-Penetration Air-Rain Occlusion (for RainStreak & ParallaxRainShells!)
// Unlike ground/roof surfaces (which need -0.24m bias so rooftops stay wet), falling air rain
// MUST stop strictly AT/ABOVE roofTopY (+0.09m margin absorbs curved/sloped ceiling quantization),
// preventing 0.5m rain-streak poke-through under thin roofs, curved ceilings & NoRainBlocker tops!
// ============================================================================
inline float VRCRain_SampleAirRainBuildingOnly(float3 worldPos)
{
    float invDiam = _UdonVRCRain_OccOrigin.w;
    if (invDiam <= 1e-5)
    {
        return 1.0;
    }

    float2 uv;
    uv.x = (worldPos.x - _UdonVRCRain_OccOrigin.x) * invDiam + 0.5;
    uv.y = (worldPos.z - _UdonVRCRain_OccOrigin.z) * invDiam + 0.5;

    float2 edgeDist = min(uv, 1.0 - uv);
    float boundsFade = saturate(min(edgeDist.x, edgeDist.y) * 16.0);
    if (boundsFade <= 0.001)
    {
        return 1.0;
    }

    float validHit = 0.0;
    float roofTopY = VRCRain_DecodeOccDepthToTopY(uv, validHit);
    if (validHit < 0.5)
    {
        return 1.0;
    }

    // Strictly 0.0 for any air raindrop at or below roofTopY + 0.09m; fades smoothly to 1.0 by +0.21m above ground/roofs.
    float exposed = saturate((worldPos.y - (roofTopY + 0.09)) / 0.12);
    return lerp(1.0, exposed, boundsFade);
}

inline float VRCRain_SampleAirRainExposure(float3 worldPos)
{
    float umbExp = VRCRain_SampleUmbrellaExposure(worldPos);
    float avExp  = VRCRain_SampleAvatarAirExposure(worldPos);
    return min(min(umbExp, avExp), VRCRain_SampleAirRainBuildingOnly(worldPos));
}

inline float VRCRain_SampleRoofExposureNormal(float3 worldPos, float3 worldNormal)
{
    float umbExp = VRCRain_SampleUmbrellaExposure(worldPos);
    return min(umbExp, VRCRain_SampleBuildingRoofNormal(worldPos, worldNormal));
}

// Building-roof-only exposure (ignores dynamic umbrella shelter cones so umbrella rim curtains & drops never self-clip!)
inline float VRCRain_SampleBuildingRoofOnly(float3 worldPos)
{
    float invDiam = _UdonVRCRain_OccOrigin.w;
    if (invDiam <= 1e-5)
    {
        return 1.0;
    }
    float2 uv;
    uv.x = (worldPos.x - _UdonVRCRain_OccOrigin.x) * invDiam + 0.5;
    uv.y = (worldPos.z - _UdonVRCRain_OccOrigin.z) * invDiam + 0.5;
    float2 edgeDist = min(uv, 1.0 - uv);
    float boundsFade = saturate(min(edgeDist.x, edgeDist.y) * 16.0);
    if (boundsFade <= 0.001)
    {
        return 1.0;
    }
    float bias = max(0.05, _UdonVRCRain_OccRange.z);
    float softness = max(0.05, _UdonVRCRain_OccRange.w);
    float exposed = VRCRain_EvalSingleOccExposure(uv, worldPos.y, bias, softness);
    return lerp(1.0, exposed, boundsFade);
}

inline float VRCRain_SampleRoofExposure(float3 worldPos)
{
    return VRCRain_SampleRoofExposureNormal(worldPos, float3(0.0, 1.0, 0.0));
}

// Combined single-tap Overhead Height + Roof Exposure (used by dual-layer Volumetric Fog
// so ground-hugging rain spray mist auto-tracks sloped streets/terrain with 0 extra texture reads!)
inline float VRCRain_SampleOverheadHeightAndExposure(float3 worldPos, out float surfaceY, out float hasSurface)
{
    surfaceY = 0.0;
    hasSurface = 0.0;
    float invDiam = _UdonVRCRain_OccOrigin.w;
    if (invDiam <= 1e-5)
    {
        return 1.0;
    }

    float2 uv;
    uv.x = (worldPos.x - _UdonVRCRain_OccOrigin.x) * invDiam + 0.5;
    uv.y = (worldPos.z - _UdonVRCRain_OccOrigin.z) * invDiam + 0.5;

    float2 edgeDist = min(uv, 1.0 - uv);
    float boundsFade = saturate(min(edgeDist.x, edgeDist.y) * 16.0);
    if (boundsFade <= 0.001)
    {
        return 1.0;
    }

    float validHit = 0.0;
    float topY = VRCRain_DecodeOccDepthToTopY(uv, validHit);
    surfaceY = topY;
    hasSurface = validHit * boundsFade;
    if (validHit < 0.5)
    {
        return 1.0;
    }

    float bias = max(0.05, _UdonVRCRain_OccRange.z);
    float softness = max(0.05, _UdonVRCRain_OccRange.w);
    float exposed = saturate((worldPos.y - (topY - bias - softness)) / softness);
    return lerp(1.0, exposed, boundsFade);
}

// ============================================================================
// 3D Volume Glimmer / Scintillation Helper
// ============================================================================
inline float VRCRain_SampleGlimmer(sampler3D volumeTex, float3 worldPos, float randomSeed, float scale, float speed)
{
    float3 uvw = worldPos * scale + float3(randomSeed * 3.17, _Time.y * speed, randomSeed * 7.41);
    float g = tex3D(volumeTex, uvw).g;
    return saturate((g - 0.36) * 2.45);
}

// ============================================================================
// Zero-Dependency Local Scene Illumination (VRC Light Volumes v2/v3 Auto-Compat + Unity Light Probes!)
// Enabled in SM 3.5+ atmospheric/particle shaders via #define VRCRAIN_ENABLE_VRCLV.
// Zero cost (1 scalar branch) when VRCLV is not installed; auto-reads baked 3D voxel light
// & dynamic VRCLV point/spot/area lights when active, falling back cleanly to Unity Light Probes!
// ============================================================================
#if defined(VRCRAIN_ENABLE_VRCLV) && SHADER_TARGET >= 35

uniform float _UdonLightVolumeEnabled;
uniform float _UdonLightVolumeCount;
uniform float _UdonLightVolumeAdditiveCount;
uniform float _UdonLightVolumeAdditiveMaxOverdraw;
uniform float _UdonLightVolumeProbesBlend;
uniform float _UdonLightVolumeSharpBounds;
uniform float _UdonPointLightVolumeCount;

uniform float4x4 _UdonLightVolumeInvWorldMatrix[32];
uniform float4   _UdonLightVolumeUvwScale[96];
uniform float4   _UdonLightVolumeColor[32];
uniform float4   _UdonLightVolumeInvLocalEdgeSmooth[32];

uniform float4   _UdonPointLightVolumePosition[128];
uniform float4   _UdonPointLightVolumeColor[128];
uniform float4   _UdonPointLightVolumeDirection[128];
uniform float4   _UdonPointLightVolumeCustomID[128];

uniform Texture3D _UdonLightVolume;
uniform SamplerState sampler_UdonLightVolume;

inline float3 VRCRain_VRCLV_SampleL0Atlas(uint volId, float3 localUVW)
{
    uint idx = volId * 3u;
    float4 p0 = _UdonLightVolumeUvwScale[idx];
    float4 p1 = _UdonLightVolumeUvwScale[idx + 1u];
    float4 p2 = _UdonLightVolumeUvwScale[idx + 2u];
    float3 atlasScale = float3(p0.w, p1.w, p2.w);
    float3 uvw0 = p0.xyz + saturate(localUVW + 0.5) * atlasScale;
    float3 l0 = _UdonLightVolume.SampleLevel(sampler_UdonLightVolume, uvw0, 0).rgb;
    return max(float3(0.0, 0.0, 0.0), l0 * _UdonLightVolumeColor[volId].rgb);
}

inline float VRCRain_VRCLV_EdgeMask(float3 localUVW, uint volId)
{
    float3 fade = saturate((0.5 - abs(localUVW)) * _UdonLightVolumeInvLocalEdgeSmooth[volId].xyz);
    return fade.x * fade.y * fade.z;
}

// Strictly guarded Light Probe / Ambient fallback: NEVER reads stale unity_SHAr/g/b when LIGHTPROBE_SH is inactive (fixes DX12/Bakery flicker!)
inline float3 VRCRain_SafeUnityProbeOrAmbient()
{
    #if defined(LIGHTPROBE_SH)
        return max(float3(0.0, 0.0, 0.0), float3(unity_SHAr.w, unity_SHAg.w, unity_SHAb.w));
    #else
        return max(float3(0.0, 0.0, 0.0), UNITY_LIGHTMODEL_AMBIENT.rgb);
    #endif
}

// Samples local baked 3D radiance (VRCLV 3D Voxel Atlas when active, or guarded Light Probes / Ambient otherwise)
inline float3 VRCRain_SampleLocalSceneRadiance(float3 worldPos)
{
    float3 probeL0 = VRCRain_SafeUnityProbeOrAmbient();
    float3 accum = probeL0;

    [branch] if (_UdonLightVolumeEnabled > 0.5)
    {
        uint volCount = min((uint)_UdonLightVolumeCount, 32u);
        uint addCount = min((uint)_UdonLightVolumeAdditiveCount, volCount);
        accum = float3(0.0, 0.0, 0.0);

        // 1. Primary regular baked light volume (with smooth edge blend)
        if (volCount > addCount)
        {
            uint idA = addCount;
            float3 localA = float3(0.0, 0.0, 0.0);
            [loop]
            for (; idA < volCount; idA++)
            {
                localA = mul(_UdonLightVolumeInvWorldMatrix[idA], float4(worldPos, 1.0)).xyz;
                if (all(abs(localA) <= 0.5)) break;
            }

            if (idA >= volCount)
            {
                accum = (_UdonLightVolumeProbesBlend > 0.5)
                    ? probeL0
                    : VRCRain_VRCLV_SampleL0Atlas(volCount - 1u, localA);
            }
            else
            {
                float3 colA = VRCRain_VRCLV_SampleL0Atlas(idA, localA);
                float maskA = VRCRain_VRCLV_EdgeMask(localA, idA);
                if (maskA >= 0.995 || _UdonLightVolumeSharpBounds > 0.5)
                {
                    accum = colA;
                }
                else
                {
                    uint idB = idA + 1u;
                    float3 localB = float3(0.0, 0.0, 0.0);
                    [loop]
                    for (; idB < volCount; idB++)
                    {
                        localB = mul(_UdonLightVolumeInvWorldMatrix[idB], float4(worldPos, 1.0)).xyz;
                        if (all(abs(localB) <= 0.5)) break;
                    }
                    float3 colB = (idB < volCount)
                        ? VRCRain_VRCLV_SampleL0Atlas(idB, localB)
                        : ((_UdonLightVolumeProbesBlend > 0.5) ? probeL0 : colA);
                    accum = lerp(colB, colA, maskA);
                }
            }
        }
        else
        {
            accum = probeL0;
        }

        // 2. Additive glow volumes (neon windows, vending machines, emissive portals; capped at 4 overdraw)
        if (addCount > 0u)
        {
            uint maxOver = min(max((uint)_UdonLightVolumeAdditiveMaxOverdraw, 1u), 4u);
            uint hits = 0u;
            [loop]
            for (uint aid = 0u; aid < addCount && hits < maxOver; aid++)
            {
                float3 localAdd = mul(_UdonLightVolumeInvWorldMatrix[aid], float4(worldPos, 1.0)).xyz;
                if (all(abs(localAdd) <= 0.5))
                {
                    float m = VRCRain_VRCLV_EdgeMask(localAdd, aid);
                    accum += VRCRain_VRCLV_SampleL0Atlas(aid, localAdd) * m;
                    hits++;
                }
            }
        }
    }

    return max(float3(0.0, 0.0, 0.0), accum);
}

// Spatial-only VRCLV 3D Voxel radiance for world-scale atmospheric volumes (VolumetricRainFog).
// Never smears a single-point Unity Light Probe (or stale SH register on DX12) across the entire 240m sky!
inline float3 VRCRain_SampleSpatialVolumeRadianceOnly(float3 worldPos)
{
    float3 res = float3(0.0, 0.0, 0.0);
    [branch] if (_UdonLightVolumeEnabled > 0.5)
    {
        res = VRCRain_SampleLocalSceneRadiance(worldPos);
    }
    return res;
}

// Samples VRCLV dynamic Point / Spot / Area lights for atmospheric mist & raindrop scattering
inline float3 VRCRain_EvalVRCLV_DynamicLights(float3 worldPos, float3 viewDirToCam, float hgG, uint maxActive)
{
    float3 sumLit = float3(0.0, 0.0, 0.0);

    [branch] if (_UdonLightVolumeEnabled > 0.5 && _UdonPointLightVolumeCount > 0.5)
    {
        uint lightCount = min((uint)_UdonPointLightVolumeCount, 128u);
        uint activeHits = 0u;
        float g2 = hgG * hgG;

        [loop]
        for (uint pid = 0u; pid < lightCount && activeHits < maxActive; pid++)
        {
            float4 posData = _UdonPointLightVolumePosition[pid];
            float3 toLight = posData.xyz - worldPos;
            float distSq = dot(toLight, toLight);
            float4 cidData = _UdonPointLightVolumeCustomID[pid];
            float rangeSq = cidData.z;
            if (rangeSq <= 1e-4 || distSq > rangeSq) continue;

            float4 colData = _UdonPointLightVolumeColor[pid];
            float invDist = rsqrt(max(distSq, 0.04));
            float3 L = toLight * invDist;

            float rangeFade = saturate(1.0 - distSq / rangeSq);
            rangeFade *= rangeFade;
            float att = rangeFade / (0.65 + distSq * 0.32);

            // Spot light cone attenuation (negative posData.w indicates Spot light in VRCLV protocol)
            if (posData.w < 0.0)
            {
                float4 spotDir = _UdonPointLightVolumeDirection[pid];
                float cosOuter = (cidData.x < -0.5) ? rsqrt(1.0 + colData.w * colData.w) : colData.w;
                float cosAng = dot(normalize(spotDir.xyz + float3(0.0, 1e-5, 0.0)), -L);
                if (cosAng <= cosOuter) continue;
                float coneFall = saturate((cosAng - cosOuter) / max(0.08, 1.0 - cosOuter));
                att *= coneFall * coneFall;
            }
            else if (colData.w > 1.5)
            {
                // Area light (glowing shop windows / vending machines): wider soft volumetric bloom
                att = rangeFade / (1.0 + distSq * 0.22) * 0.72;
            }

            // Mild forward-scattering Henyey-Greenstein phase so lamps bloom naturally when looked toward
            float cosTheta = dot(-viewDirToCam, L);
            float denom = max(0.08, 1.0 + g2 - 2.0 * hgG * cosTheta);
            float phase = lerp(0.55, (1.0 - g2) / pow(denom, 1.5), 0.55);

            sumLit += max(float3(0.0, 0.0, 0.0), colData.rgb) * (att * phase);
            activeHits++;
        }
    }

    return sumLit;
}

#else

inline float3 VRCRain_SampleLocalSceneRadiance(float3 worldPos)
{
    #if defined(LIGHTPROBE_SH)
        return max(float3(0.0, 0.0, 0.0), float3(unity_SHAr.w, unity_SHAg.w, unity_SHAb.w));
    #else
        return max(float3(0.0, 0.0, 0.0), UNITY_LIGHTMODEL_AMBIENT.rgb);
    #endif
}

inline float3 VRCRain_SampleSpatialVolumeRadianceOnly(float3 worldPos)
{
    return float3(0.0, 0.0, 0.0);
}

inline float3 VRCRain_EvalVRCLV_DynamicLights(float3 worldPos, float3 viewDirToCam, float hgG, uint maxActive)
{
    return float3(0.0, 0.0, 0.0);
}

#endif

#endif // VRCRAIN_COMMON_INCLUDED
