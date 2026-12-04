#if UNITY_EDITOR
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Unified, native-Unity-styled workspace for VRCRainSystem:
    /// Weather & Look controls, Eave Water Curtain line tool, and Scene Validator / Exporter.
    /// </summary>
    public class VRCRainControlPanelWindow : EditorWindow
    {
        public enum StudioTab
        {
            Weather = 0,
            EaveTool = 1,
            Validator = 2
        }

        private const string MatDir = "Assets/VRCRainSystem/Materials";
        private static readonly string[] TabTitles = { "天气与画面", "屋檐拉线", "体检与导出" };

        private static readonly GUIContent[] WeatherPresetItems =
        {
            new GUIContent("晴朗", "降雨强度 0.0，地面逐步晒干，关闭屋檐水帘。"),
            new GUIContent("细雨", "降雨强度 0.35，轻微斜风与稀疏雨帘。"),
            new GUIContent("大雨", "降雨强度 0.78，明显积水与完整水帘。"),
            new GUIContent("暴雨", "降雨强度 1.0，强斜风、高密度雨幕与雷暴。")
        };

        private static readonly GUIContent[] QualityTierItems =
        {
            new GUIContent("极致", "完整体积雾、视差雨幕与粒子上限（仅本地生效）。"),
            new GUIContent("均衡", "保持视觉主体并适度降低粒子与刷新开销（仅本地生效）。"),
            new GUIContent("VR 轻量", "关闭体积雾并大幅降低粒子负担，适配高帧率 VR（仅本地生效）。")
        };

        private static readonly string[] CloudSkyModeLabels =
        {
            "独立运行",
            "驱动 CloudSky / Lite",
            "跟随 CloudSky / Lite"
        };

        private StudioTab _activeTab = StudioTab.Weather;
        private Vector2 _scrollPos;

        private readonly VRCRainEaveToolDrawer _eaveDrawer = new VRCRainEaveToolDrawer();
        private readonly VRCRainValidatorDrawer _validatorDrawer = new VRCRainValidatorDrawer();

        private static GUIStyle _headerStyle;
        private static GUIStyle _bodyStyle;
        private static GUIStyle _footerStyle;

        private static GUIStyle HeaderStyle => _headerStyle ?? (_headerStyle = new GUIStyle { padding = new RectOffset(8, 8, 6, 4) });
        private static GUIStyle BodyStyle   => _bodyStyle   ?? (_bodyStyle   = new GUIStyle { padding = new RectOffset(6, 6, 2, 6) });
        private static GUIStyle FooterStyle => _footerStyle ?? (_footerStyle = new GUIStyle { padding = new RectOffset(8, 8, 5, 6) });

        private Material _matVolFog;
        private Material _matParallaxShells;
        private Material _matStreak;
        private Material _matJewel;
        private Material _matRoofDrip;
        private Material _matSplashSnap;
        private Material _matWall;
        private Material _matRoof;
        private Material _matCanopy;
        private Material _matPlaza;
        private Material _matSky;
        private Material _matUmbrellaRim;

        [MenuItem("Tools/VRCRain/控制面板", false, 1)]
        public static void OpenWindow()
        {
            OpenTab(StudioTab.Weather);
        }

        public static void OpenTab(StudioTab tab)
        {
            VRCRainControlPanelWindow win = GetWindow<VRCRainControlPanelWindow>("VRCRain");
            win.minSize = new Vector2(310f, 440f);
            win.SwitchTab(tab);
            win.Show();
        }

        private void SwitchTab(StudioTab tab)
        {
            if (_activeTab == StudioTab.EaveTool && tab != StudioTab.EaveTool)
            {
                _eaveDrawer.CancelPickMode();
            }
            _activeTab = tab;
            if (_activeTab == StudioTab.Validator)
            {
                _validatorDrawer.RunScan();
            }
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnEnable()
        {
            CacheMaterials();
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            _eaveDrawer.CancelPickMode();
        }

        private void OnFocus()
        {
            if (_activeTab == StudioTab.Validator)
            {
                _validatorDrawer.RunScan();
            }
        }

        private void OnSceneGUI(SceneView sv)
        {
            if (_activeTab == StudioTab.EaveTool)
            {
                _eaveDrawer.OnSceneGUI(sv, this);
            }
        }

        private void CacheMaterials()
        {
            _matVolFog         = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_VolumetricFog.mat");
            _matParallaxShells = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_ParallaxRainShells.mat");
            _matStreak         = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_Streak.mat");
            _matJewel          = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_JewelDrop.mat");
            _matRoofDrip       = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_RoofDrip.mat");
            _matSplashSnap     = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_SplashGroundSnap.mat");
            _matWall           = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_WallConcrete.mat")
                                 ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/VRCRainSystem/Presets/PolyHavenCC0/M_VRCRain_Preset_WetRedBrick.mat");
            _matRoof           = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_PavilionRoof.mat")
                                 ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/VRCRainSystem/Presets/PolyHavenCC0/M_VRCRain_Preset_WetMetalPlate.mat");
            _matCanopy         = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_MovingCanopy.mat")
                                 ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/VRCRainSystem/Presets/PolyHavenCC0/M_VRCRain_Preset_WetWoodDeck.mat");
            _matPlaza          = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_PlazaStone.mat")
                                 ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/VRCRainSystem/Presets/PolyHavenCC0/M_VRCRain_Preset_WetAsphalt.mat");
            _matSky            = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_OvercastSkybox.mat");
            _matUmbrellaRim    = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_UmbrellaRimCurtain.mat");
        }

        private static string DetectSkySystemLabel(VRCRainWeatherController ctrl)
        {
            Material sky = (ctrl != null && ctrl.linkedSkyMaterial != null) ? ctrl.linkedSkyMaterial : RenderSettings.skybox;
            if (sky == null) return "当前天空：未设置 Skybox";
            if (sky.HasProperty("_StormLightning") && sky.HasProperty("_WeatherPrecip"))
                return "当前天空：CloudSky 完整版（支持天气与闪电联动）";
            if (sky.HasProperty("_Cloud25DFormTex") && sky.HasProperty("_CloudCoverage"))
                return "当前天空：CloudSkyLite（支持云量/风速/色调联动）";
            return $"当前天空：{sky.name}（独立模式）";
        }

        private void OnGUI()
        {
            if (_matVolFog == null || _matRoofDrip == null || _matParallaxShells == null)
            {
                CacheMaterials();
            }

            VRCRainWeatherController ctrl = Object.FindObjectOfType<VRCRainWeatherController>();

            DrawTopHeader(ctrl);

            int nextTab = VRCRainEditorUI.DrawTabToolbar((int)_activeTab, TabTitles);
            if (nextTab != (int)_activeTab)
            {
                SwitchTab((StudioTab)nextTab);
            }

            EditorGUILayout.Space(4f);

            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * 0.38f, 96f, 138f);

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.BeginVertical(BodyStyle);

            switch (_activeTab)
            {
                case StudioTab.Weather:
                    DrawWeatherTab(ctrl);
                    break;
                case StudioTab.EaveTool:
                    _eaveDrawer.DrawGUI();
                    break;
                case StudioTab.Validator:
                    _validatorDrawer.DrawGUI();
                    break;
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();

            EditorGUIUtility.labelWidth = prevLabelWidth;

            if (_activeTab == StudioTab.Weather)
            {
                DrawBottomFooter();
            }
        }

        private void DrawTopHeader(VRCRainWeatherController ctrl)
        {
            EditorGUILayout.BeginHorizontal(HeaderStyle);
            GUILayout.Label("VRCRain", EditorStyles.boldLabel);
            GUILayout.Label("v1.3.4", VRCRainEditorUI.MiniMutedStyle);
            GUILayout.FlexibleSpace();

            if (ctrl != null)
            {
                if (GUILayout.Button(new GUIContent("选中主控", "在 Hierarchy 中选中场景里的 VRCRainWeatherController。"), EditorStyles.miniButtonLeft, GUILayout.Width(60f)))
                {
                    Selection.activeGameObject = ctrl.gameObject;
                    EditorGUIUtility.PingObject(ctrl.gameObject);
                }
                if (GUILayout.Button(new GUIContent("闪电", "立即触发一次雷暴闪电（支持编辑态与运行态）。"), EditorStyles.miniButtonMid, GUILayout.Width(42f)))
                {
                    if (EditorApplication.isPlaying) ctrl.TriggerLightningNow();
                    else VRCRainSceneViewPreview.TriggerEditorLightningPreview();
                }
                if (GUILayout.Button(new GUIContent("踩水", "在当前视角前方地面触发一次脚步踩水涟漪。"), EditorStyles.miniButtonRight, GUILayout.Width(42f)))
                {
                    Vector3 footPos = new Vector3(-4.5f, 0f, -6.0f);
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null && sv.camera != null)
                    {
                        Vector3 p = sv.camera.transform.position + sv.camera.transform.forward * 3.5f;
                        footPos = new Vector3(p.x, 0f, p.z);
                    }
                    if (EditorApplication.isPlaying) ctrl.SpawnFootstepRipple(footPos);
                    else VRCRainSceneViewPreview.SpawnEditorFootstepPreview(footPos);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawWeatherTab(VRCRainWeatherController ctrl)
        {
            // Compact Quick Strip
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Row 1: Weather Presets
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("天气预设", "一键切换已校准的晴朗/细雨/大雨/暴雨参数，编辑态与运行态均即时生效。"));
            int curPreset = ctrl != null ? VRCRainEditorUI.InferWeatherPresetIndex(ctrl.targetRainIntensity) : -1;
            int clickedPreset = VRCRainEditorUI.DrawSegmentedButtons(curPreset, WeatherPresetItems, 20f);
            if (clickedPreset >= 0)
            {
                VRCRainEditorPresets.ApplyPresetByIndex(clickedPreset);
            }
            EditorGUILayout.EndHorizontal();

            // Row 2: Quality Tier
            if (ctrl != null)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PrefixLabel(new GUIContent("本地画质", "单人本地性能档位，不会同步给房间其他玩家。"));
                int clickedTier = VRCRainEditorUI.DrawSegmentedButtons(ctrl.qualityTier, QualityTierItems, 20f);
                if (clickedTier >= 0)
                {
                    ApplyQualityTier(ctrl, clickedTier);
                }
                EditorGUILayout.EndHorizontal();
            }

            // Row 3: SceneView Preview Toggles
            EditorGUILayout.Space(2f);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("视口预览", "仅作用于 Unity 编辑态 Scene 视口，不修改场景资源。"));

            bool liveRain = GUILayout.Toggle(
                VRCRainSceneViewPreview.LiveRainEnabled,
                new GUIContent("雨滴", "在编辑态 Scene 视口实时预览下落雨滴粒子。"),
                EditorStyles.miniButtonLeft, GUILayout.Height(19f));
            if (liveRain != VRCRainSceneViewPreview.LiveRainEnabled)
                VRCRainSceneViewPreview.LiveRainEnabled = liveRain;

            bool liveOcc = GUILayout.Toggle(
                VRCRainSceneViewPreview.IsEnabled,
                new GUIContent("遮挡", "在编辑态实时刷新顶视屋顶遮挡深度图。"),
                EditorStyles.miniButtonMid, GUILayout.Height(19f));
            if (liveOcc != VRCRainSceneViewPreview.IsEnabled)
                VRCRainSceneViewPreview.IsEnabled = liveOcc;

            bool hudOn = GUILayout.Toggle(
                VRCRainSceneViewPreview.SceneHudEnabled,
                new GUIContent("悬浮条", "在 Scene 视口左下角显示紧凑快捷切换栏。"),
                EditorStyles.miniButtonRight, GUILayout.Height(19f));
            if (hudOn != VRCRainSceneViewPreview.SceneHudEnabled)
                VRCRainSceneViewPreview.SceneHudEnabled = hudOn;

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            // 1. Base Weather & Wind (Default Open)
            if (VRCRainEditorUI.DrawSectionHeader("WeatherBase", "基础天气与风场", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (ctrl == null)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField("当前场景未找到雨天主控。", VRCRainEditorUI.WordWrapMiniStyle);
                    if (GUILayout.Button("去体检添加", EditorStyles.miniButton, GUILayout.Width(76f)))
                    {
                        SwitchTab(StudioTab.Validator);
                    }
                    EditorGUILayout.EndHorizontal();
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    float rain = EditorGUILayout.Slider(new GUIContent("降雨强度", "全局降雨强度（0 = 晴朗，1 = 最大暴雨）。"), ctrl.targetRainIntensity, 0f, 1f);
                    float densMul = EditorGUILayout.Slider(new GUIContent("密度倍率", "整体雨滴粒子与雨幕密度缩放（0.2 ~ 4.0x）。"), ctrl.rainDensityMultiplier, 0.2f, 4.0f);
                    Vector2 windXZ = VRCRainEditorUI.DrawCompactVector2Row(
                        new GUIContent("水平风速", "X/Z 方向斜风速度（m/s），同步驱动雨丝、水帘与树叶摆动。"),
                        "X", ctrl.targetWindVelocity.x, "Z", ctrl.targetWindVelocity.z);
                    windXZ.x = Mathf.Clamp(windXZ.x, -12f, 12f);
                    windXZ.y = Mathf.Clamp(windXZ.y, -12f, 12f);
                    Color skyTint = EditorGUILayout.ColorField(new GUIContent("环境色调", "雨天冷暖氛围着色。"), ctrl.targetSkyAmbientTint);
                    float backlight = EditorGUILayout.Slider(new GUIContent("逆光增益", "雨滴受背景光和路灯照亮的亮度增益。"), ctrl.targetBacklightBoost, 0.2f, 2.5f);
                    bool useOcc = EditorGUILayout.Toggle(new GUIContent("屋顶防漏雨", "启用顶视深度图，使室内屋顶下方自动保持干燥且无雨滴穿透。"), ctrl.useOverheadOcclusion);
                    bool netSync = EditorGUILayout.Toggle(new GUIContent("多人同步", "通过 Udon 手动同步在房间内共享天气预设、风速与手动闪电。"), ctrl.syncWeatherOverNetwork);

                    float streakMax = ctrl.maxStreakEmission;
                    float fineMax = ctrl.maxFineFieldEmission;
                    float jewelMax = ctrl.maxJewelDropEmission;

                    EditorGUILayout.Space(2f);
                    bool showAdvanced = VRCRainEditorUI.DrawSubFoldout("WeatherAdv", "雨幕与粒子发射上限", false);
                    if (showAdvanced)
                    {
                        EditorGUI.indentLevel++;
                        streakMax = EditorGUILayout.Slider(new GUIContent("主雨丝上限", "近景主雨丝粒子最大发射速率。"), ctrl.maxStreakEmission, 1000f, 24000f);
                        fineMax   = EditorGUILayout.Slider(new GUIContent("细雨簇上限", "14 连细雨簇体积粒子最大发射速率。"), ctrl.maxFineFieldEmission, 1000f, 16000f);
                        jewelMax  = EditorGUILayout.Slider(new GUIContent("晶钻滴上限", "近景短晶钻水滴粒子最大发射速率。"), ctrl.maxJewelDropEmission, 500f, 10000f);
                        EditorGUI.indentLevel--;
                    }

                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(ctrl, "Edit VRCRain Weather");
                        ctrl.targetRainIntensity = rain;
                        ctrl.rainDensityMultiplier = densMul;
                        ctrl.targetWindVelocity = new Vector3(windXZ.x, 0f, windXZ.y);
                        ctrl.targetSkyAmbientTint = skyTint;
                        ctrl.targetBacklightBoost = backlight;
                        ctrl.useOverheadOcclusion = useOcc;
                        ctrl.syncWeatherOverNetwork = netSync;
                        ctrl.maxStreakEmission = streakMax;
                        ctrl.maxFineFieldEmission = fineMax;
                        ctrl.maxJewelDropEmission = jewelMax;
                        if (EditorApplication.isPlaying)
                        {
                            ctrl.SetWeatherState(rain, ctrl.targetWindVelocity, skyTint, backlight);
                            ctrl.SetRainDensityMultiplier(densMul);
                            ctrl.SetRoofOcclusionEnabled(useOcc);
                        }
                        else
                        {
                            UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                            EditorUtility.SetDirty(ctrl);
                            VRCRainSceneViewPreview.ForceRefreshNow();
                            VRCRainSceneViewPreview.SyncPreviewParticlesNow();
                        }
                    }

                    if (showAdvanced)
                    {
                        EditorGUI.indentLevel++;
                        if (_matParallaxShells != null)
                        {
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_ShellDensity", "视差雨幕密度", 0.0f, 4.0f, "GPU 五层暴雨视差雨幕密度（零 CPU 粒子开销）。");
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_FallSpeed", "雨幕下落速度", 0.8f, 8.0f, "视差雨幕贴图滚动速度。");
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_GustBreakup", "阵风起伏", 0.0f, 1.0f, "3D 风阵造成的雨幕疏密波动。");
                        }
                        if (_matSky != null)
                        {
                            VRCRainEditorUI.DrawMatSlider(_matSky, "_Exposure", "天空盒曝光", 0.3f, 1.5f, "内置阴雨天空盒曝光亮度。");
                        }
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 2. CloudSky Bridge & Lightning
            if (ctrl != null && VRCRainEditorUI.DrawSectionHeader("CloudSky", "天空联动与闪电", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(DetectSkySystemLabel(ctrl), VRCRainEditorUI.MiniMutedStyle);
                EditorGUILayout.Space(2f);

                EditorGUI.BeginChangeCheck();
                int syncMode = EditorGUILayout.Popup(new GUIContent("联动模式", "设置与 CloudSky / CloudSkyLite 的单向或独立运行方式。"), ctrl.cloudSkySyncMode, CloudSkyModeLabels);
                Material skyOverride = (Material)EditorGUILayout.ObjectField(new GUIContent("天空盒材质", "留空时自动读取当前场景 RenderSettings.skybox。"), ctrl.linkedSkyMaterial, typeof(Material), false);
                bool ltOn = EditorGUILayout.Toggle(new GUIContent("启用闪电", "在大雨/暴雨阶段自动触发多脉冲雷暴闪电，照亮雨雾与雨丝。"), ctrl.enableStormLightning);

                float ltInt = ctrl.stormLightningIntensity;
                float ltFreq = ctrl.stormLightningFrequency;
                Color ltCol = ctrl.stormLightningColor;
                if (ltOn)
                {
                    EditorGUI.indentLevel++;
                    ltInt = EditorGUILayout.Slider(new GUIContent("闪电强度", "闪电瞬间照亮雨雾、天空与雨丝的亮度倍率。"), ctrl.stormLightningIntensity, 0f, 2.5f);
                    ltFreq = EditorGUILayout.Slider(new GUIContent("触发频率", "雷暴闪电的平均触发频率（Hz）。"), ctrl.stormLightningFrequency, 0.04f, 0.6f);
                    ltCol = EditorGUILayout.ColorField(new GUIContent("闪电色调", "电浆闪光色温。"), ctrl.stormLightningColor);
                    EditorGUI.indentLevel--;
                }

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(ctrl, "Edit CloudSky & Lightning");
                    ctrl.cloudSkySyncMode = syncMode;
                    ctrl.linkedSkyMaterial = skyOverride;
                    ctrl.enableStormLightning = ltOn;
                    ctrl.stormLightningIntensity = ltInt;
                    ctrl.stormLightningFrequency = ltFreq;
                    ctrl.stormLightningColor = ltCol;
                    if (!EditorApplication.isPlaying)
                    {
                        UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                        EditorUtility.SetDirty(ctrl);
                        VRCRainSceneViewPreview.ForceRefreshNow();
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 3. Volumetric Fog & Raindrop Optics
            if ((_matVolFog != null || _matStreak != null) && VRCRainEditorUI.DrawSectionHeader("FogOptics", "体积雾与雨滴光学", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (_matVolFog != null)
                {
                    VRCRainEditorUI.DrawSubHeader("体积雨雾");
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_FogDensity", "雾浓度", 0.0f, 0.16f, "体积雨雾主消光密度。");
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_StartDistance", "起雾距离 (m)", 0.5f, 15.0f, "相机前方保持清晰的起始距离。");
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_MaxOpacity", "最大遮蔽", 0.1f, 0.98f, "远景雾气最高不透明度上限。");
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_NoiseContrast", "层次对比", 0.2f, 2.5f, "3D 翻涌雨雾的明暗体积感。");
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_PointLightHaloStrength", "路灯光晕", 0.0f, 1.5f, "点光源在雨雾中产生的丁达尔散射光晕。");
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_IndoorSuppress", "室内抑制", 0.0f, 1.0f, "进入屋顶下方后减弱雨雾的比例。");
                    VRCRainEditorUI.DrawMatColor(_matVolFog, "_FogColor", "雾主色", "近中景深层雨雾主色调。");
                    VRCRainEditorUI.DrawMatColor(_matVolFog, "_HorizonScatterColor", "地平散射", "天际线方向的散射提亮色。");
                }

                if (_matStreak != null)
                {
                    if (_matVolFog != null) VRCRainEditorUI.DrawDivider(4f);
                    VRCRainEditorUI.DrawSubHeader("雨滴光学");
                    VRCRainEditorUI.DrawMatAlphaSlider(_matStreak, "_TintColor", "主雨丝透明", "近景主雨丝粒子可见度。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_LightResponse", "灯光闪烁", 0.2f, 3.0f, "经过路灯与高亮背景时的折射闪亮强度。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_BacklightStrength", "逆光透射", 0.2f, 2.5f, "雨滴折射背后环境光的亮度权重。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_HeadCausticBoost", "水滴焦散", 0.0f, 2.5f, "雨滴下落形变产生的振荡焦散亮点。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_GustBreakupAmount", "阵风打散", 0.0f, 1.0f, "3D 风阵对雨丝空间分布的疏密调制。");
                    if (_matJewel != null)
                    {
                        VRCRainEditorUI.DrawMatAlphaSlider(_matJewel, "_TintColor", "晶钻滴透明", "近距离短晶钻雨滴的可见度。");
                        VRCRainEditorUI.DrawMatSlider(_matJewel, "_LightResponse", "晶钻高光", 0.2f, 3.0f, "短晶钻雨滴在灯光下的高光响应。");
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 4. Eave & Umbrella Rim Curtains
            if ((_matRoofDrip != null || _matUmbrellaRim != null) && VRCRainEditorUI.DrawSectionHeader("EaveRim", "屋檐与伞沿水帘", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (_matRoofDrip != null)
                {
                    VRCRainEditorUI.DrawSubHeader("屋檐水帘");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_CurtainDensity", "雨帘密度", 0.0f, 2.0f, "0 为关闭，1 为常规大雨，2 为暴雨双倍密度。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_StreamThickness", "水线粗细", 0.4f, 2.0f, "水帘水流线条的视觉饱满度。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_WeatherDensityLink", "雨量联动", 0.0f, 1.0f, "随全局降雨强度自动缩放水帘密度的权重。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_RootPoolBoost", "檐口挂水", 0.0f, 1.5f, "屋檐顶部挂水堆积厚度。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_AnimFPS", "播放帧率", 10.0f, 48.0f, "水帘动画播放速度（FPS）。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_WindSwayStrength", "风摆幅度", 0.0f, 0.45f, "水帘底部受风吹拂的摆动距离（m）。");
                    VRCRainEditorUI.DrawMatAlphaSlider(_matRoofDrip, "_TintColor", "透明度", "屋檐水帘整体可见透明度。");
                }

                if (_matUmbrellaRim != null)
                {
                    if (_matRoofDrip != null) VRCRainEditorUI.DrawDivider(4f);
                    VRCRainEditorUI.DrawSubHeader("透明伞沿水帘");
                    VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_CurtainDensity", "伞沿密度", 0.0f, 2.0f, "透明雨伞边缘垂落水帘总密度。");
                    VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_RibTipBoost", "伞骨尖水流", 0.2f, 2.5f, "8 根伞骨尖端汇聚水滴的强化倍率。");
                    VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_ArcEdgeDensity", "弧边细水帘", 0.0f, 1.5f, "伞骨之间弧形边缘的细密水流密度。");
                    VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_DropLength", "挂水长度 (m)", 0.06f, 0.85f, "伞沿自然垂落的水柱长度。");
                }

                EditorGUILayout.Space(3f);
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("打开屋檐拉线工具", EditorStyles.miniButton, GUILayout.Width(116f)))
                {
                    SwitchTab(StudioTab.EaveTool);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
            }

            // 5. Ground Puddles, Footsteps & Wall/Slope Runoff
            if ((_matPlaza != null || _matWall != null) && VRCRainEditorUI.DrawSectionHeader("GroundWall", "地面与墙面流水", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (_matPlaza != null)
                {
                    VRCRainEditorUI.DrawSubHeader("积水与水花");
                    VRCRainEditorUI.DrawMatSlider(_matPlaza, "_PuddleCoverage", "积水覆盖", 0.0f, 1.0f, "地面低洼处的最大积水面积占比。");
                    VRCRainEditorUI.DrawMatSlider(_matPlaza, "_RippleStrength", "涟漪强度", 0.0f, 0.8f, "雨滴落入积水产生的涟漪法线凹凸强度。");
                    VRCRainEditorUI.DrawMatSlider(_matPlaza, "_RippleSpeed", "涟漪频率", 0.2f, 2.0f, "积水涟漪向外扩散的速度。");
                    VRCRainEditorUI.DrawMatSlider(_matPlaza, "_WetDarkening", "湿润变暗", 0.25f, 0.9f, "多孔石材/路面浸湿后的反照率压暗系数。");
                    if (_matSplashSnap != null)
                    {
                        VRCRainEditorUI.DrawMatSlider(_matSplashSnap, "_CrownScale", "水花缩放", 0.4f, 2.0f, "地面 3D 溅射水花的整体尺寸倍率。");
                        VRCRainEditorUI.DrawMatSlider(_matSplashSnap, "_TopDownTilt", "俯视防扁", 0.0f, 0.5f, "俯视地面时水花面片的微倾角度，避免压扁消失。");
                    }
                }

                if (ctrl != null)
                {
                    EditorGUILayout.Space(2f);
                    EditorGUI.BeginChangeCheck();
                    bool footOn = EditorGUILayout.Toggle(new GUIContent("踩水涟漪", "玩家在室外湿滑地面行走时自动产生脚步扩散涟漪。"), ctrl.enableFootstepRipples);
                    float stride = ctrl.footstepStrideDistance;
                    if (footOn)
                    {
                        EditorGUI.indentLevel++;
                        stride = EditorGUILayout.Slider(new GUIContent("触发步幅 (m)", "脚步移动超过该距离后触发下一次踩水涟漪。"), ctrl.footstepStrideDistance, 0.25f, 1.2f);
                        EditorGUI.indentLevel--;
                    }
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(ctrl, "Edit Footstep Ripples");
                        ctrl.enableFootstepRipples = footOn;
                        ctrl.footstepStrideDistance = stride;
                        if (!EditorApplication.isPlaying)
                        {
                            UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                            EditorUtility.SetDirty(ctrl);
                        }
                    }
                }

                if (_matWall != null)
                {
                    VRCRainEditorUI.DrawDivider(4f);
                    VRCRainEditorUI.DrawSubHeader("立面与斜坡流水");
                    bool wallFlowOn = DrawSyncedWallToggle("启用动态流水", "_EnableWallDrips", "批量开关默认建筑湿润材质的立面/斜坡水流。");
                    if (wallFlowOn)
                    {
                        EditorGUI.indentLevel++;
                        DrawSyncedWallSlider("水路密度", "_DripScale", 0.4f, 2.4f, "数值越大，墙面与斜坡上的水流分布越细密。");
                        DrawSyncedWallSlider("滑落速度", "_DripSpeed", 0.05f, 0.8f, "墙面与斜坡水珠沿重力滑落的速度。");
                        DrawSyncedWallSlider("立体凹凸", "_DripStrength", 0.1f, 2.0f, "水流与水珠的高光法线凹凸强度。");
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUILayout.EndVertical();
            }
        }

        private void DrawBottomFooter()
        {
            Rect lineRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            Color lineCol = EditorGUIUtility.isProSkin
                ? new Color(0.26f, 0.27f, 0.30f, 1f)
                : new Color(0.68f, 0.70f, 0.72f, 1f);
            EditorGUI.DrawRect(lineRect, lineCol);

            EditorGUILayout.BeginHorizontal(FooterStyle);
            GUILayout.Label("修改实时生效", VRCRainEditorUI.MiniMutedStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("保存材质修改", "将当前所有已修改的雨天材质与配置写入磁盘。"), GUILayout.Width(104f), GUILayout.Height(22f)))
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[VRCRain] Saved all modified rain materials & settings.");
            }
            EditorGUILayout.EndHorizontal();
        }

        private static void ApplyQualityTier(VRCRainWeatherController ctrl, int tier)
        {
            Undo.RecordObject(ctrl, "Switch VRCRain Quality Tier");
            ctrl.qualityTier = tier;
            if (EditorApplication.isPlaying)
            {
                ctrl.SetQualityTier(tier);
            }
            else
            {
                if (ctrl.volumetricFogRenderer != null) ctrl.volumetricFogRenderer.enabled = (tier <= 1);
                UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                EditorUtility.SetDirty(ctrl);
                VRCRainSceneViewPreview.ForceRefreshNow();
                VRCRainSceneViewPreview.SyncPreviewParticlesNow();
            }
        }

        private bool DrawSyncedWallToggle(string label, string prop, string tooltip)
        {
            if (_matWall == null || !_matWall.HasProperty(prop)) return false;
            bool cur = _matWall.GetFloat(prop) > 0.5f;
            EditorGUI.BeginChangeCheck();
            bool next = EditorGUILayout.Toggle(new GUIContent(label, tooltip), cur);
            if (EditorGUI.EndChangeCheck())
            {
                ApplyWallProp(prop, next ? 1f : 0f);
            }
            return next;
        }

        private void DrawSyncedWallSlider(string label, string prop, float min, float max, string tooltip)
        {
            if (_matWall == null || !_matWall.HasProperty(prop)) return;
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.Slider(new GUIContent(label, tooltip), _matWall.GetFloat(prop), min, max);
            if (EditorGUI.EndChangeCheck())
            {
                ApplyWallProp(prop, v);
            }
        }

        private void ApplyWallProp(string prop, float value)
        {
            Material[] mats = { _matWall, _matRoof, _matCanopy, _matPlaza };
            foreach (Material m in mats)
            {
                if (m != null && m.HasProperty(prop))
                {
                    Undo.RecordObject(m, "Edit Wall/Slope Flow " + prop);
                    m.SetFloat(prop, value);
                    EditorUtility.SetDirty(m);
                }
            }
            SceneView.RepaintAll();
        }
    }
}
#endif
