Shader "VRCRain/Surface/LitWetSurface"
{
    Properties
    {
        [Header(Base Surface PBR)]
        _Color ("Base Color", Color) = (0.52, 0.53, 0.55, 1.0)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        [Normal] _BumpMap ("Surface Normal Map", 2D) = "bump" {}
        _BumpScale ("Surface Normal Scale", Range(0.0, 2.0)) = 1.0
        _Glossiness ("Dry Smoothness", Range(0.0, 1.0)) = 0.25
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0

        [Header(Rain System Textures)]
        [NoScaleOffset] _PuddleMaskTex ("Puddle Basin & Distortion Mask", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _PuddleWindNormal ("Puddle Micro Surface Normal", 2D) = "bump" {}
        [NoScaleOffset] _FlowRainArray ("Houdini 5-Layer Flow Texture2DArray", 2DArray) = "" {}
        [NoScaleOffset] _FlowMotionArray ("Houdini 5-Layer Optical Flow Motion Array (1K)", 2DArray) = "" {}
        _FlowMotionScale ("Optical Flow Warp Strength", Range(0.0, 1.5)) = 1.0

        [Header(Quality and Coordinate Mode)]
        [KeywordEnum(High, Lite)] _VRCRAIN_QUALITY ("Rain Shader Quality Tier", Float) = 0
        [Toggle] _UseLocalUV ("Moving Object Mode (Lock Rain to Mesh UV)", Float) = 0
        [Toggle] _UseRoofOcclusion ("Auto Dry Under Roofs (Depth Map)", Float) = 1.0
        _PuddleScale ("World Puddle Noise Scale", Range(0.01, 0.5)) = 0.095
        _PuddleCoverage ("Puddle Max Coverage", Range(0.0, 1.5)) = 0.68
        _PuddleSharpness ("Puddle Shoreline Sharpness", Range(1.0, 16.0)) = 8.5
        _SlopeCutoff ("Slope Puddle Cutoff (Normal Y)", Range(0.5, 0.98)) = 0.85
        _SlopeFalloff ("Slope Puddle Falloff", Range(0.02, 0.3)) = 0.08
        _WetDarkening ("Porous Surface Darkening", Range(0.2, 1.0)) = 0.44
        _PuddleTint ("Standing Puddle Water Tint", Color) = (0.05, 0.07, 0.09, 1.0)
        _PuddleTintStrength ("Puddle Water Opacity", Range(0.0, 1.0)) = 0.42

        [Header(Continuous Analytical Capillary Ripples and Wind)]
        _RippleTiling ("Rain Ripple World Cell Density", Range(0.2, 4.0)) = 1.45
        _RippleSpeed ("Rain Ripple Expansion Speed (Hz)", Range(0.1, 3.0)) = 0.85
        _RippleStrength ("Rain Ripple Normal Intensity", Range(0.0, 1.5)) = 0.24
        _RippleCrestHighlight ("Ripple Impact Glint Strength", Range(0.0, 1.5)) = 0.16
        _WindRippleTiling ("Wind Wave World Tiling", Range(0.1, 3.0)) = 0.85
        _WindRippleSpeed ("Wind Wave Scroll Speed", Range(0.05, 2.0)) = 0.35
        _WindRippleStrength ("Micro Surface Tension (0=Mirror Puddle)", Range(0.0, 0.08)) = 0.0

        [Header(Triplanar Wall Water Drips)]
        [Toggle] _EnableWallDrips ("Enable Wall & Pillar Drips", Float) = 1.0
        _DripScale ("Wall Drip World Scale", Range(0.2, 4.0)) = 1.25
        _DripSpeed ("Wall Drip Slide Speed", Range(0.05, 2.0)) = 0.42
        _DripStrength ("Wall Drip Normal Intensity", Range(0.0, 1.0)) = 0.38

        [Header(Editor Preview Fallbacks when Not in Play Mode)]
        _FallbackRain ("Preview Rain Intensity", Range(0.0, 1.0)) = 0.78
        _FallbackWetness ("Preview Surface Wetness", Range(0.0, 1.0)) = 0.88
        _FallbackPuddle ("Preview Puddle Depth", Range(0.0, 1.0)) = 0.78
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma shader_feature_local _VRCRAIN_QUALITY_HIGH _VRCRAIN_QUALITY_LITE

        #include "Includes/VRCRain_SurfaceWetness.cginc"

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _PuddleMaskTex;
        sampler2D _PuddleWindNormal;

        fixed4 _Color;
        half _BumpScale;
        half _Glossiness;
        half _Metallic;

        float _UseRoofOcclusion;
        float _UseLocalUV;
        float _PuddleScale;
        float _PuddleCoverage;
        float _PuddleSharpness;
        float _SlopeCutoff;
        float _SlopeFalloff;
        float _WetDarkening;
        fixed4 _PuddleTint;
        float _PuddleTintStrength;

        float _RippleTiling;
        float _RippleSpeed;
        float _RippleStrength;
        float _RippleCrestHighlight;
        float _WindRippleTiling;
        float _WindRippleSpeed;
        float _WindRippleStrength;

        float _EnableWallDrips;
        float _DripScale;
        float _DripSpeed;
        float _DripStrength;

        float _FallbackRain;
        float _FallbackWetness;
        float _FallbackPuddle;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half3 baseNormal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            half metallic = _Metallic;
            half smoothness = _Glossiness;
            half3 albedo = c.rgb;
            half3 rippleSparkle = half3(0.0, 0.0, 0.0);

            // Extract exact mesh TBN in world space BEFORE writing o.Normal
            float3 worldT = WorldNormalVector(IN, float3(1.0, 0.0, 0.0));
            float3 worldB = WorldNormalVector(IN, float3(0.0, 1.0, 0.0));
            float3 worldN = WorldNormalVector(IN, float3(0.0, 0.0, 1.0));

            VRCRainSurfaceInputs rIn;
            rIn.worldPos = IN.worldPos;
            rIn.localUV = IN.uv_MainTex;
            rIn.worldTangent = worldT;
            rIn.worldBitangent = worldB;
            rIn.worldGeomNormal = worldN;
            rIn.worldViewDir = _WorldSpaceCameraPos - IN.worldPos;

            rIn.localRainFallback = _FallbackRain;
            rIn.localWetnessFallback = _FallbackWetness;
            rIn.localPuddleFallback = _FallbackPuddle;
            rIn.useRoofOcclusion = _UseRoofOcclusion;
            rIn.useLocalUV = _UseLocalUV;

            rIn.puddleScale = _PuddleScale;
            rIn.puddleCoverage = _PuddleCoverage;
            rIn.puddleSharpness = _PuddleSharpness;
            rIn.slopeCutoff = _SlopeCutoff;
            rIn.slopeFalloff = _SlopeFalloff;
            rIn.wetDarkening = _WetDarkening;
            rIn.puddleTint = _PuddleTint.rgb;
            rIn.puddleTintStrength = _PuddleTintStrength;

            rIn.rippleTiling = _RippleTiling;
            rIn.rippleSpeed = _RippleSpeed;
            rIn.rippleStrength = _RippleStrength;
            rIn.rippleCrestHighlight = _RippleCrestHighlight;
            rIn.windRippleTiling = _WindRippleTiling;
            rIn.windRippleSpeed = _WindRippleSpeed;
            rIn.windRippleStrength = _WindRippleStrength;

            rIn.enableWallDrips = _EnableWallDrips;
            rIn.dripScale = _DripScale;
            rIn.dripSpeed = _DripSpeed;
            rIn.dripStrength = _DripStrength;

            VRCRain_ApplyWetnessAndPuddles(
                rIn,
                _PuddleMaskTex,
                _PuddleWindNormal,
                albedo,
                baseNormal,
                metallic,
                smoothness,
                rippleSparkle);

            o.Albedo = albedo;
            o.Normal = baseNormal;
            o.Metallic = metallic;
            o.Smoothness = smoothness;
            o.Emission = rippleSparkle;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Standard"
    CustomEditor "VRCRain.Editor.VRCRainSurfaceShaderGUI"
}
