Shader "VRCRain/Particle/GroundSplash"
{
    Properties
    {
        [Header(Houdini 22 FLIP 3D Splash or Spray Bead)]
        [NoScaleOffset] _MainTex ("Side-View FLIP Splash 8x4 Atlas or Bead (RG:Normal B:Fresnel A:Alpha)", 2D) = "white" {}
        [NoScaleOffset] _TopTex ("Top-Down 90-deg FLIP Splash 8x4 Atlas (Full-3D Overhead View)", 2D) = "black" {}
        [NoScaleOffset] _VolumeNoise3D ("3D Glimmer Volume Noise", 3D) = "gray" {}
        [NoScaleOffset] _PuddleMaskTex ("World Puddle Basin Mask (Matches Plaza)", 2D) = "gray" {}
        _TopDownTilt ("Mid-Angle Vertical Anti-Squash Tilt", Range(0.0, 0.5)) = 0.28

        [Header(Ripple Lockstep Synchronization Settings)]
        [Enum(WorldCollision,0,GroundSnapCrown,1,GroundSnapBallisticBead,2,RippleSyncedCrowns,3,RippleSyncedBeads,4,EaveDripLineCrowns,5,EaveDripLineBeads,6)] _SnapMode ("Splash Placement Mode", Float) = 3.0
        _RippleTiling ("Synced Ripple Cell Density (Matches Plaza)", Range(0.2, 4.0)) = 1.65
        _RippleSpeed ("Synced Ripple Speed Hz (Matches Plaza)", Range(0.1, 3.0)) = 0.88
        _SplashDurationFrac ("Splash Active Fraction of Ripple Cycle", Range(0.15, 0.85)) = 0.44
        _SplashDensity ("Ground & Eave Splash Density", Range(0.2, 3.0)) = 1.65
        _CrownScale ("Synced Crown World Size Multiplier", Range(0.2, 2.2)) = 0.94
        _BeadSize ("Synced Ballistic Bead Size (m)", Range(0.004, 0.03)) = 0.013
        _HardSurfaceKeepRatio ("Exposed Rooftop & Damp Stone Splash Ratio", Range(0.0, 1.0)) = 0.92
        _HardSurfaceScale ("Exposed Rooftop & Damp Stone Splash Scale", Range(0.2, 1.2)) = 0.76

        [Header(Puddle Mask Matching LitWetSurface)]
        _PuddleScale ("World Puddle Noise Scale", Range(0.01, 0.5)) = 0.095
        _PuddleCoverage ("Puddle Max Coverage", Range(0.0, 1.5)) = 0.78
        _PuddleSharpness ("Puddle Shoreline Sharpness", Range(1.0, 16.0)) = 9.5
        _PuddleSplashBoost ("Particle Mode Puddle Scale Boost", Range(0.5, 2.2)) = 1.40
        _DryStoneKeepRatio ("Particle Mode Damp Stone Keep Ratio", Range(0.0, 1.0)) = 0.14
        _DryStoneScale ("Particle Mode Damp Stone Scale", Range(0.15, 1.0)) = 0.42

        [Header(Placement and Soft Fade)]
        _TintColor ("Water Specular Tint", Color) = (0.90, 0.95, 1.0, 0.78)
        _CameraPushOffset ("Anti Ground Clip Camera Push (m)", Range(0.0, 0.35)) = 0.04
        _VerticalLift ("Ground Contact Lift (m)", Range(-0.05, 0.25)) = 0.004
        _MaxDrawDistance ("Splash Max Fade Distance (m)", Range(5.0, 60.0)) = 22.0
        _SoftParticleFade ("Soft Particle InvFade", Range(0.5, 25.0)) = 14.0

        [Header(Ballistic Spray Arc Settings)]
        _BallisticDuration ("Ballistic Arc Time Span (s)", Range(0.15, 0.8)) = 0.32
        _BallisticUpSpeed ("Ballistic Launch Up Speed (m/s)", Range(0.5, 5.0)) = 1.85
        _BallisticSpread ("Ballistic Radial Spread (m/s)", Range(0.1, 3.0)) = 0.55

        [Header(PBR Lit Optical Refraction and Fresnel Rim)]
        _NormalIntensity ("3D FLIP Liquid Normal Intensity", Range(0.2, 3.0)) = 1.38
        _RefractionSpread ("Liquid Normal Refraction Spread", Range(0.0, 0.08)) = 0.020
        _BacklightStrength ("Refracted Background Transmission", Range(0.0, 3.0)) = 1.02
        _ReflectionStrength ("Scene Lighting & Env Reflection", Range(0.0, 3.0)) = 1.08
        _RimHighlightStrength ("Glassy Fresnel Rim Specular", Range(0.0, 3.0)) = 0.92
        _GlimmerIntensity ("Sparkle Glimmer Intensity", Range(0.0, 3.0)) = 0.78
        [Toggle] _UseRoofOcclusion ("Hide Non Snapped Splashes Under Roofs", Float) = 1.0
        [Toggle(_VRCRAIN_NO_GRAB)] _DisableGrabRefraction ("Lite Mode: Skip Screen Grab Refraction", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+12"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        // Reuses the exact same named GrabPass already captured for RainStreak!
        GrabPass { "_VRCRainGrabTexture" }

        Pass
        {
            Name "GroundSplashForwardLit"
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Off
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ LIGHTPROBE_SH
            #pragma multi_compile _ VERTEXLIGHT_ON
            #pragma multi_compile_particles
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _VRCRAIN_NO_GRAB

            #define VRCRAIN_ENABLE_VRCLV
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Includes/VRCRain_Common.cginc"
            #include "Includes/VRCRain_RippleSync.cginc"

            sampler2D _MainTex;
            sampler2D _TopTex;
            sampler3D _VolumeNoise3D;
            sampler2D _PuddleMaskTex;
            float _TopDownTilt;

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture);
            #if defined(SOFTPARTICLES_ON)
                UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif

            float4 _TintColor;
            float _SnapMode;
            float _RippleTiling;
            float _RippleSpeed;
            float _SplashDurationFrac;
            float _SplashDensity;
            float _CrownScale;
            float _BeadSize;
            float _HardSurfaceKeepRatio;
            float _HardSurfaceScale;

            float _PuddleScale;
            float _PuddleCoverage;
            float _PuddleSharpness;
            float _PuddleSplashBoost;
            float _DryStoneKeepRatio;
            float _DryStoneScale;

            float _CameraPushOffset;
            float _VerticalLift;
            float _MaxDrawDistance;
            float _SoftParticleFade;
            float _BallisticDuration;
            float _BallisticUpSpeed;
            float _BallisticSpread;
            float _NormalIntensity;
            float _RefractionSpread;
            float _BacklightStrength;
            float _ReflectionStrength;
            float _RimHighlightStrength;
            float _GlimmerIntensity;
            float _UseRoofOcclusion;

            // Dual-purpose input:
            // Modes 0..2 (Unity ParticleSystem): texcoord=(u,v,age,rndX), texcoord1=centerWS
            // Modes 3..4 (Procedural Sync Grid): vertex=(cornerX,cornerY,0), texcoord=(u,v,0,0), texcoord1=(ix,iz,layer)
            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 texcoord : TEXCOORD0;
                float3 centerOrGrid : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uvAndFrame : TEXCOORD0; // xy: UV, z: flipbookFrame (-1 = direct particle UV), w: flipSign
                float3 worldPos : TEXCOORD1;
                float4 grabPos : TEXCOORD2;
                float4 projPos : TEXCOORD3;
                float3 rndValidPuddle : TEXCOORD4; // x: rnd, y: validMask, z: puddleMask
                float3 billRight : TEXCOORD5;
                float3 billUp : TEXCOORD6;
                UNITY_FOG_COORDS(7)
                float4 baseProjPos : TEXCOORD8; // Impact anchor screen-pos & eyeZ (rejects mid-air splashes on invisible NoRainBlocker!)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Seam-free 8x4 FLIP flipbook lookup (32 frames top-to-bottom)
            inline half4 VRCRain_SampleSplash8x4Tex(sampler2D tex, float2 localUV, float frameIdx)
            {
                float col = fmod(frameIdx, 8.0);
                float rowFromTop = floor(frameIdx * 0.125);
                float rowFromBottom = 3.0 - rowFromTop;
                float2 safeUV = clamp(localUV, float2(0.005, 0.005), float2(0.995, 0.995));
                float2 atlasUV = float2((col + safeUV.x) * 0.125, (rowFromBottom + safeUV.y) * 0.25);
                return tex2D(tex, atlasUV);
            }

            // Per-pixel PBR specular from Directional Light + Local VRCLV / Probes + 4 Vertex Lights + Reflection Probe!
            inline half3 VRCRain_EvalWaterLighting(float3 worldPos, float3 N, float3 V, float fresnel)
            {
                // 1. Directional sky light specular
                float3 Ldir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-5, 0.0));
                float3 Hdir = normalize(Ldir + V);
                float specDir = pow(saturate(dot(N, Hdir)), 52.0);
                half3 lit = _LightColor0.rgb * (specDir * 1.15 + saturate(dot(N, Ldir)) * 0.10);

                // 2. Real 4-Point-Light specular (ONLY when VERTEXLIGHT_ON is bound in ForwardBase!)
                #if defined(VERTEXLIGHT_ON)
                    float4 toLightX = unity_4LightPosX0 - worldPos.x;
                    float4 toLightY = unity_4LightPosY0 - worldPos.y;
                    float4 toLightZ = unity_4LightPosZ0 - worldPos.z;
                    float4 distSq = max(1e-4, toLightX * toLightX + toLightY * toLightY + toLightZ * toLightZ);
                    float4 atten = 1.0 / (1.0 + distSq * unity_4LightAtten0);

                    [unroll]
                    for (int k = 0; k < 4; k++)
                    {
                        float3 Lk = normalize(float3(toLightX[k], toLightY[k], toLightZ[k]));
                        float3 Hk = normalize(Lk + V);
                        float sp = pow(saturate(dot(N, Hk)), 36.0);
                        lit += unity_LightColor[k].rgb * (atten[k] * (sp * 1.45 + saturate(dot(N, Lk)) * 0.12));
                    }
                #endif

                // 3. VRC Light Volumes (VRCLV) baked 3D voxel light + dynamic point/spot lights (or Unity Light Probes!)
                float3 localScene = VRCRain_SampleLocalSceneRadiance(worldPos);
                float3 vrclvDyn = VRCRain_EvalVRCLV_DynamicLights(worldPos, V, 0.35, 6u);
                lit += localScene * (0.28 + 0.42 * fresnel) + vrclvDyn * (0.55 + 0.85 * fresnel);

                // 4. Environment cubemap / Reflection Probe glossy water reflection + Storm Lightning Flash!
                float3 R = reflect(-V, N);
                half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, 1.0);
                half3 envCol = DecodeHDR(envSample, unity_SpecCube0_HDR);
                float flashPwr = 0.0;
                float3 flashCol = VRCRain_EvalStormLightning(R, flashPwr);
                return lit + (envCol + flashCol * 0.65) * (0.18 + 0.62 * fresnel);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float rainRate = VRCRain_GetIntensity(0.84);
                float puddleLevel = VRCRain_GetPuddleLevel(0.88);
                float3 wp = float3(0.0, 0.0, 0.0);
                float validMask = 1.0;
                float puddleMask = 1.0;
                float rndVal = v.texcoord.w;
                float frameParam = -1.0;
                float flipSign = 1.0;
                float2 outUV = v.texcoord.xy;
                float3 billRight = float3(1.0, 0.0, 0.0);
                float3 billUp = float3(0.0, 1.0, 0.0);
                float4 baseProjPos = float4(0.0, 0.0, -1.0, 1.0);

                if (_SnapMode > 4.5)
                {
                    // =========================================================================
                    // MODES 5 & 6: CONTINUOUS GPU EAVE DRIP-LINE IMPACT CROWNS & BOUNCING BEADS!
                    // Anchored in local space right where the 4m roof-eave curtain hits the floor
                    // (centerOrGrid = localAnchorPos, color = (phase, sizeVar, speedVar, mirrorFlag))
                    // Works 100% in Edit Mode & Play Mode without overhead-roof depth self-clipping!
                    // =========================================================================
                    float3 basePos = mul(unity_ObjectToWorld, float4(v.centerOrGrid, 1.0)).xyz;
                    float phaseSeed = v.color.r;
                    float sizeSeed  = v.color.g;
                    float spdSeed   = v.color.b;
                    float mirrorBit = v.color.a;
                    rndVal = phaseSeed;
                    puddleMask = 0.90;

                    float eaveDens = max(0.0, _SplashDensity);
                    float freq = lerp(1.35, 2.25, spdSeed) * lerp(0.55, 1.15, rainRate) * (0.72 + min(eaveDens, 8.0) * 0.28);
                    float cycT = _Time.y * freq + phaseSeed * 19.37;
                    float cycIdx = floor(cycT);
                    float life = frac(cycT);
                    float instSeed = frac(sin(cycIdx * 127.1 + phaseSeed * 311.7) * 43758.5453);

                    // Weather-modulated impact duty cycle (quiet in Clear, lively continuous splashes in Heavy/Storm!)
                    float eaveSpawnProb = saturate((0.25 + rainRate * 0.85) * (0.45 + eaveDens * 0.52));
                    if (rainRate < 0.02 || eaveDens <= 0.005 || instSeed > eaveSpawnProb)
                    {
                        validMask = 0.0;
                    }
                    else
                    {
                        float3 toCam = _WorldSpaceCameraPos - basePos;
                        float3 toCamXZ = float3(toCam.x, 0.0, toCam.z);
                        float xzLen = length(toCamXZ);
                        float3 fwdXZ = (xzLen > 1e-4) ? (toCamXZ / xzLen) : float3(0.0, 0.0, 1.0);
                        billRight = normalize(cross(float3(0.0, 1.0, 0.0), fwdXZ));
                        billUp = float3(0.0, 1.0, 0.0);

                        // Small per-cycle jitter along the drip line so splashes dance organically!
                        float jx = (frac(instSeed * 17.3) - 0.5) * 0.14;
                        float jz = (frac(instSeed * 29.7) - 0.5) * 0.12;
                        basePos.xz += float2(jx, jz);

                        // Calm eave ground splashes cleanly when an umbrella or avatar blocks the curtain right above!
                        float eaveBlockVis = VRCRain_SampleUmbrellaExposure(basePos) * VRCRain_SampleAvatarAirExposure(basePos);

                        if (_SnapMode > 5.5)
                        {
                            // Mode 6: Bouncing Eave Impact Spray Beads!
                            float beadLife = life / 0.72;
                            if (beadLife >= 1.0 || eaveBlockVis <= 0.02)
                            {
                                validMask = 0.0;
                            }
                            else
                            {
                                float phi = frac(instSeed * 41.9) * 6.2831853;
                                float vHoriz = lerp(0.32, 0.95, frac(instSeed * 13.7)) * _BallisticSpread;
                                float vUp = lerp(0.75, 1.45, frac(instSeed * 23.1 + sizeSeed)) * _BallisticUpSpeed;
                                float tSec = beadLife * _BallisticDuration;
                                float arcY = vUp * tSec - 4.9 * tSec * tSec;
                                if (arcY <= 0.004)
                                {
                                    validMask = 0.0;
                                }
                                else
                                {
                                    float3 camRight = UNITY_MATRIX_V[0].xyz;
                                    float3 camUp = UNITY_MATRIX_V[1].xyz;
                                    billRight = camRight;
                                    billUp = camUp;
                                    float sz = _BeadSize * lerp(0.85, 1.45, sizeSeed);
                                    float2 arcXZ = float2(cos(phi), sin(phi)) * (vHoriz * tSec);
                                    float3 beadCenter = basePos + float3(arcXZ.x, arcY + 0.01, arcXZ.y);
                                    wp = beadCenter + camRight * (v.vertex.x * sz) + camUp * ((v.vertex.y - 0.5) * sz);
                                    validMask = smoothstep(0.0, 0.08, beadLife) * (1.0 - smoothstep(0.70, 1.0, beadLife)) * eaveBlockVis;
                                    frameParam = -1.0;
                                }
                            }
                        }
                        else
                        {
                                // Mode 5: Full-360 3D FLIP Eave Drip-Line Splash Crowns (Side + Delicate Overhead Micro-Spray!)
                            float durEave = (v.vertex.z > 0.5) ? 0.50 : 0.68;
                            float splashAge = life / durEave;
                            if (splashAge >= 1.0 || eaveBlockVis <= 0.02)
                            {
                                validMask = 0.0;
                            }
                            else
                            {
                                float crownSz = lerp(0.095, 0.165, sizeSeed) * _CrownScale;
                                float pitchAbsE = saturate(abs(toCam.y) / max(length(toCam), 1e-4));
                                bool isTopEave = (v.vertex.z > 0.5);
                                bool doMirrorE = (mirrorBit > 0.5 || instSeed > 0.5);
                                if (doMirrorE) { outUV.x = 1.0 - outUV.x; }

                                if (isTopEave)
                                {
                                    float topFadeE = smoothstep(0.32, 0.68, pitchAbsE);
                                    float topSzE = crownSz * 0.70;
                                    float yawE = phaseSeed * 6.2831853 + cycIdx * 1.9;
                                    float cyE = cos(yawE), syE = sin(yawE);
                                    billRight = float3(cyE, 0.0, syE);
                                    billUp = float3(-syE, 0.0, cyE);
                                    wp = basePos + billRight * (v.vertex.x * topSzE) + billUp * ((v.vertex.y - 0.5) * topSzE) + float3(0.0, 0.010, 0.0);
                                    flipSign = doMirrorE ? -2.0 : 2.0;
                                    validMask = smoothstep(0.0, 0.05, splashAge) * (1.0 - smoothstep(0.56, 1.0, splashAge)) * topFadeE * eaveBlockVis;
                                }
                                else
                                {
                                    float sideFadeE = 1.0 - smoothstep(0.46, 0.74, pitchAbsE);
                                    billUp = normalize(lerp(float3(0.0, 1.0, 0.0), UNITY_MATRIX_V[1].xyz, smoothstep(0.18, 0.62, pitchAbsE) * _TopDownTilt));
                                    wp = basePos + billRight * (v.vertex.x * crownSz) + billUp * ((v.vertex.y - 0.22) * crownSz * 0.92);
                                    flipSign = doMirrorE ? -1.0 : 1.0;
                                    validMask = smoothstep(0.0, 0.04, splashAge) * (1.0 - smoothstep(0.60, 1.0, splashAge)) * sideFadeE * eaveBlockVis;
                                }
                                frameParam = clamp(splashAge * 31.999, 0.0, 31.999);
                            }
                        }
                    }
                }
                else if (_SnapMode > 2.5)
                {
                    // =========================================================================
                    // MODES 3 & 4: UNIVERSAL EXPOSED SURFACE + RIPPLE-SYNCED 3D FLIP SPLASHES!
                    //   * Inside standing puddles: 100% lockstep ripple-synced crowns + jets + beads!
                    //   * On ALL other sky-exposed surfaces (rooftops, ramps, moving canopies,
                    //     pedestals, damp stone tiles): crisp fine hard-surface impact splashes & beads!
                    //   * Indoors under roofs: 0% leakage via Overhead Height-Depth snap!
                    // =========================================================================
                    float2 gridOff = v.centerOrGrid.xy;
                    float layerTag = v.centerOrGrid.z;
                    float tBase = _Time.y * _RippleSpeed;

                    if (layerTag < -1.0)
                    {
                        // Bounds-anchor degenerate vertices (keeps giant AABB without ever rendering!)
                        validMask = 0.0;
                    }
                    else
                    {
                    float2 dropWorldXZ = float2(0.0, 0.0);
                    float life = 0.0;
                    float ampSeed = 0.5;
                    float active = 0.0;
                    float randSeed = 0.5;
                    float densMul = VRCRain_GetRainDensityMul(1.0);
                    float splashDens = max(0.0, _SplashDensity);
                    float effRainSplash = saturate(rainRate * (0.42 + splashDens * 0.58));
                    float qTier = VRCRain_GetQualityTier();
                    float isTopLayer = (layerTag > 9.5) ? 1.0 : 0.0;
                    float baseTag = (isTopLayer > 0.5) ? (layerTag - 10.0) : layerTag;

                    // Mode 3 crowns: baseTag 0=L1, 1=L2, 2=L3(Storm); Mode 4 beads: tag 2,3=L1 beads, tag 4=L2 beads!
                    bool useLayer3 = (_SnapMode < 3.5 && baseTag > 1.5);
                    bool useLayer2 = (_SnapMode < 3.5) ? (baseTag > 0.5 && baseTag < 1.5) : (layerTag > 3.5);

                    if (useLayer3)
                    {
                        // Layer 3: High-Density Torrential Storm Micro-Splashes (scales smoothly even for extreme custom values!)
                        float l3TierGate = (qTier < 0.5) ? 1.0 : ((qTier < 1.5) ? 0.78 : 0.0);
                        float l3Rate = l3TierGate * saturate((rainRate * densMul * splashDens - 0.30) * 1.12);
                        if (l3Rate > 0.02)
                        {
                            float l3Boost = clamp((splashDens - 0.5) * 0.5, 0.0, 2.2);
                            float scale3 = _RippleTiling * VRCRAIN_L3_SCALE * (0.92 + l3Boost * 0.34);
                            float2 camRot3 = VRCRain_Rot71(_WorldSpaceCameraPos.xz) * scale3 + VRCRAIN_L3_OFFSET;
                            float2 id = floor(camRot3) + gridOff;
                            float2 dropInCell;
                            VRCRain_EvalRippleCellState(
                                id, tBase * VRCRAIN_L3_SPEED_MUL * (0.90 + l3Boost * 0.38), l3Rate, VRCRAIN_L3_SEED,
                                dropInCell, life, ampSeed, active, randSeed);
                            dropWorldXZ = VRCRain_InvRot71(((id + dropInCell) - VRCRAIN_L3_OFFSET) / scale3);
                        }
                    }
                    else if (useLayer2)
                    {
                        // Layer 2 (Ultra & Balanced tiers; skipped in VR Lite!)
                        if (qTier < 1.5)
                        {
                            float scale2 = _RippleTiling * VRCRAIN_L2_SCALE;
                            float2 camRotUV = VRCRain_Rot37(_WorldSpaceCameraPos.xz) * scale2 + VRCRAIN_L2_OFFSET;
                            float2 id = floor(camRotUV) + gridOff;
                            float2 dropInCell;
                            VRCRain_EvalRippleCellState(
                                id, tBase * VRCRAIN_L2_SPEED_MUL, saturate(effRainSplash * 0.94), VRCRAIN_L2_SEED,
                                dropInCell, life, ampSeed, active, randSeed);
                            dropWorldXZ = VRCRain_InvRot37(((id + dropInCell) - VRCRAIN_L2_OFFSET) / scale2);
                        }
                    }
                    else
                    {
                        // Layer 1 (primary ripples — used by both Mode 3 Crowns & Mode 4 Synchronized Beads!)
                        float2 camUV = _WorldSpaceCameraPos.xz * _RippleTiling;
                        float2 id = floor(camUV) + gridOff;
                        float2 dropInCell;
                        VRCRain_EvalRippleCellState(
                            id, tBase, effRainSplash, VRCRAIN_L1_SEED,
                            dropInCell, life, ampSeed, active, randSeed);
                        dropWorldXZ = (id + dropInCell) / _RippleTiling;
                    }

                    rndVal = randSeed;

                    // Evaluate EXACT same puddle basin mask as LitWetSurface!
                    float4 pMask = tex2Dlod(_PuddleMaskTex, float4(dropWorldXZ * _PuddleScale, 0.0, 0.0));
                    float basin = pMask.r * 0.84 + pMask.a * 0.16;
                    float threshold = 1.0 - saturate(puddleLevel * _PuddleCoverage);
                    puddleMask = saturate((basin - threshold) * _PuddleSharpness) * step(0.005, puddleLevel);

                    // Sample exposed surface Y from Overhead Height-Depth Map (hits rooftops, ramps, props & outdoor ground; 0 indoors!)
                    float surfaceY = 0.0;
                    float hit = VRCRain_SampleOverheadSurfaceY(dropWorldXZ, surfaceY);

                    // Distinguishes deep puddle crowns vs snappy hard-surface rooftop/stone splashes!
                    bool isPuddleHit = (puddleMask >= 0.16);
                    float effHardKeep = saturate(_HardSurfaceKeepRatio * (0.48 + splashDens * 0.55));
                    float hardKeep = step(1.0 - effHardKeep, frac(randSeed * 53.71));
                    float effDurBase = clamp(_SplashDurationFrac * (0.64 + splashDens * 0.30), 0.12, 0.96);

                    if (active < 0.5 || hit < 0.5 || rainRate < 0.01 || splashDens <= 0.005 || (!isPuddleHit && hardKeep < 0.5))
                    {
                        validMask = 0.0;
                    }
                    else
                    {
                        // Verify camera-facing horizontal basis for clean vertical billboard
                        float3 basePos = float3(dropWorldXZ.x, surfaceY, dropWorldXZ.y);
                        float4 baseClip = UnityWorldToClipPos(basePos);
                        baseProjPos = ComputeScreenPos(baseClip);
                        baseProjPos.z = -mul(UNITY_MATRIX_V, float4(basePos, 1.0)).z;

                        float3 toCam = _WorldSpaceCameraPos - basePos;
                        float3 toCamXZ = float3(toCam.x, 0.0, toCam.z);
                        float xzLen = length(toCamXZ);
                        float3 fwdXZ = (xzLen > 1e-4) ? (toCamXZ / xzLen) : float3(0.0, 0.0, 1.0);
                        billRight = normalize(cross(float3(0.0, 1.0, 0.0), fwdXZ));
                        billUp = float3(0.0, 1.0, 0.0);

                        float surfScale = isPuddleHit ? 1.0 : _HardSurfaceScale;
                        float umbVis    = VRCRain_SampleUmbrellaExposure(basePos) * VRCRain_SampleAvatarAirExposure(basePos);
                        float surfVis   = (isPuddleHit ? saturate(puddleMask * 1.4) : 0.82) * umbVis;
                        // Keep optical glass clarity crisp on elevated rooftops & wet concrete tiles!
                        puddleMask = isPuddleHit ? puddleMask : 0.72;

                        if (_SnapMode > 3.5)
                        {
                            // Mode 4: SYNCHRONIZED LEAPING BALLISTIC WATER BEADS (puddles + exposed rooftops & damp ground!)
                            float beadIdx = (layerTag > 3.5) ? 2.0 : ((layerTag > 2.5) ? 1.0 : 0.0);
                            float beadLife = (life - 0.02) / max(0.10, effDurBase * (isPuddleHit ? 1.15 : 0.92));
                            if (beadLife <= 0.0 || beadLife >= 1.0)
                            {
                                validMask = 0.0;
                            }
                            else
                            {
                                float seedB = frac(randSeed * (beadIdx > 0.5 ? 23.71 : 11.17) + beadIdx * 0.43);
                                float phi = seedB * 6.2831853 + beadIdx * 2.4;
                                float vHoriz = lerp(0.28, 0.95, frac(seedB * 7.31)) * _BallisticSpread * (isPuddleHit ? 1.0 : 1.15);
                                float vUp = lerp(0.65, 1.25, frac(seedB * 13.19 + ampSeed)) * _BallisticUpSpeed * (isPuddleHit ? 1.0 : 0.85);
                                float tSec = beadLife * _BallisticDuration;
                                float arcY = vUp * tSec - 4.9 * tSec * tSec;

                                if (arcY <= 0.003)
                                {
                                    validMask = 0.0;
                                }
                                else
                                {
                                    float3 camRight = UNITY_MATRIX_V[0].xyz;
                                    float3 camUp = UNITY_MATRIX_V[1].xyz;
                                    billRight = camRight;
                                    billUp = camUp;
                                    float sz = _BeadSize * lerp(0.75, 1.35, ampSeed) * (isPuddleHit ? 1.0 : 0.92);
                                    float2 arcXZ = float2(cos(phi), sin(phi)) * (vHoriz * tSec);
                                    float3 beadCenter = basePos + float3(arcXZ.x, arcY + 0.01, arcXZ.y);
                                    wp = beadCenter + camRight * (v.vertex.x * sz) + camUp * ((v.vertex.y - 0.5) * sz);
                                    validMask = smoothstep(0.0, 0.08, beadLife) * (1.0 - smoothstep(0.72, 1.0, beadLife)) * surfVis;
                                    frameParam = -1.0; // Direct single-bead texture
                                }
                            }
                        }
                        else
                        {
                            // Mode 3: Full-360 3D HOUDINI SPLASH (Side FLIP Crown + Delicate Overhead Ballistic Micro-Spray!)
                            // Scales 1:1 with rain density across 3 lockstep layers; zero solid silver O-rings!
                            float durFrac = effDurBase * ((isTopLayer > 0.5) ? (isPuddleHit ? 0.78 : 0.64) : (isPuddleHit ? 1.0 : 0.80));
                            float splashAge = life / max(0.10, durFrac);
                            if (splashAge >= 1.0)
                            {
                                validMask = 0.0;
                            }
                            else
                            {
                                float layerScale = useLayer3 ? 0.72 : (useLayer2 ? 0.86 : 1.0);
                                float crownW = lerp(0.085, 0.145, ampSeed) * _CrownScale * layerScale * surfScale * lerp(0.84, 1.08, puddleMask);
                                float crownH = crownW * (isPuddleHit ? 0.94 : 0.82);
                                float pitchAbs = saturate(abs(toCam.y) / max(length(toCam), 1e-4));
                                bool doMirror = (randSeed > 0.5);
                                if (doMirror) { outUV.x = 1.0 - outUV.x; }

                                if (isTopLayer > 0.5)
                                {
                                    // Overhead Ballistic Micro-Droplet Starburst & Delicate Micro-Mist (ZERO donuts!)
                                    float topPitchFade = smoothstep(0.28, 0.64, pitchAbs);
                                    float topW = crownW * (isPuddleHit ? 0.90 : 0.78);
                                    float yaw = randSeed * 6.2831853 + frac(ampSeed * 7.13) * 3.14159;
                                    float cy = cos(yaw), sy = sin(yaw);
                                    billRight = float3(cy, 0.0, sy);
                                    billUp    = float3(-sy, 0.0, cy);
                                    wp = basePos + billRight * (v.vertex.x * topW) + billUp * ((v.vertex.y - 0.5) * topW) + float3(0.0, 0.010, 0.0);
                                    flipSign = doMirror ? -2.0 : 2.0;
                                    validMask = smoothstep(0.0, 0.04, splashAge) * (1.0 - smoothstep(0.64, 1.0, splashAge)) * surfVis * topPitchFade;
                                }
                                else
                                {
                                    // Side Vertical FLIP Crown with Mid-Angle Anti-Squash Tilt + Steep Top-Down Fade-Out!
                                    float sidePitchFade = 1.0 - smoothstep(0.46, 0.74, pitchAbs);
                                    billUp = normalize(lerp(float3(0.0, 1.0, 0.0), UNITY_MATRIX_V[1].xyz, smoothstep(0.18, 0.62, pitchAbs) * _TopDownTilt));
                                    wp = basePos + billRight * (v.vertex.x * crownW) + billUp * ((v.vertex.y - 0.06) * crownH);
                                    flipSign = doMirror ? -1.0 : 1.0;
                                    validMask = smoothstep(0.0, 0.03, splashAge) * (1.0 - smoothstep(0.68, 1.0, splashAge)) * surfVis * sidePitchFade;
                                }
                                frameParam = clamp(splashAge * 31.999, 0.0, 31.999);
                            }
                        }
                    }
                    } // end layerTag >= -1.0
                }
                else
                {
                    // =========================================================================
                    // MODES 0..2: Unity ParticleSystem Splashes (WorldCollision / Damp Micro-Spray)
                    // =========================================================================
                    wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                    float3 centerWS = v.centerOrGrid;
                    float age = saturate(v.texcoord.z);
                    float rndX = v.texcoord.w;
                    float rndY = frac(sin(rndX * 91.371 + 1.73) * 43758.5453);
                    rndVal = rndX;
                    billRight = UNITY_MATRIX_V[0].xyz;
                    billUp = UNITY_MATRIX_V[1].xyz;

                    float4 pMask = tex2Dlod(_PuddleMaskTex, float4(centerWS.xz * _PuddleScale, 0.0, 0.0));
                    float basin = pMask.r * 0.84 + pMask.a * 0.16;
                    float threshold = 1.0 - saturate(puddleLevel * _PuddleCoverage);
                    puddleMask = saturate((basin - threshold) * _PuddleSharpness) * step(0.005, puddleLevel);

                    if (_SnapMode > 0.5)
                    {
                        float surfaceY = 0.0;
                        float hit = VRCRain_SampleOverheadSurfaceY(centerWS.xz, surfaceY);
                        if (hit > 0.5)
                        {
                            float surfaceKeep = (puddleMask > 0.22) ? 1.0 : step(rndY, _DryStoneKeepRatio);
                            if (surfaceKeep < 0.5)
                            {
                                validMask = 0.0;
                            }
                            else
                            {
                                float3 localOffset = wp - centerWS;
                                float sizeScale = lerp(_DryStoneScale, _PuddleSplashBoost, puddleMask);
                                if (_SnapMode > 1.5)
                                {
                                    float phi = rndX * 6.2831853;
                                    float vHoriz = lerp(0.28, 1.0, rndY) * _BallisticSpread;
                                    float vUp = lerp(0.55, 1.25, frac(rndX * 11.73 + rndY * 3.19)) * _BallisticUpSpeed;
                                    float t = age * _BallisticDuration;
                                    float arcY = vUp * t - 4.9 * t * t;
                                    if (arcY <= 0.002) { validMask = 0.0; }
                                    else
                                    {
                                        float2 arcXZ = float2(cos(phi), sin(phi)) * (vHoriz * t);
                                        wp = float3(centerWS.x + arcXZ.x, surfaceY + arcY, centerWS.z + arcXZ.y) + localOffset * sizeScale;
                                        validMask = smoothstep(0.0, 0.05, age) * (1.0 - smoothstep(0.74, 1.0, age));
                                    }
                                }
                                else
                                {
                                    wp = float3(centerWS.x, surfaceY, centerWS.z) + localOffset * sizeScale;
                                }
                            }
                        }
                        else { validMask = 0.0; }
                    }
                    else
                    {
                        // Mode 0 (WorldCollision on moving props & eave drip-line impacts)
                        puddleMask = max(puddleMask, 0.78);
                    }
                }

                float3 sampleOrigin = wp;

                // Subtle camera push & lift so ground surface never Z-fights the crown base
                float3 toCamFinal = _WorldSpaceCameraPos - wp;
                float dist = length(toCamFinal);
                float3 camDir = (dist > 1e-4) ? (toCamFinal / dist) : float3(0.0, 1.0, 0.0);
                wp += camDir * min(_CameraPushOffset, dist * 0.16) + float3(0.0, _VerticalLift, 0.0);

                o.pos = (validMask > 0.005) ? UnityWorldToClipPos(wp) : float4(0.0, 0.0, 0.0, 1.0);
                o.worldPos = sampleOrigin;
                o.uvAndFrame = float4(outUV, frameParam, flipSign);
                o.color = (_SnapMode > 2.5) ? fixed4(1, 1, 1, 1) : v.color;
                o.grabPos = ComputeGrabScreenPos(o.pos);
                o.projPos = ComputeScreenPos(o.pos);
                // CRITICAL: compute exact eye depth from displaced WORLD position `wp`, NOT local `v.vertex`!
                o.projPos.z = -mul(UNITY_MATRIX_V, float4(wp, 1.0)).z;
                o.rndValidPuddle = float3(rndVal, validMask, puddleMask);
                o.billRight = billRight;
                o.billUp = billUp;
                o.baseProjPos = baseProjPos;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                if (i.rndValidPuddle.y <= 0.005)
                {
                    discard;
                }

                bool useTopTex = (abs(i.uvAndFrame.w) > 1.5);
                float normFlipSign = (i.uvAndFrame.w < 0.0) ? -1.0 : 1.0;

                half4 samp;
                if (i.uvAndFrame.z >= 0.0)
                {
                    // Smooth alpha-weighted temporal interpolation across 32 Houdini FLIP frames!
                    float f0 = floor(i.uvAndFrame.z);
                    float f1 = min(31.0, f0 + 1.0);
                    float blend = frac(i.uvAndFrame.z);
                    half4 s0 = useTopTex
                        ? VRCRain_SampleSplash8x4Tex(_TopTex, i.uvAndFrame.xy, f0)
                        : VRCRain_SampleSplash8x4Tex(_MainTex, i.uvAndFrame.xy, f0);
                    half4 s1 = useTopTex
                        ? VRCRain_SampleSplash8x4Tex(_TopTex, i.uvAndFrame.xy, f1)
                        : VRCRain_SampleSplash8x4Tex(_MainTex, i.uvAndFrame.xy, f1);
                    float a0 = s0.a * (1.0 - blend);
                    float a1 = s1.a * blend;
                    float sumA = a0 + a1;
                    half3 rgbW = (sumA > 1e-4) ? ((s0.rgb * a0 + s1.rgb * a1) / sumA) : half3(0.5, 0.5, 0.0);
                    samp = half4(rgbW, sumA);
                }
                else
                {
                    samp = tex2D(_MainTex, i.uvAndFrame.xy);
                }

                float puddleW = i.rndValidPuddle.z;
                float distFade = 1.0 - smoothstep(_MaxDrawDistance * 0.62, _MaxDrawDistance, i.projPos.z);
                float weatherFade = saturate(VRCRain_GetIntensity(0.84) * 1.45);

                // Crisp delicate micro-spray alpha: fine & translucent, yet clearly alive on dark wet puddles!
                float opticalAlpha = useTopTex
                    ? (samp.a * lerp(0.42, 0.86, pow(saturate(samp.b), 0.95)) * lerp(0.72, 1.0, puddleW))
                    : (samp.a * lerp(0.28, 0.84, pow(saturate(samp.b), 1.08)) * lerp(0.56, 1.0, puddleW));
                float alpha = opticalAlpha * i.color.a * _TintColor.a * distFade * weatherFade * i.rndValidPuddle.y;

                if (_UseRoofOcclusion > 0.5 && _SnapMode < 0.5)
                {
                    alpha *= VRCRain_SampleRoofExposure(i.worldPos);
                }

                #if defined(SOFTPARTICLES_ON)
                    // Reject floating mid-air splashes snapped onto an invisible NoRainBlocker top face!
                    // Real solid roofs/floors write into _CameraDepthTexture (baseSceneZ ≈ baseEyeZ); invisible air-walls do NOT!
                    if (i.baseProjPos.z > 0.05 && i.baseProjPos.w > 0.001)
                    {
                        float2 baseUV = i.baseProjPos.xy / i.baseProjPos.w;
                        if (baseUV.x >= 0.01 && baseUV.x <= 0.99 && baseUV.y >= 0.01 && baseUV.y <= 0.99)
                        {
                            float baseSceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.baseProjPos)));
                            if ((baseSceneZ - i.baseProjPos.z) > 0.55)
                            {
                                discard;
                            }
                        }
                    }

                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                    float softDepth = (_SnapMode > 2.5)
                        ? saturate(_SoftParticleFade * 2.5 * (sceneZ - i.projPos.z) + 0.25)
                        : saturate(_SoftParticleFade * (sceneZ - i.projPos.z));
                    alpha *= softDepth;
                #endif

                if (alpha <= 0.004)
                {
                    discard;
                }

                // Reconstruct true 3D world-space normal from Houdini FLIP normal XY!
                float2 normalXY = (samp.rg * 2.0 - 1.0) * _NormalIntensity;
                normalXY.x *= normFlipSign;
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 billFwd = useTopTex ? float3(0.0, 1.0, 0.0) : normalize(cross(i.billRight, i.billUp));
                if (!useTopTex && dot(billFwd, V) < 0.0) billFwd = -billFwd;
                float3 worldN = normalize(i.billRight * normalXY.x + i.billUp * normalXY.y + billFwd);

                float NdotV = saturate(dot(worldN, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 4.0);
                float3 skyTint = VRCRain_GetSkyTint(float3(0.84, 0.91, 0.99));

                #if defined(_VRCRAIN_NO_GRAB)
                    half3 bgCol = skyTint * 0.50;
                #else
                    half3 bgCol = skyTint * 0.50;
                    if (VRCRain_GetQualityTier() < 0.5)
                    {
                        float2 lensOffset = normalXY * (_RefractionSpread * 0.65);
                        float2 grabUV = (i.grabPos.xy / max(1e-4, i.grabPos.w)) + lensOffset;
                        bgCol = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture, saturate(grabUV)).rgb;
                    }
                #endif

                // Per-pixel scene lighting (Directional + 4 Point Lights + Reflection Probe!)
                half3 waterLit = VRCRain_EvalWaterLighting(i.worldPos, worldN, V, fresnel);
                float glimmer = VRCRain_SampleGlimmer(_VolumeNoise3D, i.worldPos, i.rndValidPuddle.x, 0.65, 1.6);
                float boost = VRCRain_GetBacklightBoost(1.0) * _BacklightStrength;

                float fresnelSpec = pow(saturate(samp.b), useTopTex ? 1.45 : 1.60);
                half litLuma = dot(waterLit, half3(0.2126, 0.7152, 0.0722));
                half bgLuma  = dot(bgCol, half3(0.2126, 0.7152, 0.0722));
                // Keep fine splashes readable & sparkling while avoiding chalky overexposure in dark shadows
                half sceneLightGate = lerp(0.62, 1.12, saturate(litLuma * 0.85 + bgLuma * 0.65));

                half3 refractedBody = bgCol * boost * lerp(0.95, 1.18, fresnelSpec);
                half3 rimSpecular   = (skyTint * 0.75 + waterLit * 0.55) * _TintColor.rgb * (fresnelSpec * _RimHighlightStrength * sceneLightGate * (useTopTex ? 0.42 : 0.50));
                half3 sparkle       = (skyTint * 0.65 + waterLit * 0.65) * (pow(saturate(samp.b), 2.0) * glimmer * _GlimmerIntensity * sceneLightGate * (useTopTex ? 0.92 : 0.86));

                half3 col = lerp(refractedBody, waterLit * _ReflectionStrength, saturate(0.22 + fresnel * (useTopTex ? 0.52 : 0.58)))
                          + waterLit * (fresnelSpec * _ReflectionStrength * 0.30)
                          + rimSpecular + sparkle;

                half4 finalCol = half4(col, saturate(alpha * lerp(0.86, 1.0, saturate(litLuma + bgLuma * 0.5))));
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
