Shader "VRCRain/Particle/RainStreak"
{
    Properties
    {
        [Header(Houdini V8 Optical 4 Variant Rain Atlases)]
        [NoScaleOffset] _FocusTex ("4-Variant Slender Optical Streaks (RG:Normal B:Caustic A:Mask)", 2D) = "white" {}
        [NoScaleOffset] _BokehTex ("4-Variant Airy Aperture Bokeh (RG:Normal B:Ring A:Mask)", 2D) = "white" {}
        [NoScaleOffset] _VolumeNoise3D ("3D Wind Gust & Glimmer Volume", 3D) = "gray" {}
        [Toggle] _FlipStreakV ("Flip Head/Tail Along Streak V", Float) = 0.0
        [Toggle] _SwapStretchUV ("Align Texture V With Unity Stretch Velocity Axis (X)", Float) = 1.0

        [Header(Optical Appearance and Near DoF)]
        _TintColor ("Rain Base Tint & Opacity", Color) = (0.88, 0.94, 1.0, 0.62)
        _FakeDoFDistance ("Near Airy Bokeh DoF Distance (m)", Range(0.15, 2.5)) = 0.90
        _NearClipFade ("Eye Comfort Fade Distance (m)", Range(0.05, 1.5)) = 0.32
        _FarFadeDistance ("Max Draw Fade Distance (m)", Range(8.0, 80.0)) = 38.0
        _SoftParticleFade ("Soft Particle Depth InvFade", Range(0.1, 8.0)) = 2.6

        [Header(Real Scene Lighting and Contrast Backlighting)]
        _RefractionSpread ("Background Lens Refraction Spread", Range(0.0, 0.08)) = 0.020
        _BacklightStrength ("Contrast-Preserving Backlight Gain", Range(0.0, 3.0)) = 1.25
        _BacklightContrast ("Scene Backlight Contrast Lift", Range(0.5, 2.5)) = 1.32
        _BacklightDesaturate ("Backlight Desaturation", Range(0.0, 1.0)) = 0.16
        _LightResponse ("Real Sky & 4-Point-Light Sparkle Response", Range(0.0, 3.0)) = 1.35
        _HeadCausticBoost ("Leading Meniscus Caustic Boost", Range(0.0, 3.0)) = 0.90

        [Header(3D Wind Gust Breakup and Scintillation Glimmer)]
        _GustBreakupAmount ("3D Wind Gust Density Breakup", Range(0.0, 1.0)) = 0.52
        _GustScale ("3D Gust World Scale", Range(0.01, 0.35)) = 0.085
        _GustSpeed ("3D Gust Drift Speed", Range(0.0, 3.0)) = 0.55
        _GlimmerIntensity ("3D Glimmer Scintillation", Range(0.0, 3.0)) = 0.95
        _GlimmerScale ("3D Glimmer World Scale", Range(0.05, 2.0)) = 0.45
        _GlimmerSpeed ("3D Glimmer Scroll Speed", Range(0.0, 5.0)) = 1.55

        [Header(Shelter and Lite Mode)]
        [Toggle] _UseRoofOcclusion ("Clip Under Overhead Roofs", Float) = 1.0
        [Toggle] _IgnoreUmbrellaShelter ("Ignore Umbrella Shelter (For Umbrella Rim Drops)", Float) = 0.0
        [Toggle(_VRCRAIN_NO_GRAB)] _DisableGrabRefraction ("Lite Mode: Skip Screen Grab Refraction", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        // Shared single screen grab across all rain streaks, eaves & splashes
        GrabPass { "_VRCRainGrabTexture" }

        Pass
        {
            Name "RainStreakForwardLit"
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

            sampler2D _FocusTex;
            sampler2D _BokehTex;
            sampler3D _VolumeNoise3D;

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture);
            #if defined(SOFTPARTICLES_ON)
                UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif

            float4 _TintColor;
            float _FlipStreakV;
            float _SwapStretchUV;
            float _FakeDoFDistance;
            float _NearClipFade;
            float _FarFadeDistance;
            float _SoftParticleFade;
            float _RefractionSpread;
            float _BacklightStrength;
            float _BacklightContrast;
            float _BacklightDesaturate;
            float _LightResponse;
            float _HeadCausticBoost;
            float _GustBreakupAmount;
            float _GustScale;
            float _GustSpeed;
            float _GlimmerIntensity;
            float _GlimmerScale;
            float _GlimmerSpeed;
            float _UseRoofOcclusion;
            float _IgnoreUmbrellaShelter;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 texcoord : TEXCOORD0; // xy: uv, z: StableRandom.x
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float4 grabPos : TEXCOORD2;
                float4 projPos : TEXCOORD3;
                float eyeDist : TEXCOORD4;
                float rnd : TEXCOORD5;
                UNITY_FOG_COORDS(6)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Per-pixel real scene lighting for falling raindrops:
            // Drops falling past streetlamps / VRCLV lights catch warm/cool jewel glints,
            // while drops in dark shadow stay naturally transparent & subtle instead of chalk-white!
            inline half3 VRCRain_EvalRaindropLighting(float3 worldPos, float3 N, float3 V, float caustic)
            {
                // 1. Directional sky/sun forward & side scattering
                float3 Ldir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-5, 0.0));
                float3 Hdir = normalize(Ldir + V);
                float specDir = pow(saturate(dot(N, Hdir)), 28.0);
                float backMie = pow(saturate(dot(-V, Ldir)), 3.0) * 0.45;
                half3 lit = _LightColor0.rgb * (specDir * 1.10 + backMie + 0.08);

                // 2. Real 4-Vertex-Light optical glints (ONLY when VERTEXLIGHT_ON is bound!)
                #if defined(VERTEXLIGHT_ON)
                    float4 toLightX = unity_4LightPosX0 - worldPos.x;
                    float4 toLightY = unity_4LightPosY0 - worldPos.y;
                    float4 toLightZ = unity_4LightPosZ0 - worldPos.z;
                    float4 distSq = max(0.04, toLightX * toLightX + toLightY * toLightY + toLightZ * toLightZ);
                    float4 atten = 1.0 / (1.0 + distSq * unity_4LightAtten0);

                    [unroll]
                    for (int k = 0; k < 4; k++)
                    {
                        float3 Lk = normalize(float3(toLightX[k], toLightY[k], toLightZ[k]));
                        float3 Hk = normalize(Lk + V);
                        float sp = pow(saturate(dot(N, Hk)), 22.0);
                        // Raindrops scatter nearby lamp light both via refraction (omni glow) and specular rim!
                        lit += unity_LightColor[k].rgb * (atten[k] * (0.48 + sp * 1.85) * (0.55 + 0.85 * caustic));
                    }
                #endif

                // 3. VRC Light Volumes 3D baked radiance + dynamic VRCLV point/spot lights (or Unity Light Probes!)
                float3 localIrr = VRCRain_SampleLocalSceneRadiance(worldPos);
                float3 vrclvDyn = VRCRain_EvalVRCLV_DynamicLights(worldPos, V, 0.48, 8u);
                lit += localIrr * (0.36 + 0.58 * caustic) + vrclvDyn * (0.65 + 0.95 * caustic);

                // 4. Subtle Reflection Probe sky reflection + Synchronized CloudSky Storm Lightning Flash!
                float3 R = reflect(-V, N);
                half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, 1.5);
                half3 envCol = DecodeHDR(envSample, unity_SpecCube0_HDR);
                float fresnel = pow(1.0 - saturate(dot(N, V)), 2.2);

                float flashPwr = 0.0;
                float3 flashCol = VRCRain_EvalStormLightning(-V, flashPwr);
                lit += flashCol * (0.75 + 0.95 * caustic);

                return lit + envCol * (0.10 + 0.34 * fresnel);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(wp);
                o.worldPos = wp;

                // Select one of the 4 Houdini optical raindrop variants cleanly per particle!
                // NOTE: Unity ParticleSystemRenderMode.Stretch maps falling VELOCITY along texcoord.x and WIDTH along texcoord.y!
                float rnd = v.texcoord.z;
                float colIdx = floor(frac(rnd * 17.31) * 4.0);
                float acrossAxis = (_SwapStretchUV > 0.5) ? v.texcoord.y : v.texcoord.x;
                float alongAxis  = (_SwapStretchUV > 0.5) ? v.texcoord.x : v.texcoord.y;
                float uLocal = clamp(acrossAxis, 0.008, 0.992);
                float vLocal = (_FlipStreakV > 0.5) ? (1.0 - alongAxis) : alongAxis;
                o.uv = float2((colIdx + uLocal) * 0.25, clamp(vLocal, 0.004, 0.996));

                o.color = v.color;
                o.grabPos = ComputeGrabScreenPos(o.pos);
                o.projPos = ComputeScreenPos(o.pos);
                o.projPos.z = -mul(UNITY_MATRIX_V, float4(wp, 1.0)).z;
                o.eyeDist = max(0.01, o.projPos.z);
                o.rnd = rnd;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // 1. Tight subtle near-camera optical DoF (airy translucent shimmer ONLY < 1.35m, zero white smudges!)
                float bokehWeight = 1.0 - saturate((i.eyeDist - 0.45) / max(0.10, _FakeDoFDistance));
                bokehWeight = bokehWeight * bokehWeight;

                half4 sampFocus = tex2D(_FocusTex, i.uv);
                half4 sampBokeh = tex2D(_BokehTex, i.uv);
                half4 dropSample = lerp(sampFocus, half4(sampBokeh.rgb, sampBokeh.a * 0.55), bokehWeight * 0.78);

                // 2. Natural per-drop brightness hierarchy + 3D moving wind-gust density breakup!
                float dropVar = lerp(0.62, 1.0, frac(i.rnd * 37.13));
                float3 windVel = VRCRain_GetWindVelocity(float3(1.6, 0.0, 0.8));
                float3 gustUVW = i.worldPos * _GustScale - float3(windVel.x, -3.5, windVel.z) * (_Time.y * _GustSpeed * _GustScale);
                float gustVal = tex3D(_VolumeNoise3D, gustUVW).r;
                float gustMod = lerp(1.0, smoothstep(0.08, 0.78, gustVal), _GustBreakupAmount);

                // 3. VR-comfortable near-lens fade + global weather gate (stops PS_EaveFallingDrops cleanly in Clear sky!)
                float weatherGate = saturate(VRCRain_GetIntensity(1.0) * 6.0);
                float nearFade = smoothstep(0.45, 0.45 + max(0.25, _NearClipFade), i.eyeDist);
                float farFade = 1.0 - saturate((i.eyeDist - _FarFadeDistance * 0.54) / max(1.0, _FarFadeDistance * 0.46));
                float alpha = dropSample.a * i.color.a * _TintColor.a * dropVar * gustMod * nearFade * farFade * weatherGate;

                // 4. Strict zero-penetration overhead roof & air-wall occlusion clip (zero rain poking through thin/curved ceilings!)
                if (_UseRoofOcclusion > 0.5)
                {
                    alpha *= (_IgnoreUmbrellaShelter > 0.5)
                        ? VRCRain_SampleAirRainBuildingOnly(i.worldPos)
                        : VRCRain_SampleAirRainExposure(i.worldPos);
                }

                #if defined(SOFTPARTICLES_ON)
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                    alpha *= saturate(_SoftParticleFade * (sceneZ - i.projPos.z));
                #endif

                if (alpha <= 0.003)
                {
                    discard;
                }

                // 5. Reconstruct camera-aligned 3D cylindrical water-drop normal
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp    = UNITY_MATRIX_V[1].xyz;
                float2 nxy = (dropSample.rg * 2.0 - 1.0);
                float nz = sqrt(saturate(1.0 - dot(nxy, nxy)));
                float3 N = normalize(camRight * nxy.x + camUp * nxy.y + V * nz);

                float3 skyTint = VRCRain_GetSkyTint(float3(0.84, 0.90, 0.98));
                float backlightBoost = VRCRain_GetBacklightBoost(1.0) * _BacklightStrength;

                // 6. Contrast-Preserving Optical Screen Backlighting & Refraction (Ultra tier; fast sky backlit in Balanced/VR Lite!)
                #if defined(_VRCRAIN_NO_GRAB)
                    half3 bgCol = skyTint * 0.42;
                    half bgLuma = dot(bgCol, half3(0.2126, 0.7152, 0.0722));
                #else
                    half3 bgCol = skyTint * 0.42;
                    half bgLuma = dot(bgCol, half3(0.2126, 0.7152, 0.0722));
                    if (VRCRain_GetQualityTier() < 0.5)
                    {
                        float2 lensOffset = nxy * _RefractionSpread / max(0.75, i.eyeDist * 0.34);
                        float2 grabUV = (i.grabPos.xy / max(1e-4, i.grabPos.w)) + lensOffset;
                        half3 rawBg = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRCRainGrabTexture, saturate(grabUV)).rgb;
                        bgLuma = dot(rawBg, half3(0.2126, 0.7152, 0.0722));
                        // Contrast-preserving optical lift: dark backgrounds stay subtly translucent, bright sky/lamps glow!
                        half liftedLuma = pow(max(0.001, bgLuma), 1.0 / max(0.4, _BacklightContrast));
                        bgCol = rawBg * (liftedLuma / max(0.001, bgLuma));
                        bgCol = lerp(bgCol, liftedLuma.xxx, _BacklightDesaturate);
                    }
                #endif

                // 7. V10 Garg & Nayar (SIGGRAPH 2006) Optical Rain Streak Shading:
                //    Real camera-shutter raindrops are translucent refractive cylinders whose brightness
                //    oscillates smoothly (dropSample.b) from aerodynamic oblate/prolate vibration and pops
                //    cleanly under real streetlamps / bright sky rather than chalk-white flat paint!
                half3 realLit = VRCRain_EvalRaindropLighting(i.worldPos, N, V, dropSample.b) * _LightResponse;
                float glimmer = VRCRain_SampleGlimmer(_VolumeNoise3D, i.worldPos, i.rnd, _GlimmerScale, _GlimmerSpeed);
                float oscPulse = pow(saturate(dropSample.b), 1.85);

                half3 refractedBody = (bgCol * 0.98 + skyTint * 0.05) * backlightBoost * (0.48 + 0.62 * dropSample.b);
                half3 oscCaustic    = (realLit * 0.85 + skyTint * (0.20 + 0.58 * bgLuma)) * (dropSample.b * _HeadCausticBoost);
                half3 crystalGlint  = (skyTint * 0.30 + realLit * 0.78) * (oscPulse * (0.42 + 0.85 * glimmer) * _HeadCausticBoost);
                half3 sparkle       = (skyTint * 0.32 + realLit * 0.68) * (dropSample.b * glimmer * _GlimmerIntensity) * (0.28 + bgLuma);

                // Translucent optical glass body: silky-quiet in dark shadow, jewel-bright when backlit or near lamps!
                half litLuma = dot(realLit, half3(0.2126, 0.7152, 0.0722));
                float opticalVis = lerp(0.30, 0.96, saturate(dropSample.b * 0.65 + litLuma * 0.62 + bgLuma * 0.44));
                float finalAlpha = saturate(alpha * opticalVis);

                half4 finalCol = half4((refractedBody + oscCaustic * 0.85 + crystalGlint * 0.55 + realLit * 0.24 + sparkle * 0.75) * _TintColor.rgb * i.color.rgb, finalAlpha);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
