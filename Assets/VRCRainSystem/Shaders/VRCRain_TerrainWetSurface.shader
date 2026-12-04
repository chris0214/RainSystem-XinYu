Shader "VRCRain/Terrain/LitWetTerrain"
{
    Properties
    {
        [HideInInspector] _Control ("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3 ("Layer 3 (A)", 2D) = "white" {}
        [HideInInspector] _Splat2 ("Layer 2 (B)", 2D) = "white" {}
        [HideInInspector] _Splat1 ("Layer 1 (G)", 2D) = "white" {}
        [HideInInspector] _Splat0 ("Layer 0 (R)", 2D) = "white" {}
        [HideInInspector] [Normal] _Normal3 ("Normal 3 (A)", 2D) = "bump" {}
        [HideInInspector] [Normal] _Normal2 ("Normal 2 (B)", 2D) = "bump" {}
        [HideInInspector] [Normal] _Normal1 ("Normal 1 (G)", 2D) = "bump" {}
        [HideInInspector] [Normal] _Normal0 ("Normal 0 (R)", 2D) = "bump" {}
        [HideInInspector] [Gamma] _Metallic0 ("Metallic 0", Range(0.0, 1.0)) = 0.0
        [HideInInspector] [Gamma] _Metallic1 ("Metallic 1", Range(0.0, 1.0)) = 0.0
        [HideInInspector] [Gamma] _Metallic2 ("Metallic 2", Range(0.0, 1.0)) = 0.0
        [HideInInspector] [Gamma] _Metallic3 ("Metallic 3", Range(0.0, 1.0)) = 0.0
        [HideInInspector] _Smoothness0 ("Smoothness 0", Range(0.0, 1.0)) = 0.16
        [HideInInspector] _Smoothness1 ("Smoothness 1", Range(0.0, 1.0)) = 0.14
        [HideInInspector] _Smoothness2 ("Smoothness 2", Range(0.0, 1.0)) = 0.12
        [HideInInspector] _Smoothness3 ("Smoothness 3", Range(0.0, 1.0)) = 0.18
        _NormalScale0 ("Layer 0 Normal Scale", Range(0.0, 2.0)) = 1.0
        _NormalScale1 ("Layer 1 Normal Scale", Range(0.0, 2.0)) = 1.0
        _NormalScale2 ("Layer 2 Normal Scale", Range(0.0, 2.0)) = 1.0
        _NormalScale3 ("Layer 3 Normal Scale", Range(0.0, 2.0)) = 1.0

        [NoScaleOffset] _PuddleMaskTex ("Puddle Basin & Distortion Mask", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _PuddleWindNormal ("Puddle Micro Surface Normal", 2D) = "bump" {}
        [NoScaleOffset] _FlowRainArray ("Houdini 5-Layer Flow Texture2DArray", 2DArray) = "" {}
        [NoScaleOffset] _FlowMotionArray ("Houdini 5-Layer Optical Flow Motion Array (1K)", 2DArray) = "" {}
        _FlowMotionScale ("Optical Flow Warp Strength", Range(0.0, 1.5)) = 1.0

        [Toggle] _UseRoofOcclusion ("Auto Dry Under Roofs", Float) = 1.0
        _PuddleScale ("World Puddle Noise Scale", Range(0.01, 0.5)) = 0.085
        _PuddleCoverage ("Terrain Puddle Coverage", Range(0.0, 1.5)) = 0.72
        _PuddleSharpness ("Puddle Shoreline Sharpness", Range(1.0, 16.0)) = 8.5
        _SlopeCutoff ("Slope Puddle Cutoff (Normal Y)", Range(0.5, 0.98)) = 0.88
        _SlopeFalloff ("Slope Puddle Falloff", Range(0.02, 0.3)) = 0.08
        _WetDarkening ("Porous Soil/Stone Darkening", Range(0.2, 1.0)) = 0.44
        _WetSmoothness ("Damp Terrain Smoothness", Range(0.2, 0.98)) = 0.62
        _PuddleSmoothness ("Standing Puddle Smoothness", Range(0.5, 0.99)) = 0.98
        _PuddleFlatten ("Puddle Normal Flattening", Range(0.0, 1.0)) = 0.98
        _PuddleTint ("Standing Puddle Water Tint", Color) = (0.05, 0.07, 0.09, 1.0)
        _PuddleTintStrength ("Puddle Water Opacity", Range(0.0, 1.0)) = 0.34

        _RippleTiling ("Rain Ripple World Cell Density", Range(0.2, 4.0)) = 2.35
        _RippleSpeed ("Rain Ripple Speed (Hz)", Range(0.1, 3.0)) = 1.18
        _RippleStrength ("Rain Ripple Normal Strength", Range(0.0, 1.0)) = 0.34
        _RippleCrestHighlight ("Rain Ripple Grazing Highlight", Range(0.0, 1.0)) = 0.22
        _FootRippleStrength ("Footstep Puddle Wake Strength", Range(0.0, 2.0)) = 1.0
        _WindRippleTiling ("Wind Wave Tiling", Range(0.1, 6.0)) = 0.85
        _WindRippleSpeed ("Wind Wave Speed", Range(0.0, 3.0)) = 0.48
        _WindRippleStrength ("Micro Surface Tension (0=Mirror Puddle)", Range(0.0, 0.08)) = 0.0

        [Toggle] _EnableWallDrips ("Enable Sloped Hillside Runoff Streams", Float) = 1.0
        _DripDensity ("Hillside Flow Density", Range(0.0, 2.0)) = 1.0
        _FlowLayerBias ("Flow Tier Manual Offset (-4 to +4)", Range(-4.0, 4.0)) = 0.0
        _DripScale ("Hillside Droplet Size Scale", Range(0.2, 4.0)) = 0.90
        _DripAspect ("Vertical Streak Stretch", Range(0.3, 3.0)) = 1.0
        _DripSpeed ("Hillside Runoff Speed", Range(0.02, 1.0)) = 0.26
        _DripStrength ("Hillside Runoff Glossy Bump", Range(0.0, 2.0)) = 0.88
        _DripTrailDarken ("Wet Trail Darkening", Range(0.0, 1.0)) = 0.42
        _DripTrailGloss ("Wet Trail Specular Smoothness", Range(0.4, 0.99)) = 0.95
        _DripSlopeStart ("Minimum Slope Threshold (1 - Normal.y)", Range(0.0, 0.5)) = 0.08

        _LocalRainFallback ("Fallback Rain Intensity", Range(0.0, 1.0)) = 0.8
        _LocalWetnessFallback ("Fallback Wetness", Range(0.0, 1.0)) = 0.85
        _LocalPuddleFallback ("Fallback Puddle Depth", Range(0.0, 1.0)) = 0.75
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry-100"
            "RenderType" = "Opaque"
            "SplatCount" = "4"
        }
        LOD 250

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5
        #pragma multi_compile_instancing

        #include "UnityCG.cginc"
        #include "Includes/VRCRain_SurfaceWetness.cginc"

        sampler2D _Control;
        sampler2D _Splat0, _Splat1, _Splat2, _Splat3;
        sampler2D _Normal0, _Normal1, _Normal2, _Normal3;
        half _Metallic0, _Metallic1, _Metallic2, _Metallic3;
        half _Smoothness0, _Smoothness1, _Smoothness2, _Smoothness3;
        half _NormalScale0, _NormalScale1, _NormalScale2, _NormalScale3;

        sampler2D _PuddleMaskTex;
        sampler2D _PuddleWindNormal;

        float _UseRoofOcclusion;
        float _PuddleScale;
        float _PuddleCoverage;
        float _PuddleSharpness;
        float _SlopeCutoff;
        float _SlopeFalloff;
        float _WetDarkening;
        float _WetSmoothness;
        float _PuddleSmoothness;
        float _PuddleFlatten;
        float4 _PuddleTint;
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

        float _LocalRainFallback;
        float _LocalWetnessFallback;
        float _LocalPuddleFallback;

        struct Input
        {
            float2 uv_Control;
            float2 uv_Splat0;
            float2 uv_Splat1;
            float2 uv_Splat2;
            float2 uv_Splat3;
            float3 worldPos;
            float3 worldNormal;
            float3 viewDir;
            INTERNAL_DATA
        };

        // Unity Terrain patches omit vertex tangents -> construct exact standard Terrain tangent basis!
        void vert(inout appdata_full v)
        {
            v.tangent.xyz = cross(v.normal, float3(0.0, 0.0, 1.0));
            v.tangent.w = -1.0;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half4 splatCtrl = tex2D(_Control, IN.uv_Control);
            half weight = dot(splatCtrl, half4(1.0, 1.0, 1.0, 1.0));
            splatCtrl /= max(weight, 1e-4);

            half4 c0 = tex2D(_Splat0, IN.uv_Splat0);
            half4 c1 = tex2D(_Splat1, IN.uv_Splat1);
            half4 c2 = tex2D(_Splat2, IN.uv_Splat2);
            half4 c3 = tex2D(_Splat3, IN.uv_Splat3);

            half3 albedo = splatCtrl.r * c0.rgb + splatCtrl.g * c1.rgb + splatCtrl.b * c2.rgb + splatCtrl.a * c3.rgb;
            half metallic = dot(splatCtrl, half4(_Metallic0, _Metallic1, _Metallic2, _Metallic3));
            half smoothness = dot(splatCtrl, half4(_Smoothness0, _Smoothness1, _Smoothness2, _Smoothness3));

            half3 n0 = UnpackScaleNormal(tex2D(_Normal0, IN.uv_Splat0), _NormalScale0);
            half3 n1 = UnpackScaleNormal(tex2D(_Normal1, IN.uv_Splat1), _NormalScale1);
            half3 n2 = UnpackScaleNormal(tex2D(_Normal2, IN.uv_Splat2), _NormalScale2);
            half3 n3 = UnpackScaleNormal(tex2D(_Normal3, IN.uv_Splat3), _NormalScale3);
            half3 tangentNormal = normalize(splatCtrl.r * n0 + splatCtrl.g * n1 + splatCtrl.b * n2 + splatCtrl.a * n3);

            float3 geomWorldNormal  = normalize(WorldNormalVector(IN, float3(0.0, 0.0, 1.0)));
            float3 geomWorldTangent = normalize(WorldNormalVector(IN, float3(1.0, 0.0, 0.0)));
            float3 geomWorldBitang  = normalize(WorldNormalVector(IN, float3(0.0, 1.0, 0.0)));

            VRCRainSurfaceInputs rIn;
            rIn.worldPos = IN.worldPos;
            rIn.worldGeomNormal = geomWorldNormal;
            rIn.worldTangent = geomWorldTangent;
            rIn.worldBitangent = geomWorldBitang;
            rIn.worldViewDir = normalize(_WorldSpaceCameraPos.xyz - IN.worldPos);
            rIn.localUV = IN.uv_Control;
            rIn.useLocalUV = 0.0;
            rIn.useRoofOcclusion = _UseRoofOcclusion;
            rIn.puddleScale = _PuddleScale;
            rIn.puddleCoverage = _PuddleCoverage;
            rIn.puddleSharpness = _PuddleSharpness;
            rIn.slopeCutoff = _SlopeCutoff;
            rIn.slopeFalloff = _SlopeFalloff;
            rIn.wetDarkening = _WetDarkening;
            rIn.wetSmoothness = _WetSmoothness;
            rIn.puddleSmoothness = _PuddleSmoothness;
            rIn.puddleFlatten = _PuddleFlatten;
            rIn.puddleTint = _PuddleTint.rgb;
            rIn.puddleTintStrength = _PuddleTintStrength;
            rIn.rippleTiling = _RippleTiling;
            rIn.rippleSpeed = _RippleSpeed;
            rIn.rippleStrength = _RippleStrength;
            rIn.rippleCrestHighlight = _RippleCrestHighlight;
            rIn.footRippleStrength = _FootRippleStrength;
            rIn.windRippleTiling = _WindRippleTiling;
            rIn.windRippleSpeed = _WindRippleSpeed;
            rIn.windRippleStrength = _WindRippleStrength;
            rIn.enableWallDrips = _EnableWallDrips;
            rIn.dripDensity = _DripDensity;
            rIn.flowLayerBias = _FlowLayerBias;
            rIn.dripScale = _DripScale;
            rIn.dripAspect = _DripAspect;
            rIn.dripSpeed = _DripSpeed;
            rIn.dripStrength = _DripStrength;
            rIn.dripTrailDarken = _DripTrailDarken;
            rIn.dripTrailGloss = _DripTrailGloss;
            rIn.dripSlopeStart = _DripSlopeStart;
            rIn.localRainFallback = _LocalRainFallback;
            rIn.localWetnessFallback = _LocalWetnessFallback;
            rIn.localPuddleFallback = _LocalPuddleFallback;

            half3 rippleGlow;
            VRCRain_ApplyWetnessAndPuddles(
                rIn,
                _PuddleMaskTex,
                _PuddleWindNormal,
                albedo,
                tangentNormal,
                metallic,
                smoothness,
                rippleGlow);

            o.Albedo = albedo;
            o.Normal = tangentNormal;
            o.Metallic = metallic;
            o.Smoothness = smoothness;
            o.Emission = rippleGlow;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    Dependency "AddPassShader" = "Hidden/TerrainEngine/Splatmap/Standard-AddPass"
    Dependency "BaseMapShader" = "Hidden/TerrainEngine/Splatmap/Standard-Base"
    FallBack "Nature/Terrain/Standard"
    CustomEditor "VRCRain.Editor.VRCRainSurfaceShaderGUI"
}
