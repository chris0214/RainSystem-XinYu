#if UNITY_EDITOR
using System.Collections.Generic;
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
            QuickSetup = 1,
            EaveTool = 2,
            Validator = 3
        }

        private const string MatDir = "Assets/VRCRainSystem/Materials";
        private static readonly string[] TabTitles = { "天气与画面", "快速接入", "屋檐拉线", "体检与导出" };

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

        private readonly VRCRainQuickSetupDrawer _quickSetupDrawer = new VRCRainQuickSetupDrawer();
        private readonly VRCRainEaveToolDrawer _eaveDrawer = new VRCRainEaveToolDrawer();
        private readonly VRCRainValidatorDrawer _validatorDrawer = new VRCRainValidatorDrawer();
        private readonly List<Material> _sceneWetMats = new List<Material>();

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
        private Material _matSplashBeads;
        private Material _matEaveSplash;
        private Material _matEaveBead;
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
            if (_activeTab == StudioTab.Weather)
            {
                RefreshSceneWetMaterials();
            }
            else if (_activeTab == StudioTab.Validator)
            {
                _validatorDrawer.RunScan();
            }
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnEnable()
        {
            CacheMaterials();
            RefreshSceneWetMaterials();
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.hierarchyChanged += RefreshSceneWetMaterials;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.hierarchyChanged -= RefreshSceneWetMaterials;
            _eaveDrawer.CancelPickMode();
        }

        private void OnFocus()
        {
            RefreshSceneWetMaterials();
            if (_activeTab == StudioTab.Validator)
            {
                _validatorDrawer.RunScan();
            }
        }

        private void OnSelectionChange()
        {
            Repaint();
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
            _matSplashBeads    = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_SplashBeadsSnap.mat");
            _matEaveSplash     = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_EaveSplashLine.mat");
            _matEaveBead       = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_EaveBeadLine.mat");
            _matSky            = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_OvercastSkybox.mat");
            _matUmbrellaRim    = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_UmbrellaRimCurtain.mat");
        }

        private static bool IsBatchWetSurfaceShader(string shaderName)
        {
            return shaderName == "VRCRain/Surface/LitWetSurface"
                || shaderName == "VRCRain/Terrain/LitWetTerrain"
                || shaderName == "VRCRain/Overlay/WetRainOverlay";
        }

        private void RefreshSceneWetMaterials()
        {
            _sceneWetMats.Clear();
            HashSet<Material> seen = new HashSet<Material>();

            foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader == null || seen.Contains(m)) continue;
                    if (IsBatchWetSurfaceShader(m.shader.name))
                    {
                        seen.Add(m);
                        _sceneWetMats.Add(m);
                    }
                }
            }

            foreach (Terrain t in Object.FindObjectsOfType<Terrain>())
            {
                if (t == null || t.materialTemplate == null || t.materialTemplate.shader == null) continue;
                Material m = t.materialTemplate;
                if (!seen.Contains(m) && m.shader.name == "VRCRain/Terrain/LitWetTerrain")
                {
                    seen.Add(m);
                    _sceneWetMats.Add(m);
                }
            }

            if (_sceneWetMats.Count == 0)
            {
                Material fallback = AssetDatabase.LoadAssetAtPath<Material>("Assets/VRCRainSystem/Presets/PolyHavenCC0/M_VRCRain_Preset_WetAsphalt.mat");
                if (fallback != null) _sceneWetMats.Add(fallback);
            }
        }

        private Material GetActiveSurfaceTarget()
        {
            if (Selection.activeObject is Material selMat && selMat.shader != null && IsBatchWetSurfaceShader(selMat.shader.name))
            {
                return selMat;
            }
            if (Selection.activeGameObject != null)
            {
                Renderer r = Selection.activeGameObject.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && IsBatchWetSurfaceShader(r.sharedMaterial.shader.name))
                {
                    return r.sharedMaterial;
                }
            }
            return _sceneWetMats.Count > 0 ? _sceneWetMats[0] : null;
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

            if (ctrl != null && !VRCRainQuickSetupDrawer.IsWeatherRigOcclusionHealthy(ctrl, out string occErr))
            {
                EditorGUILayout.Space(3f);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(occErr, VRCRainEditorUI.GetStatusStyle(VRCRainEditorUI.StatusKind.Error));
                if (GUILayout.Button("一键修复", EditorStyles.miniButton, GUILayout.Width(68f), GUILayout.Height(20f)))
                {
                    VRCRainQuickSetupDrawer.AutoRepairWeatherRigOcclusion(ctrl);
                    if (_activeTab == StudioTab.Validator) _validatorDrawer.RunScan();
                    Repaint();
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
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
                case StudioTab.QuickSetup:
                    _quickSetupDrawer.DrawGUI();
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
            GUILayout.Label("v1.5.1", VRCRainEditorUI.MiniMutedStyle);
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

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("天气预设", "一键切换已校准的晴朗/细雨/大雨/暴雨参数，编辑态与运行态均即时生效。"));
            int curPreset = ctrl != null ? VRCRainEditorUI.InferWeatherPresetIndex(ctrl.targetRainIntensity) : -1;
            int clickedPreset = VRCRainEditorUI.DrawSegmentedButtons(curPreset, WeatherPresetItems, 20f);
            if (clickedPreset >= 0)
            {
                VRCRainEditorPresets.ApplyPresetByIndex(clickedPreset);
            }
            EditorGUILayout.EndHorizontal();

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

            bool showBl = GUILayout.Toggle(
                VRCRainSceneViewPreview.ShowBlockersInEditor,
                new GUIContent("空气墙", "在编辑态 Scene 视口显示防雨空气墙半透明线框。"),
                EditorStyles.miniButtonMid, GUILayout.Height(19f));
            if (showBl != VRCRainSceneViewPreview.ShowBlockersInEditor)
                VRCRainSceneViewPreview.ShowBlockersInEditor = showBl;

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
                    if (ctrl.cloudSkySyncMode == 2 && DetectSkySystemLabel(ctrl).Contains("CloudSky"))
                    {
                        EditorGUILayout.HelpBox("当前联动模式为「跟随天空天气」：进入运行态后，雨量与风速会由天空盒自动驱动（如需手动控制，请在下方「天空联动」切回独立或雨天驱动）。", MessageType.Info);
                    }

                    EditorGUI.BeginChangeCheck();
                    float rain = EditorGUILayout.Slider(new GUIContent("降雨强度", "全局降雨强度（0 = 晴朗，1 = 最大暴雨）。"), ctrl.targetRainIntensity, 0f, 1f);
                    float densMul = VRCRainEditorUI.DrawSoftSlider(new GUIContent("降雨总密度", "整体雨滴粒子、远景雨幕与暴雨微水花的全局密度倍率（滑条 0.2~5.0x，右侧输入框可手填至 25x）。"), ctrl.rainDensityMultiplier, 0.2f, 5.0f, 0f, 25f);
                    Vector2 windXZ = VRCRainEditorUI.DrawCompactVector2Row(
                        new GUIContent("水平风速", "X/Z 方向斜风速度（m/s），同步驱动雨丝、水帘与树叶摆动（可自由输入强台风风速）。"),
                        "X", ctrl.targetWindVelocity.x, "Z", ctrl.targetWindVelocity.z);
                    windXZ.x = Mathf.Clamp(windXZ.x, -60f, 60f);
                    windXZ.y = Mathf.Clamp(windXZ.y, -60f, 60f);
                    Color skyTint = EditorGUILayout.ColorField(new GUIContent("环境色调", "雨天冷暖氛围着色。"), ctrl.targetSkyAmbientTint);
                    float backlight = VRCRainEditorUI.DrawSoftSlider(new GUIContent("逆光增益", "雨滴受背景光和路灯照亮的亮度增益（右侧输入框可填更大极值）。"), ctrl.targetBacklightBoost, 0.2f, 2.5f, 0f, 20f);
                    bool useOcc = EditorGUILayout.Toggle(new GUIContent("屋顶防漏雨", "启用顶视深度图，使室内屋顶下方自动保持干燥且无雨滴穿透。"), ctrl.useOverheadOcclusion);
                    bool netSync = EditorGUILayout.Toggle(new GUIContent("多人同步", "通过 Udon 手动同步在房间内共享天气预设、风速与手动闪电。"), ctrl.syncWeatherOverNetwork);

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

                    if (_matParallaxShells != null || _matVolFog != null || _matSplashSnap != null)
                    {
                        VRCRainEditorUI.DrawDivider(3f);
                        VRCRainEditorUI.DrawSubHeader("雨幕 / 地面水雾 / 水花密度速调");
                        if (_matParallaxShells != null)
                        {
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_ShellDensity", "远景雨幕密度", 0.0f, 5.0f, "GPU 五层暴雨视差雨幕密度（滑条 0~5，右侧可手填极值）。", 0f, 50f);
                            VRCRainEditorUI.DrawMatAlphaSlider(_matParallaxShells, "_TintColor", "远景雨幕透明", "远景视差雨幕整体可见度。");
                        }
                        if (_matVolFog != null)
                        {
                            if (ctrl.qualityTier >= 2)
                            {
                                EditorGUILayout.LabelField("提示：当前本地画质为「VR 轻量」，体积雨雾与贴地水雾已自动关闭；切回极致/均衡即可显示。", VRCRainEditorUI.GetStatusStyle(VRCRainEditorUI.StatusKind.Warning));
                            }
                            VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistDensity", "地面贴地水雾", 0.0f, 0.45f, "贴地砸雨湿雾浓度（滑条 0~0.45，右侧可手填至 5.0；屋顶室内自动零渗透）。", 0f, 5f);
                        }
                        if (_matSplashSnap != null)
                        {
                            DrawSyncedSplashSlider("地面水花密度", "_SplashDensity", 0.2f, 3.0f, "同步调节地面微水花、弹跳水珠与屋檐落点溅水的密集度（滑条 0.2~3.0，右侧可手填至 15）。", true, 0f, 15f);
                        }
                    }

                    float streakMax = ctrl.maxStreakEmission;
                    float fineMax = ctrl.maxFineFieldEmission;
                    float jewelMax = ctrl.maxJewelDropEmission;
                    float transSpd = ctrl.rainTransitionSpeed;
                    float wetSpd = ctrl.surfaceWetSpeed;
                    float pudSpd = ctrl.puddleFillSpeed;
                    float drySpd = ctrl.surfaceDrySpeed;
                    float evapSpd = ctrl.puddleEvaporateSpeed;
                    bool startWet = ctrl.startFullyWet;

                    EditorGUILayout.Space(2f);
                    EditorGUI.BeginChangeCheck();
                    bool showRates = VRCRainEditorUI.DrawSubFoldout("WeatherRates", "干湿过渡速率", false);
                    if (showRates)
                    {
                        EditorGUI.indentLevel++;
                        startWet = EditorGUILayout.Toggle(new GUIContent("开局即湿润", "进入运行态/世界时直接按目标雨量初始化湿润与积水（不影响编辑态预览）。"), ctrl.startFullyWet);
                        transSpd = VRCRainEditorUI.DrawSoftSlider(new GUIContent("雨量过渡", "切换天气预设时雨量平滑过渡速度。"), ctrl.rainTransitionSpeed, 0.05f, 3.0f, 0.01f, 20f);
                        wetSpd   = VRCRainEditorUI.DrawSoftSlider(new GUIContent("表面浸湿", "下雨后地面/墙面从干到湿的速度。"), ctrl.surfaceWetSpeed, 0.02f, 1.5f, 0.005f, 10f);
                        pudSpd   = VRCRainEditorUI.DrawSoftSlider(new GUIContent("积水上涨", "下雨后水洼逐渐蓄满的速度。"), ctrl.puddleFillSpeed, 0.02f, 1.0f, 0.005f, 10f);
                        drySpd   = VRCRainEditorUI.DrawSoftSlider(new GUIContent("晴天晒干", "停雨后表面逐步恢复干燥的速度。"), ctrl.surfaceDrySpeed, 0.01f, 0.8f, 0.002f, 10f);
                        evapSpd  = VRCRainEditorUI.DrawSoftSlider(new GUIContent("积水蒸发", "停雨后地面积水逐渐退去的速度。"), ctrl.puddleEvaporateSpeed, 0.01f, 0.8f, 0.002f, 10f);
                        EditorGUI.indentLevel--;
                    }

                    bool showAdvanced = VRCRainEditorUI.DrawSubFoldout("WeatherAdv", "雨幕与粒子发射上限", false);
                    if (showAdvanced)
                    {
                        EditorGUI.indentLevel++;
                        streakMax = VRCRainEditorUI.DrawSoftSlider(new GUIContent("主雨丝上限", "近景主雨丝粒子最大发射速率（右侧可手填更高极值）。"), ctrl.maxStreakEmission, 1000f, 32000f, 0f, 120000f);
                        fineMax   = VRCRainEditorUI.DrawSoftSlider(new GUIContent("细雨簇上限", "14 连细雨簇体积粒子最大发射速率（右侧可手填更高极值）。"), ctrl.maxFineFieldEmission, 1000f, 20000f, 0f, 80000f);
                        jewelMax  = VRCRainEditorUI.DrawSoftSlider(new GUIContent("晶钻滴上限", "近景短晶钻水滴粒子最大发射速率（右侧可手填更高极值）。"), ctrl.maxJewelDropEmission, 500f, 12000f, 0f, 60000f);
                        EditorGUI.indentLevel--;
                    }

                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(ctrl, "Edit VRCRain Rates & Limits");
                        ctrl.maxStreakEmission = streakMax;
                        ctrl.maxFineFieldEmission = fineMax;
                        ctrl.maxJewelDropEmission = jewelMax;
                        ctrl.rainTransitionSpeed = transSpd;
                        ctrl.surfaceWetSpeed = wetSpd;
                        ctrl.puddleFillSpeed = pudSpd;
                        ctrl.surfaceDrySpeed = drySpd;
                        ctrl.puddleEvaporateSpeed = evapSpd;
                        ctrl.startFullyWet = startWet;
                        if (!EditorApplication.isPlaying)
                        {
                            UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                            EditorUtility.SetDirty(ctrl);
                            VRCRainSceneViewPreview.SyncPreviewParticlesNow();
                        }
                    }

                    if (showAdvanced)
                    {
                        EditorGUI.indentLevel++;
                        if (_matParallaxShells != null)
                        {
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_HorizontalTiling", "雨幕雨丝细密", 8.0f, 80.0f, "水平方向雨丝平铺密度（数值越高雨丝越细密，可手填极值）。", 1f, 200f);
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_FallSpeed", "雨幕下落速度", 0.8f, 12.0f, "视差雨幕贴图滚动速度。", 0f, 40f);
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_WindShearScale", "雨幕风切斜度", 0.0f, 1.5f, "远景雨幕随斜风倾斜的幅度。", 0f, 8f);
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_GustBreakup", "阵风起伏", 0.0f, 1.0f, "3D 风阵造成的雨幕疏密波动。", 0f, 1f);
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_LightResponse", "雨幕灯光响应", 0.0f, 3.0f, "视差雨幕被路灯、VRCLV 与闪电照亮的强度。", 0f, 20f);
                            VRCRainEditorUI.DrawMatSlider(_matParallaxShells, "_ShadowVisibility", "暗部雨丝克制", 0.05f, 1.0f, "无光暗处远景雨幕的可见度（越低越克制、亮暗对比更强）。", 0.01f, 1f);
                        }
                        if (_matSky != null)
                        {
                            VRCRainEditorUI.DrawMatSlider(_matSky, "_Exposure", "天空盒曝光", 0.3f, 1.5f, "内置阴雨天空盒曝光亮度。", 0f, 8f);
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
                    ltInt = VRCRainEditorUI.DrawSoftSlider(new GUIContent("闪电强度", "闪电瞬间照亮雨雾、天空与雨丝的亮度倍率（右侧可手填极值）。"), ctrl.stormLightningIntensity, 0f, 2.5f, 0f, 15f);
                    ltFreq = VRCRainEditorUI.DrawSoftSlider(new GUIContent("触发频率", "雷暴闪电的平均触发频率（Hz）。"), ctrl.stormLightningFrequency, 0.04f, 0.6f, 0.005f, 5f);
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
                    VRCRainEditorUI.DrawSubHeader("体积雨雾与贴地水汽");
                    if (ctrl != null && ctrl.qualityTier >= 2)
                    {
                        EditorGUILayout.HelpBox("当前本地画质为「VR 轻量」，体积雨雾与贴地水雾已自动关闭以节省性能；在顶部切回「极致」或「均衡」即可实时生效。", MessageType.Warning);
                    }
                    EditorGUILayout.LabelField("已自动兼容 VRC Light Volumes 烘焙光场（未安装时自动使用光探针与实时点/聚光灯）", VRCRainEditorUI.WordWrapMiniStyle);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_FogDensity", "高空雾浓度", 0.0f, 0.20f, "远景与高空体积雨雾主消光密度（右侧可手填极值）。", 0f, 5f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistDensity", "贴地砸雨雾", 0.0f, 0.45f, "贴地水汽细雾浓度（滑条 0~0.45，右侧可手填极值；室内自动零渗透）。", 0f, 5f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistHeight", "贴地雾高度", 0.4f, 6.0f, "低空贴地雨雾的垂直衰减高度（m，右侧可手填极值）。", 0.15f, 50f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistStartDist", "贴地雾起距", 0.2f, 10.0f, "低空贴地水汽在相机前方的平滑起始距离（m）。", 0f, 100f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistBrightness", "贴地雾亮度", 0.4f, 2.5f, "贴地砸雨雾吸收天空散射的明亮通透度（右侧可手填极值）。", 0f, 10f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistNoiseScale", "贴地雾噪波尺度", 0.02f, 0.25f, "顺风薄雾带的宽窄尺度（越小雾带越宽广柔和，越大顺风波纹越细密）。", 0.005f, 2.0f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_GroundMistContrast", "贴地雾形态对比", 0.0f, 1.0f, "0 = 极度均匀的写实雨雾底罩；0.25~0.40 = 自然顺风薄雾浪（推荐）；高于 0.8 可调出偏风格化的流动雾带。", 0f, 2.0f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_PointLightHaloStrength", "路灯光晕", 0.0f, 4.0f, "实时点光源/聚光灯与 VRCLV 灯光在雨雾中的丁达尔光晕（右侧可手填极值）。", 0f, 25f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_LocalLightTintStrength", "局部光染色", 0.0f, 2.5f, "VRC Light Volumes (VRCLV) 3D 烘焙体素光场对雨雾的局部冷暖染色强度（未安装 VRCLV 时自动零干扰，避免单点光探针串色闪烁）。", 0f, 15f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_StartDistance", "远雾起距 (m)", 0.0f, 25.0f, "高空远景雾保持清晰的起始距离。", 0f, 150f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_MaxOpacity", "最大遮蔽", 0.0f, 1.0f, "远景雾气最高不透明度上限。", 0f, 1f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_NoiseContrast", "层次对比", 0.2f, 2.5f, "3D 翻涌雨雾的明暗体积感。", 0f, 8f);
                    VRCRainEditorUI.DrawMatSlider(_matVolFog, "_IndoorSuppress", "室内抑制", 0.0f, 1.0f, "进入屋顶下方后减弱雨雾的比例。", 0f, 1f);
                    VRCRainEditorUI.DrawMatColor(_matVolFog, "_FogColor", "雾主色", "近中景深层雨雾主色调。");
                    VRCRainEditorUI.DrawMatColor(_matVolFog, "_HorizonScatterColor", "地平散射", "天际线方向的散射提亮色。");

                    if (VRCRainEditorUI.DrawSubFoldout("VolFogAdv", "体积雾进阶", false))
                    {
                        EditorGUI.indentLevel++;
                        VRCRainEditorUI.DrawMatSlider(_matVolFog, "_MieStrength", "米氏前向散射", 0.0f, 2.5f, "逆光方向雨雾的前向提亮强度。");
                        VRCRainEditorUI.DrawMatSlider(_matVolFog, "_BaseHeight", "回退基准高度", -10.0f, 10.0f, "超出顶视深度图范围时的基准地面 Y 高度（m）。");
                        VRCRainEditorUI.DrawMatSlider(_matVolFog, "_HeightFalloff", "高空衰减", 0.005f, 0.35f, "随海拔升高雾气变薄的速度。");
                        VRCRainEditorUI.DrawMatSlider(_matVolFog, "_MaxDistance", "最大步进距", 30.0f, 250.0f, "体积雾 Raymarch 最远计算距离（m）。");
                        VRCRainEditorUI.DrawMatSlider(_matVolFog, "_DriftSpeed", "随风飘移速", 0.0f, 2.0f, "3D 雨雾在风中横移的速度。");
                        EditorGUI.indentLevel--;
                    }
                }

                if (_matStreak != null)
                {
                    if (_matVolFog != null) VRCRainEditorUI.DrawDivider(4f);
                    VRCRainEditorUI.DrawSubHeader("雨滴光学");
                    VRCRainEditorUI.DrawMatAlphaSlider(_matStreak, "_TintColor", "主雨丝透明", "近景主雨丝粒子可见度。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_LightResponse", "灯光闪烁", 0.2f, 3.0f, "经过路灯与高亮背景时的折射闪亮强度。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_BacklightStrength", "逆光透射", 0.2f, 2.5f, "雨滴折射背后环境光的亮度权重。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_HeadCausticBoost", "水滴焦散", 0.0f, 2.5f, "雨滴下落形变产生的振荡焦散亮点。");
                    VRCRainEditorUI.DrawMatSlider(_matStreak, "_GustBreakupAmount", "阵风打散", 0.0f, 1.0f, "3D 风阵对雨丝空间分布的疏密调制。", 0f, 1f);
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
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_WeatherDensityLink", "雨量联动", 0.0f, 1.0f, "随全局降雨强度自动缩放水帘密度的权重。", 0f, 1f);
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_RootPoolBoost", "檐口挂水", 0.0f, 1.5f, "屋檐顶部挂水堆积厚度。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_AnimFPS", "播放帧率", 10.0f, 48.0f, "水帘动画播放速度（FPS）。");
                    VRCRainEditorUI.DrawMatSlider(_matRoofDrip, "_WindSwayStrength", "风摆幅度", 0.0f, 0.45f, "水帘底部受风吹拂的摆动距离（m）。");
                    VRCRainEditorUI.DrawMatAlphaSlider(_matRoofDrip, "_TintColor", "透明度", "屋檐水帘整体可见透明度。");
                }

                if (_matUmbrellaRim != null || ctrl != null)
                {
                    if (_matRoofDrip != null) VRCRainEditorUI.DrawDivider(4f);
                    VRCRainEditorUI.DrawSubHeader("透明雨伞与伞沿");
                    if (_matUmbrellaRim != null)
                    {
                        VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_CurtainDensity", "伞沿密度", 0.0f, 2.0f, "透明雨伞边缘垂落水帘总密度。");
                        VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_RibTipBoost", "伞骨尖水流", 0.2f, 2.5f, "8 根伞骨尖端汇聚水滴的强化倍率。");
                        VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_ArcEdgeDensity", "弧边细水帘", 0.0f, 1.5f, "伞骨之间弧形边缘的细密水流密度。");
                        VRCRainEditorUI.DrawMatSlider(_matUmbrellaRim, "_DropLength", "挂水长度 (m)", 0.06f, 0.85f, "伞沿自然垂落的水柱长度。");
                    }
                    if (ctrl != null)
                    {
                        EditorGUI.BeginChangeCheck();
                        float umbR = VRCRainEditorUI.DrawSoftSlider(new GUIContent("伞下避雨半径", "撑伞时屏蔽空中雨丝、屋檐雨帘与溅水的水平保护半径（m）。"), ctrl.umbrellaShelterRadius, 0.3f, 1.5f, 0.05f, 10f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(ctrl, "Edit Umbrella Shelter Radius");
                            ctrl.umbrellaShelterRadius = umbR;
                            if (!EditorApplication.isPlaying)
                            {
                                UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                                EditorUtility.SetDirty(ctrl);
                                VRCRainSceneViewPreview.ForceRefreshNow();
                            }
                        }

                        VRCRainEditorUI.DrawDivider(4f);
                        VRCRainEditorUI.DrawSubHeader("角色互动（雨帘与雨水）");
                        EditorGUILayout.LabelField("进入 VRChat 后自动追踪本地头肩/双手与附近 5 名玩家；编辑态可绑定人形模型实时预览。", VRCRainEditorUI.WordWrapMiniStyle);

                        EditorGUI.BeginChangeCheck();
                        bool avOn = EditorGUILayout.Toggle(new GUIContent("启用角色挡雨", "开启后，角色头肩与伸出的双手会实时挡断并拨开屋檐雨帘，同时遮挡躯干处空中雨丝（不会吹干脚下路面）。"), ctrl.enableAvatarInteraction);
                        float avBodyR = ctrl.avatarBodyRadius;
                        float avHandR = ctrl.avatarHandRadius;
                        float partStr = ctrl.curtainPartingStrength;
                        float rimStr = ctrl.curtainContactSplashRim;
                        if (avOn)
                        {
                            EditorGUI.indentLevel++;
                            avBodyR = VRCRainEditorUI.DrawSoftSlider(new GUIContent("头肩遮挡半径", "角色头部与肩膀遮挡雨帘和空中雨丝的半径（m）。"), ctrl.avatarBodyRadius, 0.14f, 0.55f, 0.05f, 4f);
                            avHandR = VRCRainEditorUI.DrawSoftSlider(new GUIContent("手部接水半径", "伸手接触屋檐雨帘时的挡断与分流半径（m）。"), ctrl.avatarHandRadius, 0.06f, 0.28f, 0.02f, 2f);
                            partStr = VRCRainEditorUI.DrawSoftSlider(new GUIContent("雨帘分流幅度", "水流绕过角色头肩与手掌向两侧弧形拨开的幅度。"), ctrl.curtainPartingStrength, 0.0f, 0.45f, 0f, 2.5f);
                            rimStr  = VRCRainEditorUI.DrawSoftSlider(new GUIContent("接触水雾高光", "雨帘砸在头顶或手背截断边缘处的撞击水光强度。"), ctrl.curtainContactSplashRim, 0.0f, 2.0f, 0f, 10f);
                            EditorGUI.indentLevel--;
                        }
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(ctrl, "Edit Avatar Rain Interaction");
                            ctrl.enableAvatarInteraction = avOn;
                            ctrl.avatarBodyRadius = avBodyR;
                            ctrl.avatarHandRadius = avHandR;
                            ctrl.curtainPartingStrength = partStr;
                            ctrl.curtainContactSplashRim = rimStr;
                            if (EditorApplication.isPlaying)
                            {
                                ctrl.SetAvatarInteractionEnabled(avOn);
                            }
                            else
                            {
                                UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                                EditorUtility.SetDirty(ctrl);
                                VRCRainSceneViewPreview.ForceRefreshNow();
                            }
                        }

                        EditorGUILayout.BeginHorizontal();
                        if (GUILayout.Button(new GUIContent("绑定选中角色骨骼", "在 Hierarchy 选中带 Humanoid Animator 的角色模型，自动绑定头/左右手供编辑态预览雨帘交互。"), EditorStyles.miniButtonLeft, GUILayout.Height(20f)))
                        {
                            BindSelectedAvatarToPreview(ctrl);
                        }
                        if (GUILayout.Button(new GUIContent("清除预览绑定", "清空 extraAvatarProxies 与预览双手引用（不影响 VRChat 运行态自动追踪）。"), EditorStyles.miniButtonRight, GUILayout.Width(86f), GUILayout.Height(20f)))
                        {
                            Undo.RecordObject(ctrl, "Clear Preview Avatar Bindings");
                            ctrl.extraAvatarProxies = new Transform[0];
                            ctrl.previewHandLeft = null;
                            ctrl.previewHandRight = null;
                            UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                            EditorUtility.SetDirty(ctrl);
                            VRCRainSceneViewPreview.ForceRefreshNow();
                        }
                        EditorGUILayout.EndHorizontal();
                    }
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

            // 5. Ground Puddles, Footsteps & Scene-Wide Wall/Slope Runoff
            Material surfRef = GetActiveSurfaceTarget();
            if ((surfRef != null || _matSplashSnap != null) && VRCRainEditorUI.DrawSectionHeader("GroundWall", "地面与墙面流水（批量）", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUILayout.BeginHorizontal();
                string scopeText = _sceneWetMats.Count > 0
                    ? $"批量同步当前场景 {_sceneWetMats.Count} 个湿润材质（单独微调请直接点材质球）"
                    : "未检测到场景湿润材质";
                EditorGUILayout.LabelField(scopeText, VRCRainEditorUI.WordWrapMiniStyle);
                if (GUILayout.Button("刷新", EditorStyles.miniButton, GUILayout.Width(42f)))
                {
                    RefreshSceneWetMaterials();
                }
                EditorGUILayout.EndHorizontal();

                if (surfRef != null)
                {
                    VRCRainEditorUI.DrawSubHeader("积水与水花");
                    DrawSyncedSurfaceSlider(surfRef, "积水覆盖", "_PuddleCoverage", 0.0f, 1.5f, "地面低洼处的最大积水面积占比（可手填极值）。", 0f, 6f);
                    DrawSyncedSurfaceSlider(surfRef, "涟漪强度", "_RippleStrength", 0.0f, 1.0f, "雨滴落入积水产生的涟漪法线凹凸强度。", 0f, 5f);
                    DrawSyncedSurfaceSlider(surfRef, "涟漪频率", "_RippleSpeed", 0.2f, 2.5f, "积水涟漪向外扩散的速度。", 0.05f, 12f);
                    DrawSyncedSurfaceSlider(surfRef, "湿润变暗", "_WetDarkening", 0.2f, 1.0f, "多孔石材/路面浸湿后的反照率压暗系数。", 0f, 1f);
                    DrawSyncedSurfaceSlider(surfRef, "叠加压暗", "_OverlayDarkenStrength", 0.0f, 1.0f, "雨水叠加层对原材质的潮湿压暗深度。", 0f, 1f);
                    DrawSyncedSurfaceSlider(surfRef, "潮湿光滑度", "_WetSmoothness", 0.2f, 0.98f, "无积水但被雨打湿表面的光滑度。", 0f, 0.99f);
                    DrawSyncedSurfaceSlider(surfRef, "积水光滑度", "_PuddleSmoothness", 0.5f, 0.99f, "积水区域镜面反射锐度。", 0f, 0.99f);
                }
                if (_matSplashSnap != null)
                {
                    DrawSyncedSplashSlider("水花密度", "_SplashDensity", 0.2f, 3.0f, "同步调节地面微水花、弹跳水珠与屋檐落点溅水的密集度（滑条 0.2~3.0，右侧可手填至 15）。", true, 0f, 15f);
                    DrawSyncedSplashSlider("硬地面水花", "_HardSurfaceKeepRatio", 0.0f, 1.0f, "无积水的露天石面/水泥地面保留细碎水花的比例。", false, 0f, 1f);
                    VRCRainEditorUI.DrawMatSlider(_matSplashSnap, "_CrownScale", "水花尺寸", 0.2f, 2.0f, "地面微水花的整体尺寸倍率（默认 0.94 为真实雨滴比例，右侧可手填极值）。", 0.05f, 10f);
                    VRCRainEditorUI.DrawMatAlphaSlider(_matSplashSnap, "_TintColor", "水花透明", "地面水花的雾感通透度（数值越小越轻盈自然）。");
                    DrawSyncedSplashSlider("水花滞留", "_SplashDurationFrac", 0.15f, 0.70f, "单朵水花与水珠在周期内停留的时间占比（越小越干脆灵动）。", false, 0.10f, 0.95f);
                    VRCRainEditorUI.DrawMatSlider(_matSplashSnap, "_TopDownTilt", "俯视防扁", 0.0f, 0.5f, "俯视地面时水花面片的微倾角度，避免压扁消失。", 0f, 1f);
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
                        stride = VRCRainEditorUI.DrawSoftSlider(new GUIContent("触发步幅 (m)", "脚步移动超过该距离后触发下一次踩水涟漪。"), ctrl.footstepStrideDistance, 0.25f, 1.2f, 0.05f, 5f);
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

                if (surfRef != null)
                {
                    VRCRainEditorUI.DrawDivider(4f);
                    VRCRainEditorUI.DrawSubHeader("立面与斜坡流水");
                    bool wallFlowOn = DrawSyncedSurfaceToggle(surfRef, "启用动态流水", "_EnableWallDrips", "批量开关场景内所有湿润材质的立面/斜坡水流。");
                    if (wallFlowOn)
                    {
                        EditorGUI.indentLevel++;
                        DrawSyncedSurfaceSlider(surfRef, "水流密度", "_DripDensity", 0.0f, 2.0f, "控制墙面与斜坡实际水流稀疏程度（0.3 偏稀疏水珠，1.0 常规，右侧可手填极值）。", 0f, 10f);
                        DrawSyncedSurfaceSlider(surfRef, "流态偏移", "_FlowLayerBias", -4.0f, 4.0f, "在 5 层 Houdini 烘焙流态间整体偏移。", -10f, 10f);
                        DrawSyncedSurfaceSlider(surfRef, "水珠尺寸", "_DripScale", 0.2f, 4.0f, "数值越大，水滴与水痕越细小。", 0.05f, 20f);
                        DrawSyncedSurfaceSlider(surfRef, "纵向拉伸", "_DripAspect", 0.3f, 3.0f, ">1 拉长为细竖流，<1 偏短水珠。", 0.05f, 15f);
                        DrawSyncedSurfaceSlider(surfRef, "滑落速度", "_DripSpeed", 0.05f, 1.5f, "墙面与斜坡水珠沿重力滑落的速度。", 0f, 10f);
                        DrawSyncedSurfaceSlider(surfRef, "立体凹凸", "_DripStrength", 0.0f, 2.0f, "水流与水珠的高光法线凹凸强度。", 0f, 10f);
                        DrawSyncedSurfaceSlider(surfRef, "水痕压暗", "_DripTrailDarken", 0.0f, 1.0f, "水痕在多孔墙面留下的深色湿印强度。", 0f, 1f);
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
            GUILayout.Label("修改实时生效 · 右侧数字框可手填超大极值", VRCRainEditorUI.MiniMutedStyle);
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

        private bool DrawSyncedSurfaceToggle(Material refMat, string label, string prop, string tooltip)
        {
            if (refMat == null || !refMat.HasProperty(prop)) return false;
            bool cur = refMat.GetFloat(prop) > 0.5f;
            EditorGUI.BeginChangeCheck();
            bool next = EditorGUILayout.Toggle(new GUIContent(label, tooltip), cur);
            if (EditorGUI.EndChangeCheck())
            {
                ApplySurfaceProp(prop, next ? 1f : 0f);
            }
            return next;
        }

        private void DrawSyncedSurfaceSlider(
            Material refMat, string label, string prop, float min, float max, string tooltip,
            float hardMin = float.NegativeInfinity, float hardMax = float.PositiveInfinity)
        {
            if (refMat == null || !refMat.HasProperty(prop)) return;
            float effHardMin = float.IsNegativeInfinity(hardMin) ? min : hardMin;
            EditorGUI.BeginChangeCheck();
            float v = VRCRainEditorUI.DrawSoftSlider(new GUIContent(label, tooltip), refMat.GetFloat(prop), min, max, effHardMin, hardMax);
            if (EditorGUI.EndChangeCheck())
            {
                ApplySurfaceProp(prop, v);
            }
        }

        private static void BindSelectedAvatarToPreview(VRCRainWeatherController ctrl)
        {
            if (ctrl == null) return;
            GameObject sel = Selection.activeGameObject;
            if (sel == null)
            {
                EditorUtility.DisplayDialog("VRCRain 角色预览绑定", "请先在 Hierarchy 中选中一个角色模型（带 Animator 或任意物体）。", "知道了");
                return;
            }

            Transform head = null;
            Transform lh = null;
            Transform rh = null;

            Animator anim = sel.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                head = anim.GetBoneTransform(HumanBodyBones.Head);
                lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
            }

            if (head == null)
            {
                foreach (Transform t in sel.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (head == null && (n == "head" || n.EndsWith("_head") || n.Contains("head"))) head = t;
                    if (lh == null && (n.Contains("left") || n.EndsWith(".l") || n.EndsWith("_l")) && n.Contains("hand")) lh = t;
                    if (rh == null && (n.Contains("right") || n.EndsWith(".r") || n.EndsWith("_r")) && n.Contains("hand")) rh = t;
                }
            }

            if (head == null) head = sel.transform;

            Undo.RecordObject(ctrl, "Bind Selected Avatar For Rain Interaction Preview");
            ctrl.enableAvatarInteraction = true;
            ctrl.extraAvatarProxies = new[] { head };
            ctrl.previewHandLeft = lh;
            ctrl.previewHandRight = rh;
            UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
            EditorUtility.SetDirty(ctrl);
            VRCRainSceneViewPreview.ForceRefreshNow();
            SceneView.RepaintAll();
            Debug.Log($"[VRCRain] Bound preview avatar '{sel.name}' (Head='{head.name}', LeftHand='{(lh != null ? lh.name : "None")}', RightHand='{(rh != null ? rh.name : "None")}').");
        }

        private void DrawSyncedSplashSlider(
            string label, string prop, float min, float max, string tooltip, bool includeEaves,
            float hardMin = float.NegativeInfinity, float hardMax = float.PositiveInfinity)
        {
            if (_matSplashSnap == null || !_matSplashSnap.HasProperty(prop)) return;
            float effHardMin = float.IsNegativeInfinity(hardMin) ? min : hardMin;
            EditorGUI.BeginChangeCheck();
            float v = VRCRainEditorUI.DrawSoftSlider(new GUIContent(label, tooltip), _matSplashSnap.GetFloat(prop), min, max, effHardMin, hardMax);
            if (EditorGUI.EndChangeCheck())
            {
                Material[] targets = includeEaves
                    ? new[] { _matSplashSnap, _matSplashBeads, _matEaveSplash, _matEaveBead }
                    : new[] { _matSplashSnap, _matSplashBeads };
                for (int i = 0; i < targets.Length; i++)
                {
                    Material m = targets[i];
                    if (m != null && m.HasProperty(prop))
                    {
                        Undo.RecordObject(m, "Edit Splash " + prop);
                        m.SetFloat(prop, v);
                        EditorUtility.SetDirty(m);
                    }
                }
                SceneView.RepaintAll();
            }
        }

        private void ApplySurfaceProp(string prop, float value)
        {
            foreach (Material m in _sceneWetMats)
            {
                if (m != null && m.HasProperty(prop))
                {
                    Undo.RecordObject(m, "Edit Surface " + prop);
                    m.SetFloat(prop, value);
                    EditorUtility.SetDirty(m);
                }
            }

            // Keep lockstep ripple/puddle parameters synced on GPU GroundSplash & Bead materials
            // so changing Puddle Coverage or Ripple Speed NEVER desyncs ground splashes from ripples!
            if (prop == "_PuddleCoverage" || prop == "_RippleSpeed" || prop == "_RippleTiling")
            {
                Material[] splashSyncTargets = { _matSplashSnap, _matSplashBeads };
                for (int i = 0; i < splashSyncTargets.Length; i++)
                {
                    Material sm = splashSyncTargets[i];
                    if (sm != null && sm.HasProperty(prop))
                    {
                        Undo.RecordObject(sm, "Sync Splash " + prop);
                        sm.SetFloat(prop, value);
                        EditorUtility.SetDirty(sm);
                    }
                }
            }
            SceneView.RepaintAll();
        }
    }
}
#endif
