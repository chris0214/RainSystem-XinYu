#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRCRain.Editor
{
    /// <summary>
    /// Dual-mode 1-click Rain Applicator (Non-destructive Overlay for lilToon/lilPBR/custom shaders
    /// + 1-click PBR Converter) and Unlimited-Count Indoor No-Rain Air-Wall creator.
    /// Hosted inside the unified VRCRain Control Panel ("快速接入" tab) and Hierarchy context menus.
    /// </summary>
    internal sealed class VRCRainQuickSetupDrawer
    {
        private const string NoRainShaderName = "VRCRain/Utility/NoRainBlocker";
        private const string OverlayShaderName = "VRCRain/Overlay/WetRainOverlay";
        private const string WetSurfaceShaderName = "VRCRain/Surface/LitWetSurface";
        private const string WetFoliageShaderName = "VRCRain/Foliage/LitWetFoliage";
        private const string WetTerrainShaderName = "VRCRain/Terrain/LitWetTerrain";

        public enum WetMaterialPreset
        {
            GeneralSurface = 0, // Ground + Slope + Wall (puddles + ripples + 5-layer wall flow)
            WallNoPuddle   = 1, // Pure walls / pillars (_PuddleCoverage = 0, wall flow ON)
            FoliageCutout  = 2  // Trees / shrubs / leaves (VRCRain/Foliage/LitWetFoliage)
        }

        private const string BlockerMatPath = "Assets/VRCRainSystem/Materials/M_VRCRain_NoRainBlocker.mat";
        private const string BlockerPrefabPath = "Assets/VRCRainSystem/Prefabs/VRCRain_NoRainZone.prefab";
        private const string DefaultOverlayMatPath = "Assets/VRCRainSystem/Materials/M_VRCRain_WetOverlay.mat";
        private const string DefaultWetTerrainMatPath = "Assets/VRCRainSystem/Materials/M_VRCRain_WetTerrain.mat";
        private const string CustomOverlayDir = "Assets/VRCRainSystem/Materials/CustomOverlays";
        private const string ConvertedMatDir = "Assets/VRCRainSystem/Materials/Converted";

        private const string TexDir = "Assets/VRCRainSystem/Textures";
        private const string HeightDepthRTPath = TexDir + "/RT_VRCRain_HeightDepth.renderTexture";
        private const string PuddleMaskPath = TexDir + "/T_VRCRain_PuddleMask.png";
        private const string PuddleWindPath = TexDir + "/T_VRCRain_PuddleWind_N.png";
        private const string SlopeFlowPath  = TexDir + "/T_VRCRain_SlopeFlowArray_2K.png";
        private const string SlopeMvPath    = TexDir + "/T_VRCRain_SlopeMotionArray_1K.png";

        private const string OverlaySuffix = "_VRCRainOverlay";
        private const string RoofBlockerSuffix = "_VRCRainRoofBlocker";

        private static readonly GUIContent[] ApplyModeItems =
        {
            new GUIContent("叠加雨水层（保留原 Shader）", "在物体表面生成共享网格的透明叠加层，完整保留 lilToon / lilPBR / Poiyomi / 自定义 Shader，随时可一键移除。"),
            new GUIContent("转为湿润 PBR（替换 Shader）", "将 Standard / 普通 PBR 材质迁移为内置 VRCRain/Surface/LitWetSurface，零额外 DrawCall 且支持积水压平法线。")
        };

        private static readonly GUIContent[] MaterialPresetItems =
        {
            new GUIContent("通用地面/墙面", "水平面自动积水涟漪，斜坡与立面自动 5 层光流流水（VRCRain/Surface/LitWetSurface）。"),
            new GUIContent("仅墙面/立柱", "关闭水平积水，仅保留潮湿压暗与 5 层墙面流水，适合外墙、柱子与屋檐边。"),
            new GUIContent("植物/树叶", "转为 VRCRain/Foliage/LitWetFoliage，保留镂空贴图并开启风雨摇摆与雨打微颤。")
        };

        private int _applyMode = 0; // 0 = Overlay, 1 = Convert PBR
        private bool _includeChildren = true;
        private bool _cloneOnConvert = true;
        private Material _overlayMaterial;

        // Material-first 1-click wetness workflow (for Project window .mat selections or drag-and-drop)
        private Material _manualDropMaterial;
        private WetMaterialPreset _matPreset = WetMaterialPreset.GeneralSurface;
        private bool _cloneSelectedMaterials = false;

        private string _lastFeedback;
        private VRCRainEditorUI.StatusKind _lastFeedbackKind = VRCRainEditorUI.StatusKind.Ok;

        public void DrawGUI()
        {
            if (_overlayMaterial == null)
            {
                _overlayMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultOverlayMatPath);
            }

            VRCRainWeatherController ctrl = UnityEngine.Object.FindObjectOfType<VRCRainWeatherController>();

            DrawQuickMaterialWetnessSection();
            EditorGUILayout.Space(2f);
            DrawQuickApplySection();
            EditorGUILayout.Space(2f);
            DrawNoRainSection(ctrl);

            if (!string.IsNullOrEmpty(_lastFeedback))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(_lastFeedback, VRCRainEditorUI.GetStatusStyle(_lastFeedbackKind));
                EditorGUILayout.EndVertical();
            }
        }

        // =========================================================================
        // Section 1: 1-Click Add Wetness to Selected Material(s) (Beginner-Friendly!)
        // =========================================================================
        private void DrawQuickMaterialWetnessSection()
        {
            if (!VRCRainEditorUI.DrawSectionHeader("QuickMatWet", "一键给选中材质添加湿润效果", true))
            {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(
                "在 Project 窗口选中材质球（.mat）或文件夹，或直接把材质拖入下方槽位，一键自动切换 Shader、保留原贴图并补全 4 张雨效贴图。",
                VRCRainEditorUI.WordWrapMiniStyle);

            EditorGUILayout.Space(3f);
            EditorGUILayout.BeginHorizontal();
            _manualDropMaterial = (Material)EditorGUILayout.ObjectField(
                new GUIContent("拖入材质（可选）", "可直接把任意 .mat 材质球拖到这里；留空时自动读取你在 Project 窗口选中的所有材质球或文件夹。"),
                _manualDropMaterial, typeof(Material), false);
            if (_manualDropMaterial != null && GUILayout.Button("清空", EditorStyles.miniButton, GUILayout.Width(42f)))
            {
                _manualDropMaterial = null;
            }
            EditorGUILayout.EndHorizontal();

            List<Material> targetMats = CollectTargetMaterialsForWetness(_manualDropMaterial, out int missingTexCount, out bool hasCustomToon, out int readOnlyCount);
            List<MeshRenderer> sceneUsers = FindSceneRenderersUsingMaterials(targetMats);

            EditorGUILayout.Space(2f);
            string matSummary;
            if (targetMats.Count > 0)
            {
                string srcTag = _manualDropMaterial != null ? "指定材质" : "已选材质";
                matSummary = $"{srcTag}：{targetMats.Count} 个";
                if (sceneUsers.Count > 0) matSummary += $"（当前场景 {sceneUsers.Count} 个物体正在使用）";
                if (missingTexCount > 0) matSummary += $"，{missingTexCount} 个缺少雨效贴图";
            }
            else
            {
                matSummary = "请在 Project 窗口点击 .mat 材质球 / 文件夹，或直接拖入上方槽位（也可右键材质 → VRCRain）";
            }
            EditorGUILayout.LabelField(matSummary, VRCRainEditorUI.MiniMutedStyle);

            if (readOnlyCount > 0)
            {
                EditorGUILayout.LabelField(
                    $"提示：其中 {readOnlyCount} 个为模型内嵌/只读材质，执行时将自动克隆为独立湿润材质并替换当前场景引用。",
                    VRCRainEditorUI.MiniMutedStyle);
            }

            if (hasCustomToon)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(
                    "检测到 lilToon / Poiyomi / 卡通 Shader：直接转换会改为 PBR 湿润；若想保留原画风，请点下方「叠加雨水层」。",
                    VRCRainEditorUI.GetStatusStyle(VRCRainEditorUI.StatusKind.Warning));
            }

            EditorGUILayout.Space(3f);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("湿润类型", "根据材质用途自动设置积水/流水或植物叶片参数。"));
            int clickedPreset = VRCRainEditorUI.DrawSegmentedButtons((int)_matPreset, MaterialPresetItems, 20f);
            if (clickedPreset >= 0)
            {
                _matPreset = (WetMaterialPreset)clickedPreset;
            }
            EditorGUILayout.EndHorizontal();

            _cloneSelectedMaterials = EditorGUILayout.Toggle(
                new GUIContent("克隆备份（不改原材质）", "开启后会在 Materials/Converted/ 生成新材质并自动替换当前场景引用；关闭则直接原地升级原材质（Ctrl+Z 可撤回）。"),
                _cloneSelectedMaterials);

            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(targetMats.Count == 0))
            {
                string presetTag = _matPreset == WetMaterialPreset.FoliageCutout ? "湿润树叶"
                                 : (_matPreset == WetMaterialPreset.WallNoPuddle ? "墙面湿润" : "湿润效果");
                if (GUILayout.Button($"一键添加{presetTag}（{targetMats.Count} 个材质）", GUILayout.Height(26f)))
                {
                    int changed = ConvertMaterialAssetsToWet(
                        targetMats, _matPreset, _cloneSelectedMaterials,
                        out int repairedCount, out int clonedCount, out int replacedSceneRenderers);

                    if (changed > 0 || repairedCount > 0)
                    {
                        List<string> parts = new List<string>();
                        if (changed > 0) parts.Add($"已升级 {changed} 个材质为{presetTag}");
                        if (repairedCount > 0) parts.Add($"补全 {repairedCount} 个材质雨效贴图");
                        if (clonedCount > 0) parts.Add($"克隆 {clonedCount} 份至 Converted");
                        if (replacedSceneRenderers > 0) parts.Add($"已替换场景 {replacedSceneRenderers} 个物体引用");
                        SetFeedback(string.Join("，", parts) + "（Ctrl+Z 可撤回）。", VRCRainEditorUI.StatusKind.Ok);
                    }
                    else
                    {
                        SetFeedback("未找到可升级的材质（可能已是对应湿润材质且贴图完整）。", VRCRainEditorUI.StatusKind.Warning);
                    }
                }
            }

            if (sceneUsers.Count > 0 || missingTexCount > 0)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.BeginHorizontal();
                if (sceneUsers.Count > 0)
                {
                    if (GUILayout.Button(
                        new GUIContent($"为使用此材质的场景物体叠加雨水层 ({sceneUsers.Count})", "不修改原材质，为当前场景里所有用到这些材质的物体自动添加透明雨水叠加层（保留 lilToon / 自定义 Shader）。"),
                        EditorStyles.miniButton, GUILayout.Height(20f)))
                    {
                        int applied = ApplyOverlayToTargets(sceneUsers, _overlayMaterial);
                        if (applied > 0)
                        {
                            SetFeedback($"已为当前场景中使用所选材质的 {applied} 个物体叠加雨水层（保留原 Shader）。", VRCRainEditorUI.StatusKind.Ok);
                        }
                    }
                }
                if (missingTexCount > 0)
                {
                    if (GUILayout.Button(
                        new GUIContent($"补全雨效贴图 ({missingTexCount})", "为已切换为 VRCRain 的材质自动填齐 4 张公共雨效贴图。"),
                        EditorStyles.miniButton, GUILayout.Width(104f), GUILayout.Height(20f)))
                    {
                        int fixedCount = RepairMissingRainTextures(targetMats);
                        SetFeedback($"已为 {fixedCount} 个材质补全缺失的雨效贴图。", VRCRainEditorUI.StatusKind.Ok);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndVertical();
        }

        // =========================================================================
        // Section 1: Unlimited-Count Indoor No-Rain Air-Walls
        // =========================================================================
        private void DrawNoRainSection(VRCRainWeatherController ctrl)
        {
            if (!VRCRainEditorUI.DrawSectionHeader("QuickNoRain", "室内防雨区（防雨空气墙）", true))
            {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(
                "不限数量，任意缩放或旋转即可挡住下方雨滴与地面湿润；不投射日光阴影、无碰撞体，进入 VRChat 后自动完全隐形。",
                VRCRainEditorUI.WordWrapMiniStyle);

            if (ctrl != null && !ctrl.useOverheadOcclusion)
            {
                EditorGUILayout.Space(3f);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("注意：主控的「屋顶防漏雨」当前已关闭，空气墙暂不生效。", VRCRainEditorUI.GetStatusStyle(VRCRainEditorUI.StatusKind.Warning));
                if (GUILayout.Button("立即开启", EditorStyles.miniButton, GUILayout.Width(64f)))
                {
                    Undo.RecordObject(ctrl, "Enable VRCRain Overhead Occlusion");
                    ctrl.useOverheadOcclusion = true;
                    if (EditorApplication.isPlaying) ctrl.SetRoofOcclusionEnabled(true);
                    else
                    {
                        UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                        EditorUtility.SetDirty(ctrl);
                        VRCRainSceneViewPreview.ForceRefreshNow();
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            List<GameObject> blockers = FindSceneNoRainBlockers();

            EditorGUILayout.Space(3f);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"场景已有防雨空气墙：{blockers.Count} 个", VRCRainEditorUI.MiniMutedStyle);
            GUILayout.FlexibleSpace();

            bool showBl = VRCRainSceneViewPreview.ShowBlockersInEditor;
            bool nextShowBl = GUILayout.Toggle(
                showBl,
                new GUIContent("视口显示", "仅控制 Scene 视口中空气墙半透明线框的可见性（游戏与 VRChat 内始终隐形）。"),
                EditorStyles.miniButtonLeft, GUILayout.Width(62f));
            if (nextShowBl != showBl)
            {
                VRCRainSceneViewPreview.ShowBlockersInEditor = nextShowBl;
            }

            using (new EditorGUI.DisabledScope(blockers.Count == 0))
            {
                if (GUILayout.Button(new GUIContent("选中全部", "在 Hierarchy 中选中场景里所有的防雨空气墙。"), EditorStyles.miniButtonRight, GUILayout.Width(62f)))
                {
                    Selection.objects = blockers.ToArray();
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("添加方形防雨空气墙", "若已选中建筑/天花板则自动按包围盒尺寸包裹创建，否则创建在当前视角前方。"), GUILayout.Height(25f)))
            {
                GameObject created = CreateNoRainZone(false);
                if (created != null)
                {
                    SetFeedback($"已创建方形防雨空气墙「{created.name}」，可自由拖动、旋转或缩放。", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            if (GUILayout.Button(new GUIContent("添加圆柱防雨区", "适合圆形凉亭、拱顶或弧形大厅室内避雨。"), GUILayout.Width(104f), GUILayout.Height(25f)))
            {
                GameObject created = CreateNoRainZone(true);
                if (created != null)
                {
                    SetFeedback($"已创建圆柱防雨区「{created.name}」，可自由缩放与旋转。", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            EditorGUILayout.EndHorizontal();

            // Transparent Glass Roof / Single-Sided Ceiling 1:1 Exact-Mesh Blocker
            VRCRainEditorUI.DrawDivider(5f);
            VRCRainEditorUI.DrawSubHeader("透明玻璃屋顶 / 单面弧顶一键封顶");
            EditorGUILayout.LabelField(
                "透明玻璃（Queue ≥ 3000 / ZWrite Off）默认不写入屋顶深度图会导致室内漏雨；贴合原网格生成隐形防漏层可 1:1 密封任意曲面玻璃顶且完全透光、无阴影。",
                VRCRainEditorUI.WordWrapMiniStyle);

            List<MeshRenderer> unsealedGlass = FindUnsealedTransparentRoofs();
            if (unsealedGlass.Count > 0)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(
                    $"检测到 {unsealedGlass.Count} 个未封顶的透明屋顶（如 {unsealedGlass[0].gameObject.name}）",
                    VRCRainEditorUI.GetStatusStyle(VRCRainEditorUI.StatusKind.Warning));
                if (GUILayout.Button("选中", EditorStyles.miniButtonLeft, GUILayout.Width(42f)))
                {
                    GameObject[] gos = new GameObject[unsealedGlass.Count];
                    for (int k = 0; k < unsealedGlass.Count; k++) gos[k] = unsealedGlass[k].gameObject;
                    Selection.objects = gos;
                }
                if (GUILayout.Button("一键封顶", EditorStyles.miniButtonRight, GUILayout.Width(64f)))
                {
                    int sealedCount = ApplyGlassRoofBlockerToTargets(unsealedGlass);
                    SetFeedback($"已为 {sealedCount} 个透明玻璃屋顶生成 1:1 贴合防漏层（完全隐形、无阴影、Ctrl+Z 可撤回）。", VRCRainEditorUI.StatusKind.Ok);
                }
                EditorGUILayout.EndHorizontal();
            }

            List<MeshRenderer> selRoofTargets = CollectSelectedTargetMeshRenderers(_includeChildren, out _, out _, out _);
            List<GameObject> selRoofBlockers = CollectSelectedRoofBlockers(_includeChildren);
            EditorGUILayout.Space(3f);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(selRoofTargets.Count == 0))
            {
                if (GUILayout.Button(
                    new GUIContent($"贴合选中屋顶网格防漏 ({selRoofTargets.Count})", "为当前选中的透明玻璃顶、弧顶或单面天花板生成 1:1 同形隐形防雨层，无需手动缩放方块。"),
                    GUILayout.Height(22f)))
                {
                    int sealedCount = ApplyGlassRoofBlockerToTargets(selRoofTargets);
                    SetFeedback($"已为选中的 {sealedCount} 个屋顶网格生成 1:1 贴合防漏层（Ctrl+Z 可撤回）。", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            using (new EditorGUI.DisabledScope(selRoofBlockers.Count == 0))
            {
                if (GUILayout.Button(
                    new GUIContent($"移除 ({selRoofBlockers.Count})", "移除选中物体下的贴合防漏层子物体。"),
                    GUILayout.Width(72f), GUILayout.Height(22f)))
                {
                    int removed = RemoveOverlays(selRoofBlockers);
                    VRCRainSceneViewPreview.ForceRefreshNow();
                    SetFeedback($"已移除 {removed} 个屋顶贴合防漏层。", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(2f);
            if (VRCRainEditorUI.DrawSubFoldout("NoRainTips", "使用说明与异形建筑技巧", false))
            {
                EditorGUILayout.LabelField(
                    "1. 与现有屋顶自动遮挡无缝叠加：普通实心屋顶无需额外放置；透明玻璃顶、天窗、单面镂空顶可直接点上方「一键封顶」或「贴合选中屋顶网格防漏」。\n" +
                    "2. 任意开放挑檐或容易斜风飘雨的区域，可额外放置方形/圆柱防雨空气墙，数量无上限。\n" +
                    "3. 覆盖范围跟随玩家头顶深度相机（默认 ±22m，可在主控 Occlusion Ortho Size 调整）。",
                    VRCRainEditorUI.WordWrapMiniStyle);
            }
            EditorGUILayout.EndVertical();
        }

        // =========================================================================
        // Section 2: Dual-Mode 1-Click Rain Applicator
        // =========================================================================
        private void DrawQuickApplySection()
        {
            if (!VRCRainEditorUI.DrawSectionHeader("QuickApply", "一键为选中物体添加雨水", true))
            {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            _includeChildren = EditorGUILayout.Toggle(
                new GUIContent("包含选中物体的子物体", "勾选后只需选中整栋建筑或父节点，即可批量为旗下所有网格处理。"),
                _includeChildren);

            List<Terrain> selectedTerrains = CollectSelectedTerrains(_includeChildren);
            List<Terrain> unconfiguredSceneTerrains = FindNonWetSceneTerrains();
            if (selectedTerrains.Count > 0 || unconfiguredSceneTerrains.Count > 0)
            {
                DrawTerrainQuickWetnessStrip(selectedTerrains, unconfiguredSceneTerrains);
                EditorGUILayout.Space(4f);
            }

            List<MeshRenderer> targets = CollectSelectedTargetMeshRenderers(_includeChildren, out int existingOverlays, out int skinnedCount, out bool hasCustomToon);

            EditorGUILayout.BeginHorizontal();
            string selSummary = targets.Count > 0
                ? $"已选可用网格：{targets.Count} 个" + (existingOverlays > 0 ? $"（其中 {existingOverlays} 个已有叠加层）" : "")
                : (selectedTerrains.Count > 0
                    ? $"当前选中了 {selectedTerrains.Count} 个 Unity 地形（请点上方「一键开启地形湿润」，已刷地形贴图将完整保留）"
                    : "请先在 Hierarchy 或 Scene 中选中地面、墙面、建筑或地形物体");
            EditorGUILayout.LabelField(selSummary, VRCRainEditorUI.MiniMutedStyle);
            EditorGUILayout.EndHorizontal();

            if (skinnedCount > 0)
            {
                EditorGUILayout.LabelField($"提示：已跳过 {skinnedCount} 个 SkinnedMeshRenderer（骨骼蒙皮网格建议手动配置材质）。", VRCRainEditorUI.MiniMutedStyle);
            }

            EditorGUILayout.Space(4f);
            int clickedMode = VRCRainEditorUI.DrawSegmentedButtons(_applyMode, ApplyModeItems, 22f);
            if (clickedMode >= 0)
            {
                _applyMode = clickedMode;
            }
            EditorGUILayout.Space(4f);

            if (_applyMode == 0)
            {
                DrawOverlayModePanel(targets, existingOverlays);
            }
            else
            {
                DrawConvertPbrModePanel(targets, hasCustomToon);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawTerrainQuickWetnessStrip(List<Terrain> selectedTerrains, List<Terrain> unconfiguredSceneTerrains)
        {
            List<Terrain> actionTargets = selectedTerrains.Count > 0 ? selectedTerrains : unconfiguredSceneTerrains;
            int wetCount = 0;
            int maxLayers = 0;
            for (int i = 0; i < actionTargets.Count; i++)
            {
                Terrain t = actionTargets[i];
                if (t == null) continue;
                if (t.materialTemplate != null && t.materialTemplate.shader != null
                    && t.materialTemplate.shader.name == WetTerrainShaderName)
                {
                    wetCount++;
                }
                if (t.terrainData != null && t.terrainData.terrainLayers != null)
                {
                    maxLayers = Mathf.Max(maxLayers, t.terrainData.terrainLayers.Length);
                }
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            VRCRainEditorUI.DrawSubHeader("Unity 地形（Terrain）一键湿润");
            EditorGUILayout.LabelField(
                "地形刷的是贴图层（Terrain Layers）而非材质球；点击下方按钮会自动将地形整体材质设为 M_VRCRain_WetTerrain，你已刷好的草地/泥土/石子贴图全部原样保留，并立即获得积水、涟漪与顺坡流水。",
                VRCRainEditorUI.WordWrapMiniStyle);

            if (maxLayers > 4)
            {
                EditorGUILayout.LabelField(
                    $"提示：检测到地形包含 {maxLayers} 层贴图，前 4 层享受完整积水与光流，第 5 层起自动按默认叠加兼容。",
                    VRCRainEditorUI.MiniMutedStyle);
            }

            EditorGUILayout.Space(3f);
            EditorGUILayout.BeginHorizontal();
            string scopeTag = selectedTerrains.Count > 0 ? $"选中地形 ({actionTargets.Count})" : $"场景未配置地形 ({actionTargets.Count})";
            if (GUILayout.Button(
                new GUIContent($"一键开启地形湿润 · {scopeTag}", "将地形 Material Template 绑定为 M_VRCRain_WetTerrain 并补全雨效贴图，不破坏任何已刷地形贴图。"),
                GUILayout.Height(24f)))
            {
                int applied = ApplyWetTerrainToTargets(actionTargets);
                if (applied > 0)
                {
                    SetFeedback($"已为 {applied} 个 Unity 地形开启湿润与顺坡流水（已刷好的地形贴图全部保留，Ctrl+Z 可撤回）。", VRCRainEditorUI.StatusKind.Ok);
                }
                else
                {
                    SetFeedback("未找到 VRCRain/Terrain/LitWetTerrain Shader，请检查插件完整导入。", VRCRainEditorUI.StatusKind.Error);
                }
            }

            if (wetCount > 0)
            {
                if (GUILayout.Button(
                    new GUIContent("选中材质调参", "在 Project 中定位并选中 M_VRCRain_WetTerrain，方便微调积水与坡面流水。"),
                    EditorStyles.miniButtonLeft, GUILayout.Width(82f), GUILayout.Height(24f)))
                {
                    Material tm = null;
                    for (int i = 0; i < actionTargets.Count; i++)
                    {
                        if (actionTargets[i] != null && actionTargets[i].materialTemplate != null
                            && actionTargets[i].materialTemplate.shader != null
                            && actionTargets[i].materialTemplate.shader.name == WetTerrainShaderName)
                        {
                            tm = actionTargets[i].materialTemplate;
                            break;
                        }
                    }
                    if (tm != null)
                    {
                        Selection.activeObject = tm;
                        EditorGUIUtility.PingObject(tm);
                    }
                }
                if (GUILayout.Button(
                    new GUIContent("恢复默认", "清除地形自定义材质，恢复 Unity 默认地形材质（Ctrl+Z 可撤回）。"),
                    EditorStyles.miniButtonRight, GUILayout.Width(60f), GUILayout.Height(24f)))
                {
                    int restored = RestoreDefaultTerrainMaterial(actionTargets);
                    SetFeedback($"已将 {restored} 个地形恢复为默认地形材质。", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawOverlayModePanel(List<MeshRenderer> targets, int existingOverlays)
        {
            EditorGUILayout.LabelField(
                "在选中物体下生成共享网格的透明叠加层（Layer 1，不投射阴影），原 lilToon / lilPBR / 自定义 Shader 完全保持不变，晴天时自动隐形。",
                VRCRainEditorUI.WordWrapMiniStyle);

            EditorGUILayout.Space(3f);
            EditorGUILayout.BeginHorizontal();
            _overlayMaterial = (Material)EditorGUILayout.ObjectField(
                new GUIContent("叠加层材质", "默认使用 M_VRCRain_WetOverlay；如需为某面墙单独调水流密度，可点右侧复制独立材质。"),
                _overlayMaterial, typeof(Material), false);
            if (GUILayout.Button(new GUIContent("复制独立材质", "在 Materials/CustomOverlays/ 下新建一份独立叠加材质，互不干扰。"), EditorStyles.miniButton, GUILayout.Width(86f)))
            {
                Material dup = DuplicateOverlayMaterial(_overlayMaterial);
                if (dup != null)
                {
                    _overlayMaterial = dup;
                    EditorGUIUtility.PingObject(dup);
                    SetFeedback($"已新建独立叠加材质：{dup.name}", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(targets.Count == 0))
            {
                if (GUILayout.Button($"一键叠加雨水层（{targets.Count} 个物体）", GUILayout.Height(26f)))
                {
                    int applied = ApplyOverlayToTargets(targets, _overlayMaterial);
                    if (applied > 0)
                    {
                        SetFeedback($"已为 {applied} 个物体叠加/更新雨水层（Ctrl+Z 可撤回）。", VRCRainEditorUI.StatusKind.Ok);
                    }
                    else
                    {
                        SetFeedback("未找到有效叠加材质，请确认 Assets/VRCRainSystem/Materials/M_VRCRain_WetOverlay.mat 存在。", VRCRainEditorUI.StatusKind.Error);
                    }
                }
            }

            List<GameObject> removableOverlays = CollectSelectedOverlays(_includeChildren);
            EditorGUILayout.Space(2f);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(removableOverlays.Count == 0))
            {
                if (GUILayout.Button($"选中叠加层 ({removableOverlays.Count})", EditorStyles.miniButtonLeft, GUILayout.Height(20f)))
                {
                    Selection.objects = removableOverlays.ToArray();
                }
                if (GUILayout.Button($"移除雨水叠加层 ({removableOverlays.Count})", EditorStyles.miniButtonRight, GUILayout.Height(20f)))
                {
                    int removed = RemoveOverlays(removableOverlays);
                    SetFeedback($"已移除 {removed} 个雨水叠加层（原物体与材质未受影响）。", VRCRainEditorUI.StatusKind.Ok);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawConvertPbrModePanel(List<MeshRenderer> targets, bool hasCustomToon)
        {
            EditorGUILayout.LabelField(
                "自动迁移 Standard / PBR 材质的基础贴图、颜色、UV 缩放、法线、金属度与光滑度至 VRCRain/Surface/LitWetSurface，并自动补齐 4 张雨效贴图。",
                VRCRainEditorUI.WordWrapMiniStyle);

            if (hasCustomToon)
            {
                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(
                    "检测到选中物体包含卡通或第三方 Shader（如 lilToon / Poiyomi），建议切回「叠加雨水层」以保留原渲染风格。",
                    VRCRainEditorUI.GetStatusStyle(VRCRainEditorUI.StatusKind.Warning));
            }

            EditorGUILayout.Space(3f);
            _cloneOnConvert = EditorGUILayout.Toggle(
                new GUIContent("克隆新材质（保护原材质）", "在 Assets/VRCRainSystem/Materials/Converted/ 生成新材质球，不破坏原始材质资产。"),
                _cloneOnConvert);

            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(targets.Count == 0))
            {
                if (GUILayout.Button($"一键转为湿润 PBR（{targets.Count} 个物体）", GUILayout.Height(26f)))
                {
                    int matCount = ConvertTargetsToLitWetSurface(targets, _cloneOnConvert, out int skippedAlreadyWet);
                    if (matCount > 0)
                    {
                        string extra = skippedAlreadyWet > 0 ? $"，另有 {skippedAlreadyWet} 个已是 VRCRain 材质已跳过" : "";
                        SetFeedback($"已转换 {matCount} 个材质为 LitWetSurface{extra}。", VRCRainEditorUI.StatusKind.Ok);
                    }
                    else if (skippedAlreadyWet > 0)
                    {
                        SetFeedback($"所选物体的 {skippedAlreadyWet} 个材质均已是 VRCRain 材质，无需重复转换。", VRCRainEditorUI.StatusKind.Warning);
                    }
                    else
                    {
                        SetFeedback("未找到可转换的材质，或缺少 VRCRain/Surface/LitWetSurface Shader。", VRCRainEditorUI.StatusKind.Error);
                    }
                }
            }
        }

        private void SetFeedback(string msg, VRCRainEditorUI.StatusKind kind)
        {
            _lastFeedback = msg;
            _lastFeedbackKind = kind;
        }

        // =========================================================================
        // Static Helpers & Hierarchy Context Menus
        // =========================================================================
        [MenuItem("Tools/VRCRain/快速接入与防雨区", false, 2)]
        public static void OpenQuickSetupTab()
        {
            VRCRainControlPanelWindow.OpenTab(VRCRainControlPanelWindow.StudioTab.QuickSetup);
        }

        [MenuItem("GameObject/VRCRain/防雨空气墙 (No-Rain Box)", false, 10)]
        public static void MenuCreateNoRainBox(MenuCommand menuCommand)
        {
            if (IsDuplicateMultiSelectInvocation(menuCommand)) return;
            CreateNoRainZone(false);
        }

        [MenuItem("GameObject/VRCRain/圆柱防雨区 (No-Rain Cylinder)", false, 11)]
        public static void MenuCreateNoRainCylinder(MenuCommand menuCommand)
        {
            if (IsDuplicateMultiSelectInvocation(menuCommand)) return;
            CreateNoRainZone(true);
        }

        [MenuItem("GameObject/VRCRain/一键叠加雨水层 (保留原 Shader)", false, 12)]
        public static void MenuApplyOverlayToSelection(MenuCommand menuCommand)
        {
            if (IsDuplicateMultiSelectInvocation(menuCommand)) return;
            List<MeshRenderer> targets = CollectSelectedTargetMeshRenderers(true, out _, out _, out _);
            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("VRCRain 叠加雨水层", "请先在 Hierarchy 或 Scene 中选中包含 MeshRenderer 的物体。", "知道了");
                return;
            }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(DefaultOverlayMatPath);
            int applied = ApplyOverlayToTargets(targets, mat);
            Debug.Log($"[VRCRain] Applied/updated WetRainOverlay on {applied} mesh(es).");
        }

        [MenuItem("GameObject/VRCRain/透明屋顶防漏雨封顶 (贴合原网格)", false, 13)]
        public static void MenuSealGlassRoofSelection(MenuCommand menuCommand)
        {
            if (IsDuplicateMultiSelectInvocation(menuCommand)) return;
            List<MeshRenderer> targets = CollectSelectedTargetMeshRenderers(true, out _, out _, out _);
            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("VRCRain 透明屋顶防漏封顶", "请先在 Hierarchy 或 Scene 中选中玻璃屋顶或单面天花板网格。", "知道了");
                return;
            }
            int sealedCount = ApplyGlassRoofBlockerToTargets(targets);
            Debug.Log($"[VRCRain] Sealed {sealedCount} roof mesh(es) with exact-fit NoRainBlocker.");
        }

        [MenuItem("GameObject/VRCRain/一键开启地形湿润 (保留已刷贴图)", false, 14)]
        public static void MenuApplyWetTerrainSelection(MenuCommand menuCommand)
        {
            if (IsDuplicateMultiSelectInvocation(menuCommand)) return;
            List<Terrain> terrains = CollectSelectedTerrains(true);
            if (terrains.Count == 0) terrains = FindNonWetSceneTerrains();
            if (terrains.Count == 0)
            {
                EditorUtility.DisplayDialog("VRCRain 地形湿润", "未在当前选中项或场景中找到需要配置的 Unity Terrain 地形。", "知道了");
                return;
            }
            int applied = ApplyWetTerrainToTargets(terrains);
            Debug.Log($"[VRCRain] Enabled LitWetTerrain on {applied} Terrain(s) while preserving all painted TerrainLayers.");
        }

        [MenuItem("CONTEXT/Terrain/VRCRain: 一键开启地形湿润 (保留已刷贴图)", false, 300)]
        public static void MenuContextTerrainWet(MenuCommand cmd)
        {
            Terrain t = cmd.context as Terrain;
            if (t == null) return;
            int applied = ApplyWetTerrainToTargets(new List<Terrain> { t });
            Debug.Log($"[VRCRain] Enabled LitWetTerrain on Terrain '{t.name}' (applied={applied}).");
        }

        // --- Project Window Right-Click Material Context Menus (Assets/VRCRain/...) ---
        [MenuItem("Assets/VRCRain/一键添加湿润效果 (原地升级)", false, 2000)]
        public static void MenuAssetsConvertMaterialsInPlace()
        {
            List<Material> mats = CollectTargetMaterialsForWetness(null, out _, out _, out _);
            if (mats.Count == 0)
            {
                EditorUtility.DisplayDialog("VRCRain 材质湿润化", "请先在 Project 窗口选中至少一个材质球（.mat）或包含材质的文件夹。", "知道了");
                return;
            }
            int changed = ConvertMaterialAssetsToWet(mats, WetMaterialPreset.GeneralSurface, false, out int repaired, out int cloned, out int replaced);
            Debug.Log($"[VRCRain] Material 1-click wetness done: upgraded={changed}, repaired={repaired}, autoCloned={cloned}, sceneSwapped={replaced}.");
        }

        [MenuItem("Assets/VRCRain/一键添加湿润效果 (原地升级)", true, 2000)]
        private static bool ValidateAssetsHasMaterials()
        {
            return CollectTargetMaterialsForWetness(null, out _, out _, out _).Count > 0;
        }

        [MenuItem("Assets/VRCRain/克隆为湿润材质 (保护原材质并替换当前场景)", false, 2001)]
        public static void MenuAssetsConvertMaterialsCloned()
        {
            List<Material> mats = CollectTargetMaterialsForWetness(null, out _, out _, out _);
            if (mats.Count == 0) return;
            int changed = ConvertMaterialAssetsToWet(mats, WetMaterialPreset.GeneralSurface, true, out int repaired, out int cloned, out int replaced);
            Debug.Log($"[VRCRain] Material cloned wetness done: upgraded={changed}, repaired={repaired}, cloned={cloned}, sceneSwapped={replaced}.");
        }

        [MenuItem("Assets/VRCRain/克隆为湿润材质 (保护原材质并替换当前场景)", true, 2001)]
        private static bool ValidateAssetsHasMaterialsClone() => ValidateAssetsHasMaterials();

        [MenuItem("Assets/VRCRain/为场景中使用此材质的物体叠加雨水层 (保留原 Shader)", false, 2002)]
        public static void MenuAssetsOverlaySceneUsers()
        {
            List<Material> mats = CollectTargetMaterialsForWetness(null, out _, out _, out _);
            List<MeshRenderer> users = FindSceneRenderersUsingMaterials(mats);
            if (users.Count == 0)
            {
                EditorUtility.DisplayDialog("VRCRain 叠加雨水层", "当前打开的场景中没有找到使用所选材质的 MeshRenderer 物体。", "知道了");
                return;
            }
            Material ovMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultOverlayMatPath);
            int applied = ApplyOverlayToTargets(users, ovMat);
            Debug.Log($"[VRCRain] Applied WetRainOverlay to {applied} scene object(s) using selected material(s).");
        }

        [MenuItem("Assets/VRCRain/为场景中使用此材质的物体叠加雨水层 (保留原 Shader)", true, 2002)]
        private static bool ValidateAssetsOverlaySceneUsers() => ValidateAssetsHasMaterials();

        [MenuItem("Assets/VRCRain/转为湿润树叶 (LitWetFoliage)", false, 2003)]
        public static void MenuAssetsConvertFoliage()
        {
            List<Material> mats = CollectTargetMaterialsForWetness(null, out _, out _, out _);
            if (mats.Count == 0) return;
            int changed = ConvertMaterialAssetsToWet(mats, WetMaterialPreset.FoliageCutout, false, out int repaired, out int cloned, out int replaced);
            Debug.Log($"[VRCRain] Converted {changed} material(s) to LitWetFoliage (repaired={repaired}, cloned={cloned}, sceneSwapped={replaced}).");
        }

        [MenuItem("Assets/VRCRain/转为湿润树叶 (LitWetFoliage)", true, 2003)]
        private static bool ValidateAssetsConvertFoliage() => ValidateAssetsHasMaterials();

        [MenuItem("Assets/VRCRain/补全缺失的雨效贴图", false, 2004)]
        public static void MenuAssetsRepairRainTextures()
        {
            List<Material> mats = CollectTargetMaterialsForWetness(null, out _, out _, out _);
            int fixedCount = RepairMissingRainTextures(mats);
            Debug.Log($"[VRCRain] Repaired missing rain textures on {fixedCount} material(s).");
        }

        [MenuItem("Assets/VRCRain/补全缺失的雨效贴图", true, 2004)]
        private static bool ValidateAssetsRepairRainTextures()
        {
            CollectTargetMaterialsForWetness(null, out int missingTex, out _, out _);
            return missingTex > 0;
        }

        // --- Inspector Material Header Context Menus (right-click Material title bar / three-dots icon) ---
        [MenuItem("CONTEXT/Material/VRCRain: 一键添加湿润效果 (LitWetSurface)", false, 300)]
        public static void MenuContextMaterialConvertWet(MenuCommand cmd)
        {
            Material mat = cmd.context as Material;
            if (mat == null || IsSystemNonSurfaceVRCRainMaterial(mat)) return;
            int changed = ConvertMaterialAssetsToWet(new List<Material> { mat }, WetMaterialPreset.GeneralSurface, false, out int repaired, out int cloned, out int replaced);
            Debug.Log($"[VRCRain] Inspector Material wetness done on '{mat.name}': upgraded={changed}, repaired={repaired}, autoCloned={cloned}, sceneSwapped={replaced}.");
        }

        [MenuItem("CONTEXT/Material/VRCRain: 转为湿润树叶 (LitWetFoliage)", false, 301)]
        public static void MenuContextMaterialConvertFoliage(MenuCommand cmd)
        {
            Material mat = cmd.context as Material;
            if (mat == null || IsSystemNonSurfaceVRCRainMaterial(mat)) return;
            int changed = ConvertMaterialAssetsToWet(new List<Material> { mat }, WetMaterialPreset.FoliageCutout, false, out int repaired, out int cloned, out int replaced);
            Debug.Log($"[VRCRain] Inspector Material foliage done on '{mat.name}': upgraded={changed}, repaired={repaired}, autoCloned={cloned}, sceneSwapped={replaced}.");
        }

        [MenuItem("CONTEXT/Material/VRCRain: 补全缺失的雨效贴图", false, 302)]
        public static void MenuContextMaterialRepairTextures(MenuCommand cmd)
        {
            Material mat = cmd.context as Material;
            if (mat == null) return;
            int fixedCount = RepairMissingRainTextures(new List<Material> { mat });
            Debug.Log($"[VRCRain] Inspector Material repair on '{mat.name}': fixed={fixedCount}.");
        }

        private static bool IsDuplicateMultiSelectInvocation(MenuCommand menuCommand)
        {
            // Unity invokes GameObject/* context MenuItems once per selected object; guard so we execute only once!
            return menuCommand != null && menuCommand.context != null && Selection.activeObject != menuCommand.context;
        }

        /// <summary>
        /// Checks whether a VRCRainWeatherController has valid, active OverheadOcclusionCamera & RenderTexture bindings.
        /// </summary>
        public static bool IsWeatherRigOcclusionHealthy(VRCRainWeatherController ctrl, out string diagnostic)
        {
            diagnostic = null;
            if (ctrl == null) { diagnostic = "场景未找到雨天主控。"; return false; }
            if (ctrl.occlusionDepthCamera == null)
            {
                diagnostic = "缺少顶视深度相机（OcclusionDepthCamera）引用，所有屋顶与防雨空气墙都会漏雨。";
                return false;
            }
            if (!ctrl.occlusionDepthCamera.gameObject.activeInHierarchy)
            {
                diagnostic = "子物体 OverheadOcclusionCamera 被禁用，屋顶防漏雨无法工作。";
                return false;
            }
            if (ctrl.occlusionDepthTexture == null)
            {
                diagnostic = "缺少深度贴图（RT_VRCRain_HeightDepth）引用，所有屋顶与防雨空气墙都会漏雨。";
                return false;
            }
            if (ctrl.occlusionDepthCamera.targetTexture != ctrl.occlusionDepthTexture)
            {
                diagnostic = "OverheadOcclusionCamera 的 Target Texture 与主控引用不一致，点击一键修复即可同步。";
                return false;
            }
            if (!ctrl.useOverheadOcclusion)
            {
                diagnostic = "主控的「屋顶防漏雨」开关当前处于关闭状态，室内将会漏雨。";
                return false;
            }
            return true;
        }

        /// <summary>
        /// One-click self-repair for VRCRainWeatherController occlusion camera & RenderTexture bindings
        /// (recovers or recreates OverheadOcclusionCamera and RT_VRCRain_HeightDepth, syncs Udon proxy, and refreshes SceneView!).
        /// </summary>
        public static bool AutoRepairWeatherRigOcclusion(VRCRainWeatherController ctrl)
        {
            if (ctrl == null) return false;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Auto-Repair VRCRain Overhead Occlusion");

            // 1. Recover or recreate OverheadOcclusionCamera
            Camera occCam = ctrl.occlusionDepthCamera;
            if (occCam == null)
            {
                Transform camT = ctrl.transform.Find("OverheadOcclusionCamera");
                if (camT != null) occCam = camT.GetComponent<Camera>();
                if (occCam == null) occCam = ctrl.GetComponentInChildren<Camera>(true);
            }
            if (occCam == null)
            {
                GameObject camGO = new GameObject("OverheadOcclusionCamera");
                camGO.transform.SetParent(ctrl.transform, false);
                camGO.transform.localPosition = new Vector3(0f, 32f, 0f);
                camGO.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                occCam = camGO.AddComponent<Camera>();
                occCam.orthographic = true;
                occCam.orthographicSize = Mathf.Max(8f, ctrl.occlusionOrthoSize);
                occCam.nearClipPlane = 0.5f;
                occCam.farClipPlane = 65f;
                occCam.clearFlags = CameraClearFlags.SolidColor;
                occCam.backgroundColor = Color.black;
                occCam.cullingMask = ~((1 << 1) | (1 << 2) | (1 << 4) | (1 << 5) | (1 << 9) | (1 << 10) | (1 << 12) | (1 << 13) | (1 << 14) | (1 << 15) | (1 << 16) | (1 << 18));
                occCam.stereoTargetEye = StereoTargetEyeMask.None;
                occCam.allowHDR = false;
                occCam.allowMSAA = false;
                occCam.useOcclusionCulling = false;
                occCam.depth = -100f;
                occCam.enabled = false;
                Undo.RegisterCreatedObjectUndo(camGO, "Recreate OverheadOcclusionCamera");
            }
            else if (!occCam.gameObject.activeSelf)
            {
                Undo.RecordObject(occCam.gameObject, "Activate OverheadOcclusionCamera");
                occCam.gameObject.SetActive(true);
            }

            // 2. Recover or recreate RT_VRCRain_HeightDepth.renderTexture
            RenderTexture occRT = ctrl.occlusionDepthTexture;
            if (occRT == null && occCam.targetTexture != null) occRT = occCam.targetTexture;
            if (occRT == null) occRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(HeightDepthRTPath);
            if (occRT == null)
            {
                EnsureAssetFolder(TexDir);
                RenderTextureDescriptor desc = new RenderTextureDescriptor(512, 512, RenderTextureFormat.Depth, 24)
                {
                    shadowSamplingMode = ShadowSamplingMode.RawDepth,
                    useMipMap = false,
                    autoGenerateMips = false,
                    sRGB = false
                };
                occRT = new RenderTexture(desc)
                {
                    name = "RT_VRCRain_HeightDepth",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 0
                };
                AssetDatabase.CreateAsset(occRT, HeightDepthRTPath);
                AssetDatabase.SaveAssets();
            }

            Undo.RecordObject(occCam, "Bind OverheadOcclusionCamera TargetTexture");
            occCam.targetTexture = occRT;
            occCam.orthographic = true;
            occCam.aspect = 1.0f;
            occCam.depth = -100f;
            occCam.stereoTargetEye = StereoTargetEyeMask.None;
            occCam.cullingMask &= ~((1 << 1) | (1 << 2) | (1 << 4) | (1 << 5) | (1 << 13) | (1 << 14));
            occCam.enabled = false;
            EditorUtility.SetDirty(occCam);

            Undo.RecordObject(ctrl, "Repair VRCRainWeatherController Occlusion Refs");
            ctrl.occlusionDepthCamera = occCam;
            ctrl.occlusionDepthTexture = occRT;
            ctrl.useOverheadOcclusion = true;
            if (ctrl.occlusionOrthoSize < 4f) ctrl.occlusionOrthoSize = 22f;
            if (ctrl.occlusionResolution < 64) ctrl.occlusionResolution = 512;

            UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
            EditorUtility.SetDirty(ctrl);

            Undo.CollapseUndoOperations(undoGroup);
            VRCRainSceneViewPreview.ForceRefreshNow();
            SceneView.RepaintAll();
            Debug.Log($"[VRCRain] Auto-repaired overhead roof occlusion on '{ctrl.gameObject.name}' (Camera='{occCam.name}', RT='{occRT.name}').");
            return true;
        }

        public static List<GameObject> FindSceneNoRainBlockers()
        {
            List<GameObject> result = new List<GameObject>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
            {
                if (r == null || r.hideFlags != HideFlags.None) continue;
                Material m = r.sharedMaterial;
                if (m != null && m.shader != null && m.shader.name == NoRainShaderName)
                {
                    result.Add(r.gameObject);
                }
            }
            return result;
        }

        public static GameObject CreateNoRainZone(bool cylinder)
        {
            Material blockerMat = AssetDatabase.LoadAssetAtPath<Material>(BlockerMatPath);
            if (blockerMat == null)
            {
                Shader sh = Shader.Find(NoRainShaderName);
                if (sh != null)
                {
                    blockerMat = new Material(sh);
                    blockerMat.enableInstancing = true;
                    EnsureAssetFolder("Assets/VRCRainSystem/Materials");
                    AssetDatabase.CreateAsset(blockerMat, BlockerMatPath);
                    AssetDatabase.SaveAssets();
                }
            }

            // Compute smart placement from selected scene objects (if any non-blocker objects selected)
            bool hasBounds = false;
            Bounds fitBounds = new Bounds();
            foreach (GameObject sel in Selection.gameObjects)
            {
                if (sel == null || !sel.scene.IsValid()) continue;
                if (sel.GetComponentInParent<VRCRainWeatherController>() != null) continue;
                Renderer[] rs = sel.GetComponentsInChildren<Renderer>(false);
                foreach (Renderer r in rs)
                {
                    if (r == null || IsBlockerOrOverlay(r)) continue;
                    // Ignore ParticleSystemRenderer / TrailRenderer / LineRenderer whose bounds can be giant or misleading
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    if (!hasBounds)
                    {
                        fitBounds = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        fitBounds.Encapsulate(r.bounds);
                    }
                }
            }

            GameObject go = null;
            if (!cylinder)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BlockerPrefabPath);
                if (prefab != null)
                {
                    go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                }
            }

            if (go == null)
            {
                go = GameObject.CreatePrimitive(cylinder ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                go.name = cylinder ? "VRCRain_NoRainCylinder" : "VRCRain_NoRainZone";
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    if (blockerMat != null) mr.sharedMaterial = blockerMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off; // Zero real shadow CPU/GPU cost; OverheadOcclusionCamera captures LightMode=Always depth pass!
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                }
                go.layer = 0; // Default layer: visible to OverheadOcclusionCamera
            }

            if (hasBounds)
            {
                go.transform.position = fitBounds.center;
                Vector3 sz = fitBounds.size + new Vector3(0.4f, 0.3f, 0.4f);
                if (cylinder)
                {
                    float diam = Mathf.Max(1.0f, Mathf.Max(sz.x, sz.z));
                    go.transform.localScale = new Vector3(diam, Mathf.Max(0.4f, sz.y * 0.5f), diam);
                }
                else
                {
                    go.transform.localScale = new Vector3(Mathf.Max(1.0f, sz.x), Mathf.Max(0.5f, sz.y), Mathf.Max(1.0f, sz.z));
                }
            }
            else
            {
                Vector3 pos = new Vector3(0f, 2f, 0f);
                SceneView sv = SceneView.lastActiveSceneView;
                if (sv != null && sv.camera != null)
                {
                    pos = sv.camera.transform.position + sv.camera.transform.forward * 7f;
                    pos.y = Mathf.Max(0.5f, pos.y);
                }
                go.transform.position = pos;
                go.transform.localScale = cylinder ? new Vector3(6f, 2f, 6f) : new Vector3(6f, 4f, 6f);
            }

            Undo.RegisterCreatedObjectUndo(go, "Create VRCRain No-Rain Zone");
            Selection.activeGameObject = go;
            VRCRainSceneViewPreview.ShowBlockersInEditor = true;
            VRCRainSceneViewPreview.ForceRefreshNow();
            return go;
        }

        // These shaders own their rendering passes. A material migration or an extra
        // overlay mesh would break the water, glass or sky, even if its asset is renamed.
        private static bool IsWeatherEffectShader(string name)
        {
            return name.StartsWith("VRCWater/", StringComparison.Ordinal)
                || name.StartsWith("VRChat/RainWindow/", StringComparison.Ordinal)
                || name.StartsWith("CloudSky/", StringComparison.Ordinal)
                || name.StartsWith("CloudSkyLite/", StringComparison.Ordinal);
        }

        private static bool IsBlockerOrOverlay(Renderer r)
        {
            if (r == null) return true;
            if (r.gameObject.name.EndsWith(OverlaySuffix, StringComparison.Ordinal)) return true;
            if (r.gameObject.name.EndsWith(RoofBlockerSuffix, StringComparison.Ordinal)) return true;
            Material[] mats = r.sharedMaterials;
            if (mats == null) return false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || m.shader == null) continue;
                string sn = m.shader.name;
                if (IsWeatherEffectShader(sn) || sn == NoRainShaderName || sn == OverlayShaderName ||
                    sn.Contains("RoofEaveDrip") || sn.Contains("UmbrellaRimCurtain") ||
                    sn.Contains("ClearUmbrellaCanopy") || sn.Contains("RainWindow") ||
                    sn.Contains("VolumetricRainFog") || sn.Contains("ParallaxRainShells"))
                {
                    return true;
                }
            }
            return false;
        }

        private static List<Terrain> CollectSelectedTerrains(bool includeChildren)
        {
            List<Terrain> list = new List<Terrain>();
            HashSet<Terrain> seen = new HashSet<Terrain>();
            foreach (GameObject sel in Selection.gameObjects)
            {
                if (sel == null || !sel.scene.IsValid()) continue;
                Terrain[] ts = includeChildren ? sel.GetComponentsInChildren<Terrain>(true) : sel.GetComponents<Terrain>();
                for (int i = 0; i < ts.Length; i++)
                {
                    if (ts[i] != null && seen.Add(ts[i])) list.Add(ts[i]);
                }
            }
            return list;
        }

        private static List<Terrain> FindNonWetSceneTerrains()
        {
            List<Terrain> list = new List<Terrain>();
            foreach (Terrain t in UnityEngine.Object.FindObjectsOfType<Terrain>(true))
            {
                if (t == null || !t.gameObject.scene.IsValid()) continue;
                bool isWet = t.materialTemplate != null && t.materialTemplate.shader != null
                    && t.materialTemplate.shader.name == WetTerrainShaderName;
                if (!isWet) list.Add(t);
            }
            return list;
        }

        private static Material EnsureDefaultWetTerrainMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(DefaultWetTerrainMatPath);
            if (mat != null && mat.shader != null && mat.shader.name == WetTerrainShaderName)
            {
                if (HasMissingRainTextures(mat))
                {
                    BindDefaultRainTextures(mat, overwriteExisting: false);
                    EditorUtility.SetDirty(mat);
                    AssetDatabase.SaveAssets();
                }
                return mat;
            }

            Shader sh = Shader.Find(WetTerrainShaderName);
            if (sh == null) return null;

            mat = new Material(sh);
            BindDefaultRainTextures(mat, overwriteExisting: true);
            EnsureAssetFolder("Assets/VRCRainSystem/Materials");
            AssetDatabase.CreateAsset(mat, DefaultWetTerrainMatPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        public static int ApplyWetTerrainToTargets(List<Terrain> terrains)
        {
            Material wetTerrainMat = EnsureDefaultWetTerrainMaterial();
            if (wetTerrainMat == null || terrains == null || terrains.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Enable VRCRain Wet Terrain");

            int count = 0;
            for (int i = 0; i < terrains.Count; i++)
            {
                Terrain t = terrains[i];
                if (t == null) continue;
                Undo.RecordObject(t, "Assign VRCRain Wet Terrain Material");
                t.materialTemplate = wetTerrainMat;
                EditorUtility.SetDirty(t);
                count++;
            }

            Undo.CollapseUndoOperations(undoGroup);
            VRCRainSceneViewPreview.ForceRefreshNow();
            SceneView.RepaintAll();
            return count;
        }

        private static int RestoreDefaultTerrainMaterial(List<Terrain> terrains)
        {
            if (terrains == null || terrains.Count == 0) return 0;
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore Default Terrain Material");

            int count = 0;
            for (int i = 0; i < terrains.Count; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.materialTemplate == null) continue;
                Undo.RecordObject(t, "Restore Default Terrain Material");
                t.materialTemplate = null;
                EditorUtility.SetDirty(t);
                count++;
            }
            Undo.CollapseUndoOperations(undoGroup);
            SceneView.RepaintAll();
            return count;
        }

        private static List<MeshRenderer> CollectSelectedTargetMeshRenderers(
            bool includeChildren, out int existingOverlays, out int skinnedCount, out bool hasCustomToon)
        {
            List<MeshRenderer> list = new List<MeshRenderer>();
            HashSet<MeshRenderer> seen = new HashSet<MeshRenderer>();
            HashSet<SkinnedMeshRenderer> seenSkinned = new HashSet<SkinnedMeshRenderer>();
            existingOverlays = 0;
            skinnedCount = 0;
            hasCustomToon = false;

            foreach (GameObject sel in Selection.gameObjects)
            {
                if (sel == null || !sel.scene.IsValid()) continue;
                if (sel.GetComponentInParent<VRCRainWeatherController>() != null) continue;

                MeshRenderer[] mrs = includeChildren
                    ? sel.GetComponentsInChildren<MeshRenderer>(true)
                    : sel.GetComponents<MeshRenderer>();

                for (int i = 0; i < mrs.Length; i++)
                {
                    MeshRenderer mr = mrs[i];
                    if (mr == null || seen.Contains(mr)) continue;
                    if (IsBlockerOrOverlay(mr)) continue;
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;

                    seen.Add(mr);
                    list.Add(mr);

                    if (FindDirectOverlayChild(mr.transform) != null)
                    {
                        existingOverlays++;
                    }

                    Material[] mats = mr.sharedMaterials;
                    if (mats != null)
                    {
                        for (int k = 0; k < mats.Length; k++)
                        {
                            if (mats[k] != null && mats[k].shader != null)
                            {
                                string sn = mats[k].shader.name;
                                if (sn.IndexOf("lilToon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    sn.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    sn.IndexOf("Toon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    sn.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    hasCustomToon = true;
                                }
                            }
                        }
                    }
                }

                SkinnedMeshRenderer[] smrs = includeChildren
                    ? sel.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    : sel.GetComponents<SkinnedMeshRenderer>();
                for (int i = 0; i < smrs.Length; i++)
                {
                    if (smrs[i] != null && seenSkinned.Add(smrs[i]) && !IsBlockerOrOverlay(smrs[i]))
                    {
                        skinnedCount++;
                    }
                }
            }
            return list;
        }

        private static List<GameObject> CollectSelectedOverlays(bool includeChildren)
        {
            List<GameObject> result = new List<GameObject>();
            HashSet<GameObject> seen = new HashSet<GameObject>();
            foreach (GameObject sel in Selection.gameObjects)
            {
                if (sel == null || !sel.scene.IsValid()) continue;
                Transform[] trs = includeChildren
                    ? sel.GetComponentsInChildren<Transform>(true)
                    : new[] { sel.transform };
                for (int i = 0; i < trs.Length; i++)
                {
                    GameObject go = trs[i].gameObject;
                    if (go == null || seen.Contains(go)) continue;
                    bool isOv = go.name.EndsWith(OverlaySuffix, StringComparison.Ordinal);
                    if (!isOv)
                    {
                        Renderer r = go.GetComponent<Renderer>();
                        if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null
                            && r.sharedMaterial.shader.name == OverlayShaderName)
                        {
                            isOv = true;
                        }
                    }
                    if (isOv)
                    {
                        seen.Add(go);
                        result.Add(go);
                    }
                }
            }
            return result;
        }

        private static Material EnsureDefaultOverlayMaterial(Material preferred)
        {
            if (preferred != null && preferred.shader != null && preferred.shader.name == OverlayShaderName)
            {
                return preferred;
            }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(DefaultOverlayMatPath);
            if (mat != null) return mat;

            Shader sh = Shader.Find(OverlayShaderName);
            if (sh == null) return null;

            mat = new Material(sh);
            mat.enableInstancing = true;
            BindDefaultRainTextures(mat);
            EnsureAssetFolder("Assets/VRCRainSystem/Materials");
            AssetDatabase.CreateAsset(mat, DefaultOverlayMatPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material DuplicateOverlayMaterial(Material src)
        {
            Material baseMat = EnsureDefaultOverlayMaterial(src);
            if (baseMat == null) return null;

            EnsureAssetFolder(CustomOverlayDir);
            string baseName = Selection.activeGameObject != null
                ? SanitizeFileName(Selection.activeGameObject.name)
                : "Custom";
            string dstPath = AssetDatabase.GenerateUniqueAssetPath($"{CustomOverlayDir}/M_VRCRain_Overlay_{baseName}.mat");
            Material copy = new Material(baseMat);
            copy.enableInstancing = true;
            AssetDatabase.CreateAsset(copy, dstPath);
            AssetDatabase.SaveAssets();
            return copy;
        }

        private static Material EnsureNoRainBlockerMaterial()
        {
            Material blockerMat = AssetDatabase.LoadAssetAtPath<Material>(BlockerMatPath);
            if (blockerMat != null) return blockerMat;
            Shader sh = Shader.Find(NoRainShaderName);
            if (sh == null) return null;
            blockerMat = new Material(sh);
            blockerMat.enableInstancing = true;
            EnsureAssetFolder("Assets/VRCRainSystem/Materials");
            AssetDatabase.CreateAsset(blockerMat, BlockerMatPath);
            AssetDatabase.SaveAssets();
            return blockerMat;
        }

        private static Transform FindDirectRoofBlockerChild(Transform parent)
        {
            if (parent == null) return null;
            for (int c = 0; c < parent.childCount; c++)
            {
                Transform ch = parent.GetChild(c);
                if (ch == null) continue;
                if (ch.name.EndsWith(RoofBlockerSuffix, StringComparison.Ordinal)) return ch;
                Renderer r = ch.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null
                    && r.sharedMaterial.shader.name == NoRainShaderName)
                {
                    return ch;
                }
            }
            return null;
        }

        private static List<GameObject> CollectSelectedRoofBlockers(bool includeChildren)
        {
            List<GameObject> result = new List<GameObject>();
            HashSet<GameObject> seen = new HashSet<GameObject>();
            foreach (GameObject sel in Selection.gameObjects)
            {
                if (sel == null || !sel.scene.IsValid()) continue;
                Transform[] trs = includeChildren
                    ? sel.GetComponentsInChildren<Transform>(true)
                    : new[] { sel.transform };
                for (int i = 0; i < trs.Length; i++)
                {
                    GameObject go = trs[i].gameObject;
                    if (go == null || seen.Contains(go)) continue;
                    if (go.name.EndsWith(RoofBlockerSuffix, StringComparison.Ordinal))
                    {
                        seen.Add(go);
                        result.Add(go);
                    }
                }
            }
            return result;
        }

        private static bool IsLikelyWaterSurfaceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("pool", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("pond", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("river", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("ocean", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("puddle", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("lake", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasHorizontalOrSlopedRoofGeometry(MeshRenderer mr, Mesh mesh)
        {
            Bounds b = mr.bounds;
            if (b.size.x < 0.45f || b.size.z < 0.45f || (b.size.x * b.size.z) < 0.55f)
            {
                return false;
            }
            if (mesh != null && mesh.isReadable)
            {
                Vector3[] norms = mesh.normals;
                if (norms != null && norms.Length > 0)
                {
                    int step = Mathf.Max(1, norms.Length / 64);
                    int slopedHits = 0;
                    int checkedCount = 0;
                    for (int i = 0; i < norms.Length; i += step)
                    {
                        Vector3 wn = mr.transform.TransformDirection(norms[i]);
                        float len = wn.magnitude;
                        if (len > 1e-4f && Mathf.Abs(wn.y / len) >= 0.30f)
                        {
                            slopedHits++;
                        }
                        checkedCount++;
                    }
                    if (checkedCount > 0)
                    {
                        return (slopedHits * 100 / checkedCount) >= 15;
                    }
                }
            }
            // Fallback for non-readable FBX meshes: horizontal/sloped roofs are wider than purely thin vertical panes
            return b.size.y <= Mathf.Max(b.size.x, b.size.z) * 1.15f;
        }

        /// <summary>
        /// Scans the open scene for horizontal or sloped transparent glass roofs/skylights (Queue >= 2501 / RenderType=Transparent)
        /// that are NOT yet covered by a VRCRain NoRainBlocker — because transparent glass never writes into RT_VRCRain_HeightDepth!
        /// </summary>
        public static List<MeshRenderer> FindUnsealedTransparentRoofs()
        {
            List<MeshRenderer> result = new List<MeshRenderer>();

            // Pre-collect active NoRainBlocker bounds so already-covered glass roofs are NOT flagged!
            List<Bounds> existingBlockerBounds = new List<Bounds>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (r == null || !r.enabled || r.hideFlags != HideFlags.None) continue;
                Material m = r.sharedMaterial;
                if (m != null && m.shader != null && m.shader.name == NoRainShaderName)
                {
                    existingBlockerBounds.Add(r.bounds);
                }
            }

            foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || !mr.enabled || !mr.gameObject.scene.IsValid() || mr.hideFlags != HideFlags.None) continue;
                if (IsBlockerOrOverlay(mr)) continue;
                if (mr.GetComponentInParent<VRCRainWeatherController>() != null) continue;
                if (mr.GetComponentInParent<VRCRainUmbrellaController>() != null) continue;
                if (IsLikelyWaterSurfaceName(mr.gameObject.name)) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool hasTransparentMat = false;
                bool skipMat = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader == null) continue;
                    string sn = m.shader.name;
                    if (sn.StartsWith("VRCRain/", StringComparison.Ordinal)) { skipMat = true; break; }
                    if (IsLikelyWaterSurfaceName(m.name) || IsLikelyWaterSurfaceName(sn)) { skipMat = true; break; }
                    string rt = m.GetTag("RenderType", false, "");
                    if (m.renderQueue >= 2501 || rt.IndexOf("Transparent", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasTransparentMat = true;
                    }
                }
                if (!hasTransparentMat || skipMat) continue;

                if (!HasHorizontalOrSlopedRoofGeometry(mr, mf.sharedMesh)) continue;

                // Already sealed by a direct roof-blocker child?
                if (FindDirectRoofBlockerChild(mr.transform) != null) continue;

                // Already covered overhead by an existing NoRainZone box/cylinder?
                Bounds gb = mr.bounds;
                bool coveredByZone = false;
                for (int bIdx = 0; bIdx < existingBlockerBounds.Count; bIdx++)
                {
                    Bounds bb = existingBlockerBounds[bIdx];
                    if (gb.center.x >= bb.min.x - 0.15f && gb.center.x <= bb.max.x + 0.15f &&
                        gb.center.z >= bb.min.z - 0.15f && gb.center.z <= bb.max.z + 0.15f &&
                        bb.max.y >= gb.min.y - 0.35f)
                    {
                        coveredByZone = true;
                        break;
                    }
                }
                if (coveredByZone) continue;

                result.Add(mr);
            }

            return result;
        }

        /// <summary>
        /// Creates a 1:1 exact-mesh invisible NoRainBlocker child on Layer 0 for transparent glass roofs,
        /// curved glass domes, skylights, or single-sided ceilings (0 real shadows, 100% transparent sunlight,
        /// 100% invisible in GameView/VRChat, 0 rain leakage indoors!).
        /// </summary>
        public static int ApplyGlassRoofBlockerToTargets(List<MeshRenderer> targets)
        {
            Material blockerMat = EnsureNoRainBlockerMaterial();
            if (blockerMat == null || targets == null || targets.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Seal Glass Roof with VRCRain NoRainBlocker");

            int count = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                MeshRenderer srcMr = targets[i];
                if (IsBlockerOrOverlay(srcMr)) continue;
                MeshFilter srcMf = srcMr.GetComponent<MeshFilter>();
                if (srcMf == null || srcMf.sharedMesh == null) continue;

                string childName = srcMr.gameObject.name + RoofBlockerSuffix;
                Transform existingTr = FindDirectRoofBlockerChild(srcMr.transform);
                GameObject blGO;
                if (existingTr != null)
                {
                    blGO = existingTr.gameObject;
                    Undo.RecordObject(blGO, "Update VRCRain Glass Roof Blocker");
                    if (!blGO.activeSelf) blGO.SetActive(true);
                }
                else
                {
                    blGO = new GameObject(childName);
                    blGO.transform.SetParent(srcMr.transform, false);
                    blGO.transform.localPosition = Vector3.zero;
                    blGO.transform.localRotation = Quaternion.identity;
                    blGO.transform.localScale = Vector3.one;
                    Undo.RegisterCreatedObjectUndo(blGO, "Create VRCRain Glass Roof Blocker");
                }

                // Layer 0 (Default): captured by OverheadOcclusionCamera even if parent glass is on Layer 1 (TransparentFX)!
                blGO.layer = 0;
                GameObjectUtility.SetStaticEditorFlags(blGO, 0);

                MeshFilter blMf = blGO.GetComponent<MeshFilter>();
                if (blMf == null) blMf = Undo.AddComponent<MeshFilter>(blGO);
                Undo.RecordObject(blMf, "Bind Glass Roof Blocker Mesh");
                blMf.sharedMesh = srcMf.sharedMesh;

                MeshRenderer blMr = blGO.GetComponent<MeshRenderer>();
                if (blMr == null) blMr = Undo.AddComponent<MeshRenderer>(blGO);
                Undo.RecordObject(blMr, "Configure Glass Roof Blocker Renderer");

                int subCount = Mathf.Max(1, srcMf.sharedMesh.subMeshCount);
                Material[] slots = new Material[subCount];
                for (int s = 0; s < subCount; s++) slots[s] = blockerMat;
                blMr.sharedMaterials = slots;
                blMr.shadowCastingMode = ShadowCastingMode.Off; // Zero real sun/moon shadows; sunlight passes right through glass!
                blMr.receiveShadows = false;
                blMr.lightProbeUsage = LightProbeUsage.Off;
                blMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                blMr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                EditorUtility.SetDirty(blGO);
                count++;
            }

            Undo.CollapseUndoOperations(undoGroup);
            VRCRainSceneViewPreview.ForceRefreshNow();
            SceneView.RepaintAll();
            return count;
        }

        private static Transform FindDirectOverlayChild(Transform parent)
        {
            if (parent == null) return null;
            for (int c = 0; c < parent.childCount; c++)
            {
                Transform ch = parent.GetChild(c);
                if (ch == null) continue;
                if (ch.name.EndsWith(OverlaySuffix, StringComparison.Ordinal))
                {
                    return ch;
                }
                Renderer r = ch.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null
                    && r.sharedMaterial.shader.name == OverlayShaderName)
                {
                    return ch;
                }
            }
            return null;
        }

        public static int ApplyOverlayToTargets(List<MeshRenderer> targets, Material overlayMat)
        {
            Material mat = EnsureDefaultOverlayMaterial(overlayMat);
            if (mat == null || targets == null || targets.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply VRCRain Wet Overlay");

            int count = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                MeshRenderer srcMr = targets[i];
                if (IsBlockerOrOverlay(srcMr)) continue;
                MeshFilter srcMf = srcMr.GetComponent<MeshFilter>();
                if (srcMf == null || srcMf.sharedMesh == null) continue;

                string childName = srcMr.gameObject.name + OverlaySuffix;
                Transform existingTr = FindDirectOverlayChild(srcMr.transform);
                GameObject ovGO;
                if (existingTr != null)
                {
                    ovGO = existingTr.gameObject;
                    Undo.RecordObject(ovGO, "Update VRCRain Overlay");
                    if (!ovGO.activeSelf) ovGO.SetActive(true);
                }
                else
                {
                    ovGO = new GameObject(childName);
                    ovGO.transform.SetParent(srcMr.transform, false);
                    ovGO.transform.localPosition = Vector3.zero;
                    ovGO.transform.localRotation = Quaternion.identity;
                    ovGO.transform.localScale = Vector3.one;
                    Undo.RegisterCreatedObjectUndo(ovGO, "Create VRCRain Overlay");
                }

                // Layer 1 (TransparentFX): invisible to OverheadOcclusionCamera so overlay never self-occludes!
                ovGO.layer = 1;
                GameObjectUtility.SetStaticEditorFlags(ovGO, 0);

                MeshFilter ovMf = ovGO.GetComponent<MeshFilter>();
                if (ovMf == null) ovMf = Undo.AddComponent<MeshFilter>(ovGO);
                Undo.RecordObject(ovMf, "Bind Overlay Mesh");
                ovMf.sharedMesh = srcMf.sharedMesh;

                MeshRenderer ovMr = ovGO.GetComponent<MeshRenderer>();
                if (ovMr == null) ovMr = Undo.AddComponent<MeshRenderer>(ovGO);
                Undo.RecordObject(ovMr, "Configure Overlay Renderer");

                int subCount = Mathf.Max(1, srcMf.sharedMesh.subMeshCount);
                Material[] slots = new Material[subCount];
                for (int s = 0; s < subCount; s++) slots[s] = mat;
                ovMr.sharedMaterials = slots;
                ovMr.shadowCastingMode = ShadowCastingMode.Off;
                ovMr.receiveShadows = false;
                ovMr.lightProbeUsage = LightProbeUsage.Off;
                ovMr.reflectionProbeUsage = srcMr.reflectionProbeUsage;
                ovMr.probeAnchor = srcMr.probeAnchor;

                EditorUtility.SetDirty(ovGO);
                count++;
            }

            Undo.CollapseUndoOperations(undoGroup);
            SceneView.RepaintAll();
            return count;
        }

        private static int RemoveOverlays(List<GameObject> overlays)
        {
            if (overlays == null || overlays.Count == 0) return 0;
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Remove VRCRain Wet Overlay");
            int removed = 0;
            for (int i = 0; i < overlays.Count; i++)
            {
                GameObject ov = overlays[i];
                if (ov == null) continue;
                // Guard baked Prefab asset children (Unity forbids DestroyObjectImmediate on non-override Prefab children!)
                if (PrefabUtility.IsPartOfPrefabInstance(ov) && !PrefabUtility.IsAddedGameObjectOverride(ov))
                {
                    Undo.RecordObject(ov, "Disable Prefab VRCRain Overlay");
                    ov.SetActive(false);
                    Debug.LogWarning($"[VRCRain] '{ov.name}' belongs to a source Prefab and cannot be destroyed directly; disabled it instead.");
                }
                else
                {
                    Undo.DestroyObjectImmediate(ov);
                }
                removed++;
            }
            Undo.CollapseUndoOperations(undoGroup);
            SceneView.RepaintAll();
            return removed;
        }

        private static int ConvertTargetsToLitWetSurface(List<MeshRenderer> targets, bool cloneMaterials, out int skippedAlreadyWet)
        {
            skippedAlreadyWet = 0;
            Shader wetShader = Shader.Find(WetSurfaceShaderName);
            if (wetShader == null || targets == null || targets.Count == 0) return 0;

            if (cloneMaterials)
            {
                EnsureAssetFolder(ConvertedMatDir);
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Convert Materials to VRCRain LitWetSurface");

            Dictionary<Material, Material> convertedMap = new Dictionary<Material, Material>();
            HashSet<Material> skippedSet = new HashSet<Material>();

            for (int i = 0; i < targets.Count; i++)
            {
                MeshRenderer mr = targets[i];
                if (mr == null) continue;
                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool rendererDirty = false;
                for (int s = 0; s < mats.Length; s++)
                {
                    Material orig = mats[s];
                    if (orig == null || IsSystemNonSurfaceVRCRainMaterial(orig)) continue;

                    if (orig.shader != null && orig.shader.name.StartsWith("VRCRain/", StringComparison.Ordinal))
                    {
                        if (skippedSet.Add(orig)) skippedAlreadyWet++;
                        continue;
                    }

                    if (!convertedMap.TryGetValue(orig, out Material dst))
                    {
                        dst = MigrateSingleMaterialToWet(orig, wetShader, WetMaterialPreset.GeneralSurface, cloneMaterials, out _);
                        convertedMap[orig] = dst;
                    }

                    if (dst != null && mats[s] != dst)
                    {
                        mats[s] = dst;
                        rendererDirty = true;
                    }
                }

                if (rendererDirty)
                {
                    Undo.RecordObject(mr, "Assign Converted VRCRain Materials");
                    mr.sharedMaterials = mats;
                    EditorUtility.SetDirty(mr);
                }
            }

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undoGroup);
            VRCRainSceneViewPreview.ForceRefreshNow();
            SceneView.RepaintAll();
            return convertedMap.Count;
        }

        // =========================================================================
        // Material-First 1-Click Wetness Engine (Supports .mat, folders, embedded FBX mats,
        // Standard / lilToon / lilPBR / Poiyomi / URP / UTS2 property migration + scene swap)
        // =========================================================================
        private static bool IsSystemNonSurfaceVRCRainMaterial(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            string sn = mat.shader.name;
            if (IsWeatherEffectShader(sn) || sn.StartsWith("VRCSnow/", StringComparison.Ordinal)) return true;
            if (!sn.StartsWith("VRCRain/", StringComparison.Ordinal)) return false;
            return sn != WetSurfaceShaderName && sn != WetFoliageShaderName && sn != WetTerrainShaderName;
        }

        private static bool IsReadOnlyMaterialAsset(Material mat)
        {
            if (mat == null) return true;
            string p = AssetDatabase.GetAssetPath(mat);
            if (string.IsNullOrEmpty(p)) return true;
            if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) return true;
            if (AssetDatabase.IsSubAsset(mat)) return true;
            if (!p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool IsCustomToonShaderName(string sn)
        {
            if (string.IsNullOrEmpty(sn)) return false;
            return sn.IndexOf("lilToon", StringComparison.OrdinalIgnoreCase) >= 0
                || sn.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) >= 0
                || sn.IndexOf("Toon", StringComparison.OrdinalIgnoreCase) >= 0
                || sn.IndexOf("UTS", StringComparison.OrdinalIgnoreCase) >= 0
                || sn.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasMissingRainTextures(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            string sn = mat.shader.name;
            if (sn != WetSurfaceShaderName && sn != WetTerrainShaderName && sn != OverlayShaderName) return false;
            if (mat.HasProperty("_PuddleMaskTex") && mat.GetTexture("_PuddleMaskTex") == null) return true;
            if (mat.HasProperty("_FlowRainArray") && mat.GetTexture("_FlowRainArray") == null) return true;
            if (mat.HasProperty("_FlowMotionArray") && mat.GetTexture("_FlowMotionArray") == null) return true;
            return false;
        }

        private static List<Material> CollectTargetMaterialsForWetness(
            Material manualDrop, out int missingTexCount, out bool hasCustomToon, out int readOnlyCount)
        {
            List<Material> result = new List<Material>();
            HashSet<Material> seen = new HashSet<Material>();
            int localMissing = 0;
            bool localToon = false;
            int localReadOnly = 0;

            void TryAdd(Material m)
            {
                if (m == null || seen.Contains(m)) return;
                if (IsSystemNonSurfaceVRCRainMaterial(m)) return;
                seen.Add(m);
                result.Add(m);
                if (HasMissingRainTextures(m)) localMissing++;
                if (m.shader != null && IsCustomToonShaderName(m.shader.name)) localToon = true;
                if (IsReadOnlyMaterialAsset(m)) localReadOnly++;
            }

            if (manualDrop != null)
            {
                TryAdd(manualDrop);
                missingTexCount = localMissing;
                hasCustomToon = localToon;
                readOnlyCount = localReadOnly;
                return result;
            }

            UnityEngine.Object[] objs = Selection.objects;
            if (objs != null)
            {
                for (int i = 0; i < objs.Length; i++)
                {
                    UnityEngine.Object o = objs[i];
                    if (o == null) continue;
                    if (o is Material m)
                    {
                        TryAdd(m);
                    }
                    else
                    {
                        string path = AssetDatabase.GetAssetPath(o);
                        if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
                        {
                            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { path });
                            for (int g = 0; g < guids.Length; g++)
                            {
                                string mp = AssetDatabase.GUIDToAssetPath(guids[g]);
                                // Avoid bulk-converting core VRCRainSystem materials if user selects Assets/ root
                                if (mp.StartsWith("Assets/VRCRainSystem/Materials/", StringComparison.OrdinalIgnoreCase)) continue;
                                TryAdd(AssetDatabase.LoadAssetAtPath<Material>(mp));
                            }
                        }
                    }
                }
            }

            missingTexCount = localMissing;
            hasCustomToon = localToon;
            readOnlyCount = localReadOnly;
            return result;
        }

        private static List<MeshRenderer> FindSceneRenderersUsingMaterials(List<Material> mats)
        {
            List<MeshRenderer> users = new List<MeshRenderer>();
            if (mats == null || mats.Count == 0) return users;
            HashSet<Material> matSet = new HashSet<Material>(mats);
            foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (mr == null || !mr.gameObject.scene.IsValid()) continue;
                if (IsBlockerOrOverlay(mr)) continue;
                if (mr.GetComponentInParent<VRCRainWeatherController>() != null) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Material[] shared = mr.sharedMaterials;
                if (shared == null) continue;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] != null && matSet.Contains(shared[i]))
                    {
                        users.Add(mr);
                        break;
                    }
                }
            }
            return users;
        }

        public static int RepairMissingRainTextures(List<Material> materials)
        {
            if (materials == null || materials.Count == 0) return 0;
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Repair Missing VRCRain Textures");

            int fixedCount = 0;
            for (int i = 0; i < materials.Count; i++)
            {
                Material m = materials[i];
                if (!HasMissingRainTextures(m)) continue;
                Undo.RecordObject(m, "Fill VRCRain Default Textures");
                BindDefaultRainTextures(m, overwriteExisting: false);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                fixedCount++;
            }

            if (fixedCount > 0)
            {
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);
                VRCRainSceneViewPreview.ForceRefreshNow();
                SceneView.RepaintAll();
            }
            return fixedCount;
        }

        public static int ConvertMaterialAssetsToWet(
            List<Material> materials,
            WetMaterialPreset preset,
            bool cloneMaterials,
            out int repairedCount,
            out int clonedCount,
            out int replacedSceneRenderers)
        {
            repairedCount = 0;
            clonedCount = 0;
            replacedSceneRenderers = 0;

            string targetShaderName = (preset == WetMaterialPreset.FoliageCutout) ? WetFoliageShaderName : WetSurfaceShaderName;
            Shader targetShader = Shader.Find(targetShaderName);
            if (targetShader == null || materials == null || materials.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add VRCRain Wetness to Selected Materials");

            Dictionary<Material, Material> clonedSwapMap = new Dictionary<Material, Material>();
            Material lastCloned = null;
            int upgradedCount = 0;

            for (int i = 0; i < materials.Count; i++)
            {
                Material orig = materials[i];
                if (orig == null || IsSystemNonSurfaceVRCRainMaterial(orig)) continue;

                // Never overwrite Terrain shader — only repair its missing rain textures!
                if (orig.shader != null && orig.shader.name == WetTerrainShaderName)
                {
                    if (HasMissingRainTextures(orig))
                    {
                        Undo.RecordObject(orig, "Repair VRCRain Terrain Textures");
                        BindDefaultRainTextures(orig, overwriteExisting: false);
                        orig.enableInstancing = true;
                        EditorUtility.SetDirty(orig);
                        repairedCount++;
                    }
                    continue;
                }

                // Already on target shader: repair missing textures & apply Wall/General puddle preset cleanly without losing tweaks!
                if (orig.shader != null && orig.shader.name == targetShaderName)
                {
                    bool modified = false;
                    if (HasMissingRainTextures(orig))
                    {
                        Undo.RecordObject(orig, "Repair VRCRain Material Textures");
                        BindDefaultRainTextures(orig, overwriteExisting: false);
                        orig.enableInstancing = true;
                        repairedCount++;
                        modified = true;
                    }
                    if (preset == WetMaterialPreset.WallNoPuddle && orig.HasProperty("_PuddleCoverage") && orig.GetFloat("_PuddleCoverage") > 0.001f)
                    {
                        Undo.RecordObject(orig, "Set Wall-Only Wet Preset");
                        orig.SetFloat("_PuddleCoverage", 0.0f);
                        if (orig.HasProperty("_EnableWallDrips")) orig.SetFloat("_EnableWallDrips", 1.0f);
                        upgradedCount++;
                        modified = true;
                    }
                    else if (preset == WetMaterialPreset.GeneralSurface && orig.HasProperty("_PuddleCoverage") && orig.GetFloat("_PuddleCoverage") <= 0.001f)
                    {
                        Undo.RecordObject(orig, "Set General Wet Preset");
                        orig.SetFloat("_PuddleCoverage", 0.68f);
                        upgradedCount++;
                        modified = true;
                    }
                    if (modified) EditorUtility.SetDirty(orig);
                    continue;
                }

                Material dst = MigrateSingleMaterialToWet(orig, targetShader, preset, cloneMaterials, out bool didClone);
                if (dst != null)
                {
                    upgradedCount++;
                    if (didClone)
                    {
                        clonedCount++;
                        lastCloned = dst;
                        clonedSwapMap[orig] = dst;
                    }
                }
            }

            // If cloned, automatically swap references on MeshRenderers in the currently open scene for instant WYSIWYG feedback!
            if (clonedSwapMap.Count > 0)
            {
                foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
                {
                    if (r == null || !r.gameObject.scene.IsValid()) continue;
                    Material[] mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    bool dirty = false;
                    for (int s = 0; s < mats.Length; s++)
                    {
                        if (mats[s] != null && clonedSwapMap.TryGetValue(mats[s], out Material swapped))
                        {
                            mats[s] = swapped;
                            dirty = true;
                        }
                    }
                    if (dirty)
                    {
                        Undo.RecordObject(r, "Replace Scene Material with Cloned VRCRain Wet Material");
                        r.sharedMaterials = mats;
                        EditorUtility.SetDirty(r);
                        replacedSceneRenderers++;
                    }
                }
            }

            if (upgradedCount > 0 || repairedCount > 0)
            {
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);
                if (lastCloned != null) EditorGUIUtility.PingObject(lastCloned);
                VRCRainSceneViewPreview.ForceRefreshNow();
                SceneView.RepaintAll();
            }

            return upgradedCount;
        }

        private static Material MigrateSingleMaterialToWet(
            Material orig,
            Shader targetShader,
            WetMaterialPreset preset,
            bool cloneMaterials,
            out bool didClone)
        {
            didClone = false;
            if (orig == null || targetShader == null) return null;

            // Extract original PBR/Toon properties BEFORE switching shader
            Texture albedo = GetFirstTex(orig, "_MainTex", "_BaseMap", "_Albedo", "_Diffuse");
            Vector2 texScale = Vector2.one;
            Vector2 texOffset = Vector2.zero;
            if (orig.HasProperty("_MainTex"))
            {
                texScale = orig.GetTextureScale("_MainTex");
                texOffset = orig.GetTextureOffset("_MainTex");
            }
            else if (orig.HasProperty("_BaseMap"))
            {
                texScale = orig.GetTextureScale("_BaseMap");
                texOffset = orig.GetTextureOffset("_BaseMap");
            }

            Color tint = Color.white;
            if (orig.HasProperty("_Color")) tint = orig.GetColor("_Color");
            else if (orig.HasProperty("_BaseColor")) tint = orig.GetColor("_BaseColor");
            else if (orig.HasProperty("_TintColor")) tint = orig.GetColor("_TintColor");

            Texture normalTex = GetFirstTex(orig, "_BumpMap", "_NormalMap", "_MainNormalMap");
            float bumpScale = orig.HasProperty("_BumpScale") ? orig.GetFloat("_BumpScale")
                            : (orig.HasProperty("_NormalScale") ? orig.GetFloat("_NormalScale")
                            : (orig.HasProperty("_BumpMapScale") ? orig.GetFloat("_BumpMapScale") : 1.0f));

            float gloss = 0.24f;
            if (orig.HasProperty("_MetallicGlossMap") && orig.GetTexture("_MetallicGlossMap") != null && orig.HasProperty("_GlossMapScale"))
                gloss = orig.GetFloat("_GlossMapScale");
            else if (orig.HasProperty("_Glossiness"))
                gloss = orig.GetFloat("_Glossiness");
            else if (orig.HasProperty("_Smoothness"))
                gloss = orig.GetFloat("_Smoothness");

            float metallic = orig.HasProperty("_Metallic") ? orig.GetFloat("_Metallic") : 0.0f;
            float cutoff = orig.HasProperty("_Cutoff") ? orig.GetFloat("_Cutoff")
                         : (orig.HasProperty("_AlphaCutoff") ? orig.GetFloat("_AlphaCutoff") : 0.42f);

            // Always clone read-only / embedded FBX / Packages / built-in materials so Unity never errors or wipes edits!
            bool forceClone = cloneMaterials || IsReadOnlyMaterialAsset(orig);

            Material dst;
            if (forceClone)
            {
                EnsureAssetFolder(ConvertedMatDir);
                dst = new Material(targetShader);
                string suffix = preset == WetMaterialPreset.FoliageCutout ? "_VRCRainFoliage.mat" : "_VRCRainWet.mat";
                string safeName = SanitizeFileName(orig.name);
                string outPath = AssetDatabase.GenerateUniqueAssetPath($"{ConvertedMatDir}/{safeName}{suffix}");
                AssetDatabase.CreateAsset(dst, outPath);
                didClone = true;
            }
            else
            {
                Undo.RecordObject(orig, "Convert Material to VRCRain Wet");
                orig.shader = targetShader;
                dst = orig;
            }

            if (albedo != null && dst.HasProperty("_MainTex")) dst.SetTexture("_MainTex", albedo);
            if (dst.HasProperty("_MainTex"))
            {
                dst.SetTextureScale("_MainTex", texScale);
                dst.SetTextureOffset("_MainTex", texOffset);
            }
            if (dst.HasProperty("_Color")) dst.SetColor("_Color", tint);
            if (normalTex != null && dst.HasProperty("_BumpMap")) dst.SetTexture("_BumpMap", normalTex);
            if (dst.HasProperty("_BumpScale")) dst.SetFloat("_BumpScale", bumpScale);
            if (dst.HasProperty("_Glossiness")) dst.SetFloat("_Glossiness", Mathf.Clamp01(gloss));
            if (dst.HasProperty("_Metallic")) dst.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (dst.HasProperty("_UseRoofOcclusion")) dst.SetFloat("_UseRoofOcclusion", 1.0f);

            if (preset == WetMaterialPreset.FoliageCutout)
            {
                if (dst.HasProperty("_Cutoff")) dst.SetFloat("_Cutoff", Mathf.Clamp(cutoff, 0.05f, 0.95f));
            }
            else
            {
                if (preset == WetMaterialPreset.WallNoPuddle && dst.HasProperty("_PuddleCoverage"))
                {
                    dst.SetFloat("_PuddleCoverage", 0.0f);
                }
                else if (dst.HasProperty("_PuddleCoverage"))
                {
                    dst.SetFloat("_PuddleCoverage", 0.68f);
                }
                if (dst.HasProperty("_EnableWallDrips")) dst.SetFloat("_EnableWallDrips", 1.0f);
                BindDefaultRainTextures(dst, overwriteExisting: true);
            }

            dst.enableInstancing = true;
            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static Texture GetFirstTex(Material m, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (m.HasProperty(names[i]))
                {
                    Texture t = m.GetTexture(names[i]);
                    if (t != null) return t;
                }
            }
            return null;
        }

        private static void BindDefaultRainTextures(Material mat, bool overwriteExisting = true)
        {
            if (mat == null) return;
            Texture2D puddleMask = AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleMaskPath);
            Texture2D puddleWind = AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleWindPath);
            Texture2DArray flowArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(SlopeFlowPath);
            Texture2DArray mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(SlopeMvPath);

            if (puddleMask != null && mat.HasProperty("_PuddleMaskTex") && (overwriteExisting || mat.GetTexture("_PuddleMaskTex") == null))
                mat.SetTexture("_PuddleMaskTex", puddleMask);
            if (puddleWind != null && mat.HasProperty("_PuddleWindNormal") && (overwriteExisting || mat.GetTexture("_PuddleWindNormal") == null))
                mat.SetTexture("_PuddleWindNormal", puddleWind);
            if (flowArr != null && mat.HasProperty("_FlowRainArray") && (overwriteExisting || mat.GetTexture("_FlowRainArray") == null))
                mat.SetTexture("_FlowRainArray", flowArr);
            if (mvArr != null && mat.HasProperty("_FlowMotionArray") && (overwriteExisting || mat.GetTexture("_FlowMotionArray") == null))
                mat.SetTexture("_FlowMotionArray", mvArr);
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(cur, parts[i]);
                }
                cur = next;
            }
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Material";
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] buf = raw.ToCharArray();
            for (int i = 0; i < buf.Length; i++)
            {
                if (Array.IndexOf(invalid, buf[i]) >= 0 || buf[i] == ' ')
                {
                    buf[i] = '_';
                }
            }
            return new string(buf);
        }
    }
}
#endif
