#if UNITY_EDITOR
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Clean, progressive-disclosure Inspector for VRCRainWeatherController.
    /// Keeps common weather controls immediately accessible and folds internal rig references away.
    /// </summary>
    [CustomEditor(typeof(VRCRainWeatherController))]
    public class VRCRainWeatherControllerEditor : UnityEditor.Editor
    {
        private static readonly string[] CloudSkyModes = { "独立运行", "驱动 CloudSky / Lite", "跟随 CloudSky / Lite" };
        private static readonly string[] QualityLabels = { "极致 (Ultra)", "均衡 (Balanced)", "VR 轻量 (Lite)" };

        public override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            VRCRainWeatherController ctrl = (VRCRainWeatherController)target;
            serializedObject.Update();

            EditorGUILayout.Space(2f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("VRCRain 天气主控", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("打开控制面板", EditorStyles.miniButton, GUILayout.Width(84f)))
            {
                VRCRainControlPanelWindow.OpenWindow();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();

            // 1. Core Weather
            if (VRCRainEditorUI.DrawSectionHeader("InspWeather", "基础天气设置", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawField("targetRainIntensity", "降雨强度", "目标降雨强度（0 ~ 1）。");
                DrawField("rainDensityMultiplier", "降雨总密度", "粒子、远景雨幕与暴雨微水花的全局密度倍率（默认 0.2~5.0x，支持手填更高极值）。");
                DrawField("targetWindVelocity", "目标风速", "世界空间风向与风速（m/s）。");
                DrawField("targetSkyAmbientTint", "环境色调", "雨天环境冷暖色调。");
                DrawField("targetBacklightBoost", "逆光增益", "雨滴受背景光和路灯照亮的亮度增益。");
                DrawField("startFullyWet", "开局即湿润", "进入世界时直接按目标雨量初始化地面湿润与积水。");
                DrawPopup("qualityTier", "默认本地画质", QualityLabels, "仅对本地玩家生效的性能档位。");
                DrawField("syncWeatherOverNetwork", "多人同步天气", "通过 Udon Manual 同步房间天气预设与风速。");
                EditorGUILayout.EndVertical();
            }

            // 2. Sky & Lightning
            if (VRCRainEditorUI.DrawSectionHeader("InspSky", "天空联动与雷暴闪电", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawPopup("cloudSkySyncMode", "联动模式", CloudSkyModes, "设置与 CloudSky / CloudSkyLite 的联动方向。");
                DrawField("linkedSkyMaterial", "指定天空盒", "留空时自动读取当前场景 RenderSettings.skybox。");
                DrawField("directionalSkyLight", "主方向光", "用于雷暴闪电时同步微闪的主方向光源。");
                VRCRainEditorUI.DrawDivider(3f);
                SerializedProperty ltProp = serializedObject.FindProperty("enableStormLightning");
                if (ltProp != null)
                {
                    EditorGUILayout.PropertyField(ltProp, new GUIContent("启用闪电"));
                    if (ltProp.boolValue)
                    {
                        EditorGUI.indentLevel++;
                        DrawField("stormLightningIntensity", "闪电强度");
                        DrawField("stormLightningFrequency", "触发频率");
                        DrawField("stormLightningColor", "闪电色调");
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 3. Roof Occlusion & Umbrellas
            if (VRCRainEditorUI.DrawSectionHeader("InspShelter", "屋顶遮挡与互动雨伞", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                SerializedProperty occProp = serializedObject.FindProperty("useOverheadOcclusion");
                if (occProp != null)
                {
                    EditorGUILayout.PropertyField(occProp, new GUIContent("屋顶防漏雨", "启用顶视深度图，使建筑屋顶下方保持干燥。"));
                    if (occProp.boolValue && VRCRainEditorUI.DrawSubFoldout("InspOccCam", "深度相机参数", false))
                    {
                        EditorGUI.indentLevel++;
                        DrawField("occlusionDepthCamera", "深度相机");
                        DrawField("occlusionDepthTexture", "深度贴图");
                        DrawField("occlusionCameraHeight", "相机高度");
                        DrawField("occlusionOrthoSize", "覆盖半径");
                        DrawField("occlusionResolution", "贴图分辨率");
                        DrawField("occlusionRefreshInterval", "刷新间隔");
                        DrawField("occlusionSurfaceBias", "表面偏移");
                        DrawField("occlusionVerticalSoftness", "边缘柔化");
                        EditorGUI.indentLevel--;
                    }
                }

                VRCRainEditorUI.DrawDivider(3f);
                DrawField("umbrellaCanopies", "互动雨伞槽位", "最多注册 4 把雨伞的 ShelterCenter 节点，屏蔽伞下空雨与水花。");
                DrawField("umbrellaShelterRadius", "伞下遮蔽半径");

                VRCRainEditorUI.DrawDivider(3f);
                SerializedProperty avProp = serializedObject.FindProperty("enableAvatarInteraction");
                if (avProp != null)
                {
                    EditorGUILayout.PropertyField(avProp, new GUIContent("角色挡雨与雨帘互动", "开启后，角色头肩与双手会实时挡断并分流屋檐雨帘，同时遮挡空中落雨（不会吹干地面）。"));
                    if (avProp.boolValue)
                    {
                        EditorGUI.indentLevel++;
                        DrawField("avatarBodyRadius", "头肩遮挡半径");
                        DrawField("avatarHandRadius", "手部接水半径");
                        DrawField("curtainPartingStrength", "雨帘分流幅度");
                        DrawField("curtainContactSplashRim", "接触水雾高光");
                        DrawField("extraAvatarProxies", "预览/NPC 头节点");
                        DrawField("previewHandLeft", "编辑态预览左手");
                        DrawField("previewHandRight", "编辑态预览右手");
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 4. Transition Rates & Footsteps
            if (VRCRainEditorUI.DrawSectionHeader("InspRates", "干湿过渡与脚步涟漪", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawField("rainTransitionSpeed", "雨量过渡速度");
                DrawField("surfaceWetSpeed", "表面浸湿速度");
                DrawField("puddleFillSpeed", "积水上涨速度");
                DrawField("surfaceDrySpeed", "晴天晒干速度");
                DrawField("puddleEvaporateSpeed", "积水蒸发速度");

                VRCRainEditorUI.DrawDivider(3f);
                SerializedProperty footProp = serializedObject.FindProperty("enableFootstepRipples");
                if (footProp != null)
                {
                    EditorGUILayout.PropertyField(footProp, new GUIContent("脚步踩水涟漪"));
                    if (footProp.boolValue)
                    {
                        EditorGUI.indentLevel++;
                        DrawField("footstepStrideDistance", "触发步幅 (m)");
                        DrawField("footstepMinInterval", "最小间隔 (s)");
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 5. Internal Rig References & Particle Caps
            if (VRCRainEditorUI.DrawSectionHeader("InspRefs", "内部节点引用与粒子上限", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainEditorUI.DrawSubHeader("相机跟随节点");
                DrawField("rainEmitterRoot", "雨滴跟随根节点");
                DrawField("groundSplashAnchor", "地面水花锚点");
                DrawField("emitterHeightOffset", "发射器高度偏移");
                DrawField("windUpstreamLeadFactor", "逆风提前偏移");
                DrawField("editorFallbackTarget", "编辑态回退目标");
                DrawField("volumetricFogRenderer", "体积雾渲染器");
                DrawField("parallaxShellsRenderer", "视差雨幕渲染器");

                VRCRainEditorUI.DrawDivider(3f);
                VRCRainEditorUI.DrawSubHeader("粒子系统与发射上限");
                DrawField("rainStreakParticles", "主雨丝粒子");
                DrawField("maxStreakEmission", "主雨丝上限");
                DrawField("rainFineFieldParticles", "细雨簇粒子");
                DrawField("maxFineFieldEmission", "细雨簇上限");
                DrawField("rainJewelDropParticles", "晶钻雨滴粒子");
                DrawField("maxJewelDropEmission", "晶钻上限");
                DrawField("rainCurtainParticles", "补充雨幕粒子");
                DrawField("maxCurtainEmission", "补充雨幕上限");
                DrawField("groundSplashParticles", "近景水花粒子");
                DrawField("maxGroundSplashEmission", "近景水花上限");
                DrawField("groundSplashMidParticles", "中景水花粒子");
                DrawField("maxGroundSplashMidEmission", "中景水花上限");
                DrawField("groundSplashBeadsParticles", "飞溅水珠粒子");
                DrawField("maxGroundBeadsEmission", "飞溅水珠上限");
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                if (ctrl.volumetricFogRenderer != null)
                {
                    ctrl.volumetricFogRenderer.enabled = (ctrl.qualityTier <= 1);
                }
                if (EditorApplication.isPlaying)
                {
                    ctrl.SetQualityTier(ctrl.qualityTier);
                    ctrl.SetWeatherState(ctrl.targetRainIntensity, ctrl.targetWindVelocity, ctrl.targetSkyAmbientTint, ctrl.targetBacklightBoost);
                    ctrl.SetRainDensityMultiplier(ctrl.rainDensityMultiplier);
                    ctrl.SetRoofOcclusionEnabled(ctrl.useOverheadOcclusion);
                    ctrl.SetAvatarInteractionEnabled(ctrl.enableAvatarInteraction);
                }
                else
                {
                    UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                    EditorUtility.SetDirty(ctrl);
                    VRCRainSceneViewPreview.ForceRefreshNow();
                    VRCRainSceneViewPreview.SyncPreviewParticlesNow();
                }
            }
        }

        private void DrawField(string propName, string label, string tooltip = "")
        {
            SerializedProperty p = serializedObject.FindProperty(propName);
            if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label, tooltip), true);
        }

        private void DrawPopup(string propName, string label, string[] options, string tooltip = "")
        {
            SerializedProperty p = serializedObject.FindProperty(propName);
            if (p == null) return;
            int cur = Mathf.Clamp(p.intValue, 0, options.Length - 1);
            int next = EditorGUILayout.Popup(new GUIContent(label, tooltip), cur, options);
            if (next != cur) p.intValue = next;
        }
    }

    /// <summary>
    /// Clean Inspector for VRCRainUmbrellaController.
    /// </summary>
    [CustomEditor(typeof(VRCRainUmbrellaController))]
    public class VRCRainUmbrellaControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            VRCRainUmbrellaController umb = (VRCRainUmbrellaController)target;
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawField("isOpen", "初始撑开", "进入世界时雨伞的默认开合状态（多人同步）。");
            DrawField("foldAnimSpeed", "开合速度", "撑开与收拢 BlendShape 动画播放速度。");
            DrawField("maxRimDropRate", "伞沿最大滴水率", "暴雨时撑开状态下伞沿下落水滴粒子的最大速率。");
            DrawField("weatherController", "关联天气主控", "用于同步实时雨量，控制伞沿水滴粒子强度。");
            EditorGUILayout.EndVertical();

            if (VRCRainEditorUI.DrawSectionHeader("UmbRefs", "骨骼与子节点引用", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawField("canopySkinnedMesh", "伞面 SkinnedMesh");
                DrawField("ribsSkinnedMesh", "伞骨 SkinnedMesh");
                DrawField("shelterCenterObject", "避雨中心节点");
                DrawField("rimCurtainObject", "伞沿挂水水帘");
                DrawField("rimDropsParticles", "伞沿滴水粒子");
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                if (!EditorApplication.isPlaying)
                {
                    UdonSharpEditorUtility.CopyProxyToUdon(umb);
                    EditorUtility.SetDirty(umb);
                }
            }
        }

        private void DrawField(string propName, string label, string tooltip = "")
        {
            SerializedProperty p = serializedObject.FindProperty(propName);
            if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label, tooltip), true);
        }
    }

    /// <summary>
    /// Clean Inspector for VRCRainPresetPedestal (replaces magic integer action index with dropdown).
    /// </summary>
    [CustomEditor(typeof(VRCRainPresetPedestal))]
    public class VRCRainPresetPedestalEditor : UnityEditor.Editor
    {
        private static readonly string[] ActionLabels =
        {
            "0 - 晴朗晒干",
            "1 - 绵绵细雨",
            "2 - 大雨倾盆",
            "3 - 狂风暴雨",
            "4 - 开关屋顶防漏雨",
            "5 - 切换本地画质档位",
            "6 - 触发一次雷暴闪电"
        };

        public override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            VRCRainPresetPedestal ped = (VRCRainPresetPedestal)target;
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            SerializedProperty ctrlProp = serializedObject.FindProperty("weatherController");
            if (ctrlProp != null)
            {
                EditorGUILayout.PropertyField(ctrlProp, new GUIContent("天气主控", "交互时要控制的 VRCRainWeatherController。"));
            }
            SerializedProperty idxProp = serializedObject.FindProperty("presetActionIndex");
            if (idxProp != null)
            {
                int cur = Mathf.Clamp(idxProp.intValue, 0, ActionLabels.Length - 1);
                int next = EditorGUILayout.Popup(new GUIContent("交互动作", "玩家点击此开关台后触发的天气动作。"), cur, ActionLabels);
                if (next != cur) idxProp.intValue = next;
            }
            EditorGUILayout.EndVertical();

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                if (!EditorApplication.isPlaying)
                {
                    UdonSharpEditorUtility.CopyProxyToUdon(ped);
                    EditorUtility.SetDirty(ped);
                }
            }
        }
    }
}
#endif
