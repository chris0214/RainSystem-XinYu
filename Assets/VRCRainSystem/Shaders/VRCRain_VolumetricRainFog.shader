Shader "VRCRain/Atmosphere/VolumetricRainFog"
{
    Properties
    {
        [Header(Houdini 64x64x64 3D Volumetric Rain Fog)]
        [NoScaleOffset] _FogVolume3D ("3D Storm Mist & Squall Volume", 3D) = "gray" {}

        [Header(Atmosphere Colors Mie and Point Light Volumetric Halos)]
        _FogColor ("Deep Rain Fog Base Color", Color) = (0.14, 0.21, 0.31, 1.0)
        _HorizonScatterColor ("Horizon Mist & Mie Scatter Color", Color) = (0.48, 0.59, 0.74, 1.0)
        _MieStrength ("Forward Light Mie Scatter Strength", Range(0.0, 2.5)) = 0.92
        _MieAnisotropy ("Mie Forward Phase (g)", Range(0.0, 0.85)) = 0.54
        _PointLightHaloStrength ("3D Volumetric Lamp Fog Halo Strength", Range(0.0, 4.0)) = 1.85

        [Header(Volumetric Density and Height Profile)]
        _FogDensity ("Master Volumetric Fog Density", Range(0.0, 0.20)) = 0.076
        _BaseHeight ("Ground Mist Base Height (m)", Range(-10.0, 10.0)) = 0.0
        _HeightFalloff ("Height Exponential Falloff", Range(0.005, 0.35)) = 0.034
        _StartDistance ("Near Clear Start Distance (m)", Range(0.0, 25.0)) = 1.8
        _MaxDistance ("Max Raymarch Distance (m)", Range(30.0, 250.0)) = 125.0
        _MaxOpacity ("Max Volumetric Fog Opacity", Range(0.0, 1.0)) = 0.94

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
            #pragma target 3.0
            #pragma multi_compile_instancing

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

            float _FogDensity;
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

                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(wp);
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

            // Soft velvety 3D volumetric 4-point-light mist halo scattering (Reinhard-clamped -> zero white-out!)
            inline float3 VRCRain_EvalFogPointHalos(float3 sp)
            {
                float4 dx = unity_4LightPosX0 - sp.x;
                float4 dy = unity_4LightPosY0 - sp.y;
                float4 dz = unity_4LightPosZ0 - sp.z;
                float4 distSq = max(1.2, dx * dx + dy * dy + dz * dz);
                float4 atten = 1.0 / (1.0 + distSq * (unity_4LightAtten0 * 1.85 + 0.16));
                float3 raw = unity_LightColor[0].rgb * atten.x
                           + unity_LightColor[1].rgb * atten.y
                           + unity_LightColor[2].rgb * atten.z
                           + unity_LightColor[3].rgb * atten.w;
                return raw / (1.0 + raw * 1.45);
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float rainRate = VRCRain_GetIntensity(_FallbackRain);
                float wetness  = VRCRain_GetWetness(_FallbackRain);
                float weatherFactor = saturate(rainRate * 0.96 + wetness * 0.14);
                float qTier = VRCRain_GetQualityTier();
                if (weatherFactor <= 0.005 || _FogDensity <= 1e-5 || qTier >= 1.5)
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
                float endDist = min(min(sceneWorldDist, boxDist), _MaxDistance);
                float effStartDist = lerp(_StartDistance, _StartDistance * 0.62, stormSurge);
                float startDist = min(effStartDist, endDist);
                float marchSpan = endDist - startDist;

                if (marchSpan <= 0.15)
                {
                    return half4(0.0, 0.0, 0.0, 1.0);
                }

                // 3D Wind & Sky Atmosphere Vectors
                float3 windVel = VRCRain_GetWindVelocity(float3(1.8, 0.0, 0.9));
                float windSquallBoost = saturate(length(windVel.xz) / 5.5);
                float effDensity = _FogDensity * (1.0 + stormSurge * 0.58);
                float effContrast = _NoiseContrast * (1.0 + stormSurge * 0.26 + windSquallBoost * 0.18);
                float3 skyTint = VRCRain_GetSkyTint(float3(0.76, 0.84, 0.96));
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 0.001, 0.0));

                float cosLight = dot(rayDir, lightDir);
                float miePhase = saturate(VRCRain_HGPhase(cosLight, _MieAnisotropy) * 4.5);
                float horizonFactor = exp(-abs(rayDir.y) * 4.6);

                float3 baseScatCol = _FogColor.rgb * skyTint;
                float3 horzScatCol = _HorizonScatterColor.rgb * skyTint;

                // V11 CloudSky / CloudSkyLite Synchronized Directional Storm Lightning Mist Flash!
                // Reinhard soft-clamped & directionally focused so lightning illuminates storm mist dramatically without whiteout!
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
                    float nextT = startDist + marchSpan * (u1 * u1 * 0.56 + u1 * 0.44);
                    float dt = max(0.05, nextT - prevT);
                    float sampleT = prevT + dt * jitter;
                    prevT = nextT;

                    float3 sp = rayOrigin + rayDir * sampleT;

                    // 1. Exponential height mist profile (lush heavy ground mist + tall storm cloud-veil)
                    float relH = max(0.0, sp.y - _BaseHeight);
                    float heightDens = exp(-relH * _HeightFalloff) * 0.76 + exp(-relH * (_HeightFalloff * 0.20)) * 0.24;

                    // 2. Smooth 3D Houdini Perlin-Worley storm mist + wind-slanted 3D rain-squall sheets!
                    float3 uvw1 = sp * _NoiseScale + windShiftBase;
                    float4 v1 = tex3Dlod(_FogVolume3D, float4(uvw1, 0.0));

                    // Slant squall lookup slightly with wind so distant volumetric rain curtains lean into the storm!
                    float3 slantP = float3(sp.x - windSlantXZ.x * relH, sp.y * 0.36, sp.z - windSlantXZ.y * relH);
                    float3 uvw2 = slantP * _SquallScale + windShiftSq;
                    float4 v2 = tex3Dlod(_FogVolume3D, float4(uvw2, 0.0));

                    float billow = saturate(v1.r * 0.52 + v2.g * 0.48 - (1.0 - v1.a) * 0.14);
                    float volMod = lerp(max(0.20, 1.0 - 0.56 * effContrast), 1.0 + 0.78 * effContrast, billow);

                    // 3. Crisp roof shelter suppression in near/mid range so pavilion interior stays clean!
                    float roofMod = 1.0;
                    if (_UseRoofOcclusion > 0.5 && sampleT < 22.0)
                    {
                        float expSky = VRCRain_SampleRoofExposure(sp);
                        float nearWeight = 1.0 - smoothstep(14.0, 22.0, sampleT);
                        roofMod = lerp(1.0, lerp(1.0 - _IndoorSuppress, 1.0, expSky), nearWeight);
                    }

                    // Smooth distance entry fade over first 4.2m..5.5m past startDist
                    float distEntry = saturate((sampleT - startDist) / lerp(5.5, 4.0, stormSurge));
                    float sigma = effDensity * weatherFactor * heightDens * volMod * roofMod * distEntry;

                    // 4. Cool moody storm fog + subtle velvety volumetric lamp mist halos
                    float hTint = saturate(1.0 - relH / 28.0);
                    float3 lampHalo = VRCRain_EvalFogPointHalos(sp) * (_PointLightHaloStrength * (0.65 + 0.45 * billow));
                    float3 stepCol = lerp(baseScatCol * 0.85, viewScatterCol * (0.90 + 0.32 * billow), hTint) + lampHalo;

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
    }
}
