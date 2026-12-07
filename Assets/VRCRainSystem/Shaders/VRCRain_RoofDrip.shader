Shader "VRCRain/Particle/RoofEaveDrip"
{
    Properties
    {
        [Header(Houdini 22 FLIP Seamless Overlapping 6x6 Eave Atlases)]
        [NoScaleOffset] _TopTex ("Top Roof Pooling 6x6 FLIP Atlas (RG:Normal B:Fresnel A:Alpha)", 2D) = "white" {}
        [NoScaleOffset] _LoopTex ("Continuous Falling Chain 6x6 FLIP Atlas (RG:Normal B:Fresnel A:Alpha)", 2D) = "white" {}
        [NoScaleOffset] _VolumeNoise3D ("3D Glimmer Volume Noise", 3D) = "gray" {}

        [Header(Zero Seam Continuous Cascade Density and Roof Accumulation)]
        _TintColor ("Water Tint & Master Opacity", Color) = (0.90, 0.96, 1.0, 0.90)
        _CurtainDensity ("Curtain Stream Density (0=Off 1=Normal 2=Storm Deluge)", Range(0.0, 2.0)) = 1.15
        _StreamThickness ("Water Thread Thickness / Prominence", Range(0.4, 2.0)) = 1.08
        _WeatherDensityLink ("Auto-Scale Density With Global Weather Rain", Range(0.0, 1.0)) = 0.85
        _TileHeightMeters ("Houdini FLIP Window Height (m)", Range(0.4, 1.5)) = 0.76
        _AnimFPS ("FLIP Playback Speed (FPS)", Range(10.0, 48.0)) = 26.0
        _CascadePhaseDelay ("Vertical Gravity Cascade Phase Lag", Range(0.0, 0.6)) = 0.22
        _RootPoolBoost ("Roof Edge Water Accumulation Density Boost", Range(0.0, 1.5)) = 0.35
        _WindSwayStrength ("Bottom Wind Belly Sway (m)", Range(0.0, 0.45)) = 0.13
        _MaxDrawDistance ("Max Draw Fade Distance (m)", Range(8.0, 60.0)) = 34.0
        _SoftDepthFade ("Soft Geometry Depth InvFade", Range(0.5, 12.0)) = 4.5

        [Header(PBR Per Pixel Lit Water Optics)]
        _NormalIntensity ("3D Fluid Normal Intensity", Range(0.2, 3.5)) = 2.05
        _RefractionSpread ("IOR Background Refraction Spread", Range(0.0, 0.08)) = 0.030
        _MetallicReflect ("Water Specular Metallic Sheen", Range(0.0, 0.8)) = 0.26
        _ReflectionStrength ("Scene Lights & Reflection Probe Strength", Range(0.0, 3.0)) = 1.60
        _BacklightStrength ("Refracted Background Transmission", Range(0.0, 3.0)) = 1.12
        _SpecularStrength ("Sky Fresnel Rim Specular", Range(0.0, 3.0)) = 0.95
        _GlimmerIntensity ("3D Glimmer Sparkle", Range(0.0, 3.0)) = 0.78
        [Toggle(_VRCRAIN_NO_GRAB)] _DisableGrabRefraction ("Lite Mode: Skip Screen Grab Refraction", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+11"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
        }

        GrabPass { "_VRCRainGrabTexture" }

        Pass
        {
            Name "RoofEaveDripForwardLit"
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Off
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ VERTEXLIGHT_ON
            #pragma multi_compile_particles
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _VRCRAIN_NO_GRAB

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Includes/VRCRain_Common.cginc"

            sampler2D _TopTex;
            sampler2D _LoopTex;
            sampler3D _VolumeNoise3D;

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture);
            #if defined(SOFTPARTICLES_ON)
                UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif

            float4 _TintColor;
            float _CurtainDensity;
            float _StreamThickness;
            float _WeatherDensityLink;
            float _TileHeightMeters;
            float _AnimFPS;
            float _CascadePhaseDelay;
            float _RootPoolBoost;
            float _WindSwayStrength;
            float _MaxDrawDistance;
            float _SoftDepthFade;
            float _NormalIntensity;
            float _RefractionSpread;
            float _MetallicReflect;
            float _ReflectionStrength;
            float _BacklightStrength;
            float _SpecularStrength;
            float _GlimmerIntensity;

            // V8 Continuous Zero-Seam Eave Mesh Encoding (Mesh_VRCRain_EaveRibbon.asset):
            // uv0.x    : local horizontal tile U (0..1)
            // uv0.y    : distMeters — continuous downward world distance from roof overhang lip (0.0m -> 4.05m)
            // uv1.x    : globalY01 (1.0 at roof lip -> 0.0 at ground)
            // uv1.y    : reserved (tile scale = 1.0)
            // color    : R = per-column phase [0..1], G = (>0.5 mirrors U), B = column flow weight, A = master alpha
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 chainInfo : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uvAndChain : TEXCOORD0; // x: localU, y: distMeters, z: globalY01, w: unused
                float3 worldPos : TEXCOORD1;
                float4 grabPos : TEXCOORD2;
                float4 projPos : TEXCOORD3;
                float3 worldT : TEXCOORD4;
                float3 worldB : TEXCOORD5;
                float3 worldN : TEXCOORD6;
                UNITY_FOG_COORDS(7)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Seam-free 6x6 (36-frame) FLIP atlas lookup using continuous analytical screen-space derivatives
            inline half4 VRCRain_SampleFlip6x6(sampler2D tex, float2 localUV, float frameIdx, float2 ddxUV, float2 ddyUV)
            {
                float col = fmod(frameIdx, 6.0);
                float rowFromTop = floor(frameIdx / 6.0);
                float rowFromBottom = 5.0 - rowFromTop;
                float2 safeUV = clamp(localUV, float2(0.004, 0.004), float2(0.996, 0.996));
                float inv6 = 1.0 / 6.0;
                float2 atlasUV = float2((col + safeUV.x) * inv6, (rowFromBottom + safeUV.y) * inv6);
                return tex2Dgrad(tex, atlasUV, ddxUV * inv6, ddyUV * inv6);
            }

            // Temporally interpolated 36-frame FLIP sample with premultiplied-alpha normal blending
            inline half4 VRCRain_SampleAnimFlip6x6(sampler2D tex, float u, float v, float phase01, float2 ddxUV, float2 ddyUV)
            {
                float anim = frac(phase01) * 36.0;
                float f0 = floor(anim);
                float f1 = fmod(f0 + 1.0, 36.0);
                float bl = frac(anim);

                half4 s0 = VRCRain_SampleFlip6x6(tex, float2(u, v), f0, ddxUV, ddyUV);
                half4 s1 = VRCRain_SampleFlip6x6(tex, float2(u, v), f1, ddxUV, ddyUV);
                float a0 = s0.a * (1.0 - bl);
                float a1 = s1.a * bl;
                float sumA = a0 + a1;
                half3 rgb = (sumA > 1e-4) ? ((s0.rgb * a0 + s1.rgb * a1) / sumA) : half3(0.5, 0.5, 0.0);
                return half4(rgb, saturate(sumA));
            }

            // Per-pixel PBR water lighting: Directional Sky + 4 Real Point Lights + Reflection Probe!
            inline half3 VRCRain_EvalEaveWaterLighting(float3 worldPos, float3 N, float3 V, float fresnel)
            {
                // 1. Directional sky light specular
                float3 Ldir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-5, 0.0));
                float3 Hdir = normalize(Ldir + V);
                float specDir = pow(saturate(dot(N, Hdir)), 52.0);
                half3 lit = _LightColor0.rgb * (specDir * 1.48 + saturate(dot(N, Ldir)) * 0.14);

                // 2. Real 4-Point-Light GGX-style water glints (ONLY when VERTEXLIGHT_ON is bound!)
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
                        float sp = pow(saturate(dot(N, Hk)), 38.0);
                        lit += unity_LightColor[k].rgb * (atten[k] * (sp * 2.15 + saturate(dot(N, Lk)) * 0.12));
                    }
                #endif

                // 3. Reflection Probe cubemap glossy reflection + Synchronized Storm Lightning Flash!
                float3 R = reflect(-V, N);
                half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, 0.35);
                half3 envCol = DecodeHDR(envSample, unity_SpecCube0_HDR);
                float flashPwr = 0.0;
                float3 flashCol = VRCRain_EvalStormLightning(R, flashPwr);

                float reflW = lerp(0.18 + 0.82 * fresnel, 0.85, _MetallicReflect);
                return lit + (envCol + flashCol * 0.72) * reflW;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;

                // Anchored tightly at roof lip (globalY01 = 1 -> zero displacement), curving gracefully with wind downward!
                float hangFactor = pow(saturate(1.0 - v.chainInfo.x), 1.55);
                float3 windVel = VRCRain_GetWindVelocity(float3(1.6, 0.0, 0.8));
                float flutter = 0.78 + 0.22 * sin(_Time.y * 3.4 + wp.x * 1.7 + wp.z * 1.5 + v.color.r * 6.28318);
                wp.xz += windVel.xz * (_WindSwayStrength * hangFactor * flutter);

                float3 wN = UnityObjectToWorldNormal(v.normal);
                float3 wT = UnityObjectToWorldDir(v.tangent.xyz);
                float3 wB = cross(wN, wT) * v.tangent.w;

                // Subtle 3D curtain bow around nearby avatar head/shoulders, hands & umbrellas!
                float _vCut, _vDefl, _vRim;
                float3 _vPush;
                VRCRain_EvalAvatarCurtainInteraction(wp, wT, windVel.xz, _vCut, _vDefl, _vRim, _vPush);
                wp += _vPush * hangFactor;

                o.pos = UnityWorldToClipPos(wp);
                o.worldPos = wp;
                o.uvAndChain = float4(v.uv.x, v.uv.y, v.chainInfo.x, v.chainInfo.y);
                o.color = v.color;
                o.grabPos = ComputeGrabScreenPos(o.pos);
                o.projPos = ComputeScreenPos(o.pos);
                o.projPos.z = -mul(UNITY_MATRIX_V, float4(wp, 1.0)).z;

                o.worldT = normalize(wT);
                o.worldB = normalize(wB);
                o.worldN = normalize(wN);

                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // Seam-free 3-Region Continuous Roof-Pooled FLIP Sampling Helper (Reusable for Density 2x Deluge Layer!)
            inline half4 VRCRain_SampleContinuousEave(
                float uLocal, float distM, float tileH, float basePhase, float2 ddxUV, float2 ddyUV)
            {
                float overlapStart = tileH * 0.75; // 0.57m
                float overlapEnd   = tileH;        // 0.76m
                float s = (distM - overlapStart) / tileH;

                if (distM < overlapStart)
                {
                    float vTop = 1.0 - distM / tileH;
                    return VRCRain_SampleAnimFlip6x6(_TopTex, uLocal, vTop, basePhase, ddxUV, ddyUV);
                }
                else if (distM <= overlapEnd)
                {
                    float vTop = 1.0 - distM / tileH;
                    float vLoopA = 1.0 - s;
                    half4 sTop = VRCRain_SampleAnimFlip6x6(_TopTex, uLocal, vTop, basePhase, ddxUV, ddyUV);
                    half4 sLpA = VRCRain_SampleAnimFlip6x6(_LoopTex, uLocal, vLoopA, basePhase, ddxUV, ddyUV);

                    float tBlend = smoothstep(overlapStart, overlapEnd, distM);
                    float aT = sTop.a * (1.0 - tBlend);
                    float aL = sLpA.a * tBlend;
                    float sumA = aT + aL;
                    half3 rgb = (sumA > 1e-4) ? ((sTop.rgb * aT + sLpA.rgb * aL) / sumA) : half3(0.5, 0.5, 0.0);
                    return half4(rgb, saturate(sumA));
                }
                else if (s <= 0.50)
                {
                    float vLoopA = 1.0 - s;
                    return VRCRain_SampleAnimFlip6x6(_LoopTex, uLocal, vLoopA, basePhase, ddxUV, ddyUV);
                }
                else
                {
                    float fA = frac(s);
                    float wA = sin(3.14159265 * fA);
                    float wB = abs(cos(3.14159265 * fA));

                    float tileA = floor(s);
                    float vLoopA = 1.0 - fA;
                    float phaseA = basePhase - tileA * _CascadePhaseDelay;

                    float sB = s + 0.5;
                    float tileB = floor(sB);
                    float vLoopB = 1.0 - frac(sB);
                    float phaseB = basePhase - (tileB - 0.5) * _CascadePhaseDelay;

                    half4 sLpA = (wA > 0.002) ? VRCRain_SampleAnimFlip6x6(_LoopTex, uLocal, vLoopA, phaseA, ddxUV, ddyUV) : half4(0.5, 0.5, 0.0, 0.0);
                    half4 sLpB = (wB > 0.002) ? VRCRain_SampleAnimFlip6x6(_LoopTex, uLocal, vLoopB, phaseB, ddxUV, ddyUV) : half4(0.5, 0.5, 0.0, 0.0);

                    float aA = sLpA.a * wA;
                    float aB = sLpB.a * wB;
                    float aSum = aA + aB;
                    half3 rgb = (aSum > 1e-4) ? ((sLpA.rgb * aA + sLpB.rgb * aB) / aSum) : half3(0.5, 0.5, 0.0);
                    float outA = saturate(aA + aB - 0.22 * aA * aB);
                    return half4(rgb, outA);
                }
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float rainRate = VRCRain_GetIntensity(0.84);
                float wetness  = VRCRain_GetWetness(0.90);
                float drainActivity = saturate(rainRate * 1.15 + wetness * 0.18);

                // V10 Adjustable Curtain Density (0=Off, 1=Normal Heavy Rain, 2=Storm Deluge) + Weather Link
                float weatherDensMul = lerp(1.0, lerp(0.45, 1.42, rainRate), _WeatherDensityLink);
                float effDensity = max(0.0, _CurtainDensity * weatherDensMul);
                if (drainActivity <= 0.005 || effDensity <= 0.005)
                {
                    discard;
                }

                // Organic column thinning when effDensity < 1.0 (sparser columns drop out cleanly before hero streams!)
                float colRank = saturate((i.color.b - 0.70) / 0.28);
                float colGate = smoothstep(0.0, 0.28, effDensity - (1.0 - colRank) * 0.72);
                if (colGate <= 0.005)
                {
                    discard;
                }

                float flipSign = (i.color.g > 0.5) ? -1.0 : 1.0;
                float uLocal = (i.color.g > 0.5) ? (1.0 - i.uvAndChain.x) : i.uvAndChain.x;
                float distM = max(0.0, i.uvAndChain.y);
                float globalY01 = i.uvAndChain.z;
                float tileH = max(0.25, _TileHeightMeters);

                // Multiplayer Avatar (Head/Shoulders + Hands) & Umbrella Curtain Cutoff, Lateral Parting & Contact Rim!
                float3 windVelFrag = VRCRain_GetWindVelocity(float3(1.6, 0.0, 0.8));
                float cutVis, uDeflect, contactRim;
                float3 _unusedPush;
                VRCRain_EvalAvatarCurtainInteraction(i.worldPos, i.worldT, windVelFrag.xz, cutVis, uDeflect, contactRim, _unusedPush);
                float contactRimGain = (_UdonVRCRain_AvatarParams.w > 0.5) ? _UdonVRCRain_AvatarParams.y : 1.15;
                float contactSplash = contactRim * contactRimGain;
                if (cutVis <= 0.004 && contactSplash <= 0.01)
                {
                    discard;
                }

                // Continuous, wrap-free screen-space UV derivatives (computed BEFORE parting wrap -> zero 1-px mip seams!)
                float2 ddxUV = float2(ddx(uLocal), -ddx(distM) / tileH);
                float2 ddyUV = float2(ddy(uLocal), -ddy(distM) / tileH);
                uLocal = frac(uLocal + uDeflect * flipSign);

                float effFps = _AnimFPS * lerp(0.68, 1.24, rainRate);
                float basePhase = _Time.y * (effFps / 36.0) + i.color.r;

                // Primary continuous zero-seam FLIP curtain pass
                half4 fluid = VRCRain_SampleContinuousEave(uLocal, distM, tileH, basePhase, ddxUV, ddyUV);

                // Storm Deluge Density Boost (effDensity > 1.0): Ultra tier only (skips 2nd pass in Balanced / VR Lite!)
                float qTier = VRCRain_GetQualityTier();
                float extraDensity = (qTier < 0.5) ? saturate(effDensity - 1.0) : 0.0;
                if (extraDensity > 0.01)
                {
                    float uShift = frac(uLocal + 0.5);
                    half4 fluid2 = VRCRain_SampleContinuousEave(uShift, distM, tileH, basePhase + 0.37, ddxUV, ddyUV);
                    float a1 = fluid.a;
                    float a2 = fluid2.a * extraDensity * 0.92;
                    float aSum = a1 + a2;
                    half3 rgbMerge = (aSum > 1e-4) ? ((fluid.rgb * a1 + fluid2.rgb * a2) / aSum) : half3(0.5, 0.5, 0.0);
                    fluid = half4(rgbMerge, saturate(a1 + a2 - 0.35 * a1 * a2));
                }

                // =====================================================================
                // ROOF-EDGE POOLED WATER MENISCUS OPTICS (Top 0..0.14m right under lip!)
                // =====================================================================
                float rootBand = 1.0 - smoothstep(0.0, 0.14, distM);
                float thickPow = 1.0 / max(0.35, _StreamThickness);
                float poolAlpha = saturate(pow(saturate(fluid.a), thickPow) * lerp(0.74, 1.18, saturate((_StreamThickness - 0.4) / 1.6)));
                if (poolAlpha <= 0.005)
                {
                    discard;
                }

                float2 normalXY = (fluid.rg * 2.0 - 1.0) * _NormalIntensity;
                normalXY.x *= flipSign;
                float specCore = fluid.b;
                float normalTilt = saturate(length(fluid.rg * 2.0 - 1.0) * 1.65);

                // Smooth bottom fade into ground drip splashes & far distance fade (ZERO topFade!)
                float botFade  = smoothstep(0.0, 0.11, globalY01);
                float distFade = 1.0 - smoothstep(_MaxDrawDistance * 0.62, _MaxDrawDistance, i.projPos.z);

                float flowWeight = max(0.45, i.color.b) * colGate;
                float rootClearMod = lerp(1.0, lerp(0.58, 1.08, saturate(normalTilt * 0.65 + specCore * 0.75 + _RootPoolBoost * 0.25)), rootBand);
                float opticalAlpha = poolAlpha * lerp(0.32, 0.94, pow(saturate(specCore * 0.85 + normalTilt * 0.25), 1.10)) * rootClearMod;
                float baseAlpha = opticalAlpha * drainActivity * flowWeight * botFade * distFade * _TintColor.a * i.color.a;
                float contactMistAlpha = saturate(contactSplash * (0.28 + 0.48 * poolAlpha)) * drainActivity * distFade * _TintColor.a;
                float alpha = saturate(baseAlpha * cutVis + contactMistAlpha * (1.0 - baseAlpha * cutVis));

                #if defined(SOFTPARTICLES_ON)
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                    // Never fade out right where the clinging water meets the roof slab at top 12cm!
                    float depthSoft = saturate(_SoftDepthFade * (sceneZ - i.projPos.z));
                    alpha *= lerp(depthSoft, max(depthSoft, 0.85), rootBand);
                #endif

                if (alpha <= 0.004)
                {
                    discard;
                }

                // Reconstruct true double-sided world-space 3D liquid normal!
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 faceN = (dot(i.worldN, V) >= 0.0) ? i.worldN : -i.worldN;
                float nz = sqrt(saturate(1.0 - dot(normalXY, normalXY) * 0.25));
                float3 N = normalize(i.worldT * normalXY.x + i.worldB * normalXY.y + faceN * nz);

                float ndv = saturate(dot(N, V));
                float fresnel = 0.05 + 0.95 * pow(1.0 - ndv, 3.0);

                float3 skyTint = VRCRain_GetSkyTint(float3(0.84, 0.91, 0.99));
                float backlightBoost = VRCRain_GetBacklightBoost(1.0) * _BacklightStrength;

                #if defined(_VRCRAIN_NO_GRAB)
                    half3 refractedBg = skyTint * 0.52;
                    half bgLuma = dot(refractedBg, half3(0.2126, 0.7152, 0.0722));
                #else
                    half3 refractedBg = skyTint * 0.52;
                    half bgLuma = dot(refractedBg, half3(0.2126, 0.7152, 0.0722));
                    if (qTier < 0.5)
                    {
                        float2 grabUV = i.grabPos.xy / max(1e-4, i.grabPos.w);
                        float2 lensOff = normalXY * (_RefractionSpread * 0.55) / max(0.70, i.projPos.z * 0.34);
                        refractedBg = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture, saturate(grabUV + lensOff)).rgb;
                        bgLuma = dot(refractedBg, half3(0.2126, 0.7152, 0.0722));
                    }
                #endif

                // True PBR Per-Pixel Water Lighting (Directional + 4 Point Lights + Reflection Probe!)
                half3 pbrWaterLit = VRCRain_EvalEaveWaterLighting(i.worldPos, N, V, fresnel) * _ReflectionStrength;

                float glimmer = VRCRain_SampleGlimmer(_VolumeNoise3D, i.worldPos, i.color.r, 0.48, 1.55);
                half3 rimSpec = skyTint * (specCore * (0.28 + 0.72 * fresnel) * _SpecularStrength);
                half3 sparkle = skyTint * (specCore * glimmer * _GlimmerIntensity) * (0.35 + bgLuma);

                // Physical optical glass water body: subtle dark Fresnel edge + crisp refracted scene + real PBR specular + contact impact mist glint!
                half3 waterBody = refractedBg * lerp(0.82, 1.06, specCore) * backlightBoost * _TintColor.rgb;
                half3 contactGlint = (skyTint * 0.52 + pbrWaterLit * 0.45) * (contactSplash * (0.38 + 0.65 * glimmer) * (0.45 + 0.55 * poolAlpha));
                half3 col = lerp(waterBody, pbrWaterLit, saturate(0.20 + 0.62 * fresnel)) + rimSpec * 0.48 + sparkle * 0.36 + contactGlint;

                half4 finalCol = half4(col, saturate(alpha));
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
