#ifndef VRC_RAIN_WINDOW_COMMON_INCLUDED
#define VRC_RAIN_WINDOW_COMMON_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"

// ============================================================================
// Uniform Declarations (V3: 5-Layer Flow Texture2DArray + Async Macro Impact)
// ============================================================================

sampler2D _MainTex;
float4 _MainTex_ST;
sampler2D _FrostMask;
float4 _FrostMask_ST;

// 5-Slice Seamless Flow Texture2DArray (R=Nx, G=Ny, B=WipeMask, A=Height/Alpha)
UNITY_DECLARE_TEX2DARRAY(_FlowRainArray);
// 5-Slice Ground-Truth Optical Flow Motion Vector Array (R=dU, G=dV, B=MovingMask, 128/255 == exact 0)
UNITY_DECLARE_TEX2DARRAY(_FlowMotionArray);
// Macro Single-Drop Impact Splash Sheet (4 variants x 16 frames = 8x8, R=Nx, G=Ny, B=SplashEnergy, A=BeadHeight)
sampler2D _ImpactSplashTex;

half4 _GlassTint;
half _GlassAlpha;
half _GlassRoughness;

// V3.5 Architectural & Shadertoy Glass Material Controls
half4 _GlassEdgeTint;          // Beer-Lambert grazing thickness absorption color (RGB) & strength (A)
half _GlassEdgePower;          // Grazing absorption curve exponent
half _GlassPatternStrength;    // Procedural glass pattern normal/refraction depth
float _GlassPatternScale;      // Pattern tiling frequency (flutes/ribs/bricks per meter)
float _GlassPatternAngle;      // Pattern rotation angle (degrees, e.g. 0=vertical flutes, 90=horizontal)
half _DoublePaneOffset;        // Double-glazed inner pane ghost reflection strength & parallax
half _IridescenceStrength;     // Shadertoy thin-film dichroic iridescent coating strength
half _IridescenceScale;        // Thin-film interference optical thickness / color shift
half _CornerGrime;             // Subtle procedural frame border wear / dust roughness

// Frost, Bokeh Anisotropy & Condensation Fog
half _FrostBlur;
half _FrostGrain;
half _BlurAnisotropy;          // -1 = horizontal brushed blur, 0 = round bokeh, +1 = vertical reeded blur
half _BlurDepthScale;          // Depth-aware contact clarity (close objects stay sharp behind frost!)
half _FrostBacklightGlow;      // Forward-scattering Mie backlight glow through dry frost/fog
half _WetClearFactor;
half _FogBlur;
half4 _FogTint;
half _WipeStrength;
half _WipeWetReflectBoost;
half _EdgeFog;
half _RainFogLink;
half _MaxGrabHDR;

// Master 0..10 Level & Coordinates + Self-Contained VRCRain Global Weather Bridge
half _LinkVRCRainWeather;
half _VRCRainRoofMaskWeight;
half _RainLevel;               // 0..10 Master weather / flow intensity controller

// Global uniforms broadcast by VRCRainWeatherController (zero hard file dependency if used standalone!)
float4 _UdonVRCRain_Params;    // x: rain(0..1), y: wetness(0..1), z: puddle(0..1), w: active(0/1)
float4 _UdonVRCRain_Wind;      // xyz: windVelocityWS, w: windMagnitude
float4 _UdonVRCRain_OccOrigin; // xyz: snappedCamOrigin, w: invOrthoDiameter
float4 _UdonVRCRain_OccRange;  // x: near, y: far, z: bias, w: softness
sampler2D_float _UdonVRCRain_OccDepthTex;

inline float EvalVRCRainWindowRoofShelter(float3 worldPos)
{
    if (_VRCRainRoofMaskWeight <= 0.001h || _UdonVRCRain_OccOrigin.w <= 1e-5)
        return 1.0;
    float2 uv = (worldPos.xz - _UdonVRCRain_OccOrigin.xz) * _UdonVRCRain_OccOrigin.w + 0.5;
    float2 edgeDist = min(uv, 1.0 - uv);
    float boundsFade = saturate(min(edgeDist.x, edgeDist.y) * 16.0);
    if (boundsFade <= 0.001)
        return 1.0;
    float rawD = tex2Dlod(_UdonVRCRain_OccDepthTex, float4(saturate(uv), 0.0, 0.0)).r;
    #if defined(UNITY_REVERSED_Z)
        float lin01 = 1.0 - rawD;
    #else
        float lin01 = rawD;
    #endif
    if (lin01 >= 0.998)
        return 1.0;
    float roofY = _UdonVRCRain_OccOrigin.y - lerp(_UdonVRCRain_OccRange.x, _UdonVRCRain_OccRange.y, lin01);
    float bias = max(0.05, _UdonVRCRain_OccRange.z);
    float soft = max(0.05, _UdonVRCRain_OccRange.w);
    float exposed = saturate((worldPos.y - (roofY - bias - soft)) / soft);
    return lerp(1.0, lerp(1.0, exposed, boundsFade), saturate((float)_VRCRainRoofMaskWeight));
}

inline float ResolveLinkedWindowRainLevel(float3 worldPos)
{
    float baseLvl = clamp((float)_RainLevel, 0.0, 10.0);
    if (_LinkVRCRainWeather < 0.5h || _UdonVRCRain_Params.w < 0.5)
        return baseLvl;

    float gRain = saturate(_UdonVRCRain_Params.x);
    float gWet  = saturate(_UdonVRCRain_Params.y);
    float shelter = EvalVRCRainWindowRoofShelter(worldPos);

    // Reference Heavy Rain (0.78) maps to material's authored _RainLevel, Storm (1.0) surges up to 10,
    // and when rain stops (gRain=0), lingering wetness lets final settled beads gradually evaporate!
    float refScale = max(baseLvl, 1.5) / 0.78;
    float activeLvl = gRain * refScale;
    float residualLvl = gWet * min(1.35, baseLvl * 0.22);
    return clamp(max(activeLvl, residualLvl) * shelter, 0.0, 10.0);
}
half _RainSpeed;
float _RainScale;
float _RainAspect;
float _RainAngle;
float _RainFadeStart;
float _RainFadeEnd;

// V3 Artist Mixer Controls — Flow Layers (5-Slice Texture2DArray)
half _FlowStrength;
half _FlowNormalScale;
half _FlowSpeedScale;
half _FlowLayerBias;           // Decouple flow topology tier from master 0..10 level (-4..+4)
half _FlowWipeFeather;
half _FlipbookEdgeSharpness;
half _FlowMotionScale;         // Optical flow warp strength for smooth slow-motion (0=linear blend, 1=exact warp)

// V3 Artist Mixer Controls — Macro Impact Splash Layer (Realistic <-> Cinematic!)
half _ImpactStrength;
half _ImpactDensity;
float _ImpactScale;
half _ImpactRate;
half _ImpactSplashBoost;       // 0.25 = subtle real macro, 1.0 = balanced, 2.0 = cinematic splash!
half _ImpactRippleRefract;     // Shockwave ripple distortion strength on impact
half _ImpactSplashDuration;    // Splash burst fraction (0.04 = crisp slap, 0.20 = slow-mo)
half _ImpactHoldRatio;         // How long settled droplets & satellite beads cling to glass
half _ImpactCluster;           // Organic dry breathing space mask
half _FlowEatImpact;           // Driveclub-style physical wipe: flowing streams eat old landed beads!
half _ImpactSlideChance;       // Artist control: probability heavy impacts break free & slide down (0..1)
half _ImpactSlideLength;       // Artist control: downward travel length multiplier (0.2..2.0)

// Storm Wind Gust Dynamic Sway
half _WindGustStrength;
half _WindGustSpeed;

// Optics: Refraction, Meniscus Dark Rim, Inner Crystal Glint (TIR), Chromatic, Reflections
half _Refraction;
half _DistanceRefractScale;
half _ChromaticAberration;
half _DropEdgeDarken;
half _DropInnerGlint;
half _ReflectionStrength;
half _FresnelPower;
half _FresnelBias;
half _DropSpecular;
half _DropSpecPower;
half _DropRimBoost;

// ============================================================================
// Vertex / Fragment & Rain Data Structures (Full VRChat SPS-I Stereo Support)
// ============================================================================

struct RainAppdata
{
    float4 vertex   : POSITION;
    float3 normal   : NORMAL;
    float4 tangent  : TANGENT;
    float2 uv       : TEXCOORD0;
    float4 color    : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct RainV2F
{
    float4 pos          : SV_POSITION;
    float4 uvPack       : TEXCOORD0; // xy: mainTex UV, zw: frostMask UV
    float4 worldPosDist : TEXCOORD1; // xyz: worldPos, w: camera distance
    float3 worldNormal  : TEXCOORD2;
    float3 worldTangent : TEXCOORD3;
    float3 worldBinorm  : TEXCOORD4;
    float4 grabPos      : TEXCOORD5; // Stereo-aware grab screen pos
    float4 nonStereoPos : TEXCOORD6; // Non-stereo screen pos for stable pixel noise
    half4  vertColor    : COLOR;
    UNITY_FOG_COORDS(7)
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

struct RainSurfaceData
{
    float2 normalXY;    // Outward tangent-space liquid normal XY
    half   dropMask;    // Crisp droplet / rivulet silhouette alpha
    half   wipeMask;    // Feathered condensation-clearing mask (drops + trails)
    half   edgeRim;     // Contact-angle outer meniscus dark rim factor
    half   innerGlint;  // Total-internal-reflection (TIR) crystal inner rim + splash glint
    half   splashMask;  // Transient kinetic impact splash energy (boosts sparkle & shock refraction)
    half   thickness;   // Optical dome thickness
};

inline RainSurfaceData EmptyRainData()
{
    RainSurfaceData d;
    d.normalXY = float2(0.0, 0.0);
    d.dropMask = 0.0h;
    d.wipeMask = 0.0h;
    d.edgeRim = 0.0h;
    d.innerGlint = 0.0h;
    d.splashMask = 0.0h;
    d.thickness = 0.0h;
    return d;
}

// ============================================================================
// Math, Periodic Hashing & Noise Utilities
// ============================================================================

inline float WrapPeriod1(float x, float period)
{
    return x - floor(x * (1.0 / period)) * period;
}

inline float2 WrapPeriod2(float2 x, float period)
{
    return x - floor(x * (1.0 / period)) * period;
}

inline float Hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

inline float2 Hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

inline float3 Hash23(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.11369, 0.13787));
    p3 += dot(p3, p3.yzx + 19.19);
    return frac(float3((p3.x + p3.y) * p3.z, (p3.x + p3.z) * p3.y, (p3.y + p3.z) * p3.x));
}

inline float ValueNoise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = Hash22(WrapPeriod2(i + float2(0.0, 0.0), 256.0)).x;
    float b = Hash22(WrapPeriod2(i + float2(1.0, 0.0), 256.0)).x;
    float c = Hash22(WrapPeriod2(i + float2(0.0, 1.0), 256.0)).x;
    float d = Hash22(WrapPeriod2(i + float2(1.0, 1.0), 256.0)).x;
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

inline float InterleavedGradientNoise(float2 pixelPos)
{
    float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
    return frac(magic.z * frac(dot(pixelPos, magic.xy)));
}

inline half3 SanitizeSceneColor(half3 c, half maxHDR)
{
    uint3 bits = asuint(float3(c)) & 0x7FFFFFFFu;
    float3 safe = float3(
        (bits.x < 0x7F800000u) ? (float)c.x : 0.0,
        (bits.y < 0x7F800000u) ? (float)c.y : 0.0,
        (bits.z < 0x7F800000u) ? (float)c.z : 0.0);
    return (half3)clamp(safe, float3(0.0, 0.0, 0.0), ((float)maxHDR).xxx);
}

// Cross-platform seam-free Texture2DArray gradient samplers
inline half4 SampleFlowArrayGrad(float2 atlasUV, float sliceIdx, float2 gdx, float2 gdy)
{
#if defined(SHADER_API_D3D11) || defined(SHADER_API_VULKAN) || defined(SHADER_API_METAL) || defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    return _FlowRainArray.SampleGrad(sampler_FlowRainArray, float3(atlasUV, sliceIdx), gdx, gdy);
#else
    return UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowRainArray, float3(atlasUV, sliceIdx), 0.0);
#endif
}

inline half4 SampleFlowMotionGrad(float2 atlasUV, float sliceIdx, float2 gdx, float2 gdy)
{
#if defined(SHADER_API_D3D11) || defined(SHADER_API_VULKAN) || defined(SHADER_API_METAL) || defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    return _FlowMotionArray.SampleGrad(sampler_FlowMotionArray, float3(atlasUV, sliceIdx), gdx, gdy);
#else
    return UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowMotionArray, float3(atlasUV, sliceIdx), 0.0);
#endif
}

// ============================================================================
// Coordinate & Tangent Basis Builder (MeshUV / ObjectScaleUV / WorldProjection)
// ============================================================================

void BuildRainCoordinates(
    RainV2F i,
    out float2 rainUV,
    out float3 rainTangentW,
    out float3 rainBinormW,
    out float3 geomNormalW)
{
    geomNormalW = normalize(i.worldNormal);

#if defined(_COORD_MODE_WORLDPROJECTION)
    float3 worldUp = float3(0.0, 1.0, 0.0);
    float3 rightAxis = (abs(geomNormalW.y) < 0.99)
        ? normalize(cross(worldUp, geomNormalW))
        : float3(1.0, 0.0, 0.0);
    float3 upAxis = normalize(cross(geomNormalW, rightAxis));

    float2 baseCoord = float2(dot(i.worldPosDist.xyz, rightAxis), dot(i.worldPosDist.xyz, upAxis));
    baseCoord *= _RainScale;

    float rad = _RainAngle * (UNITY_PI / 180.0);
    float s, c;
    sincos(rad, s, c);
    rainUV = float2(baseCoord.x * c - baseCoord.y * s, baseCoord.x * s + baseCoord.y * c);
    rainUV.x *= _RainAspect;

    rainTangentW = rightAxis * c - upAxis * s;
    rainBinormW  = rightAxis * s + upAxis * c;
#else
    float2 baseCoord = i.uvPack.xy;
    float scaleU = max(length(i.worldTangent), 1e-4);
    float scaleV = max(length(i.worldBinorm), 1e-4);
    #if defined(_COORD_MODE_OBJECTSCALEUV)
        baseCoord *= float2(scaleU, scaleV);
    #endif
    baseCoord *= _RainScale;

    float rad = _RainAngle * (UNITY_PI / 180.0);
    float s, c;
    sincos(rad, s, c);
    rainUV = float2(baseCoord.x * c - baseCoord.y * s, baseCoord.x * s + baseCoord.y * c);
    rainUV.x *= _RainAspect;

    float3 tW = i.worldTangent / scaleU;
    float3 bW = i.worldBinorm / scaleV;
    rainTangentW = tW * c - bW * s;
    rainBinormW  = tW * s + bW * c;
#endif
}

// ============================================================================
// V3.6 Procedural Architectural & Shadertoy Glass Surface Profiles (Zero Extra Textures!)
// Modes:
//   0: FlatClear      — Pure flat ultra-clear pane (zero overhead)
//   1: TemperedWave   — Subtle low-frequency roller wave of real architectural tempered plate glass
//   2: FlutedReeded   — Slim cylindrical micro-lenses (极窄长虹竖纹玻璃)
//   3: CrossRibbed    — Fine orthogonal micro-reed grid (复古织纹方格玻璃)
//   4: HammeredRipple — Continuous domain-warped flowing water-ripple glass (流光水波纹超白艺术玻, zero circular pits!)
//   5: GlassBlock     — Hollow architectural glass bricks with pillow cavity & white frosted mortar!
// ============================================================================

struct GlassPatternData
{
    float2 normalXY;       // Tangent-space glass surface normal perturbation
    half   extraFrost;     // Extra local frosting (e.g. mortar grout lines in GlassBlock!)
    half   extraRoughness; // Extra micro-roughness at grooves/seams
    half   grooveDarken;   // Subtle ambient occlusion in deep reed/brick seams
};

inline float EvalWaterRippleHeight(float2 p)
{
    // Smooth 2-stage incompressible domain warp -> organic flowing S-curve molten glass waves (ZERO circular pits!)
    float2 w1 = p + 0.42 * float2(
        sin(p.y * 1.35 + p.x * 0.45 + 0.7),
        cos(p.x * 1.25 - p.y * 0.40 + 1.9));
    float2 w2 = w1 + 0.24 * float2(
        sin(w1.y * 2.25 - w1.x * 0.85 + 2.6),
        cos(w1.x * 2.05 + w1.y * 0.75 - 1.3));
    float h1 = sin(w2.x * 1.55 + sin(w2.y * 1.15) * 0.65) * 0.58;
    float h2 = cos(w2.y * 1.35 - sin(w2.x * 1.05) * 0.55) * 0.42;
    return h1 + h2;
}

inline GlassPatternData EvaluateGlassSurfacePattern(float2 rainUV, float2 meshUV)
{
    GlassPatternData gp;
    gp.normalXY = float2(0.0, 0.0);
    gp.extraFrost = 0.0h;
    gp.extraRoughness = 0.0h;
    gp.grooveDarken = 0.0h;

#if !defined(_GLASS_PATTERN_FLATCLEAR)
    if (_GlassPatternStrength > 0.0005h)
    {
        // Window-bezel gasket perimeter taper: prevents strong glass-pattern refraction near edges
        // from pulling dark 3D window mullions into the glass as jagged teeth!
        float gasketFade = 1.0;
        #if !defined(_COORD_MODE_WORLDPROJECTION)
            float2 uv01 = saturate(meshUV);
            float2 edgeRamp = smoothstep(0.0, 0.045, uv01) * smoothstep(1.0, 0.955, uv01);
            gasketFade = edgeRamp.x * edgeRamp.y;
        #endif

        float patAng = _GlassPatternAngle * (UNITY_PI / 180.0);
        float ps, pc;
        sincos(patAng, ps, pc);
        float2 metricUV = rainUV / max(_RainScale, 0.05);
        float2 pUV = float2(metricUV.x * pc - metricUV.y * ps, metricUV.x * ps + metricUV.y * pc);
        float freq = max(_GlassPatternScale, 0.2);
        float amp = (float)_GlassPatternStrength * gasketFade;

        #if defined(_GLASS_PATTERN_TEMPEREDWAVE)
            // Real architectural tempered glass has gentle low-frequency roller waves
            float2 wUV = pUV * (freq * 0.42);
            float nx = cos(wUV.x * 6.2831853 + sin(wUV.y * 2.1) * 0.55) * 0.11
                     + (ValueNoise2D(wUV * 1.2 + 5.7) - 0.5) * 0.08;
            float ny = cos(wUV.y * 4.7123890 + sin(wUV.x * 1.7) * 0.45) * 0.11
                     + (ValueNoise2D(wUV * 1.2 + 19.3) - 0.5) * 0.08;
            float2 nLocal = float2(nx, ny) * amp;

        #elif defined(_GLASS_PATTERN_FLUTEDREEDED)
            // Slim Architectural Changhong Fluted Glass (~26 slim cylindrical reeds/m, smooth sinusoidal lens)
            float reedCoord = pUV.x * (freq * 26.0);
            float cellX = frac(reedCoord) * 2.0 - 1.0;
            float seamSoft = smoothstep(1.0, 0.88, abs(cellX));
            float nx = sin(cellX * 1.5707963) * seamSoft * 0.54;
            float ny = (ValueNoise2D(float2(floor(reedCoord) * 0.37, pUV.y * freq * 2.2)) - 0.5) * 0.035;
            float2 nLocal = float2(nx, ny) * amp;
            half seamMask = (half)smoothstep(0.86, 0.99, abs(cellX)) * saturate(_GlassPatternStrength) * (half)gasketFade;
            gp.extraRoughness = seamMask * 0.16h;
            gp.grooveDarken = seamMask * 0.045h;

        #elif defined(_GLASS_PATTERN_CROSSRIBBED)
            // Fine Kyoto Cafe Cross-Reeded Linen Grid (~22 orthogonal micro-reeds/m)
            float2 gridC = pUV * (freq * 22.0);
            float2 cellXY = frac(gridC) * 2.0 - 1.0;
            float2 seamXY = smoothstep(1.0, 0.86, abs(cellXY));
            float2 nLocal = sin(cellXY * 1.5707963) * seamXY * (0.44 * amp);
            half ribSeam = (half)max(smoothstep(0.86, 0.99, abs(cellXY.x)), smoothstep(0.86, 0.99, abs(cellXY.y)))
                         * saturate(_GlassPatternStrength) * (half)gasketFade;
            gp.extraRoughness = ribSeam * 0.15h;
            gp.grooveDarken = ribSeam * 0.04h;

        #elif defined(_GLASS_PATTERN_HAMMEREDRIPPLE)
            // Continuous Domain-Warped Ultra-Clear Water-Ripple Glass (流光水波纹超白玻 — silky S-waves, ZERO craters!)
            float2 rUV = pUV * (freq * 2.85);
            const float eps = 0.035;
            float hx = EvalWaterRippleHeight(rUV + float2(eps, 0.0)) - EvalWaterRippleHeight(rUV - float2(eps, 0.0));
            float hy = EvalWaterRippleHeight(rUV + float2(0.0, eps)) - EvalWaterRippleHeight(rUV - float2(0.0, eps));
            float2 nLocal = float2(hx, hy) * (3.8 * amp);
            float nMag = length(nLocal);
            if (nMag > 0.58)
            {
                nLocal *= (0.58 / nMag);
            }
            gp.extraRoughness = (half)(saturate(nMag * 0.25) * 0.05);

        #elif defined(_GLASS_PATTERN_GLASSBLOCK)
            // Architectural Hollow Glass Brick Wall (2.5 bricks/m = exact 5x6 whole 40cm blocks on 2.0x2.4m window!)
            float2 bUV = pUV * (freq * 2.5);
            float2 bLocal = frac(bUV) * 2.0 - 1.0;
            float2 absB = abs(bLocal);
            float boxEdge = max(absB.x, absB.y);
            half mortar = (half)smoothstep(0.89, 0.945, boxEdge);
            float2 bevelSlope = sign(bLocal) * smoothstep(0.58, 0.89, absB) * (1.0 - (float)mortar);
            float2 innerR = bLocal * 1.35 + floor(bUV) * 0.73;
            float innerHx = EvalWaterRippleHeight(innerR + float2(0.04, 0.0)) - EvalWaterRippleHeight(innerR - float2(0.04, 0.0));
            float innerHy = EvalWaterRippleHeight(innerR + float2(0.0, 0.04)) - EvalWaterRippleHeight(innerR - float2(0.0, 0.04));
            float2 nLocal = (bevelSlope * 0.52 + float2(innerHx, innerHy) * 1.65 * (1.0 - (float)mortar)) * amp;
            gp.extraFrost = mortar * 0.042h * saturate(_GlassPatternStrength);
            gp.extraRoughness = mortar * 0.65h * saturate(_GlassPatternStrength);
            gp.grooveDarken = mortar * 0.08h * saturate(_GlassPatternStrength);

        #else
            float2 nLocal = float2(0.0, 0.0);
        #endif

        gp.normalXY = float2(nLocal.x * pc + nLocal.y * ps, -nLocal.x * ps + nLocal.y * pc);
    }
#endif
    return gp;
}

// Pastel Architectural Low-E Pearlescent Grazing Sheen (Ice-Aqua <-> Soft Lavender <-> Champagne Pearl, zero olive-green mud!)
inline half3 EvalDichroicIridescence(float ndotv, float normalPerturb, half shift)
{
    float t = (1.0 - ndotv) * (1.35 + (float)shift * 1.5) + normalPerturb * 0.32 + (float)shift;
    half3 cA = half3(0.74, 0.92, 1.00); // Crystal Ice Aqua
    half3 cB = half3(0.88, 0.82, 1.00); // Soft Iris Lavender
    half3 cC = half3(1.00, 0.89, 0.86); // Warm Champagne Rose
    float w1 = 0.5 + 0.5 * sin(t * 6.2831853);
    float w2 = 0.5 + 0.5 * cos(t * 4.3982297 + 1.1);
    return lerp(lerp(cA, cB, (half)w1), cC, (half)(w2 * 0.42));
}

// ============================================================================
// Storm Wind Gust Envelope (Fixed: Pure Time-Function + Birth-Time Locking!)
// ============================================================================

inline float EvalStormGustAtTime(float timeSec, float worldX, float level010)
{
    if (_WindGustStrength <= 0.001h)
        return 0.0;
    float t = timeSec * max((float)_WindGustSpeed, 0.05);
    float phase = t * 0.58 + worldX * 0.12;
    float wave = sin(phase) * 0.56 + sin(phase * 2.27 + 1.4) * 0.30 + sin(phase * 4.13 + 3.8) * 0.14;
    float stormRamp = lerp(0.28, 1.0, smoothstep(2.0, 8.5, level010));
    return wave * (float)_WindGustStrength * stormRamp;
}

// ============================================================================
// V3.5 FLAGSHIP ENGINE A: 5-Layer Seamless Looping Flow Texture2DArray (0..10 Level)
//   FIXED: Each slice runs at its own fixed intrinsic physical FPS (11..25.5 FPS),
//   and gust pulse derivative is strictly clamped <= 45% of cycleFreq so
//   frame velocity is MATHEMATICALLY GUARANTEED > 0 (NEVER flows upward or rewinds!)
// ============================================================================

static const float kFlowSliceIntrinsicFPS[5] = { 11.0, 14.0, 17.5, 21.5, 25.5 };
static const float kFlowMaxMotionUV[5] = { 0.04, 0.06, 0.10, 0.13, 0.22 };

half4 SampleSeamlessFlowSlice(float2 uv, float2 dUVx, float2 dUVy, int sliceIdx, float speedMult, float gustAmp01)
{
    const float COLS = 8.0;
    const float ROWS = 8.0;
    const float INV_GRID = 0.125;

    int clampedIdx = clamp(sliceIdx, 0, 4);
    float baseFPS = kFlowSliceIntrinsicFPS[clampedIdx];
    float maxMotionUV = kFlowMaxMotionUV[clampedIdx];
    float cycleFreq = max(baseFPS * speedMult, 0.02) / 64.0;

    // Strictly velocity-clamped forward gust surge: |d(gustPulse)/dt| <= 0.42 * cycleFreq -> ALWAYS moves forward!
    float gustTimePulse = 0.0;
    if (gustAmp01 > 0.001)
    {
        float wFreq = max((float)_WindGustSpeed, 0.05) * 0.58;
        float maxSafeAmp = (0.42 * cycleFreq) / max(wFreq * 1.40, 1e-3);
        float pulseAmp = min(0.038 * gustAmp01, maxSafeAmp);
        float wt = _Time.y * wFreq;
        gustTimePulse = (sin(wt) * 0.75 + sin(wt * 2.0 + 1.4) * 0.25) * pulseAmp;
    }

    float exactFrame = frac(_Time.y * cycleFreq + gustTimePulse + (float)clampedIdx * 0.19) * 64.0;
    float f0 = fmod(floor(exactFrame), 64.0);
    float c0 = fmod(f0, COLS);
    float r0 = (ROWS - 1.0) - floor(f0 * INV_GRID);

    float2 gdx = dUVx * INV_GRID;
    float2 gdy = dUVy * INV_GRID;

#if defined(_FLIPBOOK_FRAMEBLEND_ON)
    float fBlend = frac(exactFrame);
    float f1 = fmod(f0 + 1.0, 64.0);
    float c1 = fmod(f1, COLS);
    float r1 = (ROWS - 1.0) - floor(f1 * INV_GRID);

    float2 uv0 = uv;
    float2 uv1 = uv;

    #if defined(_FLOW_OPTICALFLOW_ON)
    if (_FlowMotionScale > 0.001h)
    {
        // Half-texel inner clamp for 128x128 motion cell prevents cross-frame bilinear bleed!
        float2 mvLocal = frac(uv) * 0.992 + 0.004;
        float2 mvAtlasUV = (mvLocal + float2(c0, r0)) * INV_GRID;
        half4 mvRaw = SampleFlowMotionGrad(mvAtlasUV, (float)clampedIdx, gdx, gdy);
        // Zero-bias decode (128/255 == exact 0.0) gated by moving-capsule mask B (auto-safe if texture is null!)
        float2 motionUV = ((float2(mvRaw.rg) - (128.0 / 255.0)) * (255.0 / 127.0)) * (maxMotionUV * (float)_FlowMotionScale);
        float moveGate = smoothstep(0.08, 0.35, (float)mvRaw.b);
        motionUV *= moveGate;
        uv0 = uv - motionUV * fBlend;
        uv1 = uv + motionUV * (1.0 - fBlend);
    }
    #endif

    float2 localUV0 = frac(uv0) * 0.996 + 0.002;
    float2 localUV1 = frac(uv1) * 0.996 + 0.002;
    float2 atlasUV0 = (localUV0 + float2(c0, r0)) * INV_GRID;
    float2 atlasUV1 = (localUV1 + float2(c1, r1)) * INV_GRID;

    half4 s0 = SampleFlowArrayGrad(atlasUV0, (float)clampedIdx, gdx, gdy);
    half4 s1 = SampleFlowArrayGrad(atlasUV1, (float)clampedIdx, gdx, gdy);
    return lerp(s0, s1, (half)fBlend);
#else
    float2 localUV = frac(uv) * 0.996 + 0.002;
    float2 atlasUV0 = (localUV + float2(c0, r0)) * INV_GRID;
    return SampleFlowArrayGrad(atlasUV0, (float)clampedIdx, gdx, gdy);
#endif
}

RainSurfaceData EvalV3FlowArray(float2 rainUV, float2 dUVx, float2 dUVy, float level010, float distFade, float gust)
{
    RainSurfaceData outData = EmptyRainData();
    if (_FlowStrength <= 0.001h || level010 <= 0.01)
        return outData;

    float normLvl = saturate((level010 - 0.5) / 9.5);
    float flowFadeIn = smoothstep(0.0, 1.15, level010) * distFade;
    float layerPos = clamp(normLvl * 4.0 + (float)_FlowLayerBias, 0.0, 4.0);

    int sliceA = (int)floor(layerPos);
    int sliceB = min(sliceA + 1, 4);
    float blendW = frac(layerPos);

    float speedMult = max((float)_FlowSpeedScale * (float)_RainSpeed, 0.02);
    float gustAmp01 = saturate((float)_WindGustStrength) * lerp(0.25, 1.0, smoothstep(2.0, 8.5, level010));

    // Gentle spatial wind shear (no vertical velocity reversal!)
    float2 flowUV = rainUV;
    flowUV.x += gust * sin(rainUV.y * 1.3) * 0.014;

    half4 packedA = SampleSeamlessFlowSlice(flowUV, dUVx, dUVy, sliceA, speedMult, gustAmp01);
    half4 packed = packedA;

    UNITY_BRANCH
    if (blendW > 0.01 && sliceB > sliceA)
    {
        half4 packedB = SampleSeamlessFlowSlice(flowUV + float2(0.17, 0.31), dUVx, dUVy, sliceB, speedMult, gustAmp01);
        float2 nA = (packedA.rg * 2.0 - 1.0) * (1.0 - blendW);
        float2 nB = (packedB.rg * 2.0 - 1.0) * blendW;
        float2 nMix = nA + nB;
        packed.rg = (half2)(nMix * 0.5 + 0.5);
        packed.b = lerp(packedA.b, packedB.b, (half)blendW);
        packed.a = lerp(packedA.a, packedB.a, (half)blendW);
    }

    half sharp = lerp(0.16h, 0.06h, saturate(_FlipbookEdgeSharpness));
    half dropAlpha = smoothstep(0.06h, 0.06h + sharp, packed.a) * (half)flowFadeIn * saturate(_FlowStrength);
    half wipeSoft = smoothstep(0.05h, lerp(0.45h, 0.88h, saturate(_FlowWipeFeather)), packed.b) * (half)flowFadeIn;
    half wipeMask = saturate(max(dropAlpha, wipeSoft));

    float2 nXY = (packed.rg * 2.0 - 1.0) * (float)_FlowNormalScale * (float)dropAlpha;
    half thickness = saturate(packed.a * 1.15h) * dropAlpha;
    float nLen = length(nXY);

    half edgeRim = dropAlpha * saturate((half)(nLen * 1.10)) * smoothstep(0.92h, 0.18h, thickness);
    half bottomCrescent = saturate((half)(-nXY.y * 1.10)) * smoothstep(0.22h, 0.80h, (half)nLen);
    half innerGlint = dropAlpha * bottomCrescent * smoothstep(0.15h, 0.55h, thickness);

    outData.normalXY = nXY;
    outData.dropMask = dropAlpha;
    outData.wipeMask = wipeMask;
    outData.edgeRim = edgeRim;
    outData.innerGlint = innerGlint;
    outData.splashMask = 0.0h;
    outData.thickness = thickness;
    return outData;
}

// ============================================================================
// V3.5 FLAGSHIP ENGINE B: Strictly Downward-Monotonic Stochastic Impact & Slide
//   ALL 4 UPWARD-FLOW BUGS ELIMINATED:
//     1. Slot clock uses strictly time-invariant & pixel-invariant frequency (ZERO _Time.y * gustBoost!)
//     2. Stick-slip slide curve is mathematically guaranteed d(stickSlip)/dt >= 0 EVERYWHERE!
//     3. Orientation uses [-32..+32 deg] gravity-consistent fan + random X mirror (ZERO upside-down sag!)
//     4. Wind slant locks at each drop's birthTime so wiped trails stay fixed on the glass!
// ============================================================================

inline void AccumulateImpactAtlasSample(
    float2 sampleLocal,
    float2 gdx,
    float2 gdy,
    float localFrame,
    float variantIdx,
    float flipX,
    float rs,
    float rc,
    float evapFade,
    half headMask,
    half wipeEat,
    inout RainSurfaceData acc)
{
    const float INV_GRID = 0.125;
    float fBase = variantIdx * 16.0;
    float f0 = fBase + floor(min(localFrame, 15.0));
    float f1 = fBase + min(floor(localFrame) + 1.0, 15.0);
    float fBlend = frac(localFrame);

    float col0 = fmod(f0, 8.0);
    float row0 = 7.0 - floor(f0 * INV_GRID);
    half4 tex0 = tex2Dgrad(_ImpactSplashTex, (sampleLocal + float2(col0, row0)) * INV_GRID, gdx, gdy);

    float col1 = fmod(f1, 8.0);
    float row1 = 7.0 - floor(f1 * INV_GRID);
    half4 tex1 = tex2Dgrad(_ImpactSplashTex, (sampleLocal + float2(col1, row1)) * INV_GRID, gdx, gdy);

    half4 imp = lerp(tex0, tex1, (half)fBlend);

    half splashEnergy = imp.b * (half)evapFade * headMask;
    half beadAlpha = smoothstep(0.05h, 0.15h, imp.a) * (half)evapFade * headMask * (1.0h - wipeEat);
    if (beadAlpha <= 0.005h)
        return;

    half heightVal = imp.a * beadAlpha;
    half boostedSplash = saturate(splashEnergy * _ImpactSplashBoost);

    // Unpack normal, undo mirror flipX, and counter-rotate back to upright glass space!
    float2 nLocal = (imp.rg * 2.0 - 1.0);
    nLocal.x *= flipX;
    float2 nGlass = float2(nLocal.x * rc + nLocal.y * rs, -nLocal.x * rs + nLocal.y * rc);

    float splashKick = 1.0 + (float)(boostedSplash * _ImpactRippleRefract) * 1.15;
    nGlass *= (float)beadAlpha * splashKick * (float)_ImpactStrength;

    float nLen = length(nGlass);
    half edgeRim = beadAlpha * saturate((half)(nLen * (1.15 + (float)boostedSplash * 0.60))) * smoothstep(0.92h, 0.15h, heightVal);
    half bottomCrescent = saturate((half)(-nGlass.y * 1.15)) * smoothstep(0.22h, 0.80h, (half)nLen);
    half innerGlint = beadAlpha * bottomCrescent * (0.58h + boostedSplash * 0.42h);
    half impactWipe = saturate(max(beadAlpha * 0.98h, boostedSplash * 0.85h));

    acc.normalXY += nGlass;
    acc.dropMask = max(acc.dropMask, beadAlpha * saturate(_ImpactStrength));
    acc.wipeMask = max(acc.wipeMask, impactWipe);
    acc.edgeRim = max(acc.edgeRim, edgeRim * saturate(_ImpactStrength));
    acc.innerGlint = max(acc.innerGlint, innerGlint * saturate(_ImpactStrength));
    acc.splashMask = max(acc.splashMask, boostedSplash * beadAlpha * saturate(_ImpactStrength));
    acc.thickness = max(acc.thickness, heightVal);
}

void EvalSlidingImpactGrid(
    float2 rainUV,
    float2 dRainUVx,
    float2 dRainUVy,
    float2 gridScaleXY,
    float rateMult,
    float activeProb,
    float slideChance,
    float level010,
    float seedShift,
    half flowWipeMask,
    inout RainSurfaceData acc)
{
    float aspectY = gridScaleXY.x / max(gridScaleXY.y, 0.01);
    float2 gUV = rainUV * gridScaleXY + seedShift;
    float2 cellFloor = floor(gUV);
    float2 wrappedId = WrapPeriod2(cellFloor, 256.0);
    float2 cellLocal = frac(gUV) - 0.5;

    float2 isoPos = float2(cellLocal.x, cellLocal.y * aspectY);
    float2 baseDUVx = dRainUVx * gridScaleXY.x;
    float2 baseDUVy = dRainUVy * gridScaleXY.x;

    // Strictly constant-slope per-cell clock (NO gust(t), NO RainLevel, NO continuous worldX!)
    // Guarantees d(cycleRaw)/dt > 0 forever -> ZERO upward rewind even after 100 hours!
    float3 slotSeed = Hash23(wrappedId + seedShift);
    float cycleFreq = (max((float)_ImpactRate * (float)_RainSpeed * rateMult, 0.02) * lerp(0.74, 1.30, slotSeed.y))
                    / max(1.4, 3.4 * (float)_ImpactHoldRatio);
    float phaseOffset = slotSeed.z * 37.0;
    float rawCycleFloor = floor(_Time.y * cycleFreq + phaseOffset);
    float cycleIdx = WrapPeriod1(rawCycleFloor, 4096.0);
    float life01 = frac(_Time.y * cycleFreq + phaseOffset);

    float2 genOffset = float2(WrapPeriod1(cycleIdx * 19.37, 256.0), WrapPeriod1(cycleIdx * 47.13, 256.0));
    float2 genKey = wrappedId + genOffset + seedShift;
    float3 rnd  = Hash23(genKey);
    float2 rnd2 = Hash22(genKey * 1.73 + 29.1);
    float2 rnd3 = Hash22(genKey * 2.41 + 71.7);

    float cluster = ValueNoise2D(rainUV * 2.0 + seedShift * 0.3 + genOffset * 0.02);
    float localProb = saturate(activeProb * lerp(1.0, smoothstep(0.16, 0.86, cluster) * 1.48, (float)_ImpactCluster));
    UNITY_BRANCH
    if (rnd.x > localProb)
        return;

    float splashDur = clamp((float)_ImpactSplashDuration, 0.025, 0.22);
    float sizeVar = lerp(0.56, 1.15, pow(rnd2.x, 1.42)) * max((float)_ImpactScale, 0.25);
    bool willSlide = (slideChance > 0.01) && (rnd3.x < slideChance) && (rnd2.x > 0.22);

    // Lock storm wind gust at THIS drop's exact birth timestamp & cell X (wiped trail stays fixed on glass!)
    float birthTimeSec = (rawCycleFloor - phaseOffset) / max(cycleFreq, 1e-4);
    float birthGust = EvalStormGustAtTime(birthTimeSec, cellFloor.x * 0.15, level010);
    float windDrift = clamp(birthGust * 0.14, -0.22, 0.22);

    float maxImpX = max(0.06, 0.43 - 0.30 * min(sizeVar, 1.12) - abs(windDrift) * 0.55);
    float impX = (rnd.y - 0.5) * 2.0 * maxImpX;
    float impY = willSlide
        ? lerp(0.08, aspectY * 0.34, rnd.z)
        : (rnd.z - 0.5) * (aspectY * 0.70);

    float slideStart = splashDur + lerp(0.05, 0.16, rnd3.y);
    float slideT = willSlide ? saturate((life01 - slideStart) / max(0.90 - slideStart, 0.06)) : 0.0;

    // STRICTLY MONOTONIC NON-DECREASING STICK-SLIP INTEGRAL:
    // Velocity = 1.0 - 0.72 * cos(...) >= +0.28 > 0 everywhere! Mathematically impossible to move upward!
    float p0 = rnd3.y * 6.2831853;
    float rawSlip  = slideT - (0.72 / 18.849556) * (sin(slideT * 18.849556 + p0) - sin(p0));
    float rawSlip1 = 1.0    - (0.72 / 18.849556) * (sin(18.849556 + p0) - sin(p0));
    float easeBreakaway = smoothstep(0.0, 0.14, slideT);
    float stickSlip = saturate((rawSlip / max(rawSlip1, 0.1)) * easeBreakaway);

    float desiredTravel = lerp(0.55, 1.32, rnd3.y) * max(sizeVar, 0.65) * max((float)_ImpactSlideLength, 0.15);
    float maxTravel = max(min(desiredTravel, impY + aspectY * 0.44 - 0.18 * sizeVar), 0.0);

    float travelDist = stickSlip * maxTravel;
    float curY = impY - travelDist; // travelDist ONLY increases -> curY ONLY moves downward!

    // Spatial meandering path X(dist) locked to distance below impY (trail NEVER swings sideways!)
    float wiggleAmp = 0.055;
    float wiggleFreq = 6.2;
    float wigglePhase0 = rnd2.y * 6.2831853;
    float headWiggle = (sin(travelDist * wiggleFreq + wigglePhase0) * 0.72
                      + sin(travelDist * (wiggleFreq * 2.15) + rnd3.x * 6.2831) * 0.28)
                      * wiggleAmp * smoothstep(0.0, 0.14, travelDist)
                      + windDrift * travelDist;
    float curX = clamp(impX + headWiggle, -0.43, 0.43);
    float evapFade = 1.0 - smoothstep(0.84, 1.0, life01);

    // Part 1: Stationary Wind-Curved Fog-Wipe Trail + Shed Micro-Beads Behind Sliding Drop
    UNITY_BRANCH
    if (willSlide && travelDist > 0.025 && isoPos.y <= impY + 0.06 * sizeVar && isoPos.y >= curY - 0.02 * sizeVar)
    {
        float distBelowOrigin = max(0.0, impY - isoPos.y);
        float pathFrac = saturate(distBelowOrigin / max(travelDist, 1e-4));
        float trailWiggle = (sin(distBelowOrigin * wiggleFreq + wigglePhase0) * 0.72
                           + sin(distBelowOrigin * (wiggleFreq * 2.15) + rnd3.x * 6.2831) * 0.28)
                           * wiggleAmp * smoothstep(0.0, 0.14, distBelowOrigin)
                           + windDrift * distBelowOrigin;
        float trailX = clamp(impX + trailWiggle, -0.43, 0.43);
        float dx = isoPos.x - trailX;
        float absDx = abs(dx);

        float trackHalfW = 0.105 * sizeVar * lerp(0.65, 1.0, pathFrac);
        if (absDx < trackHalfW * 1.45)
        {
            float spanFade = smoothstep(0.0, 0.06, distBelowOrigin) * smoothstep(0.0, 0.05, isoPos.y - curY + 0.03);
            half trackWipe = (half)(smoothstep(trackHalfW * 1.35, trackHalfW * 0.22, absDx) * spanFade * evapFade);
            acc.wipeMask = max(acc.wipeMask, trackWipe * 0.92h);

            float beadFreq = 11.5 / max(sizeVar, 0.55);
            float beadSlot = floor(distBelowOrigin * beadFreq);
            float bRand = Hash11(beadSlot * 31.7 + rnd.x * 113.1 + cycleIdx * 7.3);
            if (bRand > 0.42)
            {
                float bY = (frac(distBelowOrigin * beadFreq) - 0.5) / beadFreq;
                float bX = dx - (bRand - 0.70) * trackHalfW * 0.55;
                float bRad = (0.018 + 0.016 * frac(bRand * 13.7)) * sizeVar * lerp(0.65, 1.0, pathFrac);
                float2 qB = float2(bX, bY) / max(bRad, 1e-4);
                float rB = length(qB);
                if (rB < 1.0)
                {
                    half bAlpha = (half)(smoothstep(1.0, 0.65, rB) * spanFade * evapFade * saturate((float)_ImpactStrength));
                    half shedEat = saturate(flowWipeMask * _FlowEatImpact * (half)smoothstep(0.25, 0.65, life01));
                    bAlpha *= (1.0h - shedEat);
                    if (bAlpha > 0.01h)
                    {
                        float2 bNorm = qB * (float)bAlpha * 0.85;
                        half bRim = bAlpha * (half)smoothstep(0.42, 0.94, rB);
                        acc.normalXY += bNorm;
                        acc.dropMask = max(acc.dropMask, bAlpha);
                        acc.wipeMask = max(acc.wipeMask, bAlpha);
                        acc.edgeRim = max(acc.edgeRim, bRim);
                        acc.innerGlint = max(acc.innerGlint, bAlpha * saturate((half)(-bNorm.y)) * 0.50h);
                        acc.thickness = max(acc.thickness, bAlpha * (half)(1.0 - rB * 0.55));
                    }
                }
            }
        }
    }

    // Part 2: Main Impact Splash -> Recoil -> Sliding Teardrop Head
    float slideVel = willSlide ? smoothstep(0.02, 0.30, slideT) * (1.0 - smoothstep(0.84, 1.0, slideT)) : 0.0;
    float2 pDelta = isoPos - float2(curX, curY);
    float endThin = lerp(1.0, 0.76, smoothstep(0.82, 1.0, life01));
    float effSize = max(sizeVar * endThin, 0.15);
    float2 p = float2(pDelta.x, pDelta.y * lerp(1.0, 0.78, slideVel)) / effSize;

    UNITY_BRANCH
    if (dot(p, p) > 0.23)
        return;

    half slideHeadMask = 1.0h;
    if (slideT > 0.01)
    {
        slideHeadMask = lerp(1.0h, (half)smoothstep(0.175, 0.130, length(p)), (half)smoothstep(0.01, 0.08, slideT));
        if (slideHeadMask <= 0.005h)
            return;
    }

    float localFrame = (life01 < splashDur)
        ? ((life01 / splashDur) * 6.0)
        : (6.0 + saturate((life01 - splashDur) / max(1.0 - splashDur, 0.01)) * 9.0);

    // Gravity-consistent upright orientation: [-30..+30 deg] fan + random X mirror flip (8x variety, NEVER upside-down!)
    float flipX = (rnd3.x > 0.5) ? -1.0 : 1.0;
    float impactTilt = (rnd2.y - 0.5) * 1.05 + windDrift * 1.2;
    float slideTilt = atan2(windDrift, 1.0) * 0.85;
    float rotAngle = willSlide ? lerp(impactTilt, slideTilt, smoothstep(0.0, 0.14, slideT)) : impactTilt;
    float rs, rc;
    sincos(rotAngle, rs, rc);
    float2 pRot = float2(p.x * rc - p.y * rs, p.x * rs + p.y * rc);
    pRot.x *= flipX;
    float2 sampleLocal = pRot + 0.5;
    if (sampleLocal.x <= 0.005 || sampleLocal.x >= 0.995 || sampleLocal.y <= 0.005 || sampleLocal.y >= 0.995)
        return;

    float2 gdx = (float2((baseDUVx.x * rc - baseDUVx.y * rs) * flipX, baseDUVx.x * rs + baseDUVx.y * rc) / effSize) * 0.125;
    float2 gdy = (float2((baseDUVy.x * rc - baseDUVy.y * rs) * flipX, baseDUVy.x * rs + baseDUVy.y * rc) / effSize) * 0.125;
    float variantIdx = floor(frac(rnd.x * 37.13 + rnd3.y * 11.7) * 4.0);
    half settleState = willSlide ? 0.0h : (half)smoothstep(splashDur + 0.10, splashDur + 0.34, life01);
    half wipeEat = saturate(flowWipeMask * _FlowEatImpact * settleState);

    AccumulateImpactAtlasSample(sampleLocal, gdx, gdy, localFrame, variantIdx, flipX, rs, rc, evapFade, slideHeadMask, wipeEat, acc);
}

// Lean Pinned Micro-Impact Grid (Strictly upright gravity + constant-slope clock!)
void EvalPinnedImpactGrid(
    float2 rainUV,
    float2 dRainUVx,
    float2 dRainUVy,
    float gridScale,
    float rateMult,
    float activeProb,
    float seedShift,
    half flowWipeMask,
    inout RainSurfaceData acc)
{
    float2 gUV = rainUV * gridScale + seedShift;
    float2 wrappedId = WrapPeriod2(floor(gUV), 256.0);
    float2 cellLocal = frac(gUV) - 0.5;
    float2 baseDUVx = dRainUVx * gridScale;
    float2 baseDUVy = dRainUVy * gridScale;

    float3 slotSeed = Hash23(wrappedId + seedShift);
    float cycleFreq = (max((float)_ImpactRate * (float)_RainSpeed * rateMult, 0.02) * lerp(0.72, 1.32, slotSeed.y))
                    / max(1.2, 3.0 * (float)_ImpactHoldRatio);
    float phaseOffset = slotSeed.z * 37.0;
    float cycleIdx = WrapPeriod1(floor(_Time.y * cycleFreq + phaseOffset), 4096.0);
    float life01 = frac(_Time.y * cycleFreq + phaseOffset);

    float2 genOffset = float2(WrapPeriod1(cycleIdx * 19.37, 256.0), WrapPeriod1(cycleIdx * 47.13, 256.0));
    float2 genKey = wrappedId + genOffset + seedShift;
    float3 rnd  = Hash23(genKey);
    float2 rnd2 = Hash22(genKey * 1.73 + 29.1);

    float cluster = ValueNoise2D(rainUV * 2.2 + seedShift * 0.3 + genOffset * 0.02);
    float localProb = saturate(activeProb * lerp(1.0, smoothstep(0.16, 0.86, cluster) * 1.48, (float)_ImpactCluster));
    UNITY_BRANCH
    if (rnd.x > localProb)
        return;

    float sizeVar = lerp(0.54, 1.08, pow(rnd2.x, 1.45)) * max((float)_ImpactScale, 0.25);
    float maxJit = max(0.06, 0.44 - 0.30 * min(sizeVar, 1.08));
    float2 p = (cellLocal - (rnd.yz - 0.5) * 2.0 * maxJit) / max(sizeVar, 0.15);

    UNITY_BRANCH
    if (dot(p, p) > 0.23)
        return;

    float splashDur = clamp((float)_ImpactSplashDuration, 0.025, 0.22);
    float localFrame = (life01 < splashDur)
        ? ((life01 / splashDur) * 6.0)
        : (6.0 + saturate((life01 - splashDur) / max(1.0 - splashDur, 0.01)) * 9.0);
    float evapFade = 1.0 - smoothstep(0.84, 1.0, life01);

    // Upright [-32..+32 deg] fan + random X mirror flip -> baked gravity sag ALWAYS hangs downward!
    float flipX = (frac(rnd.x * 19.7) > 0.5) ? -1.0 : 1.0;
    float rotAngle = (rnd2.y - 0.5) * 1.12;
    float rs, rc;
    sincos(rotAngle, rs, rc);
    float2 pRot = float2(p.x * rc - p.y * rs, p.x * rs + p.y * rc);
    pRot.x *= flipX;
    float2 sampleLocal = pRot + 0.5;
    if (sampleLocal.x <= 0.005 || sampleLocal.x >= 0.995 || sampleLocal.y <= 0.005 || sampleLocal.y >= 0.995)
        return;

    float2 gdx = (float2((baseDUVx.x * rc - baseDUVx.y * rs) * flipX, baseDUVx.x * rs + baseDUVx.y * rc) / max(sizeVar, 0.15)) * 0.125;
    float2 gdy = (float2((baseDUVy.x * rc - baseDUVy.y * rs) * flipX, baseDUVy.x * rs + baseDUVy.y * rc) / max(sizeVar, 0.15)) * 0.125;
    float variantIdx = floor(frac(rnd.x * 37.13) * 4.0);
    half wipeEat = saturate(flowWipeMask * _FlowEatImpact * (half)smoothstep(splashDur + 0.10, splashDur + 0.34, life01));

    AccumulateImpactAtlasSample(sampleLocal, gdx, gdy, localFrame, variantIdx, flipX, rs, rc, evapFade, 1.0h, wipeEat, acc);
}

RainSurfaceData EvalV3ImpactLayer(
    float2 rainUV, float2 dRainUVx, float2 dRainUVy, float level010, float distFade, half flowWipeMask)
{
    RainSurfaceData outData = EmptyRainData();
    if (_ImpactStrength <= 0.001h || level010 <= 0.01)
        return outData;

    float normLvl = saturate(level010 / 10.0);
    // RainLevel scales active slot probability & slide probability (NOT clock multiplier -> zero rewind on level change!)
    float baseProb = saturate(lerp(0.18, 0.86, sqrt(normLvl)) * (float)_ImpactDensity) * distFade;
    float slideProb = saturate((float)_ImpactSlideChance * lerp(0.55, 1.35, normLvl));

    EvalSlidingImpactGrid(rainUV, dRainUVx, dRainUVy, float2(10.0, 3.6), 1.00, baseProb * 0.78, slideProb, level010, 0.0, flowWipeMask, outData);

#if defined(_IMPACT_QUALITY_ULTRA_3LAYER)
    EvalSlidingImpactGrid(rainUV, dRainUVx, dRainUVy, float2(10.0, 3.6), 1.17, baseProb * 0.68, slideProb * 0.85, level010, 7.53, flowWipeMask, outData);
#endif

#if !defined(_IMPACT_QUALITY_FAST_1LAYER)
    EvalPinnedImpactGrid(rainUV, dRainUVx, dRainUVy, 17.5, 1.38, baseProb * 0.68, 19.31, flowWipeMask, outData);
#endif

    return outData;
}

// ============================================================================
// Master Rain Dispatcher (5-Layer Seamless Flow Array + Stochastic Impact/Slide)
// ============================================================================

inline void CombineRainData(inout RainSurfaceData dst, RainSurfaceData src)
{
    dst.normalXY += src.normalXY;
    dst.dropMask = max(dst.dropMask, src.dropMask);
    dst.wipeMask = max(dst.wipeMask, src.wipeMask);
    dst.edgeRim = max(dst.edgeRim, src.edgeRim);
    dst.innerGlint = max(dst.innerGlint, src.innerGlint);
    dst.splashMask = max(dst.splashMask, src.splashMask);
    dst.thickness = max(dst.thickness, src.thickness);
}

RainSurfaceData EvaluateRainSystemLinked(
    float2 rainUV,
    float3 worldPos,
    float3 rainTangentW,
    float3 geomNormalW,
    float camDist)
{
    float2 dRainUVx = ddx(rainUV);
    float2 dRainUVy = ddy(rainUV);

    float distFade = 1.0 - smoothstep(_RainFadeStart, max(_RainFadeEnd, _RainFadeStart + 0.01), camDist);
    float level010 = ResolveLinkedWindowRainLevel(worldPos);
    float masterRain01 = saturate(level010 * 0.1) * distFade;

    RainSurfaceData result = EmptyRainData();

    UNITY_BRANCH
    if (masterRain01 > 0.001)
    {
        float gust = EvalStormGustAtTime(_Time.y, worldPos.x, level010);

        // Project 3D global wind onto window horizontal tangent for world-consistent slant across all 4 walls!
        if (_LinkVRCRainWeather > 0.5h && _UdonVRCRain_Params.w > 0.5)
        {
            float lateralWind = dot(_UdonVRCRain_Wind.xyz, normalize(rainTangentW));
            gust += clamp(lateralWind * 0.16, -0.85, 0.85);
        }

        RainSurfaceData flowData = EvalV3FlowArray(rainUV, dRainUVx, dRainUVy, level010, distFade, gust);
        RainSurfaceData impactData = EvalV3ImpactLayer(rainUV, dRainUVx, dRainUVy, level010, distFade, flowData.wipeMask);
        result = flowData;
        CombineRainData(result, impactData);

        float nLen = length(result.normalXY);
        if (nLen > 1.55)
        {
            result.normalXY *= (1.55 / nLen);
        }
    }

    return result;
}

RainSurfaceData EvaluateRainSystem(float2 rainUV, float worldX, float camDist)
{
    return EvaluateRainSystemLinked(rainUV, float3(worldX, 0.0, 0.0), float3(1.0, 0.0, 0.0), float3(0.0, 0.0, -1.0), camDist);
}

// ============================================================================
// Frost / Fog Mask, Frame Corner Wear & Lagarde PBR Wetness + Optical Lighting
// ============================================================================

void ComputeFrostAndFogFactorsLinked(
    float2 maskUV,
    float2 mainUV,
    float3 worldPos,
    half dropMask,
    half wipeMask,
    half patternExtraFrost,
    out half effectiveFrost,
    out half effectiveFog,
    out half cornerGrime)
{
    half texMask = tex2D(_FrostMask, maskUV).r;
    float2 centered = abs(frac(mainUV) - 0.5) * 2.0;
    float edgeDist = saturate(max(centered.x, centered.y));
    half edgeBoost = smoothstep(0.45, 1.0, edgeDist) * _EdgeFog;

    half maskFactor = saturate(texMask + edgeBoost);

    float cornerRadial = saturate(length(centered * float2(0.82, 0.88)) - 0.35);
    float sillBias = saturate(1.0 - frac(mainUV.y) * 3.5) * 0.35;
    cornerGrime = saturate((half)(smoothstep(0.15, 0.85, cornerRadial + sillBias)) * _CornerGrime * (1.0h - wipeMask * 0.55h));

    half baseFrost = _FrostBlur * maskFactor + patternExtraFrost;
    effectiveFrost = baseFrost * saturate(1.0h - dropMask * _WetClearFactor);

    float effRainLvl = ResolveLinkedWindowRainLevel(worldPos);
    half humidityBoost = (_LinkVRCRainWeather > 0.5h && _UdonVRCRain_Params.w > 0.5)
        ? saturate((half)(_UdonVRCRain_Params.y * 1.15))
        : saturate((half)(effRainLvl * 0.13));
    half rainFogScale = lerp(1.0h, humidityBoost, _RainFogLink);
    effectiveFog = _FogBlur * rainFogScale * maskFactor * saturate(1.0h - wipeMask * _WipeStrength);
}

void ComputeFrostAndFogFactors(
    float2 maskUV,
    float2 mainUV,
    half dropMask,
    half wipeMask,
    half patternExtraFrost,
    out half effectiveFrost,
    out half effectiveFog,
    out half cornerGrime)
{
    ComputeFrostAndFogFactorsLinked(
        maskUV, mainUV, float3(0.0, 0.0, 0.0), dropMask, wipeMask,
        patternExtraFrost, effectiveFrost, effectiveFog, cornerGrime);
}

float3 BoxProjectedDirection(float3 worldReflDir, float3 worldPos)
{
    #if UNITY_SPECCUBE_BOX_PROJECTION
    UNITY_BRANCH
    if (unity_SpecCube0_ProbePosition.w > 0.0)
    {
        float3 nrdir = normalize(worldReflDir);
        float3 rbmax = (unity_SpecCube0_BoxMax.xyz - worldPos) / nrdir;
        float3 rbmin = (unity_SpecCube0_BoxMin.xyz - worldPos) / nrdir;
        float3 rbminmax = (nrdir > 0.0) ? rbmax : rbmin;
        float fa = min(min(rbminmax.x, rbminmax.y), rbminmax.z);
        worldReflDir = worldReflDir * fa + (worldPos - unity_SpecCube0_ProbePosition.xyz);
    }
    #endif
    return worldReflDir;
}

half3 ComputeGlassAndDropLighting(
    float3 worldPos,
    float3 viewDirW,
    float3 geomNormalW,
    float3 rainTangentW,
    float3 rainBinormW,
    GlassPatternData gp,
    RainSurfaceData rain,
    half effectiveFrost,
    half effectiveFog,
    half cornerGrime,
    half vface,
    out half outFresnel,
    out half3 outBacklightScatter)
{
    // Flip ONLY base face normal on back-faces (vface < 0) BEFORE adding world-space droplet/glass slope,
    // so convex droplets remain right-side-up and convex from BOTH indoors and outdoors!
    float3 faceNormalW = (vface >= 0.0) ? geomNormalW : -geomNormalW;
    float2 totalNormalXY = gp.normalXY * (1.0 - (float)rain.dropMask * 0.55) + rain.normalXY;
    float3 perturbedNormalW = normalize(
        faceNormalW
        + rainTangentW * (totalNormalXY.x * 0.92)
        + rainBinormW  * (totalNormalXY.y * 0.92));

    float ndotv = saturate(dot(perturbedNormalW, viewDirW));
    outFresnel = saturate(_FresnelBias + (1.0 - _FresnelBias) * pow(1.0 - ndotv, max(_FresnelPower, 0.1)));

    // Lagarde PBR Wetness Model + Architectural Groove / Corner Grime Roughness
    half wetSmoothBoost = saturate(max(rain.dropMask * 1.25h, rain.wipeMask * 0.85h));
    half surfaceRoughness = saturate(_GlassRoughness + gp.extraRoughness + cornerGrime * 0.45h + effectiveFrost * 4.5h + effectiveFog * 2.5h);
    surfaceRoughness = lerp(surfaceRoughness, 0.022h, wetSmoothBoost);
    half perceptualMip = surfaceRoughness * (1.7h - 0.7h * surfaceRoughness) * 6.0h;

    float3 rawReflDir = reflect(-viewDirW, perturbedNormalW);
    float3 reflDir = BoxProjectedDirection(rawReflDir, worldPos);
    half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflDir, perceptualMip);
    half wetReflGain = 1.0h + rain.wipeMask * _WipeWetReflectBoost + rain.splashMask * 0.70h;
    half3 envColor = DecodeHDR(envSample, unity_SpecCube0_HDR) * _ReflectionStrength * outFresnel * wetReflGain;

    // Optional Double-Pane Insulated Glass Unit (IGU) Ghost Inner Reflection!
    UNITY_BRANCH
    if (_DoublePaneOffset > 0.001h)
    {
        float3 innerPanePos = worldPos - viewDirW * ((float)_DoublePaneOffset * 0.075);
        float3 reflDir2 = BoxProjectedDirection(rawReflDir, innerPanePos);
        half3 envInner = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflDir2, perceptualMip + 0.5h), unity_SpecCube0_HDR);
        envColor += envInner * _GlassEdgeTint.rgb * (_ReflectionStrength * outFresnel * _DoublePaneOffset * 0.36h);
    }

    // Optional Pastel Low-E Pearlescent Grazing Sheen (subtle reflection tint only, never murky!)
    UNITY_BRANCH
    if (_IridescenceStrength > 0.001h)
    {
        half3 iriCol = EvalDichroicIridescence(ndotv, length(totalNormalXY), _IridescenceScale);
        envColor = lerp(envColor, envColor * iriCol * 1.18h, saturate(_IridescenceStrength * 0.75h));
        envColor += iriCol * (outFresnel * _IridescenceStrength * 0.10h);
    }

    // Forward-Scattering Mie Backlight Translucency Glow through dry Frosted / Foggy Glass!
    outBacklightScatter = half3(0.0, 0.0, 0.0);
    half dryFrostAmount = saturate((effectiveFrost * 14.0h + effectiveFog * 8.0h) * (1.0h - rain.dropMask * 0.85h));
    if (dryFrostAmount > 0.005h && _FrostBacklightGlow > 0.001h)
    {
        half3 backGlow = max(half3(0.04, 0.04, 0.05), ShadeSH9(half4(-faceNormalW, 1.0))) * 0.25h;
        if (any(_LightColor0.rgb > 0.001))
        {
            float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
            // Forward Mie lobe when looking toward the sun through frosted glass
            float mieForward = pow(saturate(dot(-sunDir, viewDirW)), 3.2) * 0.85 + 0.15 * saturate(dot(sunDir, -faceNormalW));
            backGlow += _LightColor0.rgb * (half)mieForward * 0.55h;
        }
        outBacklightScatter = backGlow * (_FogTint.rgb * dryFrostAmount * _FrostBacklightGlow);
    }

    half3 specLight = half3(0.0, 0.0, 0.0);

    // Subtle bare / patterned / frosted glass directional sun specular sheen
    if (any(_LightColor0.rgb > 0.001))
    {
        float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
        float3 halfVec = normalize(lightDir + viewDirW);
        float nhGlass = saturate(dot(perturbedNormalW, halfVec));
        half glassSpecExp = exp2(lerp(9.5h, 3.8h, surfaceRoughness));
        half glassSpecNorm = lerp(0.32h, 0.06h, surfaceRoughness);
        specLight += _LightColor0.rgb * (pow(nhGlass, glassSpecExp) * glassSpecNorm * _ReflectionStrength * (1.0h - rain.dropMask));
    }

    if (rain.dropMask > 0.005h)
    {
        half specGain = 1.0h + rain.splashMask * 1.65h;
        half specExp = exp2(lerp(5.5h, 11.5h, saturate(_DropSpecPower)));
        if (any(_LightColor0.rgb > 0.001))
        {
            float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
            float3 halfVec = normalize(lightDir + viewDirW);
            float nh = saturate(dot(perturbedNormalW, halfVec));
            specLight += _LightColor0.rgb * pow(nh, specExp) * _DropSpecular * specGain * rain.dropMask;
        }

        // Zero-extra-draw-call 4 nearest vertex/non-important point lights specular on raindrops!
        #if defined(VERTEXLIGHT_ON)
        {
            float4 toLightX = unity_4LightPosX0 - worldPos.x;
            float4 toLightY = unity_4LightPosY0 - worldPos.y;
            float4 toLightZ = unity_4LightPosZ0 - worldPos.z;
            float4 lengthSq = max(toLightX * toLightX + toLightY * toLightY + toLightZ * toLightZ, 1e-5);
            float4 invLen = rsqrt(lengthSq);
            float4 atten4 = 1.0 / (1.0 + lengthSq * unity_4LightAtten0);

            UNITY_UNROLL
            for (int li = 0; li < 4; li++)
            {
                float3 lDir = float3(toLightX[li], toLightY[li], toLightZ[li]) * invLen[li];
                float3 hVec = normalize(lDir + viewDirW);
                float nh4 = saturate(dot(perturbedNormalW, hVec));
                specLight += unity_LightColor[li].rgb * (pow(nh4, specExp) * atten4[li] * _DropSpecular * specGain * rain.dropMask);
            }
        }
        #endif

        half3 shAmbient = max(half3(0.04, 0.04, 0.05), ShadeSH9(half4(perturbedNormalW, 1.0)));
        half lowerSkyGlow = saturate(-rain.normalXY.y) * rain.dropMask * 0.45h;
        half tirCrystal = rain.innerGlint * _DropInnerGlint * 0.42h;
        half splashGrazing = rain.splashMask * (0.28h + outFresnel * 0.65h);
        specLight += shAmbient * ((lowerSkyGlow + rain.edgeRim * 0.30h) * _DropRimBoost + tirCrystal + splashGrazing);
    }

    return envColor + specLight;
}

// Safe object-space tangent frame builder: guards meshes with Tangents=None against NaN
// and preserves exact world-space U/V meter lengths on Blender/ProBuilder/mirrored meshes.
inline void BuildWorldTangentBasis(
    float3 objNormalRaw,
    float4 objTangentRaw,
    out float3 outWorldNormal,
    out float3 outWorldTanScaled,
    out float3 outWorldBinScaled)
{
    float3 nObj = (dot(objNormalRaw, objNormalRaw) > 1e-6) ? normalize(objNormalRaw) : float3(0.0, 0.0, -1.0);
    float3 tObj = objTangentRaw.xyz;
    if (dot(tObj, tObj) < 1e-6)
    {
        tObj = (abs(nObj.y) < 0.99) ? cross(float3(0.0, 1.0, 0.0), nObj) : float3(1.0, 0.0, 0.0);
    }
    tObj = normalize(tObj);
    float tanSign = (abs(objTangentRaw.w) > 0.1) ? objTangentRaw.w : 1.0;
    float3 bObj = cross(nObj, tObj) * tanSign;

    outWorldNormal = UnityObjectToWorldNormal(nObj);
    outWorldTanScaled = mul((float3x3)unity_ObjectToWorld, tObj);
    outWorldBinScaled = mul((float3x3)unity_ObjectToWorld, bObj);
}

// ============================================================================
// Ultra-Lean ForwardAdd Pass (Important / Realtime Point & Spot Light Glints!)
// ============================================================================
#if defined(VRC_RAIN_FORWARD_ADD)

struct RainAddV2F
{
    float4 pos          : SV_POSITION;
    float2 uv           : TEXCOORD0;
    float4 worldPosDist : TEXCOORD1;
    float3 worldNormal  : TEXCOORD2;
    float3 worldTangent : TEXCOORD3;
    float3 worldBinorm  : TEXCOORD4;
    UNITY_LIGHTING_COORDS(5, 6)
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

RainAddV2F vertRainAdd(RainAppdata v)
{
    RainAddV2F o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(RainAddV2F, o);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.pos = UnityWorldToClipPos(worldPos);
    o.uv = TRANSFORM_TEX(v.uv, _MainTex);
    o.worldPosDist.xyz = worldPos;
    o.worldPosDist.w = distance(_WorldSpaceCameraPos, worldPos);

    BuildWorldTangentBasis(v.normal, v.tangent, o.worldNormal, o.worldTangent, o.worldBinorm);

    UNITY_TRANSFER_LIGHTING(o, v.uv);
    return o;
}

half4 fragRainAdd(RainAddV2F i, half vface : VFACE) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    RainV2F tmp;
    UNITY_INITIALIZE_OUTPUT(RainV2F, tmp);
    tmp.uvPack.xy = i.uv;
    tmp.worldPosDist = i.worldPosDist;
    tmp.worldNormal = i.worldNormal;
    tmp.worldTangent = i.worldTangent;
    tmp.worldBinorm = i.worldBinorm;

    float2 rainUV;
    float3 rainTangentW, rainBinormW, geomNormalW;
    BuildRainCoordinates(tmp, rainUV, rainTangentW, rainBinormW, geomNormalW);

    float3 viewDirW = normalize(_WorldSpaceCameraPos - i.worldPosDist.xyz);
    float camDist = max(i.worldPosDist.w, 0.05);

    GlassPatternData gp = EvaluateGlassSurfacePattern(rainUV, i.uv);
    RainSurfaceData rain = EvaluateRainSystemLinked(rainUV, i.worldPosDist.xyz, rainTangentW, geomNormalW, camDist);
    float2 totalNormXY = gp.normalXY * (1.0 - (float)rain.dropMask * 0.55) + rain.normalXY;

    float3 faceNormalW = (vface >= 0.0) ? geomNormalW : -geomNormalW;
    float3 perturbedNormalW = normalize(
        faceNormalW
        + rainTangentW * (totalNormXY.x * 0.92)
        + rainBinormW  * (totalNormXY.y * 0.92));

    UNITY_LIGHT_ATTENUATION(atten, i, i.worldPosDist.xyz);

    float3 lightDir = (_WorldSpaceLightPos0.w > 0.5)
        ? normalize(_WorldSpaceLightPos0.xyz - i.worldPosDist.xyz)
        : normalize(_WorldSpaceLightPos0.xyz);
    float3 halfVec = normalize(lightDir + viewDirW);

    half specExp = exp2(lerp(5.5h, 11.5h, saturate(_DropSpecPower)));
    float nhDrop = saturate(dot(perturbedNormalW, halfVec));
    half specGain = 1.0h + rain.splashMask * 1.5h;
    half dropSpec = pow(nhDrop, specExp) * _DropSpecular * specGain * rain.dropMask;

    float nhPane = saturate(dot(perturbedNormalW, halfVec));
    half paneExp = exp2(lerp(9.0h, 4.0h, saturate(_GlassRoughness + gp.extraRoughness)));
    half glassSpec = pow(nhPane, paneExp) * _ReflectionStrength * 0.25h * (1.0h - rain.dropMask * 0.65h);

    half3 col = _LightColor0.rgb * (atten * (dropSpec + glassSpec));
    return half4(col, 0.0h);
}
#endif // VRC_RAIN_FORWARD_ADD

// ============================================================================
// Shared Vertex Shader
// ============================================================================

RainV2F vertRainCommon(RainAppdata v)
{
    RainV2F o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(RainV2F, o);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
    o.pos = UnityWorldToClipPos(worldPos);
    o.uvPack.xy = TRANSFORM_TEX(v.uv, _MainTex);
    o.uvPack.zw = TRANSFORM_TEX(v.uv, _FrostMask);

    o.worldPosDist.xyz = worldPos;
    o.worldPosDist.w = distance(_WorldSpaceCameraPos, worldPos);

    BuildWorldTangentBasis(v.normal, v.tangent, o.worldNormal, o.worldTangent, o.worldBinorm);

    o.grabPos = ComputeGrabScreenPos(o.pos);
    o.nonStereoPos = ComputeNonStereoScreenPos(o.pos);
    o.vertColor = v.color;

    UNITY_TRANSFER_FOG(o, o.pos);
    return o;
}

#endif // VRC_RAIN_WINDOW_COMMON_INCLUDED
