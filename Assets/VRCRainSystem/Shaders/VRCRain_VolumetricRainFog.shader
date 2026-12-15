Shader "VRCRain/Atmosphere/VolumetricRainFog"
{
    Properties
    {
        [Header(Houdini 64x64x64 3D Volumetric Rain Fog)]
        [NoScaleOffset] _FogVolume3D ("3D Storm Mist & Squall Volume", 3D) = "gray" {}

        [Header(Atmosphere Colors Mie and Point Light Volumetric Halos)]
        _FogColor ("Deep Rain Fog Base Color", Color) = (0.07, 0.11, 0.20, 1.0)
        _HorizonScatterColor ("Horizon Mist & Mie Scatter Color", Color) = (0.28, 0.38, 0.52, 1.0)
        _MieStrength ("Forward Light Mie Scatter Strength", Range(0.0, 2.5)) = 0.80
        _MieAnisotropy ("Mie Forward Phase (g)", Range(0.0, 0.85)) = 0.56
        _PointLightHaloStrength ("3D Volumetric Lamp Fog Halo Strength", Range(0.0, 4.0)) = 0.95
        _LocalLightTintStrength ("Local Scene / VRCLV Light Coloring", Range(0.0, 2.5)) = 1.15

        [Header(Volumetric Density and Dual Layer Ground Spray Mist)]
        _FogDensity ("Upper Storm Fog Density", Range(0.0, 0.20)) = 0.038
        _GroundMistDensity ("Ground Rain-Impact Spray Mist Density", Range(0.0, 0.45)) = 0.115
        _GroundMistHeight ("Ground Mist Layer Height (m)", Range(0.4, 6.0)) = 1.90
        _GroundMistStartDist ("Ground Mist Near Start (m)", Range(0.2, 10.0)) = 0.80
        _GroundMistBrightness ("Ground Mist Scatter Brightness", Range(0.4, 2.5)) = 1.40
        _GroundMistNoiseScale ("Ground Mist Wind-Sheet Scale", Range(0.02, 0.25)) = 0.052
        _GroundMistContrast ("Ground Mist Wind-Band Contrast", Range(0.0, 1.0)) = 0.30
        _BaseHeight ("Fallback Ground Base Height (m)", Range(-10.0, 10.0)) = 0.0
        _HeightFalloff ("Upper Height Exponential Falloff", Range(0.005, 0.35)) = 0.038
        _StartDistance ("Upper Fog Start Distance (m)", Range(0.0, 25.0)) = 3.2
        _MaxDistance ("Max Raymarch Distance (m)", Range(30.0, 250.0)) = 125.0
        _MaxOpacity ("Max Volumetric Fog Opacity", Range(0.0, 1.0)) = 0.88

        [Header(3D Wind Drift and Slanted Storm Squalls)]
        _NoiseScale ("3D Mist World Scale", Range(0.002, 0.08)) = 0.022
        _SquallScale ("3D Rain Squall Scale", Range(0.004, 0.12)) = 0.042
        _NoiseContrast ("Volumetric Billow Contrast", Range(0.2, 2.5)) = 1.48
        _DriftSpeed ("Wind Mist Drift Speed", Range(0.0, 2.0)) = 0.38
        _RainFallDrift ("Vertical Rain Veil Fall Drift", Range(0.0, 3.0)) = 0.65

        [Header(Roof Shelter and Quality)]
        [Toggle] _UseRoofOcclusion ("Suppress Near Fog Under Roofs", Float) = 1.0
        _IndoorSuppress ("Indoor Fog Suppression", Range(0.0, 1.0)) = 0.88
        _FallbackRain ("Editor Preview Rain Intensity", Range(0.0, 1.0)) = 0.84
    }

    CGINCLUDE
    // Optional VRCWater ocean height. Opaque objects still occlude the fog first.
    float4 _UdonVRCWater_WeatherPlane;
    float VRCRain_LimitFogToOcean(float distanceWS, float cameraY, float rayY)
    {
        float height = cameraY - _UdonVRCWater_WeatherPlane.x;
        if (_UdonVRCWater_WeatherPlane.w > 0.5 && height > 0.0 && rayY < -0.0001)
            return min(distanceWS, height / max(-rayY, 0.0001));
        return distanceWS;
    }
    ENDCG

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+2"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "ForceNoShadowCasting" = "True"
        }

        Pass
        {
            Name "VolumetricRainFogRaymarch"
            Tags { "LightMode" = "ForwardBase" }
            // Premultiplied transmittance blend: Final = ScatteredLight * 1 + Scene * Transmittance
            Blend One SrcAlpha
            ColorMask RGB
            Cull Front
            ZTest Always
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ VERTEXLIGHT_ON
            #pragma multi_compile_instancing

            #define VRCRAIN_ENABLE_VRCLV
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Includes/VRCRain_Common.cginc"

            sampler3D _FogVolume3D;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float4 _FogColor;
            float4 _HorizonScatterColor;
            float _MieStrength;
            float _MieAnisotropy;
            float _PointLightHaloStrength;
            float _LocalLightTintStrength;

            float _FogDensity;
            float _GroundMistDensity;
            float _GroundMistHeight;
            float _GroundMistStartDist;
            float _GroundMistBrightness;
            float _GroundMistNoiseScale;
            float _GroundMistContrast;
            float _BaseHeight;
            float _HeightFalloff;
            float _StartDistance;
            float _MaxDistance;
            float _MaxOpacity;

            float _NoiseScale;
            float _SquallScale;
            float _NoiseContrast;
            float _DriftSpeed;
            float _RainFallDrift;

            float _UseRoofOcclusion;
            float _IndoorSuppress;
            float _FallbackRain;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Camera-centered Cull-Front proxy box (r = 12m, strictly inside any camera's farClipPlane!)
                // Keeps world-space MeshRenderer bounds intact for ForwardAdd light overlap while eliminating far-clip & Edit-Mode escape!
                float3 wp = _WorldSpaceCameraPos.xyz + v.vertex.xyz * 24.0;
                o.pos = UnityWorldToClipPos(wp);
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z = max(o.pos.z, 1e-5);
                #else
                    o.pos.z = min(o.pos.z, o.pos.w * 0.9999);
                #endif
                o.worldPos = wp;
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            // Static screen-space Interleaved Gradient Noise (zero VR temporal flicker, zero banding!)
            inline float VRCRain_IGN(float2 pixelPos)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixelPos, magic.xy)));
            }

            // Normalized Henyey-Greenstein forward scattering phase
            inline float VRCRain_HGPhase(float cosTheta, float g)
            {
                float g2 = g * g;
                float denom = max(0.05, 1.0 + g2 - 2.0 * g * cosTheta);
                return (1.0 - g2) / (4.0 * 3.14159265 * pow(denom, 1.5));
            }

            // Soft velvety 3D volumetric 4-vertex-light mist halo scattering (ONLY when VERTEXLIGHT_ON is bound!)
            inline float3 VRCRain_EvalFogPointHalos(float3 sp, float3 rayDir)
            {
                #if defined(VERTEXLIGHT_ON)
                    float4 dx = unity_4LightPosX0 - sp.x;
                    float4 dy = unity_4LightPosY0 - sp.y;
                    float4 dz = unity_4LightPosZ0 - sp.z;
                    float4 distSq = max(0.45, dx * dx + dy * dy + dz * dz);
                    float4 atten = 1.0 / (1.0 + distSq * (unity_4LightAtten0 * 1.15 + 0.10));
                    float3 raw = unity_LightColor[0].rgb * atten.x
                               + unity_LightColor[1].rgb * atten.y
                               + unity_LightColor[2].rgb * atten.z
                               + unity_LightColor[3].rgb * atten.w;
                    return raw / (1.0 + raw * 0.65);
                #else
                    return float3(0.0, 0.0, 0.0);
                #endif
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float rainRate = VRCRain_GetIntensity(_FallbackRain);
                float wetness  = VRCRain_GetWetness(_FallbackRain);
                float weatherFactor = saturate(rainRate * 0.96 + wetness * 0.14);
                float qTier = VRCRain_GetQualityTier();
                if (weatherFactor <= 0.005 || (_FogDensity + _GroundMistDensity) <= 1e-5 || qTier >= 1.5)
                {
                    return half4(0.0, 0.0, 0.0, 1.0);
                }

                float stormSurge = smoothstep(0.72, 1.0, rainRate);
                float3 rayOrigin = _WorldSpaceCameraPos;
                float3 rayVec = i.worldPos - rayOrigin;
                float boxDist = length(rayVec);
                float3 rayDir = rayVec / max(boxDist, 1e-4);

                // VR Single Pass Instanced exact scene world distance via _CameraDepthTexture
                float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
                float eyeDepth = LinearEyeDepth(rawDepth);
                float3 camForward = -UNITY_MATRIX_V[2].xyz;
                float cosFwd = max(0.08, dot(rayDir, camForward));

                bool isSky = (eyeDepth >= _ProjectionParams.z * 0.985);
                float sceneWorldDist = isSky ? _MaxDistance : (eyeDepth / cosFwd);
                float endDist = VRCRain_LimitFogToOcean(min(sceneWorldDist, _MaxDistance), rayOrigin.y, rayDir.y);
                float effStartDist = lerp(_StartDistance, _StartDistance * 0.68, stormSurge);
                float nearMistStart = (_GroundMistDensity > 1e-4) ? min(effStartDist, _GroundMistStartDist) : effStartDist;
                float startDist = min(nearMistStart, endDist);
                float marchSpan = endDist - startDist;

                if (marchSpan <= 0.15)
                {
                    return half4(0.0, 0.0, 0.0, 1.0);
                }

                // 3D Wind & Sky Atmosphere Vectors
                float3 windVel = VRCRain_GetWindVelocity(float3(1.8, 0.0, 0.9));
                float windSquallBoost = saturate(length(windVel.xz) / 5.5);
                float effDensity = max(0.0, _FogDensity) * (1.0 + stormSurge * 0.52);
                float effGroundMist = max(0.0, _GroundMistDensity) * (0.65 + 0.55 * rainRate + stormSurge * 0.25);
                float effContrast = max(0.0, _NoiseContrast) * (1.0 + stormSurge * 0.22 + windSquallBoost * 0.16);
                float gMistScale = max(0.005, _GroundMistNoiseScale);
                float2 windXZ = windVel.xz;
                float windSpdXZ = length(windXZ);
                float2 windDirXZ = (windSpdXZ > 0.05) ? (windXZ / windSpdXZ) : float2(0.85, 0.5268);
                float2 windPerpXZ = float2(-windDirXZ.y, windDirXZ.x);
                // Along-wind frequency compression + Houdini G-channel 2.4x Y-elongation => smooth 3.5x..5.5x wind-sheared vapor sheets!
                float gAlongScale = lerp(0.56, 0.36, windSquallBoost);
                float gDriftRate = max(0.0, _DriftSpeed) * gMistScale;
                float gWindAdvect = _Time.y * gDriftRate * max(0.85, windSpdXZ) * gAlongScale * 1.15;
                float gRiseAdvect = _Time.y * gDriftRate * 0.24;
                float3 skyTint = VRCRain_GetSkyTint(float3(0.76, 0.84, 0.96));
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 0.001, 0.0));

                float cosLight = dot(rayDir, lightDir);
                float miePhase = saturate(VRCRain_HGPhase(cosLight, _MieAnisotropy) * 4.5);
                float horizonFactor = exp(-abs(rayDir.y) * 4.6);

                float3 baseScatCol = _FogColor.rgb * skyTint;
                float3 horzScatCol = _HorizonScatterColor.rgb * skyTint;

                // Synchronized Directional Storm Lightning Mist Flash (Reinhard soft-clamped)
                float flashPwr = 0.0;
                float3 flashRaw = VRCRain_EvalStormLightning(rayDir, flashPwr);
                float3 flashGlow = (flashRaw / (1.0 + flashRaw * 1.65)) * 0.42;
                float3 viewScatterCol = lerp(baseScatCol, horzScatCol, saturate(horizonFactor * 0.68 + miePhase * _MieStrength * 0.45))
                                      + flashGlow * (0.35 + 0.65 * horizonFactor);

                float3 windShiftBase = float3(-windVel.x, _RainFallDrift * 1.4, -windVel.z) * (_Time.y * _DriftSpeed * _NoiseScale);
                float3 windShiftSq   = float3(-windVel.x * 1.5, _RainFallDrift * 4.6, -windVel.z * 1.5) * (_Time.y * _DriftSpeed * _SquallScale);
                float2 windSlantXZ   = windVel.xz * lerp(0.065, 0.095, windSquallBoost);

                // Dynamic quality-scaled raymarch steps: 18 steps (Ultra) -> 10 steps (Balanced) -> skipped (VR Lite)!
                const int MAX_STEPS = 18;
                int activeSteps = (qTier >= 0.5) ? 10 : MAX_STEPS;
                float invSteps = 1.0 / (float)activeSteps;
                float jitter = VRCRain_IGN(i.pos.xy);
                float transmittance = 1.0;
                float3 accumLight = float3(0.0, 0.0, 0.0);

                float prevT = startDist;
                [loop]
                for (int s = 0; s < MAX_STEPS; s++)
                {
                    if (s >= activeSteps) break;
                    float u1 = (float)(s + 1) * invSteps;
                    // Denser near-field step allocation for smooth ground mist & streetlamp transition!
                    float nextT = startDist + marchSpan * (u1 * u1 * 0.64 + u1 * 0.36);
                    float dt = max(0.05, nextT - prevT);
                    float sampleT = prevT + dt * jitter;
                    prevT = nextT;

                    float3 sp = rayOrigin + rayDir * sampleT;

                    // 1. Single-tap Overhead Ground Height + Roof Shelter Suppression!
                    float localGroundY = _BaseHeight;
                    float hasSurf = 0.0;
                    float expSky = 1.0;
                    float roofMod = 1.0;
                    if (_UseRoofOcclusion > 0.5 && sampleT < 24.0)
                    {
                        expSky = VRCRain_SampleOverheadHeightAndExposure(sp, localGroundY, hasSurf);
                        float nearWeight = 1.0 - smoothstep(15.0, 24.0, sampleT);
                        roofMod = lerp(1.0, lerp(1.0 - _IndoorSuppress, 1.0, expSky), nearWeight);
                    }

                    // 2. Smooth 3D Houdini Perlin-Worley storm mist + wind-slanted 3D rain-squall sheets!
                    float3 uvw1 = sp * _NoiseScale + windShiftBase;
                    float4 v1 = tex3Dlod(_FogVolume3D, float4(uvw1, 0.35));

                    float relH = max(0.0, sp.y - _BaseHeight);
                    float3 slantP = float3(sp.x - windSlantXZ.x * relH, sp.y * 0.36, sp.z - windSlantXZ.y * relH);
                    float3 uvw2 = slantP * _SquallScale + windShiftSq;
                    float4 v2 = tex3Dlod(_FogVolume3D, float4(uvw2, 0.35));

                    float billow = saturate(v1.r * 0.52 + v2.g * 0.48 - (1.0 - v1.a) * 0.14);
                    float volMod = lerp(max(0.22, 1.0 - 0.52 * effContrast), 1.0 + 0.72 * effContrast, billow);

                    // 3. Dual-layer density:
                    //    - Upper storm veil (starts smoothly past effStartDist)
                    //    - Ground-hugging rain spray mist (continuous wet-pavement aerosol haze + wind-sheared smooth FBM vapor veils!)
                    float heightDens = exp(-relH * _HeightFalloff) * 0.76 + exp(-relH * (_HeightFalloff * 0.20)) * 0.24;
                    float upperEntry = saturate((sampleT - effStartDist) / lerp(5.2, 3.8, stormSurge));
                    float upperSigma = effDensity * heightDens * volMod * upperEntry;

                    float hAboveGround = lerp(relH, max(0.0, sp.y - localGroundY), hasSurf);
                    // Physically realistic rain-impact mist: NO Worley crater holes or dry-ice blobs!
                    // Uses wind-aligned coordinates mapped onto the pure smooth FFT FBM channel (G, lod 0.85) so gusts sweep as silky elongated veils.
                    float alongW = dot(sp.xz, windDirXZ);
                    float crossW = dot(sp.xz, windPerpXZ);
                    float softWarp = (v1.g - 0.5) * 0.14;
                    float3 gUVW = float3(
                        crossW * gMistScale * 0.85 + softWarp,
                        alongW * gMistScale * gAlongScale - gWindAdvect,
                        sp.y * gMistScale * 0.78 - gRiseAdvect
                    );
                    float vgSheet = tex3Dlod(_FogVolume3D, float4(gUVW, 0.85)).g;
                    float rawVeil = saturate(vgSheet * 0.68 + v2.g * 0.32);
                    float gustVeil = smoothstep(0.18, 0.84, rawVeil);

                    float cAmt = saturate(_GroundMistContrast);
                    // Continuous floor keeps wet streets naturally hazy without dark empty blotches (0 = uniform photographic haze, 0.3 = natural wind waves)
                    float lowFloor = lerp(1.0, 0.28, cAmt);
                    float highPeak = lerp(1.0, 1.85, cAmt);
                    float broadBreath = lerp(0.92, 1.08, v1.g);
                    float groundMod = lerp(lowFloor, highPeak, gustVeil) * lerp(1.0, broadBreath, saturate(cAmt * 1.4));
                    if (_GroundMistContrast > 1.0)
                    {
                        float overC = saturate(_GroundMistContrast - 1.0);
                        float sharpVeil = smoothstep(lerp(0.0, 0.34, overC), lerp(1.0, 0.88, overC), gustVeil);
                        groundMod = lerp(lerp(0.28, 0.06, overC), lerp(1.85, 2.60, overC), sharpVeil);
                    }

                    float heightWave = lerp(1.0, lerp(0.72, 1.32, gustVeil), cAmt * 0.85);
                    float localMistH = max(0.25, _GroundMistHeight * heightWave);
                    float groundProfile = exp(-hAboveGround / localMistH) * expSky;
                    // Continuous thin wet-pavement contact film prevents dark blotches on wet reflections even at higher contrast
                    float lowCushion = exp(-hAboveGround / max(0.24, _GroundMistHeight * 0.35)) * expSky;
                    float groundEntry = smoothstep(_GroundMistStartDist, _GroundMistStartDist + 2.2, sampleT);
                    float groundSigma = effGroundMist * groundEntry * (groundProfile * groundMod * 0.82 + lowCushion * 0.22);

                    float sigma = (upperSigma + groundSigma) * weatherFactor * roofMod;

                    // 4. Spatial Local Scene Illumination (VRC Light Volumes 3D baked voxel radiance + VRCLV dynamic lights + vertex halos!)
                    // Uses spatial-only VRCLV sampler so non-VRCLV worlds NEVER bleed a single room probe or stale DX12 SH across the 240m sky!
                    float hTint = saturate(1.0 - relH / 26.0);
                    float3 localIrr = VRCRain_SampleSpatialVolumeRadianceOnly(sp);
                    float3 localTint = (localIrr / (1.0 + localIrr * 0.48)) * (_LocalLightTintStrength * (0.48 + 0.52 * groundProfile));
                    float3 vrclvDyn = VRCRain_EvalVRCLV_DynamicLights(sp, -rayDir, 0.50, 6u);
                    float3 vtxLamp = VRCRain_EvalFogPointHalos(sp, rayDir);
                    float3 lampHaloRaw = (vtxLamp + vrclvDyn) * (_PointLightHaloStrength * (0.76 + 0.36 * billow) * (1.0 + 0.28 * groundProfile * (0.85 + 0.28 * gustVeil)));
                    float3 lampHalo = lampHaloRaw / (1.0 + lampHaloRaw * 0.55);

                    float3 baseMist = lerp(baseScatCol * 0.85, viewScatterCol * (0.88 + 0.28 * billow), hTint);
                    // Translucent rain-impact haze catches cool sky bounce smoothly without solid cloud-relief shading!
                    float groundShare = saturate(groundSigma / max(1e-4, upperSigma + groundSigma));
                    float3 groundSprayCol = (horzScatCol * 0.62 + baseScatCol * 0.42) * max(0.0, _GroundMistBrightness) * lerp(0.95, 1.06, gustVeil);
                    float3 stepCol = lerp(baseMist, groundSprayCol, groundShare * 0.78) + localTint * (0.48 + 0.42 * billow) + lampHalo;

                    // Exact analytical Beer-Lambert integration across step dt
                    float stepTrans = exp(-sigma * dt);
                    float stepScatter = 1.0 - stepTrans;
                    accumLight += transmittance * stepScatter * stepCol;
                    transmittance *= stepTrans;
                }

                float finalOpacity = min(_MaxOpacity, 1.0 - transmittance);
                float outTrans = 1.0 - finalOpacity;
                float scaleLight = (1.0 - transmittance > 1e-4) ? (finalOpacity / (1.0 - transmittance)) : 0.0;

                return half4(accumLight * scaleLight, outTrans);
            }
            ENDCG
        }

        // =========================================================================
        // PASS 2 (v1.5.0): REAL-TIME UNITY POINT & SPOT LIGHT VOLUMETRIC HALOS!
        // Uses exact closed-form analytical line integral for Point lights (0 loop, 0 banding!)
        // and 10-step cone march for Spot lights so EVERY streetlamp / neon beacon casts dreamy
        // volumetric fog halos automatically even in worlds without VRC Light Volumes!
        // =========================================================================
        Pass
        {
            Name "VolumetricRainFogPointSpotAdd"
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ColorMask RGB
            Cull Front
            ZTest Always
            ZWrite Off

            CGPROGRAM
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma target 3.5
            #pragma multi_compile_fwdadd
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "Includes/VRCRain_Common.cginc"

            sampler3D _FogVolume3D;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float _PointLightHaloStrength;
            float _FogDensity;
            float _GroundMistDensity;
            float _GroundMistHeight;
            float _GroundMistNoiseScale;
            float _GroundMistContrast;
            float _BaseHeight;
            float _MaxDistance;
            float _NoiseScale;
            float _DriftSpeed;
            float _RainFallDrift;
            float _UseRoofOcclusion;
            float _IndoorSuppress;
            float _FallbackRain;

            struct appdataAdd
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2fAdd
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fAdd vertAdd(appdataAdd v)
            {
                v2fAdd o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fAdd, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 wp = _WorldSpaceCameraPos.xyz + v.vertex.xyz * 24.0;
                o.pos = UnityWorldToClipPos(wp);
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z = max(o.pos.z, 1e-5);
                #else
                    o.pos.z = min(o.pos.z, o.pos.w * 0.9999);
                #endif
                o.worldPos = wp;
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            inline float VRCRain_IGNAdd(float2 pixelPos)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixelPos, magic.xy)));
            }

            half4 fragAdd(v2fAdd i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Skip Directional lights (handled in ForwardBase Mie), VR Lite tier, or dry/zero-halo settings!
                float rainRate = VRCRain_GetIntensity(_FallbackRain);
                float wetness  = VRCRain_GetWetness(_FallbackRain);
                float weatherFactor = saturate(rainRate * 0.96 + wetness * 0.14);
                float qTier = VRCRain_GetQualityTier();
                if (_WorldSpaceLightPos0.w < 0.5 || weatherFactor <= 0.005 || _PointLightHaloStrength <= 1e-4 || qTier >= 1.5)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float3 rayOrigin = _WorldSpaceCameraPos;
                float3 rayVec = i.worldPos - rayOrigin;
                float boxDist = length(rayVec);
                float3 rayDir = rayVec / max(boxDist, 1e-4);

                float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
                float eyeDepth = LinearEyeDepth(rawDepth);
                float3 camForward = -UNITY_MATRIX_V[2].xyz;
                float cosFwd = max(0.08, dot(rayDir, camForward));
                bool isSky = (eyeDepth >= _ProjectionParams.z * 0.985);
                float sceneWorldDist = isSky ? _MaxDistance : (eyeDepth / cosFwd);
                float endDist = VRCRain_LimitFogToOcean(min(sceneWorldDist, _MaxDistance), rayOrigin.y, rayDir.y);
                if (endDist <= 0.25)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float3 windVel = VRCRain_GetWindVelocity(float3(1.8, 0.0, 0.9));
                float3 windShiftBase = float3(-windVel.x, _RainFallDrift * 1.4, -windVel.z) * (_Time.y * _DriftSpeed * _NoiseScale);
                float densityScale = (_FogDensity * 1.45 + _GroundMistDensity * 1.15) * weatherFactor;

                #if defined(SPOT)
                    // Volumetric Spot Light god-ray cone: intersect ray with spotlight range sphere FIRST for tight 10-step march!
                    float3 spotPos = _WorldSpaceLightPos0.xyz;
                    float spotInvRange = length(unity_WorldToLight[2].xyz);
                    float spotRange = 1.0 / max(1e-4, spotInvRange);
                    float3 toSpot = spotPos - rayOrigin;
                    float sT0 = dot(toSpot, rayDir);
                    float sH2 = max(0.0, dot(toSpot, toSpot) - sT0 * sT0);
                    float sR2 = spotRange * spotRange;
                    if (sH2 >= sR2) return half4(0.0, 0.0, 0.0, 0.0);

                    float sSpan = sqrt(sR2 - sH2);
                    float sTA = max(0.25, sT0 - sSpan);
                    float sTB = min(min(endDist, 64.0), sT0 + sSpan);
                    if (sTB <= sTA + 0.05) return half4(0.0, 0.0, 0.0, 0.0);

                    float stepLen = (sTB - sTA) * 0.10;
                    float jitter = VRCRain_IGNAdd(i.pos.xy);
                    float accum = 0.0;
                    [loop]
                    for (int k = 0; k < 10; k++)
                    {
                        float t = sTA + ((float)k + jitter) * stepLen;
                        float3 sp = rayOrigin + rayDir * t;
                        float4 lc = mul(unity_WorldToLight, float4(sp, 1.0));
                        if (lc.z > 0.0)
                        {
                            float2 cookieUV = lc.xy / max(lc.w, 1e-4) + 0.5;
                            if (all(cookieUV >= 0.0) && all(cookieUV <= 1.0))
                            {
                                float spotC = tex2Dlod(_LightTexture0, float4(cookieUV, 0.0, 0.0)).w;
                                float att = tex2Dlod(_LightTextureB0, float4(dot(lc.xyz, lc.xyz).xx, 0.0, 0.0)).r * spotC;
                                if (att > 0.002)
                                {
                                    float b = tex3Dlod(_FogVolume3D, float4(sp * _NoiseScale + windShiftBase, 0.0)).r;
                                    float localGY = _BaseHeight, hasS = 0.0;
                                    float rExp = (_UseRoofOcclusion > 0.5 && t < 24.0) ? VRCRain_SampleOverheadHeightAndExposure(sp, localGY, hasS) : 1.0;
                                    float rMod = lerp(1.0 - _IndoorSuppress * 0.65, 1.0, rExp);
                                    float trans = exp(-_FogDensity * 0.45 * weatherFactor * t);
                                    accum += att * stepLen * trans * rMod * (0.65 + 0.55 * b);
                                }
                            }
                        }
                    }

                    float3 haloCol = _LightColor0.rgb * (accum * densityScale * _PointLightHaloStrength * 0.55);
                    haloCol = haloCol / (1.0 + haloCol * 0.72);
                    return half4(haloCol, 0.0);
                #elif defined(POINT) || defined(POINT_COOKIE)
                    // Exact closed-form analytical line integral of inverse-square scattering along the ray!
                    float3 lightPos = _WorldSpaceLightPos0.xyz;
                    float invRange = length(mul((float3x3)unity_WorldToLight, float3(1.0, 0.0, 0.0)));
                    float lightRange = 1.0 / max(1e-4, invRange);

                    float3 toLight = lightPos - rayOrigin;
                    float t0 = dot(toLight, rayDir);
                    float h2 = max(0.0, dot(toLight, toLight) - t0 * t0);
                    float r2 = lightRange * lightRange;
                    if (h2 >= r2)
                    {
                        return half4(0.0, 0.0, 0.0, 0.0);
                    }

                    float span = sqrt(r2 - h2);
                    float tA = max(0.25, t0 - span);
                    float tB = min(endDist, t0 + span);
                    if (tB <= tA)
                    {
                        return half4(0.0, 0.0, 0.0, 0.0);
                    }

                    float hSoft = sqrt(h2 + 0.26);
                    float integral = (atan((tB - t0) / hSoft) - atan((tA - t0) / hSoft)) / hSoft;
                    // Smooth dual-lobe cinematic halo (focused luminous lamp core + soft natural atmospheric mist corona, zero pop-out at any angle!)
                    float hDist = sqrt(h2);
                    float normDist = saturate(hDist / max(0.5, lightRange));
                    float edgeFade = pow(1.0 - normDist, 2.1) * (0.62 * exp(-hDist * 0.24) + 0.38 * exp(-hDist * 0.085));

                    float tMid = clamp(t0, tA, tB);
                    float3 spMid = rayOrigin + rayDir * tMid;
                    float4 bMacro = tex3Dlod(_FogVolume3D, float4(spMid * _NoiseScale + windShiftBase, 0.35));
                    float gScaleAdd = max(0.005, _GroundMistNoiseScale);
                    float2 windXZAdd = windVel.xz;
                    float windSpdAdd = length(windXZAdd);
                    float2 windDirAdd = (windSpdAdd > 0.05) ? (windXZAdd / windSpdAdd) : float2(0.85, 0.5268);
                    float2 windPerpAdd = float2(-windDirAdd.y, windDirAdd.x);
                    float alongAdd = dot(spMid.xz, windDirAdd);
                    float crossAdd = dot(spMid.xz, windPerpAdd);
                    float gAlongAdd = lerp(0.56, 0.36, saturate(windSpdAdd / 5.5));
                    float gAdvAdd = _Time.y * max(0.0, _DriftSpeed) * gScaleAdd * max(0.85, windSpdAdd) * gAlongAdd * 1.15;
                    float gVeilAdd = tex3Dlod(_FogVolume3D, float4(
                        crossAdd * gScaleAdd * 0.85 + (bMacro.g - 0.5) * 0.14,
                        alongAdd * gScaleAdd * gAlongAdd - gAdvAdd,
                        spMid.y * gScaleAdd * 0.78,
                        0.85)).g;
                    float billow = lerp(bMacro.g, smoothstep(0.18, 0.84, gVeilAdd), saturate(_GroundMistContrast * 0.85));

                    float localGY = _BaseHeight, hasS = 0.0;
                    float roofExp = (_UseRoofOcclusion > 0.5 && tMid < 24.0)
                        ? VRCRain_SampleOverheadHeightAndExposure(spMid, localGY, hasS)
                        : 1.0;
                    float hAbove = lerp(max(0.0, spMid.y - _BaseHeight), max(0.0, spMid.y - localGY), hasS);
                    float mistBoost = 0.48 + 0.72 * exp(-hAbove / max(0.45, _GroundMistHeight * 1.4)) * roofExp;
                    float roofMod = lerp(1.0 - _IndoorSuppress * 0.65, 1.0, roofExp);
                    float camTrans = exp(-_FogDensity * 0.45 * weatherFactor * tMid);

                    float3 toLightDir = normalize(toLight + float3(0.0, 1e-5, 0.0));
                    float fwdPhase = lerp(0.70, 1.42, pow(saturate(dot(rayDir, toLightDir) * 0.5 + 0.5), 3.0));

                    float scatter = integral * edgeFade * mistBoost * roofMod * camTrans * fwdPhase * densityScale * _PointLightHaloStrength * (0.82 + 0.32 * billow) * 0.42;
                    float3 haloCol = _LightColor0.rgb * scatter;
                    haloCol = haloCol / (1.0 + haloCol * 0.65);
                    return half4(haloCol, 0.0);
                #else
                    return half4(0.0, 0.0, 0.0, 0.0);
                #endif
            }
            ENDCG
        }
    }
}
