Shader "VRCRain/Atmosphere/ParallaxRainShells"
{
    Properties
    {
        [Header(Houdini 22 Seamless Multi Streak Torrential Rain Cluster Sheet)]
        [NoScaleOffset] _RainSheetTex ("Tileable Multi-Streak Rain Sheet (RG:Normal B:Caustic A:Alpha)", 2D) = "black" {}
        [NoScaleOffset] _VolumeNoise3D ("3D Wind Gust & Squall Volume", 3D) = "gray" {}

        [Header(Torrential Density Parallax and Wind Shear)]
        _TintColor ("Rain Curtain Tint & Master Alpha", Color) = (0.84, 0.91, 1.0, 0.42)
        _ShellDensity ("Torrential Rain Shell Density", Range(0.0, 5.0)) = 1.85
        _HorizontalTiling ("Horizontal Sheet Repeat (True mm Rain Scale)", Range(8.0, 80.0)) = 36.0
        _VerticalTiling ("Vertical Sheet Repeat (True 20-40cm Streak Scale)", Range(6.0, 32.0)) = 15.0
        _FallSpeed ("Rain Sheet Fall Speed", Range(1.0, 12.0)) = 5.8
        _WindShearScale ("Wind Diagonal Shear Multiplier", Range(0.0, 1.5)) = 0.62
        _GustBreakup ("3D Storm Gust Wave Breakup", Range(0.0, 1.0)) = 0.54
        _SoftDepthFade ("Soft Geometry Depth Fade", Range(0.2, 6.0)) = 1.15

        [Header(Optical Lighting and Roof Shelter)]
        _LightResponse ("Sky, Local Lights & Lightning Response", Range(0.0, 3.0)) = 1.65
        _BacklightStrength ("Background Optical Transmission", Range(0.0, 3.0)) = 0.92
        _ShadowVisibility ("Dark Shadow Rain Subtlety", Range(0.05, 1.0)) = 0.34
        [Toggle] _UseRoofOcclusion ("Clip Under Overhead Roofs", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+8"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "ForceNoShadowCasting" = "True"
        }

        Pass
        {
            Name "ParallaxRainShellsForwardLit"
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #define VRCRAIN_ENABLE_VRCLV
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "Includes/VRCRain_Common.cginc"

            sampler2D _RainSheetTex;
            sampler3D _VolumeNoise3D;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float4 _TintColor;
            float _ShellDensity;
            float _HorizontalTiling;
            float _VerticalTiling;
            float _FallSpeed;
            float _WindShearScale;
            float _GustBreakup;
            float _SoftDepthFade;
            float _LightResponse;
            float _BacklightStrength;
            float _ShadowVisibility;
            float _UseRoofOcclusion;

            // 3 nested open vertical mid/far cylinders (r = 5.5m, 11.5m, 21.0m) centered at GroundSplashAnchor:
            // uv0.x: angular wrap U (0..1 around 360 deg), uv0.y: height01 (0=bottom, 1=top)
            // color.r: shellIndex01 (0.0 inner, 0.5 mid, 1.0 outer), color.g: circumferenceRatio (r / 21.0)
            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 uvAndShell : TEXCOORD0; // x: wrapU/capU, y: height01/capV, z: shellIndex01
                float3 worldPos : TEXCOORD1;
                float4 projPos : TEXCOORD2;
                float eyeDist : TEXCOORD3;
                float3 localOffset : TEXCOORD5; // local XZ offset from vanishing ray & height Y (for zenith canopy!)
                UNITY_FOG_COORDS(4)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            inline float4 VRCRain_Hash42Cap(float2 p)
            {
                float4 p4 = frac(float4(p.xyxy) * float4(0.1031, 0.1030, 0.0973, 0.1099));
                p4 += dot(p4, p4.wzxy + 33.33);
                return frac((p4.xxyz + p4.yzzw) * p4.zywx);
            }

            // Procedural oncoming foreshortened raindrops for the overhead zenith canopy planes!
            // Dead-center along the falling rain axis: crisp round dots rushing down from storm clouds.
            // Away from center: smoothly stretches radially into slender rain streaks matching the 5 cylinder walls!
            inline float VRCRain_EvalZenithRainLayer(
                float2 planeXZ, float2 radDir, float radStretch, float t, float freq, float seed, out float causticOut)
            {
                float2 st = planeXZ * freq;
                float2 id = floor(st);
                float2 gv = frac(st) - 0.5;
                float4 h = VRCRain_Hash42Cap(id + seed);

                float spd = lerp(1.6, 2.8, h.x);
                float cyc = t * spd + h.y * 13.7;
                float cycId = floor(cyc);
                float phase = frac(cyc);
                float4 hc = VRCRain_Hash42Cap(id + float2(cycId * 17.3, cycId * 29.1) + seed);

                // Subtle outward perspective drift as drops fall past the overhead canopy plane toward the eye!
                float2 dropCenter = (hc.xy - 0.5) * 0.62 + radDir * ((phase - 0.5) * radStretch * 0.24);
                float2 d = gv - dropCenter;

                // Project onto radial direction (foreshortened streak length) & tangential direction (slender width)
                float2 tangDir = float2(-radDir.y, radDir.x);
                float alongR = dot(d, radDir);
                float across = dot(d, tangDir);

                // Soft airy foreshortened raindrops overhead (NEVER sharp hyperspace spiderweb needles!)
                float halfW = lerp(0.013, 0.024, hc.z);
                float halfL = lerp(halfW * 1.15, 0.135, pow(radStretch, 1.35));
                float2 normD = float2(across / max(halfW, 1e-4), alongR / max(halfL, 1e-4));
                float r2 = dot(normD, normD);
                float dropMask = (1.0 - smoothstep(0.05, 1.0, r2));
                dropMask *= dropMask;

                float lifeEnv = smoothstep(0.0, 0.18, phase) * (1.0 - smoothstep(0.68, 1.0, phase));
                float brightVar = lerp(0.30, 0.95, hc.w);
                causticOut = dropMask * brightVar * (0.35 + 0.65 * saturate(1.0 - r2));
                return dropMask * lifeEnv * brightVar;
            }

            inline half3 VRCRain_EvalShellLighting(float3 worldPos, float3 V, float caustic)
            {
                float3 Ldir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-5, 0.0));
                float backMie = pow(saturate(dot(-V, Ldir)), 2.5) * 0.34;
                half3 lit = _LightColor0.rgb * (0.14 + backMie);

                #if defined(VERTEXLIGHT_ON)
                    float4 dx = unity_4LightPosX0 - worldPos.x;
                    float4 dy = unity_4LightPosY0 - worldPos.y;
                    float4 dz = unity_4LightPosZ0 - worldPos.z;
                    float4 distSq = max(0.65, dx * dx + dy * dy + dz * dz);
                    float4 atten = 1.0 / (1.0 + distSq * (unity_4LightAtten0 * 1.10 + 0.08));
                    [unroll]
                    for (int k = 0; k < 4; k++)
                    {
                        lit += unity_LightColor[k].rgb * (atten[k] * (0.45 + 0.72 * caustic));
                    }
                #endif

                // VRC Light Volumes 3D baked radiance + dynamic VRCLV point/spot lights (or Unity Light Probes!)
                float3 localIrr = VRCRain_SampleLocalSceneRadiance(worldPos);
                float3 vrclvDyn = VRCRain_EvalVRCLV_DynamicLights(worldPos, V, 0.45, 6u);
                lit += localIrr * (0.42 + 0.55 * caustic) + vrclvDyn * (0.68 + 0.82 * caustic);

                // Soft-clamped CloudSky / CloudSkyLite Storm Lightning Flash!
                float flashPwr = 0.0;
                float3 flashRaw = VRCRain_EvalStormLightning(-V, flashPwr);
                float3 flashCol = (flashRaw / (1.0 + flashRaw * 1.6)) * 0.65;
                lit += flashCol * (0.55 + 0.65 * caustic);

                return lit;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Camera-centered 5-shell concentric torrential rain walls (works identically in SceneView, Play Mode & VR!)
                // Shear along real-time wind vector so driving rain leans naturally into the gale!
                float3 localP = v.vertex.xyz;
                float3 windVel = VRCRain_GetWindVelocity(float3(5.6, 0.0, 2.5));
                float3 wp = _WorldSpaceCameraPos.xyz + localP;
                wp.xz -= windVel.xz * (localP.y * 0.045 * _WindShearScale);

                o.pos = UnityWorldToClipPos(wp);
                o.worldPos = wp;
                o.localOffset = localP;
                o.uvAndShell = float3(v.uv.x, v.uv.y, v.color.r);
                o.color = v.color;
                o.projPos = ComputeScreenPos(o.pos);
                o.eyeDist = max(0.1, -mul(UNITY_MATRIX_V, float4(wp, 1.0)).z);
                o.projPos.z = o.eyeDist;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float rainRate = VRCRain_GetIntensity(1.0);
                float densMul = VRCRain_GetRainDensityMul(1.0);
                float effDensity = rainRate * _ShellDensity * densMul;
                if (effDensity <= 0.02)
                {
                    discard;
                }

                // Per-pixel strict zero-penetration overhead roof & air-wall occlusion (ZERO rain sheets leak under thin/curved ceilings!)
                float roofExp = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleAirRainExposure(i.worldPos) : 1.0;
                if (roofExp <= 0.01)
                {
                    discard;
                }

                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 windVel = VRCRain_GetWindVelocity(float3(5.6, 0.0, 2.5));

                float rawMask = 0.0;
                float caustic = 0.0;
                float shellWeight = 0.5;
                float angleFade = 1.0;
                float nearFade = 1.0;

                if (i.color.b < 0.5)
                {
                    // =========================================================================
                    // AIRY OVERHEAD ZENITH RAIN CANOPY (2 sparse gentle layers, 75%+ sky breathing room!)
                    // Smoothly bridges overhead without any sky hole OR creepy dense spiderweb needles!
                    // =========================================================================
                    if (i.uvAndShell.z > 0.55)
                    {
                        discard;
                    }
                    float lookUpAlign = saturate(-V.y);
                    float zenithIn = smoothstep(0.36, 0.72, lookUpAlign);
                    float2 normCap = (i.uvAndShell.xy - 0.5) * 2.0;
                    float radFade = 1.0 - smoothstep(0.42, 0.95, length(normCap));
                    angleFade = zenithIn * radFade;
                    if (angleFade <= 0.005)
                    {
                        discard;
                    }

                    // Radial vector from exact wind-shifted rain vanishing point -> gentle foreshortened droplets
                    float2 radXZ = i.localOffset.xz;
                    float rDist = length(radXZ);
                    float2 radDir = (rDist > 1e-3) ? (radXZ / rDist) : float2(1.0, 0.0);
                    float capH = max(1.0, i.localOffset.y);
                    float radStretch = saturate(rDist / sqrt(rDist * rDist + capH * capH));

                    float2 planeCoord = i.localOffset.xz + _WorldSpaceCameraPos.xz * 0.35;
                    float2 rotCoord = float2(planeCoord.x * 0.80 - planeCoord.y * 0.60, planeCoord.x * 0.60 + planeCoord.y * 0.80);
                    float tCap = _Time.y * (_FallSpeed * 0.30) * lerp(0.78, 1.22, rainRate);

                    // Sparse natural spacing (~4x airier than before!) so sky clouds shine cleanly through
                    float baseFreq = 4.6 / max(2.2, capH * 0.45);
                    float cA = 0.0, cB = 0.0;
                    float mA = VRCRain_EvalZenithRainLayer(planeCoord, radDir, radStretch, tCap, baseFreq, 17.3 + i.uvAndShell.z * 31.0, cA);
                    float layerBWeight = saturate((effDensity - 0.55) * 0.55) * 0.48;
                    float mB = VRCRain_EvalZenithRainLayer(rotCoord + float2(5.1, 8.7), radDir, radStretch, tCap * 1.24, baseFreq * 1.32, 63.9 + i.uvAndShell.z * 47.0, cB) * layerBWeight;

                    rawMask = saturate(mA + mB);
                    caustic = max(cA, cB * layerBWeight);
                    shellWeight = lerp(0.28, 0.16, saturate(i.uvAndShell.z * 1.8));
                    nearFade = smoothstep(1.2, 2.8, i.eyeDist);
                }
                else
                {
                    // =========================================================================
                    // 5-SHELL CONCENTRIC CYLINDRICAL RAIN CURTAINS (Early zenith fade + airy depth falloff!)
                    // Fades smoothly past 30-52 deg pitch so looking up NEVER stacks dense funnel walls!
                    // =========================================================================
                    float pitchFade = 1.0 - smoothstep(0.45, 0.78, abs(V.y));
                    float vFade = smoothstep(0.0, 0.10, i.uvAndShell.y) * (1.0 - smoothstep(0.76, 1.0, i.uvAndShell.y));
                    angleFade = pitchFade * vFade;
                    if (angleFade <= 0.005)
                    {
                        discard;
                    }

                    float shellIdx = i.uvAndShell.z;
                    float circumScale = max(0.095, i.color.g) * 2.20;
                    float uRepeats = max(4.0, floor(_HorizontalTiling * circumScale + 0.5));
                    float uBase = i.uvAndShell.x * uRepeats;
                    float vBase = i.uvAndShell.y * _VerticalTiling;

                    float t = _Time.y * _FallSpeed * lerp(0.78, 1.28, rainRate);
                    float2 uvA = float2(uBase + shellIdx * 0.37, vBase + t * (1.00 + shellIdx * 0.14));
                    float2 uvB = float2(uBase * 1.50 + 0.53 - shellIdx * 0.29, vBase * 1.35 + t * (1.38 + shellIdx * 0.18) + 0.41);

                    half4 sA = tex2D(_RainSheetTex, uvA);
                    half4 sB = tex2D(_RainSheetTex, uvB);

                    float layerBWeight = saturate((effDensity - 0.45) * 0.65) * 0.82;
                    float aA = sA.a;
                    float aB = sB.a * layerBWeight;
                    rawMask = saturate(aA + aB - 0.24 * aA * aB);
                    caustic = max(sA.b, sB.b * layerBWeight);
                    // Real atmospheric perspective: outer distant shells fade softly instead of sharp grey needles!
                    shellWeight = lerp(0.36, 0.15, shellIdx);
                    nearFade = smoothstep(0.95, 2.2, i.eyeDist);
                }

                // 3D moving wind-gust squall breakup so torrential rain sweeps in organic waves!
                float3 gustUVW = i.worldPos * 0.065 - float3(windVel.x, -4.5, windVel.z) * (_Time.y * 0.045);
                float gust = tex3D(_VolumeNoise3D, gustUVW).r;
                float gustMod = lerp(1.0, smoothstep(0.10, 0.82, gust), _GustBreakup);

                // Soft geometry depth fade so close shells NEVER hard-slice through wet tiles, roofs, or pillars!
                float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                float depthSoft = saturate(_SoftDepthFade * (sceneZ - i.eyeDist));

                float densityAlpha = min(effDensity * 0.34, 2.6) * lerp(0.88, 1.45, saturate((effDensity - 1.0) * 0.42));
                float alpha = rawMask * densityAlpha * gustMod * angleFade * nearFade * depthSoft * roofExp * shellWeight * _TintColor.a;
                if (alpha <= 0.004)
                {
                    discard;
                }

                float3 skyTint = VRCRain_GetSkyTint(float3(0.76, 0.85, 0.96));
                float backBoost = VRCRain_GetBacklightBoost(1.10) * _BacklightStrength;
                half3 realLit = VRCRain_EvalShellLighting(i.worldPos, V, caustic) * _LightResponse;

                // Cinematic light/shadow contrast: quiet subtle threads in dark shadows, vivid backlit curtains under lamps!
                half litLuma = dot(realLit, half3(0.2126, 0.7152, 0.0722));
                float shadowGate = lerp(_ShadowVisibility, 1.0, saturate(litLuma * 1.20 + caustic * 0.28));
                half3 col = (skyTint * (0.20 + 0.32 * caustic) * backBoost * shadowGate + realLit * (0.56 + 0.42 * caustic)) * _TintColor.rgb;
                float finalAlpha = saturate(alpha * lerp(0.56, 1.05, saturate(litLuma * 1.15 + 0.24)));
                half4 finalCol = half4(col, finalAlpha);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }

        // =========================================================================
        // PASS 2 (v1.5.0): REAL-TIME UNITY POINT & SPOT LIGHT BACKLIT RAIN CURTAINS!
        // Lights up falling rain sheets vividly right around every real-time streetlamp / neon light!
        // =========================================================================
        Pass
        {
            Name "ParallaxRainShellsPointSpotAdd"
            Tags { "LightMode" = "ForwardAdd" }
            Blend SrcAlpha One
            ColorMask RGB
            Cull Off
            ZWrite Off

            CGPROGRAM
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma target 3.5
            #pragma multi_compile_fwdadd
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "Includes/VRCRain_Common.cginc"

            sampler2D _RainSheetTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float4 _TintColor;
            float _ShellDensity;
            float _HorizontalTiling;
            float _VerticalTiling;
            float _FallSpeed;
            float _WindShearScale;
            float _SoftDepthFade;
            float _LightResponse;
            float _UseRoofOcclusion;

            struct appdataAdd
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2fAdd
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 uvAndShell : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float4 projPos : TEXCOORD2;
                float eyeDist : TEXCOORD3;
                UNITY_FOG_COORDS(4)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fAdd vertAdd(appdataAdd v)
            {
                v2fAdd o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fAdd, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 localP = v.vertex.xyz;
                float3 windVel = VRCRain_GetWindVelocity(float3(5.6, 0.0, 2.5));
                float3 wp = _WorldSpaceCameraPos.xyz + localP;
                wp.xz -= windVel.xz * (localP.y * 0.045 * _WindShearScale);

                o.pos = UnityWorldToClipPos(wp);
                o.worldPos = wp;
                o.uvAndShell = float3(v.uv.x, v.uv.y, v.color.r);
                o.color = v.color;
                o.projPos = ComputeScreenPos(o.pos);
                o.eyeDist = max(0.1, -mul(UNITY_MATRIX_V, float4(wp, 1.0)).z);
                o.projPos.z = o.eyeDist;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 fragAdd(v2fAdd i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Skip Directional lights (in ForwardBase), overhead zenith caps, and VR Lite tier!
                float rainRate = VRCRain_GetIntensity(1.0);
                float densMul = VRCRain_GetRainDensityMul(1.0);
                float effDensity = rainRate * _ShellDensity * densMul;
                if (_WorldSpaceLightPos0.w < 0.5 || i.color.b < 0.5 || effDensity <= 0.02 || VRCRain_GetQualityTier() >= 1.5)
                {
                    discard;
                }

                // Evaluate Unity real-time Point / Spot attenuation early & discard pixels outside light radius!
                float att = 0.0;
                #if defined(SPOT)
                    float4 lc = mul(unity_WorldToLight, float4(i.worldPos, 1.0));
                    if (lc.z > 0.0)
                    {
                        float2 cuv = lc.xy / max(lc.w, 1e-4) + 0.5;
                        if (all(cuv >= 0.0) && all(cuv <= 1.0))
                        {
                            att = tex2Dlod(_LightTexture0, float4(cuv, 0.0, 0.0)).w
                                * tex2Dlod(_LightTextureB0, float4(dot(lc.xyz, lc.xyz).xx, 0.0, 0.0)).r;
                        }
                    }
                #elif defined(POINT)
                    float3 lc = mul(unity_WorldToLight, float4(i.worldPos, 1.0)).xyz;
                    float r2 = dot(lc, lc);
                    if (r2 < 1.0)
                    {
                        att = tex2Dlod(_LightTexture0, float4(r2.xx, 0.0, 0.0)).r;
                    }
                #elif defined(POINT_COOKIE)
                    float3 lc = mul(unity_WorldToLight, float4(i.worldPos, 1.0)).xyz;
                    float r2 = dot(lc, lc);
                    if (r2 < 1.0)
                    {
                        att = tex2Dlod(_LightTextureB0, float4(r2.xx, 0.0, 0.0)).r * texCUBE(_LightTexture0, lc).w;
                    }
                #endif

                if (att <= 0.01)
                {
                    discard;
                }

                float roofExp = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleAirRainExposure(i.worldPos) : 1.0;
                if (roofExp <= 0.01)
                {
                    discard;
                }

                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float pitchFade = 1.0 - smoothstep(0.45, 0.78, abs(V.y));
                float vFade = smoothstep(0.0, 0.10, i.uvAndShell.y) * (1.0 - smoothstep(0.76, 1.0, i.uvAndShell.y));
                float angleFade = pitchFade * vFade;
                if (angleFade <= 0.005)
                {
                    discard;
                }

                float shellIdx = i.uvAndShell.z;
                float circumScale = max(0.095, i.color.g) * 2.20;
                float uRepeats = max(4.0, floor(_HorizontalTiling * circumScale + 0.5));
                float uBase = i.uvAndShell.x * uRepeats;
                float vBase = i.uvAndShell.y * _VerticalTiling;
                float t = _Time.y * _FallSpeed * lerp(0.78, 1.28, rainRate);
                float2 uvA = float2(uBase + shellIdx * 0.37, vBase + t * (1.00 + shellIdx * 0.14));
                half4 sA = tex2D(_RainSheetTex, uvA);

                float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                float depthSoft = saturate(_SoftDepthFade * (sceneZ - i.eyeDist));
                float nearFade = smoothstep(0.95, 2.2, i.eyeDist);
                float shellWeight = lerp(0.42, 0.18, shellIdx);
                float densityAlpha = min(effDensity * 0.36, 2.4);

                float alpha = sA.a * densityAlpha * angleFade * nearFade * depthSoft * roofExp * shellWeight * _TintColor.a;
                if (alpha <= 0.004)
                {
                    discard;
                }

                // Backlit lamp gleam along rain streak caustics!
                float3 L = normalize(_WorldSpaceLightPos0.xyz - i.worldPos + float3(0.0, 1e-5, 0.0));
                float fwdScatter = lerp(0.65, 1.45, pow(saturate(dot(-V, L) * 0.5 + 0.5), 2.0));
                half3 litCol = _LightColor0.rgb * (att * fwdScatter * (0.48 + 0.85 * sA.b) * _LightResponse * 0.62);
                litCol = litCol / (1.0 + litCol * 0.55);
                half4 addCol = half4(litCol, saturate(alpha));
                UNITY_APPLY_FOG_COLOR(i.fogCoord, addCol, fixed4(0, 0, 0, 0));
                return addCol;
            }
            ENDCG
        }
    }
}
