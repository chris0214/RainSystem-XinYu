Shader "VRCRain/Props/UmbrellaRimCurtain"
{
    Properties
    {
        [Header(Houdini 22 FLIP Seamless Eave Atlases Reused for Zero Extra VRAM)]
        [NoScaleOffset] _TopTex ("Top Rim Pooling 6x6 FLIP Atlas", 2D) = "white" {}
        [NoScaleOffset] _LoopTex ("Continuous Falling Stream 6x6 FLIP Atlas", 2D) = "white" {}
        [NoScaleOffset] _VolumeNoise3D ("3D Glimmer Volume Noise", 3D) = "gray" {}

        [Header(Umbrella Scalloped Rim Water Curtain and Rib Tip Streams)]
        _TintColor ("Water Tint & Master Opacity", Color) = (0.92, 0.97, 1.0, 0.72)
        _CurtainDensity ("Rim Drip Density (0=Off 1=Realistic)", Range(0.0, 2.0)) = 0.72
        _RibTipBoost ("8-Rib Tip Drip Prominence", Range(0.2, 2.5)) = 1.25
        _ArcEdgeDensity ("Mid-Scallop Lip Meniscus (Keep Subtle)", Range(0.0, 1.5)) = 0.08
        _StreamThickness ("Water Thread Thickness", Range(0.4, 2.0)) = 0.76
        _DropLength ("Max Rib-Tip Hang Length (m)", Range(0.06, 0.85)) = 0.24
        _TileHeightMeters ("FLIP Stream Tile Height (m)", Range(0.20, 0.90)) = 0.34
        _AnimFPS ("FLIP Playback Speed (FPS)", Range(12.0, 48.0)) = 26.0
        _WindSwayStrength ("Storm Wind Downwind Sway (m)", Range(0.0, 0.25)) = 0.042
        _TiltRunoffBias ("Tilted Umbrella Lower-Side Runoff Boost", Range(0.0, 1.5)) = 0.72
        _UseRoofOcclusion ("Hide Rim Curtain Under Roofs", Range(0.0, 1.0)) = 1.0
        _MaxDrawDistance ("Max Draw Fade Distance (m)", Range(6.0, 45.0)) = 26.0
        _SoftDepthFade ("Soft Geometry Depth InvFade", Range(0.5, 12.0)) = 5.0

        [Header(PBR Water Optics and Lighting)]
        _NormalIntensity ("3D Fluid Normal Intensity", Range(0.2, 3.5)) = 2.15
        _RefractionSpread ("Background Refraction Spread", Range(0.0, 0.06)) = 0.022
        _ReflectionStrength ("Scene Lights & Reflection Strength", Range(0.0, 3.0)) = 1.65
        _BacklightStrength ("Refracted Background Transmission", Range(0.0, 3.0)) = 1.08
        _SpecularStrength ("Sky Fresnel Rim Specular", Range(0.0, 3.0)) = 1.05
        _GlimmerIntensity ("3D Glimmer Sparkle", Range(0.0, 3.0)) = 0.88
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+56"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "ForceNoShadowCasting" = "True"
        }

        // Shares the exact same named GrabPass as RoofEaveDrip -> ZERO extra full-screen grab!
        GrabPass { "_VRCRainGrabTexture" }

        Pass
        {
            Name "UmbrellaRimCurtainForwardLit"
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Off
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ VERTEXLIGHT_ON
            #pragma multi_compile_particles
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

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
            float _RibTipBoost;
            float _ArcEdgeDensity;
            float _StreamThickness;
            float _DropLength;
            float _TileHeightMeters;
            float _AnimFPS;
            float _WindSwayStrength;
            float _TiltRunoffBias;
            float _UseRoofOcclusion;
            float _MaxDrawDistance;
            float _SoftDepthFade;
            float _NormalIntensity;
            float _RefractionSpread;
            float _ReflectionStrength;
            float _BacklightStrength;
            float _SpecularStrength;
            float _GlimmerIntensity;

            // SM_VRCRain_ClearUmbrella_RimCurtain.obj Encoding:
            //   vertex.xyz : rimAnchorOS - float3(0, hang01 * 1.15, 0) (gives exact Unity culling bounds!)
            //   uv0.x      : tileU around the 8 scalloped gore arcs (0..8 -> 1 seamless FLIP tile per gore!)
            //   uv0.y      : hang01 (0.0 glued right at scalloped rim edge -> 1.0 at stream tail tip)
            //   normal.xyz : outward radial normal of the umbrella skirt
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uvPack : TEXCOORD0;   // x: panelU (0..8), y: distMeters, z: hang01 (0..1), w: tiltWeight
                float3 worldPos : TEXCOORD1;
                float4 grabPos : TEXCOORD2;
                float4 projPos : TEXCOORD3;
                float3 worldT : TEXCOORD4;
                float3 worldB : TEXCOORD5;
                float3 worldN : TEXCOORD6;
                float3 rimWS : TEXCOORD7;
                UNITY_FOG_COORDS(8)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            inline half4 SampleFlip6x6(sampler2D tex, float2 localUV, float frameIdx, float2 ddxUV, float2 ddyUV)
            {
                float col = fmod(frameIdx, 6.0);
                float rowFromBottom = 5.0 - floor(frameIdx / 6.0);
                float2 safeUV = clamp(localUV, float2(0.004, 0.004), float2(0.996, 0.996));
                float inv6 = 1.0 / 6.0;
                float2 atlasUV = float2((col + safeUV.x) * inv6, (rowFromBottom + safeUV.y) * inv6);
                return tex2Dgrad(tex, atlasUV, ddxUV * inv6, ddyUV * inv6);
            }

            inline half4 SampleAnimFlip6x6(sampler2D tex, float u, float v, float phase01, float2 ddxUV, float2 ddyUV)
            {
                float anim = frac(phase01) * 36.0;
                float f0 = floor(anim);
                float f1 = fmod(f0 + 1.0, 36.0);
                float bl = frac(anim);
                half4 s0 = SampleFlip6x6(tex, float2(u, v), f0, ddxUV, ddyUV);
                half4 s1 = SampleFlip6x6(tex, float2(u, v), f1, ddxUV, ddyUV);
                float a0 = s0.a * (1.0 - bl);
                float a1 = s1.a * bl;
                float sumA = a0 + a1;
                half3 rgb = (sumA > 1e-4) ? ((s0.rgb * a0 + s1.rgb * a1) / sumA) : half3(0.5, 0.5, 0.0);
                return half4(rgb, saturate(sumA));
            }

            inline half4 SampleContinuousStream(float uLocal, float distM, float tileH, float basePhase, float2 ddxUV, float2 ddyUV)
            {
                float overlapStart = tileH * 0.72;
                float overlapEnd   = tileH;
                float s = (distM - overlapStart) / tileH;

                if (distM < overlapStart)
                {
                    return SampleAnimFlip6x6(_TopTex, uLocal, 1.0 - distM / tileH, basePhase, ddxUV, ddyUV);
                }
                else if (distM <= overlapEnd)
                {
                    half4 sTop = SampleAnimFlip6x6(_TopTex, uLocal, 1.0 - distM / tileH, basePhase, ddxUV, ddyUV);
                    half4 sLpA = SampleAnimFlip6x6(_LoopTex, uLocal, 1.0 - s, basePhase, ddxUV, ddyUV);
                    float tb = smoothstep(overlapStart, overlapEnd, distM);
                    float aT = sTop.a * (1.0 - tb);
                    float aL = sLpA.a * tb;
                    float sumA = aT + aL;
                    half3 rgb = (sumA > 1e-4) ? ((sTop.rgb * aT + sLpA.rgb * aL) / sumA) : half3(0.5, 0.5, 0.0);
                    return half4(rgb, saturate(sumA));
                }
                else
                {
                    float fA = frac(s);
                    float wA = sin(3.14159265 * fA);
                    float wB = abs(cos(3.14159265 * fA));
                    half4 sLpA = (wA > 0.002) ? SampleAnimFlip6x6(_LoopTex, uLocal, 1.0 - fA, basePhase - floor(s) * 0.18, ddxUV, ddyUV) : half4(0.5, 0.5, 0.0, 0.0);
                    float sB = s + 0.5;
                    half4 sLpB = (wB > 0.002) ? SampleAnimFlip6x6(_LoopTex, uLocal, 1.0 - frac(sB), basePhase - (floor(sB) - 0.5) * 0.18, ddxUV, ddyUV) : half4(0.5, 0.5, 0.0, 0.0);
                    float aA = sLpA.a * wA;
                    float aB = sLpB.a * wB;
                    float aSum = aA + aB;
                    half3 rgb = (aSum > 1e-4) ? ((sLpA.rgb * aA + sLpB.rgb * aB) / aSum) : half3(0.5, 0.5, 0.0);
                    return half4(rgb, saturate(aA + aB - 0.22 * aA * aB));
                }
            }

            inline half3 EvalUmbrellaWaterLighting(float3 worldPos, float3 N, float3 V, float fresnel)
            {
                float3 Ldir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-5, 0.0));
                float3 Hdir = normalize(Ldir + V);
                float specDir = pow(saturate(dot(N, Hdir)), 52.0);
                half3 lit = _LightColor0.rgb * (specDir * 1.55 + saturate(dot(N, Ldir)) * 0.14);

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
                        lit += unity_LightColor[k].rgb * (atten[k] * (sp * 2.25 + saturate(dot(N, Lk)) * 0.12));
                    }
                #endif

                float3 R = reflect(-V, N);
                half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, 0.35);
                half3 envCol = DecodeHDR(envSample, unity_SpecCube0_HDR);
                float flashPwr = 0.0;
                float3 flashCol = VRCRain_EvalStormLightning(R, flashPwr);
                return lit + (envCol + flashCol * 0.72) * (0.20 + 0.80 * fresnel);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Reconstruct exact object-space rim attachment point (baked preview drop is 1.15m)
                float hang01 = saturate(v.uv.y);
                float3 rimOS = v.vertex.xyz + float3(0.0, hang01 * 1.15, 0.0);
                float3 rimWS = mul(unity_ObjectToWorld, float4(rimOS, 1.0)).xyz;
                float3 centerRimWS = mul(unity_ObjectToWorld, float4(0.0, 0.62, 0.0, 1.0)).xyz;

                // Rib-tip weighting: water pools sharply at the 8 pointed rib tips; mid-arcs stay ultra-short & clean!
                float pFrac = frac(v.uv.x);
                float ribDist = min(pFrac, 1.0 - pFrac);
                float ribMask = pow(1.0 - smoothstep(0.0, 0.16, ribDist), 1.5);

                // Tilting the umbrella naturally channels heavier runoff to the lower-hanging side!
                float tiltDelta = (centerRimWS.y - rimWS.y) * 3.2;
                float tiltWeight = clamp(1.0 + tiltDelta * _TiltRunoffBias, 0.18, 1.65);

                // World-space gravity drop: 18-24cm delicate hanging drips at 8 rib tips, ~3cm lip bead on mid-arcs!
                float localDropLen = _DropLength * lerp(0.14, 1.0, ribMask) * lerp(0.68, 1.16, saturate(tiltWeight * 0.65));
                float distMeters = hang01 * localDropLen;

                float3 windVel = VRCRain_GetWindVelocity(float3(1.6, 0.0, 0.8));
                float swayPow = pow(hang01, 1.55);
                float flutter = 0.80 + 0.20 * sin(_Time.y * 4.1 + rimWS.x * 3.1 + rimWS.z * 2.7 + v.uv.x * 1.57);
                float3 wp = rimWS + float3(windVel.x * _WindSwayStrength * swayPow * flutter, -distMeters, windVel.z * _WindSwayStrength * swayPow * flutter);

                o.pos = UnityWorldToClipPos(wp);
                o.worldPos = wp;
                o.rimWS = rimWS;
                o.uvPack = float4(v.uv.x, distMeters, hang01, tiltWeight);
                o.grabPos = ComputeGrabScreenPos(o.pos);
                o.projPos = ComputeScreenPos(o.pos);
                o.projPos.z = -mul(UNITY_MATRIX_V, float4(wp, 1.0)).z;

                // Vertical world-gravity tangent frame around the hanging water cylinder
                float3 radialW = normalize(float3(rimWS.x - centerRimWS.x, 0.0, rimWS.z - centerRimWS.z) + float3(1e-4, 0.0, 0.0));
                float3 wB = float3(0.0, 1.0, 0.0);
                float3 wT = normalize(cross(wB, radialW));
                o.worldN = radialW;
                o.worldT = wT;
                o.worldB = wB;

                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float rainRate = VRCRain_GetIntensity(0.84);
                float wetness  = VRCRain_GetWetness(0.90);
                float exposure = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleBuildingRoofOnly(i.rimWS + float3(0.0, 0.12, 0.0)) : 1.0;
                float drainActivity = saturate((rainRate * 1.25 + wetness * 0.14) * exposure);
                if (drainActivity <= 0.008 || _CurtainDensity <= 0.005)
                {
                    discard;
                }

                float panelIdx = floor(i.uvPack.x);
                float pFrac = frac(i.uvPack.x);
                float ribDist = min(pFrac, 1.0 - pFrac);
                float ribSpot = pow(1.0 - smoothstep(0.0, 0.15, ribDist), 1.6);

                // Concentrate drips at 8 pointed rib tips; keep mid-scallop arcs almost crystal-clear!
                float edgeMask = lerp(_ArcEdgeDensity, _RibTipBoost, ribSpot) * i.uvPack.w;
                float uLocal = frac(i.uvPack.x * 0.85 + panelIdx * 0.13);
                float distM = max(0.0, i.uvPack.y);
                float hang01 = i.uvPack.z;
                float tileH = max(0.20, _TileHeightMeters);

                float2 ddxUV = float2(ddx(i.uvPack.x * 0.85), -ddx(distM) / tileH);
                float2 ddyUV = float2(ddy(i.uvPack.x * 0.85), -ddy(distM) / tileH);

                float effFps = _AnimFPS * lerp(0.72, 1.28, rainRate);
                float basePhase = _Time.y * (effFps / 36.0) + frac(panelIdx * 0.371 + 0.11);

                half4 fluid = SampleContinuousStream(uLocal, distM, tileH, basePhase, ddxUV, ddyUV);

                // Delicate intermittent pearl-drip pulse at each of the 8 rib tips (breaks cleanly into 3D falling drops!)
                float pearlPulse = smoothstep(0.15, 0.88, 0.5 + 0.5 * sin(distM * 38.0 - _Time.y * (11.0 + rainRate * 6.0) + panelIdx * 2.37));
                float ribCoreThread = (1.0 - smoothstep(0.0, 0.036, ribDist)) * (1.0 - smoothstep(0.18, 0.88, hang01)) * pearlPulse * 0.52 * saturate(_RibTipBoost * 0.55);

                float thickPow = 1.0 / max(0.35, _StreamThickness);
                float rawA = max(pow(saturate(fluid.a), thickPow) * lerp(0.35, 1.0, pearlPulse), ribCoreThread);
                if (rawA <= 0.012)
                {
                    discard;
                }

                float2 normalXY = (fluid.rg * 2.0 - 1.0) * _NormalIntensity;
                float specCore = max(fluid.b, ribCoreThread * 0.85);

                // Smooth rim attachment + brisk clean breakup into discrete falling droplets (ZERO long plastic skirt!)
                float topAttach = smoothstep(0.0, 0.05, hang01);
                float botFade = 1.0 - smoothstep(0.32, 0.95, hang01);
                float distFade = 1.0 - smoothstep(_MaxDrawDistance * 0.60, _MaxDrawDistance, i.projPos.z);

                float alpha = rawA * saturate(edgeMask * _CurtainDensity) * drainActivity * topAttach * botFade * distFade * _TintColor.a;

                #if defined(SOFTPARTICLES_ON)
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                    alpha *= saturate(_SoftDepthFade * (sceneZ - i.projPos.z));
                #endif

                if (alpha <= 0.005)
                {
                    discard;
                }

                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 faceN = (dot(i.worldN, V) >= 0.0) ? i.worldN : -i.worldN;
                float nz = sqrt(saturate(1.0 - dot(normalXY, normalXY) * 0.25));
                float3 N = normalize(i.worldT * normalXY.x + i.worldB * normalXY.y + faceN * nz);
                float fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(N, V)), 3.0);

                float3 skyTint = VRCRain_GetSkyTint(float3(0.86, 0.92, 1.0));
                float qTier = VRCRain_GetQualityTier();
                half3 refractedBg = skyTint * 0.54;
                if (qTier < 0.5)
                {
                    float2 grabUV = i.grabPos.xy / max(1e-4, i.grabPos.w);
                    float2 lensOff = normalXY * (_RefractionSpread * 0.52) / max(0.55, i.projPos.z * 0.38);
                    refractedBg = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture, saturate(grabUV + lensOff)).rgb;
                }

                half3 pbrLit = EvalUmbrellaWaterLighting(i.worldPos, N, V, fresnel) * _ReflectionStrength;
                float glimmer = VRCRain_SampleGlimmer(_VolumeNoise3D, i.worldPos, panelIdx * 0.13, 0.52, 1.75);
                half3 sparkle = skyTint * (specCore * (0.35 + 0.65 * fresnel) * _SpecularStrength + specCore * glimmer * _GlimmerIntensity * 0.45);
                half3 body = refractedBg * lerp(0.84, 1.08, specCore) * _BacklightStrength * _TintColor.rgb;
                half3 col = lerp(body, pbrLit, saturate(0.24 + 0.62 * fresnel)) + sparkle * 0.48;

                half4 finalCol = half4(col, saturate(alpha));
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
