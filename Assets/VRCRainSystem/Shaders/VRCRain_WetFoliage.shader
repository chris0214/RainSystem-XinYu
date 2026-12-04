Shader "VRCRain/Foliage/LitWetFoliage"
{
    Properties
    {
        [Header(Base Foliage PBR)]
        _Color ("Foliage Tint", Color) = (0.86, 0.94, 0.84, 1.0)
        _MainTex ("Leaf Albedo (RGB) Cutout Alpha (A)", 2D) = "white" {}
        [Normal] _BumpMap ("Leaf Vein Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Intensity", Range(0.0, 2.0)) = 0.85
        _Cutoff ("Alpha Cutout Threshold", Range(0.1, 0.9)) = 0.42
        _Glossiness ("Dry Leaf Smoothness", Range(0.0, 1.0)) = 0.24
        _Metallic ("Metallic", Range(0.0, 0.5)) = 0.0

        [Header(Storm Wind Sway and Raindrop Impact Patter)]
        _WindSwayStrength ("Storm Wind Branch Sway (m)", Range(0.0, 0.35)) = 0.11
        _WindFlutterFreq ("Leaf Wind Flutter Speed", Range(0.5, 6.0)) = 2.4
        _RainPatterStrength ("Raindrop Hit Leaf Tremor (m)", Range(0.0, 0.045)) = 0.014
        _RainPatterFreq ("Raindrop Patter Cadence", Range(4.0, 28.0)) = 15.0

        [Header(Rain Wetness Gloss and Backlit Translucency)]
        [Toggle] _UseRoofOcclusion ("Auto Dry & Still Under Roofs/Umbrellas", Float) = 1.0
        _WetDarkening ("Soaked Foliage Darkening", Range(0.35, 1.0)) = 0.62
        _WetSmoothness ("Soaked Leaf Specular Smoothness", Range(0.4, 0.96)) = 0.86
        _TranslucencyColor ("Backlit Subsurface Tint", Color) = (0.34, 0.52, 0.24, 1.0)
        _TranslucencyStrength ("Backlit Rain Glow Strength", Range(0.0, 1.5)) = 0.32

        [Header(Standalone Editor Fallback)]
        _FallbackRain ("Fallback Rain Intensity", Range(0.0, 1.0)) = 0.85
        _FallbackWetness ("Fallback Wetness", Range(0.0, 1.0)) = 0.90
    }

    SubShader
    {
        Tags
        {
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
            "IgnoreProjector" = "True"
        }
        LOD 250
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff vertex:vert fullforwardshadows addshadow
        #pragma target 3.0
        #pragma multi_compile_instancing

        #include "UnityCG.cginc"
        #include "Includes/VRCRain_Common.cginc"

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _BumpScale;
        half _Glossiness;
        half _Metallic;

        float _WindSwayStrength;
        float _WindFlutterFreq;
        float _RainPatterStrength;
        float _RainPatterFreq;

        float _UseRoofOcclusion;
        float _WetDarkening;
        float _WetSmoothness;
        fixed4 _TranslucencyColor;
        float _TranslucencyStrength;

        float _FallbackRain;
        float _FallbackWetness;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 worldPos;
            float3 worldNormal;
            float facing : VFACE;
            INTERNAL_DATA
        };

        void vert(inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;

            // Sway weight from Vertex Color R (if authored, else fallback to local height above pot/ground)
            float swayMask = saturate(max(v.color.r, saturate(v.vertex.y * 1.45)));
            float leafPhase = v.color.g * 19.37 + dot(wp.xz, float2(3.71, 5.13));

            float rainRate = VRCRain_GetIntensity(_FallbackRain);
            float exposure = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleBuildingRoofOnly(wp + float3(0.0, 0.12, 0.0)) : 1.0;

            // 1. Storm Wind Directional Lean + Gust Wave Flutter (indoor plants stay calm!)
            float3 windVel = VRCRain_GetWindVelocity(float3(1.8, 0.0, 0.8));
            float windMag = min(length(windVel.xz), 7.5);
            float windFactor = saturate(windMag * 0.22) * lerp(0.12, 1.0, exposure);

            float tWind = _Time.y * _WindFlutterFreq;
            float gustWave = 0.65 + 0.35 * sin(tWind * 0.72 + wp.x * 0.45 + wp.z * 0.38);
            float leafFlutter = sin(tWind * 2.15 + leafPhase) * 0.38 + cos(tWind * 3.40 - leafPhase * 1.3) * 0.22;

            float3 windDir = (windMag > 0.01) ? float3(windVel.x / windMag, 0.0, windVel.z / windMag) : float3(0.8, 0.0, 0.6);
            float3 worldDisp = windDir * (_WindSwayStrength * windFactor * (gustWave + leafFlutter * 0.55) * swayMask);

            // 2. High-Frequency Raindrop Impact Leaf Patter Tremor (sharp downward micro-jolts when fat drops hit!)
            float patterPulse1 = pow(0.5 + 0.5 * sin(_Time.y * _RainPatterFreq + leafPhase * 2.7), 10.0);
            float patterPulse2 = pow(0.5 + 0.5 * sin(_Time.y * (_RainPatterFreq * 1.37) + leafPhase * 4.3 + 1.9), 12.0);
            float patterHit = saturate(patterPulse1 + patterPulse2 * 0.85) * rainRate * exposure * swayMask;
            worldDisp.y -= patterHit * _RainPatterStrength;

            // Transform world-space displacement back into object space cleanly
            float3 objDisp = mul((float3x3)unity_WorldToObject, worldDisp);
            v.vertex.xyz += objDisp;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half3 n = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            if (IN.facing < 0.0)
            {
                n.z = -n.z;
            }

            float3 geomN = normalize(WorldNormalVector(IN, float3(0.0, 0.0, 1.0)));
            float exposure = (_UseRoofOcclusion > 0.5) ? VRCRain_SampleBuildingRoofNormal(IN.worldPos, geomN) : 1.0;
            float wetness = VRCRain_GetWetness(_FallbackWetness) * exposure;
            float rainRate = VRCRain_GetIntensity(_FallbackRain) * exposure;

            // Soaked foliage deepens into rich dark emerald and gets glossy specular rain sheen!
            half3 albedo = c.rgb * lerp(1.0h, (half)_WetDarkening, (half)wetness);
            half smoothness = lerp(_Glossiness, (half)_WetSmoothness, (half)saturate(wetness * 1.12));

            // Subtle backlit subsurface glow + storm lightning sparkle on wet leaves
            float3 V = normalize(_WorldSpaceCameraPos.xyz - IN.worldPos);
            float3 L = normalize(_WorldSpaceLightPos0.xyz);
            float backWrap = pow(saturate(dot(-V, L) * 0.5 + 0.5), 2.5);
            float flashPwr = 0.0;
            float3 flashCol = VRCRain_EvalStormLightning(reflect(-V, geomN), flashPwr);
            half3 sss = _TranslucencyColor.rgb * albedo * (_TranslucencyStrength * (0.28 + 0.72 * backWrap) * (0.65 + 0.35 * wetness))
                      + flashCol * (0.12 * wetness * saturate(rainRate + 0.35));

            o.Albedo = albedo;
            o.Normal = n;
            o.Metallic = _Metallic;
            o.Smoothness = smoothness;
            o.Emission = sss;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
    CustomEditor "VRCRain.Editor.VRCRainFoliageShaderGUI"
}
