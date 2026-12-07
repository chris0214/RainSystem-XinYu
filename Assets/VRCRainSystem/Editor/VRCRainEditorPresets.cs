#if UNITY_EDITOR
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Standalone Editor Weather Preset utility for VRCRainSystem.
    /// Applies calibrated Clear / Light Rain / Heavy Rain / Storm presets in Edit Mode and Play Mode.
    /// </summary>
    public static class VRCRainEditorPresets
    {
        private const string MatDir = "Assets/VRCRainSystem/Materials";

        [MenuItem("Tools/VRCRain/天气预设/晴朗", false, 40)]
        public static void ApplyClearPresetMenu()
        {
            ApplyEditorWeatherPreset(
                rain: 0.0f,
                wind: new Vector3(0.4f, 0f, 0.2f),
                skyTint: new Color(0.95f, 0.96f, 1.0f, 1f),
                backlight: 1.0f,
                skyExposure: 1.15f,
                curtainDensity: 0.0f,
                label: "晴朗");
        }

        [MenuItem("Tools/VRCRain/天气预设/细雨", false, 41)]
        public static void ApplyLightRainPresetMenu()
        {
            ApplyEditorWeatherPreset(
                rain: 0.35f,
                wind: new Vector3(0.8f, 0f, 0.4f),
                skyTint: new Color(0.80f, 0.86f, 0.95f, 1f),
                backlight: 1.05f,
                skyExposure: 1.02f,
                curtainDensity: 0.65f,
                label: "细雨");
        }

        [MenuItem("Tools/VRCRain/天气预设/大雨", false, 42)]
        public static void ApplyHeavyRainPresetMenu()
        {
            ApplyEditorWeatherPreset(
                rain: 0.78f,
                wind: new Vector3(1.8f, 0f, 0.9f),
                skyTint: new Color(0.72f, 0.80f, 0.92f, 1f),
                backlight: 1.20f,
                skyExposure: 0.90f,
                curtainDensity: 1.05f,
                label: "大雨");
        }

        [MenuItem("Tools/VRCRain/天气预设/暴雨", false, 43)]
        public static void ApplyStormPresetMenu()
        {
            ApplyEditorWeatherPreset(
                rain: 1.0f,
                wind: new Vector3(3.4f, 0f, 1.8f),
                skyTint: new Color(0.64f, 0.72f, 0.85f, 1f),
                backlight: 1.42f,
                skyExposure: 0.72f,
                curtainDensity: 1.35f,
                label: "暴雨");
        }

        public static void ApplyPresetByIndex(int index)
        {
            switch (index)
            {
                case 0: ApplyClearPresetMenu(); break;
                case 1: ApplyLightRainPresetMenu(); break;
                case 2: ApplyHeavyRainPresetMenu(); break;
                default: ApplyStormPresetMenu(); break;
            }
        }

        public static void ApplyEditorWeatherPreset(
            float rain, Vector3 wind, Color skyTint, float backlight,
            float skyExposure, float curtainDensity, string label)
        {
            VRCRainWeatherController ctrl = Object.FindObjectOfType<VRCRainWeatherController>();
            if (ctrl != null)
            {
                Undo.RecordObject(ctrl, "Apply VRCRain Preset " + label);
                ctrl.targetRainIntensity = rain;
                ctrl.rainDensityMultiplier = (rain > 0.9f) ? 2.35f : ((rain > 0.5f) ? 1.85f : 1.00f);
                ctrl.targetWindVelocity = wind;
                ctrl.targetSkyAmbientTint = skyTint;
                ctrl.targetBacklightBoost = backlight;
                if (EditorApplication.isPlaying)
                {
                    ctrl.SetWeatherState(rain, wind, skyTint, backlight);
                    ctrl.SetRainDensityMultiplier(ctrl.rainDensityMultiplier);
                }
                else
                {
                    UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                    EditorUtility.SetDirty(ctrl);
                    float eff = rain * ctrl.rainDensityMultiplier;
                    UpdateParticleVelocityAndRate(ctrl.rainStreakParticles, eff * ctrl.maxStreakEmission, wind, 0.78f, 1.24f);
                    UpdateParticleVelocityAndRate(ctrl.rainFineFieldParticles, eff * ctrl.maxFineFieldEmission, wind, 0.85f, 1.38f);
                    UpdateParticleVelocityAndRate(ctrl.rainJewelDropParticles, eff * ctrl.maxJewelDropEmission, wind, 0.72f, 1.18f);
                }
            }

            Material matSky = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_OvercastSkybox.mat");
            if (matSky != null && RenderSettings.skybox == matSky)
            {
                matSky.SetFloat("_Exposure", skyExposure);
                EditorUtility.SetDirty(matSky);
            }

            // NOTE: Never overwrite M_VRCRain_RoofDrip._CurtainDensity to 0 on Clear preset!
            // VRCRain_RoofDrip.shader automatically scales smoothly with global rainRate via _WeatherDensityLink,
            // so manual rain intensity sliders continue working seamlessly after clicking Clear!

            VRCRainSceneViewPreview.ForceRefreshNow();
            VRCRainSceneViewPreview.SyncPreviewParticlesNow();
            Debug.Log($"[VRCRain] Applied preset: {label} (Rain={rain:0.00}, DensMul={(ctrl != null ? ctrl.rainDensityMultiplier : 1f):0.00}, Wind=({wind.x:0.0},{wind.z:0.0}))");
        }

        private static void UpdateParticleVelocityAndRate(ParticleSystem ps, float rate, Vector3 wind, float minMul, float maxMul)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
            var vel = ps.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(wind.x * minMul, wind.x * maxMul);
            vel.z = new ParticleSystem.MinMaxCurve(wind.z * minMul, wind.z * maxMul);
        }
    }
}
#endif
