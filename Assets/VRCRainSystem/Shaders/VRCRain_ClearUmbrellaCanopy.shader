Shader "VRCRain/Props/ClearUmbrellaCanopy"
{
    Properties
    {
        [Header(Render States)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth Write (ZWrite)", Float) = 0

        [Header(Architectural and Shadertoy Glass Material)]
        _MainTex ("Glass Tint / Dirt Texture (RGB) Alpha (A)", 2D) = "white" {}
        _GlassTint ("Glass Body Tint", Color) = (0.92, 0.96, 0.99, 1.0)
        _GlassAlpha ("Body Tint Opacity", Range(0.0, 1.0)) = 0.06
        _GlassRoughness ("Base Glass Roughness", Range(0.0, 1.0)) = 0.04
        _GlassEdgeTint ("Thick Glass Grazing Tint (RGB) Strength (A)", Color) = (0.42, 0.78, 0.72, 0.45)
        _GlassEdgePower ("Grazing Thickness Falloff", Range(1.0, 8.0)) = 3.2
        [KeywordEnum(FlatClear, TemperedWave, FlutedReeded, CrossRibbed, HammeredRipple, GlassBlock)] _GLASS_PATTERN ("Glass Surface Style", Float) = 1
        _GlassPatternStrength ("Surface Pattern Depth / Waviness", Range(0.0, 2.0)) = 0.14
        _GlassPatternScale ("Pattern Density Scale", Range(0.2, 5.0)) = 1.0
        _GlassPatternAngle ("Pattern Angle (Degrees)", Range(-90.0, 90.0)) = 0.0
        _DoublePaneOffset ("Double-Pane Ghost Reflection", Range(0.0, 1.0)) = 0.22
        _IridescenceStrength ("Dichroic Thin-Film Iridescence", Range(0.0, 1.0)) = 0.0
        _IridescenceScale ("Iridescence Color Phase", Range(0.0, 2.0)) = 0.65
        _CornerGrime ("Frame Corner & Sill Subtle Wear", Range(0.0, 1.0)) = 0.16

        [Header(Frosted Bokeh Blur and Surface Fog)]
        [KeywordEnum(Off, Fast_4Tap, Balanced_8Tap, High_16Tap)] _BLUR_QUALITY ("Blur Quality Tier", Float) = 2
        [Toggle(_DEPTH_GUARD_ON)] _DepthGuard ("Depth Anti-Bleed & Contact Clarity", Float) = 0
        _FrostBlur ("Permanent Frosted Blur", Range(0.0, 0.08)) = 0.0
        _FrostGrain ("Frosted Sandblast Grain", Range(0.0, 1.0)) = 0.0
        _BlurAnisotropy ("Anisotropic Brushed / Reeded Blur (-1=H +1=V)", Range(-1.0, 1.0)) = 0.0
        _BlurDepthScale ("Depth Contact Clarity (Near=Sharp Far=Blur)", Range(0.0, 1.0)) = 0.55
        _FrostBacklightGlow ("Frosted Backlight Mie Translucency", Range(0.0, 2.0)) = 0.65
        _WetClearFactor ("Droplet Wet-Clear on Frost", Range(0.0, 1.0)) = 0.92
        _FogBlur ("Wipeable Surface Fog Blur", Range(0.0, 0.08)) = 0.015
        _FogTint ("Fog / Frost Scatter Tint (RGB) Strength (A)", Color) = (0.90, 0.94, 0.98, 0.07)
        _WipeStrength ("Rain Trail Fog Wipe", Range(0.0, 1.0)) = 0.94
        _WipeWetReflectBoost ("Wet Trail Gloss Boost (Anti-Grey)", Range(0.0, 1.5)) = 0.48
        _RainFogLink ("Link Fog to Rain Level", Range(0.0, 1.0)) = 0.30
        _EdgeFog ("Procedural Frame Edge Fog", Range(0.0, 1.0)) = 0.18
        _FrostMask ("Frost / Fog Mask (R)", 2D) = "white" {}
        _MaxGrabHDR ("Cloud HDR / NaN Guard Clamp", Range(1.0, 32.0)) = 10.0

        [Header(Master 0 to 10 Weather Level and Coords)]
        [Toggle] _LinkVRCRainWeather ("Link Global VRCRain Weather", Float) = 1.0
        _VRCRainRoofMaskWeight ("Overhead Roof Sheltering Weight", Range(0.0, 1.0)) = 0.0
        _RainLevel ("Master Rain and Flow Level (0-10)", Range(0.0, 10.0)) = 5.5
        _RainSpeed ("Global Time Speed", Range(0.0, 3.0)) = 1.0
        [KeywordEnum(MeshUV, ObjectScaleUV, WorldProjection)] _COORD_MODE ("Rain Coordinate Mode", Float) = 1
        _RainScale ("Rain Overall Scale", Float) = 0.72
        _RainAspect ("Horizontal Aspect Tweak", Range(0.2, 5.0)) = 1.0
        _RainAngle ("Gravity Angle (Degrees)", Range(-180.0, 180.0)) = 0.0
        _WindGustStrength ("Storm Wind Gust Sway", Range(0.0, 1.5)) = 0.35
        _WindGustSpeed ("Wind Gust Cadence", Range(0.2, 3.0)) = 1.0
        _RainFadeStart ("Rain Distance Fade Start (m)", Float) = 8.0
        _RainFadeEnd ("Rain Distance Fade End (m)", Float) = 18.0

        [Header(V3 Five Layer Seamless Flow Array)]
        [NoScaleOffset] _FlowRainArray ("5-Layer Flow Texture2DArray (RGBA Packed)", 2DArray) = "" {}
        [NoScaleOffset] _FlowMotionArray ("5-Layer Optical Flow Motion Array (1K)", 2DArray) = "" {}
        _FlowStrength ("Flow Layer Strength", Range(0.0, 2.0)) = 1.0
        _FlowNormalScale ("Flow Normal Depth", Range(0.0, 3.0)) = 1.28
        _FlowSpeedScale ("Flow Speed Multiplier (Decoupled)", Range(0.1, 3.0)) = 1.0
        _FlowLayerBias ("Flow Tier Manual Offset (-4 to +4)", Range(-4.0, 4.0)) = 0.0
        _FlowWipeFeather ("Wipe Track Edge Softness", Range(0.0, 1.0)) = 0.68
        _FlipbookEdgeSharpness ("Droplet Edge Sharpness", Range(0.0, 1.0)) = 0.72
        [Toggle(_FLIPBOOK_FRAMEBLEND_ON)] _FlipbookFrameBlend ("Smooth Frame Interpolation", Float) = 1
        [Toggle(_FLOW_OPTICALFLOW_ON)] _FlowOpticalFlow ("Optical Flow Slow-Mo Blending", Float) = 1
        _FlowMotionScale ("Optical Flow Warp Strength", Range(0.0, 1.5)) = 1.0

        [Header(V3 Independent Macro Impact Splash Layer)]
        [KeywordEnum(Fast_1Layer, Balanced_2Layer, Ultra_3Layer)] _IMPACT_QUALITY ("Impact Layers Quality Tier", Float) = 1
        [NoScaleOffset] _ImpactSplashTex ("Macro Impact Splash Atlas (RGBA Packed)", 2D) = "black" {}
        _ImpactStrength ("Impact Layer Strength", Range(0.0, 2.0)) = 1.20
        _ImpactDensity ("Impact Raindrop Density", Range(0.0, 2.5)) = 1.08
        _ImpactScale ("Impact Droplet Size", Range(0.3, 2.5)) = 1.02
        _ImpactRate ("Impact Slap Frequency", Range(0.1, 3.0)) = 1.15
        _ImpactSplashBoost ("Splash Style (0.3=Real 1.0=Bal 2.0=Cinema)", Range(0.0, 2.5)) = 1.20
        _ImpactRippleRefract ("Impact Splash Refraction Kick", Range(0.0, 2.0)) = 1.00
        _ImpactSplashDuration ("Splash Burst Duration (0.03=Snappy 0.20=Slow)", Range(0.02, 0.24)) = 0.095
        _ImpactHoldRatio ("Settled Bead Cling Time", Range(0.3, 3.0)) = 0.95
        _ImpactCluster ("Natural Patchy Breathing Space", Range(0.0, 1.0)) = 0.55
        _FlowEatImpact ("Flowing Streams Wipe Old Landed Beads", Range(0.0, 1.0)) = 0.80
        _ImpactSlideChance ("Post-Impact Slide Probability", Range(0.0, 1.0)) = 0.52
        _ImpactSlideLength ("Post-Impact Slide Travel Length", Range(0.2, 2.0)) = 1.00

        [Header(Optics Meniscus Crystal Glint and Reflections)]
        _Refraction ("Droplet & Pattern Refraction", Range(-0.25, 0.25)) = 0.082
        _DistanceRefractScale ("Stabilize Refraction Over Distance", Range(0.0, 1.0)) = 0.65
        _DropEdgeDarken ("Outer Meniscus Dark Rim", Range(0.0, 0.85)) = 0.28
        _DropInnerGlint ("Inner TIR Crystal Glint", Range(0.0, 2.0)) = 0.62
        [Toggle(_CHROMATIC_ON)] _ChromaticToggle ("Enable Optical Chromatic Dispersion", Float) = 0
        _ChromaticAberration ("Chromatic Dispersion", Range(0.0, 0.5)) = 0.12
        _ReflectionStrength ("Environment Reflection (Box-Projected)", Range(0.0, 2.0)) = 0.62
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 4.0
        _FresnelBias ("Front Reflection Bias", Range(0.0, 0.5)) = 0.04
        _DropSpecular ("Directional and Point Light Specular", Range(0.0, 3.0)) = 1.30
        _DropSpecPower ("Specular Sharpness", Range(0.0, 1.0)) = 0.82
        _DropRimBoost ("Ambient Water Bead Sheen", Range(0.0, 2.0)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "ForceNoShadowCasting" = "True"
        }

        // Shared Named GrabPass: only 1 screen copy per frame for all windows in the scene
        GrabPass { "_VRCRainWindowGrab" }

        Pass
        {
            Name "FORWARD_RAIN_GLASS_V35"
            Tags { "LightMode" = "ForwardBase" }

            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual
            Blend Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertRainCommon
            #pragma fragment fragGrabRain
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ VERTEXLIGHT_ON

            #pragma shader_feature_local _GLASS_PATTERN_FLATCLEAR _GLASS_PATTERN_TEMPEREDWAVE _GLASS_PATTERN_FLUTEDREEDED _GLASS_PATTERN_CROSSRIBBED _GLASS_PATTERN_HAMMEREDRIPPLE _GLASS_PATTERN_GLASSBLOCK
            #pragma shader_feature_local _IMPACT_QUALITY_FAST_1LAYER _IMPACT_QUALITY_BALANCED_2LAYER _IMPACT_QUALITY_ULTRA_3LAYER
            #pragma shader_feature_local _FLIPBOOK_FRAMEBLEND_ON
            #pragma shader_feature_local _FLOW_OPTICALFLOW_ON
            #pragma shader_feature_local _BLUR_QUALITY_OFF _BLUR_QUALITY_FAST_4TAP _BLUR_QUALITY_BALANCED_8TAP _BLUR_QUALITY_HIGH_16TAP
            #pragma shader_feature_local _DEPTH_GUARD_ON
            #pragma shader_feature_local _COORD_MODE_MESHUV _COORD_MODE_OBJECTSCALEUV _COORD_MODE_WORLDPROJECTION
            #pragma shader_feature_local _CHROMATIC_ON

            #include "Includes/VRCRain_CanopyCore.cginc"

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRCRainWindowGrab);
            float4 _VRCRainWindowGrab_TexelSize;

            #if defined(_DEPTH_GUARD_ON)
                UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif

            // Dual-Ring Smooth Bokeh / Vogel Sample Offsets (inner dense ring + outer silky ring!)
            static const float2 kVogel4[4] = {
                float2(0.32000000, 0.00000000),
                float2(-0.42000000, 0.38000000),
                float2(0.06500000, -0.74000000),
                float2(0.60000000, 0.68000000)
            };

            static const float2 kVogel8[8] = {
                float2(0.22000000, 0.00000000),
                float2(-0.28500000, 0.26000000),
                float2(0.04500000, -0.50000000),
                float2(0.39500000, 0.44500000),
                float2(-0.69000000, -0.09800000),
                float2(0.61000000, -0.47000000),
                float2(-0.18000000, 0.83000000),
                float2(-0.44500000, -0.79500000)
            };

            static const float2 kVogel16[16] = {
                float2(0.15500000, 0.00000000),
                float2(-0.19800000, 0.18200000),
                float2(0.03100000, -0.34800000),
                float2(0.27500000, 0.31000000),
                float2(-0.47500000, -0.06800000),
                float2(0.42000000, -0.32500000),
                float2(-0.12500000, 0.56800000),
                float2(-0.30500000, -0.54500000),
                float2(0.64000000, 0.22200000),
                float2(-0.67000000, 0.27800000),
                float2(0.34800000, -0.68500000),
                float2(0.21800000, 0.77000000),
                float2(-0.71500000, -0.44200000),
                float2(0.85000000, -0.17200000),
                float2(-0.52800000, 0.71500000),
                float2(-0.08400000, -0.92500000)
            };

            inline float2 ClampStereoGrabUV(float2 uv)
            {
            #if defined(UNITY_SINGLE_PASS_STEREO)
                float4 so = unity_StereoScaleOffset[unity_StereoEyeIndex];
                float2 minB = so.zw + 0.0015 * so.xy;
                float2 maxB = so.zw + 0.9985 * so.xy;
                return clamp(uv, minB, maxB);
            #else
                return clamp(uv, 0.0015, 0.9985);
            #endif
            }

            inline half3 FetchFastClampedGrab(float2 uv)
            {
                float2 safeUV = ClampStereoGrabUV(uv);
                half3 raw = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRCRainWindowGrab, safeUV).rgb;
                return min(max(raw, half3(0.0, 0.0, 0.0)), _MaxGrabHDR.xxx);
            }

            inline half3 FetchGuardedGrab(
                float2 baseGrabUV,
                float2 uvDelta,
                float2 baseDepthUV,
                float depthYSign,
                float glassEyeDepth,
                bool depthActive,
                half3 fallbackCol)
            {
                half3 result = FetchFastClampedGrab(baseGrabUV + uvDelta);
            #if defined(_DEPTH_GUARD_ON)
                if (depthActive)
                {
                    float2 dUV = ClampStereoGrabUV(baseDepthUV + float2(uvDelta.x, uvDelta.y * depthYSign));
                    float sampleEyeDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, dUV));
                    if (sampleEyeDepth < glassEyeDepth - 0.05)
                    {
                        result = fallbackCol;
                    }
                }
            #endif
                return result;
            }

            half3 SampleBlurredGrab(
                float2 baseGrabUV,
                float2 baseDepthUV,
                float depthYSign,
                float glassEyeDepth,
                float2 refractVec,
                float blurRadius,
                float2 aspectScale,
                float ignNoise,
                half activeOptics)
            {
            #if defined(_CHROMATIC_ON)
                bool doChromatic = (_ChromaticAberration > 0.001) && (activeOptics > 0.02h);
            #endif

                half3 safeCenter = FetchFastClampedGrab(baseGrabUV);
                bool depthActive = false;
                float depthContactScale = 1.0;
            #if defined(_DEPTH_GUARD_ON)
                float2 clampedBaseDepthUV = ClampStereoGrabUV(baseDepthUV);
                float centerSceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, clampedBaseDepthUV));
                depthActive = (centerSceneDepth >= glassEyeDepth - 0.08);
                if (depthActive && _BlurDepthScale > 0.001h && blurRadius > 0.0002)
                {
                    // 5-point min-depth footprint prevents sharp 1px sticker outlines on nearby objects behind frosted glass
                    float2 preStep = blurRadius * aspectScale * 0.45;
                    float dNE = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, ClampStereoGrabUV(baseDepthUV + float2( preStep.x,  preStep.y))));
                    float dNW = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, ClampStereoGrabUV(baseDepthUV + float2(-preStep.x,  preStep.y))));
                    float dSE = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, ClampStereoGrabUV(baseDepthUV + float2( preStep.x, -preStep.y))));
                    float dSW = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, ClampStereoGrabUV(baseDepthUV + float2(-preStep.x, -preStep.y))));
                    float minDepth = centerSceneDepth;
                    if (dNE >= glassEyeDepth - 0.05) minDepth = min(minDepth, dNE);
                    if (dNW >= glassEyeDepth - 0.05) minDepth = min(minDepth, dNW);
                    if (dSE >= glassEyeDepth - 0.05) minDepth = min(minDepth, dSE);
                    if (dSW >= glassEyeDepth - 0.05) minDepth = min(minDepth, dSW);

                    float separation = max(minDepth - glassEyeDepth, 0.0);
                    depthContactScale = lerp(1.0, smoothstep(0.02, 2.40, separation) * 0.92 + 0.08, saturate((float)_BlurDepthScale));
                }
            #endif

                float effBlurRadius = blurRadius * depthContactScale;
                half3 outCol = half3(0.0, 0.0, 0.0);

            #if defined(_BLUR_QUALITY_OFF)
                #if defined(_CHROMATIC_ON)
                if (doChromatic)
                {
                    float2 caDelta = refractVec * _ChromaticAberration;
                    half rCh = FetchGuardedGrab(baseGrabUV, refractVec - caDelta, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter).r;
                    half gCh = FetchGuardedGrab(baseGrabUV, refractVec, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter).g;
                    half bCh = FetchGuardedGrab(baseGrabUV, refractVec + caDelta, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter).b;
                    outCol = half3(rCh, gCh, bCh);
                }
                else
                #endif
                {
                    outCol = FetchGuardedGrab(baseGrabUV, refractVec, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter);
                }
            #else
                UNITY_BRANCH
                if (effBlurRadius <= 0.00015)
                {
                    #if defined(_CHROMATIC_ON)
                    if (doChromatic)
                    {
                        float2 caDelta = refractVec * _ChromaticAberration;
                        half rCh = FetchGuardedGrab(baseGrabUV, refractVec - caDelta, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter).r;
                        half gCh = FetchGuardedGrab(baseGrabUV, refractVec, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter).g;
                        half bCh = FetchGuardedGrab(baseGrabUV, refractVec + caDelta, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter).b;
                        outCol = half3(rCh, gCh, bCh);
                    }
                    else
                    #endif
                    {
                        outCol = FetchGuardedGrab(baseGrabUV, refractVec, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter);
                    }
                }
                else
                {
                    float rotAngle = ignNoise * 6.2831853;
                    float rotS, rotC;
                    sincos(rotAngle, rotS, rotC);

                    // Anisotropic Brushed / Reeded Blur Ratio (-1 = horizontal satin streak, +1 = vertical reeded streak!)
                    float aniso = clamp((float)_BlurAnisotropy, -1.0, 1.0);
                    float2 anisoVec = float2(1.0 + max(-aniso, 0.0) * 2.2, 1.0 + max(aniso, 0.0) * 2.2);
                    // Normalize area slightly so overall perceived blur stays consistent
                    anisoVec *= rsqrt(0.5 * (anisoVec.x * anisoVec.x + anisoVec.y * anisoVec.y));

                    half3 refrCenter = FetchGuardedGrab(baseGrabUV, refractVec, baseDepthUV, depthYSign, glassEyeDepth, depthActive, safeCenter);
                    half3 accum = refrCenter * 1.35h;
                    half weightSum = 1.35h;
                    float2 scaledRadius = effBlurRadius * aspectScale * anisoVec * 0.88;

                    #if defined(_BLUR_QUALITY_FAST_4TAP)
                        UNITY_UNROLL
                        for (int k = 0; k < 4; k++)
                        {
                            float2 v = kVogel4[k];
                            float2 disk = float2(v.x * rotC - v.y * rotS, v.x * rotS + v.y * rotC);
                            half w = (half)(1.18 - 0.58 * length(v));
                            accum += FetchGuardedGrab(baseGrabUV, refractVec + disk * scaledRadius, baseDepthUV, depthYSign, glassEyeDepth, depthActive, refrCenter) * w;
                            weightSum += w;
                        }
                        half3 blurred = accum / weightSum;
                    #elif defined(_BLUR_QUALITY_HIGH_16TAP)
                        UNITY_UNROLL
                        for (int k = 0; k < 16; k++)
                        {
                            float2 v = kVogel16[k];
                            float2 disk = float2(v.x * rotC - v.y * rotS, v.x * rotS + v.y * rotC);
                            half w = (half)(1.18 - 0.62 * length(v));
                            accum += FetchGuardedGrab(baseGrabUV, refractVec + disk * scaledRadius, baseDepthUV, depthYSign, glassEyeDepth, depthActive, refrCenter) * w;
                            weightSum += w;
                        }
                        half3 blurred = accum / weightSum;
                    #else
                        UNITY_UNROLL
                        for (int k = 0; k < 8; k++)
                        {
                            float2 v = kVogel8[k];
                            float2 disk = float2(v.x * rotC - v.y * rotS, v.x * rotS + v.y * rotC);
                            half w = (half)(1.18 - 0.60 * length(v));
                            accum += FetchGuardedGrab(baseGrabUV, refractVec + disk * scaledRadius, baseDepthUV, depthYSign, glassEyeDepth, depthActive, refrCenter) * w;
                            weightSum += w;
                        }
                        half3 blurred = accum / weightSum;
                    #endif

                    #if defined(_CHROMATIC_ON)
                    if (doChromatic)
                    {
                        float2 caDelta = refractVec * _ChromaticAberration;
                        blurred.r = lerp(blurred.r, FetchGuardedGrab(baseGrabUV, refractVec - caDelta, baseDepthUV, depthYSign, glassEyeDepth, depthActive, refrCenter).r, 0.7h);
                        blurred.b = lerp(blurred.b, FetchGuardedGrab(baseGrabUV, refractVec + caDelta, baseDepthUV, depthYSign, glassEyeDepth, depthActive, refrCenter).b, 0.7h);
                    }
                    #endif

                    outCol = blurred;
                }
            #endif
                return SanitizeSceneColor(outCol, _MaxGrabHDR);
            }

            half4 fragGrabRain(RainV2F i, half vface : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 rainUV;
                float3 rainTangentW, rainBinormW, geomNormalW;
                BuildRainCoordinates(i, rainUV, rainTangentW, rainBinormW, geomNormalW);

                float camDist = max(i.worldPosDist.w, 0.05);
                float3 viewDirW = normalize(_WorldSpaceCameraPos - i.worldPosDist.xyz);

                // 1. Evaluate Architectural / Shadertoy Glass Surface Profile & V3.6 Rain Engine (Weather-Linked)
                GlassPatternData gp = EvaluateGlassSurfacePattern(rainUV, i.uvPack.xy);
                RainSurfaceData rain = EvaluateRainSystemLinked(rainUV, i.worldPosDist.xyz, rainTangentW, geomNormalW, camDist);

                // 2. Compute Frosted Glass, Wipeable Surface Fog & Subtle Frame Corner Wear
                half effectiveFrost, effectiveFog, cornerGrime;
                ComputeFrostAndFogFactorsLinked(
                    i.uvPack.zw, i.uvPack.xy, i.worldPosDist.xyz, max(rain.dropMask, rain.splashMask * 0.5h), rain.wipeMask,
                    gp.extraFrost, effectiveFrost, effectiveFog, cornerGrime);

                // 3. Stereo-Safe Screen UV, Mirror-Safe Depth UV & Golden-Ratio + IGN Smooth Jitter
                float2 baseGrabUV = i.grabPos.xy / max(i.grabPos.w, 1e-5);
                float2 nonStereoUV = i.nonStereoPos.xy / max(i.nonStereoPos.w, 1e-5);
                float2 baseDepthUV = UnityStereoTransformScreenSpaceTex(nonStereoUV);
                float glassEyeDepth = max(i.nonStereoPos.w, 0.05);
                float2 pixelPos = nonStereoUV * _ScreenParams.xy;
                float ign = frac(InterleavedGradientNoise(pixelPos) + frac(dot(floor(pixelPos), float2(0.75487766, 0.56984029))) * 0.5);

                float screenAspect = _ScreenParams.y / max(_ScreenParams.x, 1.0);
                float2 stereoAspect = float2(screenAspect, 1.0);
                #if defined(UNITY_SINGLE_PASS_STEREO)
                    stereoAspect.x *= unity_StereoScaleOffset[unity_StereoEyeIndex].x;
                #endif

                float distScale = lerp(1.0, saturate(1.8 / (0.6 + camDist * 0.35)), _DistanceRefractScale);

                // Combine glass pattern lens normal + raindrop lens normal in World Space:
                // UNITY_MATRIX_V naturally maps world-space slope into camera view axes from BOTH front & back faces!
                float2 combinedRefractNormXY = gp.normalXY * (1.0 - (float)rain.dropMask * 0.45) + rain.normalXY;
                float3 normalDeltaW = rainTangentW * combinedRefractNormXY.x + rainBinormW * combinedRefractNormXY.y;
                float2 refractView = mul((float3x3)UNITY_MATRIX_V, normalDeltaW).xy;
                float2 refractDir = -refractView * ((float)_Refraction * distScale);
                #if UNITY_UV_STARTS_AT_TOP
                    float grabYSign = -_ProjectionParams.x;
                #else
                    float grabYSign = _ProjectionParams.x;
                #endif
                float depthYSign = grabYSign;
                refractDir.y *= grabYSign;

                if (effectiveFrost > 0.0001h && _FrostGrain > 0.001h)
                {
                    float2 gCoord = rainUV * 240.0;
                    float2 smoothGrain = float2(ValueNoise2D(gCoord), ValueNoise2D(gCoord + float2(37.1, 91.7))) - 0.5;
                    refractDir += smoothGrain * (effectiveFrost * _FrostGrain * 0.72);
                }

                float2 refractOffset = refractDir * stereoAspect;
                float totalBlurRadius = (float)(effectiveFrost + effectiveFog);

                // 4. Sample Outdoor Volumetric Clouds / 2.5D Clouds / World via Bokeh / Anisotropic / Depth-Aware Blur
                // Restrict chromatic dispersion strictly to liquid droplets so window borders never fringe!
                half activeLiquid = max(rain.dropMask, rain.splashMask);
                half3 sceneCol = SampleBlurredGrab(
                    baseGrabUV, baseDepthUV, depthYSign, glassEyeDepth,
                    refractOffset, totalBlurRadius, stereoAspect, ign, activeLiquid);

                // 5. Outer Contact-Angle Dark Rim + Architectural Reed/Mortar Groove AO + Corner Grime
                sceneCol *= (1.0h - rain.edgeRim * _DropEdgeDarken);
                sceneCol *= (1.0h - gp.grooveDarken - cornerGrime * 0.22h);

                // 6. Base Glass Tint + Beer-Lambert Thick Glass Grazing Edge Absorption!
                half4 baseTex = tex2D(_MainTex, i.uvPack.xy) * _GlassTint * i.vertColor;
                half tintFactor = saturate(_GlassAlpha * baseTex.a);
                sceneCol = lerp(sceneCol, sceneCol * baseTex.rgb, tintFactor);

                float absNdotV = saturate(abs(dot(geomNormalW, viewDirW)));
                half grazingThick = pow(1.0h - (half)absNdotV, max(_GlassEdgePower, 0.5h)) * _GlassEdgeTint.a;
                sceneCol = lerp(sceneCol, sceneCol * _GlassEdgeTint.rgb, grazingThick);

                half scatterWeight = saturate((effectiveFrost * 11.0h + effectiveFog * 12.0h + cornerGrime * 0.18h)) * _FogTint.a;
                float3 faceNormalForSH = (vface >= 0.0) ? geomNormalW : -geomNormalW;
                half3 ambientRef = max(half3(0.22, 0.24, 0.28), ShadeSH9(half4(faceNormalForSH, 1.0)));
                half3 litFogTint = _FogTint.rgb * lerp(half3(1.0, 1.0, 1.0), ambientRef * 1.25h, 0.45h);
                sceneCol = lerp(sceneCol, litFogTint, scatterWeight * (1.0h - activeLiquid * 0.75h));

                // 7. Reflections (Single + Double-Pane + Dichroic) + Multi-Light Specular + Frosted Backlight Mie Glow
                half fresnel;
                half3 backlightGlow;
                half3 reflAndSpec = ComputeGlassAndDropLighting(
                    i.worldPosDist.xyz, viewDirW, geomNormalW, rainTangentW, rainBinormW,
                    gp, rain, effectiveFrost, effectiveFog, cornerGrime, vface, fresnel, backlightGlow);

                half3 finalCol = sceneCol * (1.0h - fresnel * 0.30h) + backlightGlow + reflAndSpec;

                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return half4(finalCol, 1.0h);
            }
            ENDCG
        }

        // Ultra-Lean Additive Specular Pass for Realtime Point / Spot Lights (ZERO extra GrabPass!)
        Pass
        {
            Name "FORWARD_ADD_DROP_SPEC"
            Tags { "LightMode" = "ForwardAdd" }

            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend One One

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertRainAdd
            #pragma fragment fragRainAdd
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdadd

            #pragma shader_feature_local _GLASS_PATTERN_FLATCLEAR _GLASS_PATTERN_TEMPEREDWAVE _GLASS_PATTERN_FLUTEDREEDED _GLASS_PATTERN_CROSSRIBBED _GLASS_PATTERN_HAMMEREDRIPPLE _GLASS_PATTERN_GLASSBLOCK
            #pragma shader_feature_local _IMPACT_QUALITY_FAST_1LAYER _IMPACT_QUALITY_BALANCED_2LAYER _IMPACT_QUALITY_ULTRA_3LAYER
            #pragma shader_feature_local _FLIPBOOK_FRAMEBLEND_ON
            #pragma shader_feature_local _FLOW_OPTICALFLOW_ON
            #pragma shader_feature_local _COORD_MODE_MESHUV _COORD_MODE_OBJECTSCALEUV _COORD_MODE_WORLDPROJECTION

            #define VRC_RAIN_FORWARD_ADD 1
            #include "AutoLight.cginc"
            #include "Includes/VRCRain_CanopyCore.cginc"
            ENDCG
        }
    }

    FallBack "Transparent/Diffuse"
    CustomEditor "VRCRain.Editor.VRCRainCanopyShaderGUI"
}
