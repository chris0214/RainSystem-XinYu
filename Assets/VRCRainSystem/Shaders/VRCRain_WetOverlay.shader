Shader "VRCRain/Overlay/WetRainOverlay"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
        [KeywordEnum(High, Lite)] _VRCRAIN_QUALITY ("Rain Shader Quality Tier", Float) = 0
        [Toggle] _UseLocalUV ("Moving Object Mode (Lock Rain to Mesh UV)", Float) = 0
        [Toggle] _UseRoofOcclusion ("Auto Dry Under Roofs & Air-Walls", Float) = 1.0

        [NoScaleOffset] _PuddleMaskTex ("Puddle Basin & Distortion Mask", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _PuddleWindNormal ("Puddle Micro Surface Normal", 2D) = "bump" {}
        [NoScaleOffset] _FlowRainArray ("Houdini 5-Layer Flow Texture2DArray", 2DArray) = "" {}
        [NoScaleOffset] _FlowMotionArray ("Houdini 5-Layer Optical Flow Motion Array (1K)", 2DArray) = "" {}
        _FlowMotionScale ("Optical Flow Warp Strength", Range(0.0, 1.5)) = 1.0

        _OverlayMasterOpacity ("Overlay Master Strength", Range(0.0, 1.5)) = 1.0
        _OverlayDarkenStrength ("Wet Darkening Overlay Strength", Range(0.0, 1.0)) = 0.52
        _OverlayReflectStrength ("Water Specular & Env Reflection", Range(0.0, 2.5)) = 1.15
        _OverlaySpecularBoost ("Direct & Point Light Specular", Range(0.0, 3.0)) = 1.25

        _PuddleScale ("World Puddle Noise Scale", Range(0.01, 0.5)) = 0.095
        _PuddleCoverage ("Puddle Max Coverage", Range(0.0, 1.5)) = 0.68
        _PuddleSharpness ("Puddle Shoreline Sharpness", Range(1.0, 16.0)) = 8.5
        _SlopeCutoff ("Slope Puddle Cutoff (Normal Y)", Range(0.5, 0.98)) = 0.85
        _SlopeFalloff ("Slope Puddle Falloff", Range(0.02, 0.3)) = 0.08
        _WetSmoothness ("Damp Surface Smoothness", Range(0.2, 0.98)) = 0.65
        _PuddleSmoothness ("Standing Puddle Smoothness", Range(0.5, 0.99)) = 0.97
        _PuddleTint ("Standing Puddle Water Tint", Color) = (0.04, 0.06, 0.09, 1.0)
        _PuddleTintStrength ("Puddle Water Opacity", Range(0.0, 1.0)) = 0.38

        _RippleTiling ("Rain Ripple World Cell Density", Range(0.2, 4.0)) = 1.45
        _RippleSpeed ("Rain Ripple Expansion Speed (Hz)", Range(0.1, 3.0)) = 0.85
        _RippleStrength ("Rain Ripple Normal Intensity", Range(0.0, 1.5)) = 0.28
        _RippleCrestHighlight ("Ripple Impact Glint Strength", Range(0.0, 1.5)) = 0.18
        _FootRippleStrength ("Footstep Puddle Wake Strength", Range(0.0, 2.0)) = 1.0
        _WindRippleTiling ("Wind Wave World Tiling", Range(0.1, 3.0)) = 0.85
        _WindRippleSpeed ("Wind Wave Scroll Speed", Range(0.05, 2.0)) = 0.35
        _WindRippleStrength ("Micro Surface Tension", Range(0.0, 0.08)) = 0.0

        [Toggle] _EnableWallDrips ("Enable Wall & Slope Drips", Float) = 1.0
        _DripDensity ("Wall & Slope Flow Density", Range(0.0, 2.0)) = 1.0
        _FlowLayerBias ("Flow Tier Manual Offset (-4 to +4)", Range(-4.0, 4.0)) = 0.0
        _DripScale ("Wall Drip Droplet Size Scale", Range(0.2, 4.0)) = 1.25
        _DripAspect ("Vertical Streak Stretch", Range(0.3, 3.0)) = 1.0
        _DripSpeed ("Wall Drip Slide Speed", Range(0.05, 2.0)) = 0.42
        _DripStrength ("Wall Drip Normal Intensity", Range(0.0, 2.0)) = 0.55
        _DripTrailDarken ("Wet Trail Darkening", Range(0.0, 1.0)) = 0.40
        _DripTrailGloss ("Wet Trail Specular Smoothness", Range(0.4, 0.99)) = 0.95
        _DripSlopeStart ("Minimum Slope Threshold (1 - Normal.y)", Range(0.0, 0.5)) = 0.08

        _FallbackRain ("Preview Rain Intensity", Range(0.0, 1.0)) = 0.78
        _FallbackWetness ("Preview Surface Wetness", Range(0.0, 1.0)) = 0.88
        _FallbackPuddle ("Preview Puddle Depth", Range(0.0, 1.0)) = 0.78
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "ForceNoShadowCasting" = "True"
        }

        Pass
        {
            Name "WetRainOverlayForward"
            Tags { "LightMode" = "ForwardBase" }
            // Single-pass Premultiplied Alpha: darkens underlying lilToon/custom shader by (1 - src.a)
            // while adding crisp water cubemap reflections, GGX specular, ripples & sliding wall streams!
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ VERTEXLIGHT_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local _VRCRAIN_QUALITY_HIGH _VRCRAIN_QUALITY_LITE

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Includes/VRCRain_SurfaceWetness.cginc"

            sampler2D _PuddleMaskTex;
            sampler2D _PuddleWindNormal;

            float _UseLocalUV;
            float _UseRoofOcclusion;
            float _OverlayMasterOpacity;
            float _OverlayDarkenStrength;
            float _OverlayReflectStrength;
            float _OverlaySpecularBoost;

            float _PuddleScale;
            float _PuddleCoverage;
            float _PuddleSharpness;
            float _SlopeCutoff;
            float _SlopeFalloff;
            float _WetSmoothness;
            float _PuddleSmoothness;
            fixed4 _PuddleTint;
            float _PuddleTintStrength;

            float _RippleTiling;
            float _RippleSpeed;
            float _RippleStrength;
            float _RippleCrestHighlight;
            float _FootRippleStrength;
            float _WindRippleTiling;
            float _WindRippleSpeed;
            float _WindRippleStrength;

            float _EnableWallDrips;
            float _DripDensity;
            float _FlowLayerBias;
            float _DripScale;
            float _DripAspect;
            float _DripSpeed;
            float _DripStrength;
            float _DripTrailDarken;
            float _DripTrailGloss;
            float _DripSlopeStart;

            float _FallbackRain;
            float _FallbackWetness;
            float _FallbackPuddle;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldN : TEXCOORD2;
                float3 worldT : TEXCOORD3;
                float3 worldB : TEXCOORD4;
                UNITY_FOG_COORDS(5)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wN = UnityObjectToWorldNormal(v.normal);
                // Guard meshes without vertex tangents (common in SketchUp/Blender/VRChat props -> prevents NaN!)
                float3 rawT = UnityObjectToWorldDir(v.tangent.xyz);
                float tLen2 = dot(rawT, rawT);
                float3 wT = (tLen2 > 1e-6) ? (rawT * rsqrt(tLen2)) : normalize(cross((abs(wN.y) < 0.99) ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0), wN));
                float tSign = (v.tangent.w < 0.0) ? -1.0 : 1.0;
                float3 wB = cross(wN, wT) * (tSign * unity_WorldTransformParams.w);

                o.pos = UnityWorldToClipPos(wp);
                o.uv = v.uv;
                o.worldPos = wp;
                o.worldN = wN;
                o.worldT = wT;
                o.worldB = wB;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            inline float3 VRCRain_BoxProjectDir(float3 reflDir, float3 worldPos)
            {
                #if UNITY_SPECCUBE_BOX_PROJECTION
                if (unity_SpecCube0_ProbePosition.w > 0.0)
                {
                    float3 nrdir = normalize(reflDir);
                    float3 safeDir = nrdir + ((nrdir >= 0.0) ? 1e-5 : -1e-5);
                    float3 rbmax = (unity_SpecCube0_BoxMax.xyz - worldPos) / safeDir;
                    float3 rbmin = (unity_SpecCube0_BoxMin.xyz - worldPos) / safeDir;
                    float3 rbminmax = (nrdir > 0.0) ? rbmax : rbmin;
                    float fa = min(min(rbminmax.x, rbminmax.y), rbminmax.z);
                    return (worldPos + nrdir * fa) - unity_SpecCube0_ProbePosition.xyz;
                }
                #endif
                return reflDir;
            }

            inline half3 VRCRain_EvalOverlayLighting(float3 worldPos, float3 N, float3 V, float smoothness, float fresnel)
            {
                float rough = clamp(1.0 - smoothness, 0.02, 0.92);
                float specPow = lerp(24.0, 260.0, smoothness * smoothness);

                // 1. Reflection Probe cubemap + synchronized Storm Lightning reflection
                float3 R = reflect(-V, N);
                float3 boxR = VRCRain_BoxProjectDir(R, worldPos);
                float mip = rough * (1.7 - 0.7 * rough) * 6.0;
                half4 envSamp = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, boxR, mip);
                half3 envCol = DecodeHDR(envSamp, unity_SpecCube0_HDR);

                float flashPwr = 0.0;
                float3 flashCol = VRCRain_EvalStormLightning(R, flashPwr);
                half3 col = (envCol + flashCol * 0.65) * (fresnel * _OverlayReflectStrength);

                // 2. Directional light specular (guarded against zero-length light pos in unlit/no-sun scenes!)
                float dirLen = length(_WorldSpaceLightPos0.xyz);
                if (dirLen > 1e-4)
                {
                    float3 Ldir = _WorldSpaceLightPos0.xyz / dirLen;
                    float NdotL = saturate(dot(N, Ldir));
                    float3 hSum = Ldir + V;
                    float hLen = length(hSum);
                    float3 Hdir = (hLen > 1e-4) ? (hSum / hLen) : N;
                    float specDir = pow(saturate(dot(N, Hdir)), specPow) * NdotL;
                    col += _LightColor0.rgb * (specDir * (0.28 + 1.15 * smoothness) * _OverlaySpecularBoost);
                }

                // 3. 4 real VRChat vertex point lights (ONLY when VERTEXLIGHT_ON is bound!)
                #if defined(VERTEXLIGHT_ON)
                    float4 toLightX = unity_4LightPosX0 - worldPos.x;
                    float4 toLightY = unity_4LightPosY0 - worldPos.y;
                    float4 toLightZ = unity_4LightPosZ0 - worldPos.z;
                    float4 distSq = max(1e-4, toLightX * toLightX + toLightY * toLightY + toLightZ * toLightZ);
                    float4 atten = 1.0 / (1.0 + distSq * unity_4LightAtten0);

                    [unroll]
                    for (int k = 0; k < 4; k++)
                    {
                        float3 toL = float3(toLightX[k], toLightY[k], toLightZ[k]);
                        float lLen = length(toL);
                        float3 Lk = (lLen > 1e-4) ? (toL / lLen) : float3(0.0, 1.0, 0.0);
                        float nl = saturate(dot(N, Lk));
                        float3 hkSum = Lk + V;
                        float hkLen = length(hkSum);
                        float3 Hk = (hkLen > 1e-4) ? (hkSum / hkLen) : N;
                        float sp = pow(saturate(dot(N, Hk)), specPow * 0.75) * nl;
                        col += unity_LightColor[k].rgb * (atten[k] * sp * (0.45 + 1.35 * smoothness) * _OverlaySpecularBoost);
                    }
                #endif

                return col;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 N = normalize(i.worldN);
                float tLen2 = dot(i.worldT, i.worldT);
                float bLen2 = dot(i.worldB, i.worldB);
                float3 T = (tLen2 > 1e-6) ? (i.worldT * rsqrt(tLen2)) : float3(1.0, 0.0, 0.0);
                float3 B = (bLen2 > 1e-6) ? (i.worldB * rsqrt(bLen2)) : float3(0.0, 0.0, 1.0);
                float3 toCam = _WorldSpaceCameraPos.xyz - i.worldPos;
                float camLen = length(toCam);
                float3 V = (camLen > 1e-5) ? (toCam / camLen) : float3(0.0, 1.0, 0.0);

                float buildingExp = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleBuildingRoofNormal(i.worldPos, N) : 1.0;
                float umbExp = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleUmbrellaExposure(i.worldPos) : 1.0;

                float rainRate       = VRCRain_GetIntensity(_FallbackRain) * buildingExp;
                float rippleRainRate = rainRate * umbExp;
                float wetness        = VRCRain_GetWetness(_FallbackWetness) * buildingExp;
                float puddleLevel    = VRCRain_GetPuddleLevel(_FallbackPuddle) * buildingExp;

                if (wetness <= 0.002 && puddleLevel <= 0.002)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                bool isLocalMode = (_UseLocalUV > 0.5);
                float2 basePlanar = isLocalMode ? (i.uv * 5.0) : i.worldPos.xz;
                float2 dPlanarX = ddx(basePlanar);
                float2 dPlanarY = ddy(basePlanar);
                float3 dWPx = ddx(i.worldPos);
                float3 dWPy = ddy(i.worldPos);
                float2 dLocalX = ddx(i.uv);
                float2 dLocalY = ddy(i.uv);

                // 1. Puddle mask
                float4 pMask = tex2Dgrad(_PuddleMaskTex, basePlanar * _PuddleScale, dPlanarX * _PuddleScale, dPlanarY * _PuddleScale);
                float upMask = saturate((N.y - _SlopeCutoff) / max(0.02, _SlopeFalloff));
                float flatPoolMask = smoothstep(0.91, 0.975, N.y);
                float basin = (pMask.r * 0.84 + pMask.a * 0.16) * upMask * flatPoolMask;
                float threshold = 1.0 - saturate(puddleLevel * _PuddleCoverage);
                float puddleMask = saturate((basin - threshold) * _PuddleSharpness) * step(0.005, puddleLevel);

                float dampMask = saturate(wetness * (0.72 + 0.28 * pMask.a));

                // 2. Raindrop ripples + footsteps + micro wind
                float3 worldWaterDelta = float3(0.0, 0.0, 0.0);
                float2 localWaterDelta = float2(0.0, 0.0);
                float3 rippleSparkle = float3(0.0, 0.0, 0.0);

                if (rippleRainRate > 0.005 && puddleMask > 0.01)
                {
                    float pxFoot = max(length(dPlanarX), length(dPlanarY));
                    float aa1 = 1.0 - smoothstep(0.025, 0.16, pxFoot * _RippleTiling);
                    float aa2 = 1.0 - smoothstep(0.018, 0.11, pxFoot * _RippleTiling * VRCRAIN_L2_SCALE);
                    float radWarp = pMask.g * 2.0 - 1.0;
                    float tBase = _Time.y * _RippleSpeed;
                    float qTier = VRCRain_GetQualityTier();

                    float2 s1;
                    float imp1;
                    VRCRain_EvalAnalyticalRippleLayer(basePlanar * _RippleTiling, tBase, rippleRainRate, VRCRAIN_L1_SEED, radWarp, s1, imp1);
                    float2 ripSlope = s1 * (_RippleStrength * aa1);
                    float totalImp = imp1 * aa1;

                    #if !defined(_VRCRAIN_QUALITY_LITE)
                    if (qTier < 1.5)
                    {
                        float2 uv2 = VRCRain_Rot37(basePlanar) * (_RippleTiling * VRCRAIN_L2_SCALE) + VRCRAIN_L2_OFFSET;
                        float2 s2Rot;
                        float imp2;
                        VRCRain_EvalAnalyticalRippleLayer(uv2, tBase * VRCRAIN_L2_SPEED_MUL, rippleRainRate * 0.90, VRCRAIN_L2_SEED, -radWarp, s2Rot, imp2);
                        ripSlope += VRCRain_InvRot37(s2Rot) * (_RippleStrength * 0.64 * aa2);
                        totalImp = max(totalImp, imp2 * 0.80 * aa2);
                    }
                    #endif

                    float sLen = length(ripSlope);
                    if (sLen > 0.55) ripSlope *= (0.55 / sLen);

                    float rw = puddleMask * saturate(rippleRainRate * 1.15);
                    if (isLocalMode) localWaterDelta += ripSlope * rw;
                    else worldWaterDelta.xz += ripSlope * rw;

                    float grazing = 0.25 + 0.75 * pow(1.0 - saturate(dot(N, V)), 2.5);
                    float3 skyTint = VRCRain_GetSkyTint(float3(0.78, 0.86, 0.96));
                    float glint = (pow(saturate(totalImp), 2.2) * 0.95 + saturate(sLen * 1.4) * 0.14) * puddleMask;
                    rippleSparkle = skyTint * (glint * _RippleCrestHighlight * saturate(rippleRainRate) * grazing);
                }

                if (puddleMask > 0.03 && _FootRippleStrength > 0.005)
                {
                    float2 footSlope;
                    float footCrest;
                    VRCRain_EvalFootstepRipples(i.worldPos, footSlope, footCrest);
                    if (dot(footSlope, footSlope) > 1e-6)
                    {
                        worldWaterDelta.xz += footSlope * (puddleMask * 0.48 * _FootRippleStrength);
                        float3 skyTintF = VRCRain_GetSkyTint(float3(0.80, 0.88, 0.98));
                        rippleSparkle += skyTintF * (footCrest * puddleMask * 0.05 * _FootRippleStrength);
                    }
                }

                if (puddleMask > 0.02 && _WindRippleStrength > 0.001)
                {
                    float3 windVel = VRCRain_GetWindVelocity(float3(1.2, 0.0, 0.5));
                    float windLen = length(windVel.xz);
                    float2 windDir = (windLen > 0.01) ? (windVel.xz / windLen) : float2(0.8, 0.6);
                    float windSpd = _Time.y * _WindRippleSpeed * (0.25 + 0.14 * min(windLen, 6.0));
                    float2 wUV = basePlanar * _WindRippleTiling - windDir * windSpd;
                    half3 wn = UnpackNormal(tex2Dgrad(_PuddleWindNormal, wUV, dPlanarX * _WindRippleTiling, dPlanarY * _WindRippleTiling));
                    float2 w2 = wn.xy * (_WindRippleStrength * saturate(0.25 + windLen * 0.12) * puddleMask);
                    if (isLocalMode) localWaterDelta += w2;
                    else worldWaterDelta.xz += w2;
                }

                // 3. Wall & Slope 5-Layer Houdini Optical Flow Streams
                float dripWetBoost = 0.0;
                float trailDarkAlpha = 0.0;
                if (_EnableWallDrips > 0.5 && _DripDensity > 0.005 && wetness > 0.02)
                {
                    float slopeLo = max(0.005, _DripSlopeStart * 0.35);
                    float slopeHi = max(slopeLo + 0.04, _DripSlopeStart + 0.06);
                    float runoffMask = smoothstep(slopeLo, slopeHi, 1.0 - N.y) * smoothstep(-0.35, -0.05, N.y);
                    float flowSpeed = clamp(_DripSpeed * 3.8, 0.25, 2.5);
                    float flowScale = max(0.25, _DripScale * 0.82);
                    float aspectSqrt = sqrt(clamp(_DripAspect, 0.25, 4.0));
                    float2 scaleUV = float2(flowScale * aspectSqrt, flowScale / aspectSqrt);

                    if (runoffMask > 0.01)
                    {
                        if (isLocalMode)
                        {
                            float2 lScale = scaleUV * 2.2;
                            float2 nLoc;
                            float dLoc, wLoc;
                            VRCRain_EvalHoudiniFlowArray(i.uv * lScale, dLocalX * lScale, dLocalY * lScale, rainRate, _DripDensity, _FlowLayerBias, flowSpeed, nLoc, dLoc, wLoc);
                            localWaterDelta += nLoc * (runoffMask * wetness * _DripStrength * 0.95);
                            trailDarkAlpha = saturate(wLoc * _DripTrailDarken * runoffMask * wetness);
                            dripWetBoost = saturate(dLoc * 0.98 + wLoc * 0.88) * runoffMask * wetness;
                        }
                        else
                        {
                            float horizLen2 = N.x * N.x + N.z * N.z;
                            if (horizLen2 > 1e-4)
                            {
                                float wX = (N.x * N.x) / horizLen2;
                                float wZ = 1.0 - wX;
                                float3 deltaX = float3(0, 0, 0), deltaZ = float3(0, 0, 0);
                                float dX = 0.0, trX = 0.0, dZ = 0.0, trZ = 0.0;

                                if (wX > 0.02)
                                {
                                    float sX = (N.x >= 0.0) ? 1.0 : -1.0;
                                    float2 uvX = float2(sX * i.worldPos.z, -sX * i.worldPos.x * 0.65 + i.worldPos.y * 0.76) * scaleUV;
                                    float2 dUx = float2(sX * dWPx.z, -sX * dWPx.x * 0.65 + dWPx.y * 0.76) * scaleUV;
                                    float2 dUy = float2(sX * dWPy.z, -sX * dWPy.x * 0.65 + dWPy.y * 0.76) * scaleUV;
                                    float2 nX;
                                    VRCRain_EvalHoudiniFlowArray(uvX, dUx, dUy, rainRate, _DripDensity, _FlowLayerBias, flowSpeed, nX, dX, trX);
                                    float3 U_X = float3(0.0, 0.0, sX);
                                    float3 V_X = normalize(float3(-sX * N.y, max(1e-4, abs(N.x)), 0.0));
                                    deltaX = U_X * nX.x + V_X * nX.y;
                                }
                                if (wZ > 0.02)
                                {
                                    float sZ = (N.z >= 0.0) ? 1.0 : -1.0;
                                    float2 uvZ = float2(-sZ * i.worldPos.x, -sZ * i.worldPos.z * 0.65 + i.worldPos.y * 0.76) * scaleUV + float2(0.37, 0.19);
                                    float2 dUxZ = float2(-sZ * dWPx.x, -sZ * dWPx.z * 0.65 + dWPx.y * 0.76) * scaleUV;
                                    float2 dUyZ = float2(-sZ * dWPy.x, -sZ * dWPy.z * 0.65 + dWPy.y * 0.76) * scaleUV;
                                    float2 nZ;
                                    VRCRain_EvalHoudiniFlowArray(uvZ, dUxZ, dUyZ, rainRate, _DripDensity, _FlowLayerBias, flowSpeed, nZ, dZ, trZ);
                                    float3 U_Z = float3(-sZ, 0.0, 0.0);
                                    float3 V_Z = normalize(float3(0.0, max(1e-4, abs(N.z)), -sZ * N.y));
                                    deltaZ = U_Z * nZ.x + V_Z * nZ.y;
                                }

                                float totalDrops = dX * wX + dZ * wZ;
                                float totalTrails = trX * wX + trZ * wZ;
                                worldWaterDelta += (deltaX * wX + deltaZ * wZ) * (runoffMask * wetness * _DripStrength * 1.15);
                                trailDarkAlpha = saturate(totalTrails * _DripTrailDarken * runoffMask * wetness);
                                dripWetBoost = saturate(totalDrops * 0.98 + totalTrails * 0.88) * runoffMask * wetness;
                            }
                        }
                    }
                }

                float3 Nw = isLocalMode
                    ? normalize(N + T * localWaterDelta.x + B * localWaterDelta.y + worldWaterDelta)
                    : normalize(N + worldWaterDelta);

                // 4. Water Fresnel + Lighting + Premultiplied-Alpha Output
                float smoothness = lerp(_WetSmoothness, _DripTrailGloss, dripWetBoost);
                smoothness = lerp(smoothness, _PuddleSmoothness, puddleMask);

                float NdotV = saturate(dot(Nw, V));
                float f0 = lerp(0.025, 0.045, max(puddleMask, dripWetBoost));
                float fresnel = f0 + (1.0 - f0) * pow(max(1e-5, 1.0 - NdotV), 5.0);

                float waterVis = saturate(dampMask * 0.34 + dripWetBoost * 0.92 + puddleMask * 1.0);
                half3 litSpec = VRCRain_EvalOverlayLighting(i.worldPos, Nw, V, smoothness, fresnel) * waterVis;

                // Porous wet darkening + deep puddle tinting via premultiplied alpha (supports 0..1.5 boost!)
                float masterW = max(0.0, _OverlayMasterOpacity);
                float darkenA = dampMask * _OverlayDarkenStrength * 0.55;
                float puddleA = puddleMask * (_PuddleTintStrength * 0.55 + fresnel * 0.65);
                float finalAlpha = saturate(max(max(darkenA, trailDarkAlpha * 0.72), puddleA) * masterW);

                half3 outRGB = (litSpec + (half3)rippleSparkle + _PuddleTint.rgb * (puddleMask * _PuddleTintStrength * 0.25)) * (half)masterW;
                half4 finalCol = half4(outRGB, (half)finalAlpha);

                // Premultiplied alpha fog attenuation: MUST fade BOTH rgb AND alpha to 0 in fog
                // (standard UNITY_APPLY_FOG_COLOR only fades rgb and would leave dark alpha silhouettes in fog!)
                fixed3 fogAtten = fixed3(1.0, 1.0, 1.0);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, fogAtten, fixed3(0.0, 0.0, 0.0));
                finalCol *= (half)fogAtten.x;
                return finalCol;
            }
            ENDCG
        }
    }
    CustomEditor "VRCRain.Editor.VRCRainOverlayShaderGUI"
}
