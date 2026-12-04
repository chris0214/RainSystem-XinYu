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

        private const string BlockerMatPath = "Assets/VRCRainSystem/Materials/M_VRCRain_NoRainBlocker.mat";
        private const string BlockerPrefabPath = "Assets/VRCRainSystem/Prefabs/VRCRain_NoRainZone.prefab";
        private const string DefaultOverlayMatPath = "Assets/VRCRainSystem/Materials/M_VRCRain_WetOverlay.mat";
        private const string CustomOverlayDir = "Assets/VRCRainSystem/Materials/CustomOverlays";
        private const string ConvertedMatDir = "Assets/VRCRainSystem/Materials/Converted";

        private const string TexDir = "Assets/VRCRainSystem/Textures";
        private const string PuddleMaskPath = TexDir + "/T_VRCRain_PuddleMask.png";
        private const string PuddleWindPath = TexDir + "/T_VRCRain_PuddleWind_N.png";
        private const string SlopeFlowPath  = TexDir + "/T_VRCRain_SlopeFlowArray_2K.png";
        private const string SlopeMvPath    = TexDir + "/T_VRCRain_SlopeMotionArray_1K.png";

        private const string OverlaySuffix = "_VRCRainOverlay";

        private static readonly GUIContent[] ApplyModeItems =
        {
            new GUIContent("叠加雨水层（保留原 Shader）", "在物体表面生成共享网格的透明叠加层，完整保留 lilToon / lilPBR / Poiyomi / 自定义 Shader，随时可一键移除。"),
            new GUIContent("转为湿润 PBR（替换 Shader）", "将 Standard / 普通 PBR 材质迁移为内置 VRCRain/Surface/LitWetSurface，零额外 DrawCall 且支持积水压平法线。")
        };

        private int _applyMode = 0; // 0 = Overlay, 1 = Convert PBR
        private bool _includeChildren = true;
        private bool _cloneOnConvert = true;
        private Material _overlayMaterial;
        private string _lastFeedback;
        private VRCRainEditorUI.StatusKind _lastFeedbackKind = VRCRainEditorUI.StatusKind.Ok;

        public void DrawGUI()
        {
            if (_overlayMaterial == null)
            {
                _overlayMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultOverlayMatPath);
            }

            VRCRainWeatherController ctrl = UnityEngine.Object.FindObjectOfType<VRCRainWeatherController>();

            DrawNoRainSection(ctrl);
            EditorGUILayout.Space(2f);
            DrawQuickApplySection();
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

            EditorGUILayout.Space(2f);
            if (VRCRainEditorUI.DrawSubFoldout("NoRainTips", "使用说明与异形建筑技巧", false))
            {
                EditorGUILayout.LabelField(
                    "1. 与现有屋顶自动遮挡无缝叠加：普通实心屋顶无需额外放置，仅对玻璃顶、单面镂空顶、挑檐或容易飘雨的室内区域补放空气墙。\n" +
                    "2. 异形房间可直接把任意自定义 Mesh 的材质替换为 M_VRCRain_NoRainBlocker（Layer 保持 Default，关闭碰撞体与 Receive Shadows），即成为异形防雨区。\n" +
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

            List<MeshRenderer> targets = CollectSelectedTargetMeshRenderers(_includeChildren, out int existingOverlays, out int skinnedCount, out bool hasCustomToon);

            EditorGUILayout.BeginHorizontal();
            string selSummary = targets.Count > 0
                ? $"已选可用网格：{targets.Count} 个" + (existingOverlays > 0 ? $"（其中 {existingOverlays} 个已有叠加层）" : "")
                : "请先在 Hierarchy 或 Scene 中选中地面、墙面或建筑物体";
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

            if (!string.IsNullOrEmpty(_lastFeedback))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField(_lastFeedback, VRCRainEditorUI.GetStatusStyle(_lastFeedbackKind));
            }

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

        private static bool IsDuplicateMultiSelectInvocation(MenuCommand menuCommand)
        {
            // Unity invokes GameObject/* context MenuItems once per selected object; guard so we execute only once!
            return menuCommand != null && menuCommand.context != null && Selection.activeObject != menuCommand.context;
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

        private static bool IsBlockerOrOverlay(Renderer r)
        {
            if (r == null) return true;
            if (r.gameObject.name.EndsWith(OverlaySuffix, StringComparison.Ordinal)) return true;
            Material[] mats = r.sharedMaterials;
            if (mats == null) return false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || m.shader == null) continue;
                string sn = m.shader.name;
                if (sn == NoRainShaderName || sn == OverlayShaderName ||
                    sn.Contains("RoofEaveDrip") || sn.Contains("UmbrellaRimCurtain") ||
                    sn.Contains("ClearUmbrellaCanopy") || sn.Contains("RainWindow") ||
                    sn.Contains("VolumetricRainFog") || sn.Contains("ParallaxRainShells"))
                {
                    return true;
                }
            }
            return false;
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
                if (srcMr == null) continue;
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
                    if (orig == null) continue;

                    if (orig.shader != null && orig.shader.name.StartsWith("VRCRain/", StringComparison.Ordinal))
                    {
                        if (skippedSet.Add(orig)) skippedAlreadyWet++;
                        continue;
                    }

                    if (!convertedMap.TryGetValue(orig, out Material dst))
                    {
                        // Extract original PBR properties BEFORE switching shader
                        Texture albedo = GetFirstTex(orig, "_MainTex", "_BaseMap", "_Albedo");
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

                        Texture normalTex = GetFirstTex(orig, "_BumpMap", "_NormalMap");
                        float bumpScale = orig.HasProperty("_BumpScale") ? orig.GetFloat("_BumpScale") : 1.0f;
                        float gloss = orig.HasProperty("_Glossiness") ? orig.GetFloat("_Glossiness")
                                    : (orig.HasProperty("_Smoothness") ? orig.GetFloat("_Smoothness") : 0.25f);
                        float metallic = orig.HasProperty("_Metallic") ? orig.GetFloat("_Metallic") : 0.0f;

                        // Guard Unity read-only built-in materials (e.g. Default-Material) so we NEVER mutate editor builtins!
                        string origAssetPath = AssetDatabase.GetAssetPath(orig);
                        bool forceClone = cloneMaterials
                            || string.IsNullOrEmpty(origAssetPath)
                            || origAssetPath.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase)
                            || origAssetPath.StartsWith("Library/", StringComparison.OrdinalIgnoreCase);

                        if (forceClone)
                        {
                            EnsureAssetFolder(ConvertedMatDir);
                            dst = new Material(wetShader);
                            string safeName = SanitizeFileName(orig.name);
                            string outPath = AssetDatabase.GenerateUniqueAssetPath($"{ConvertedMatDir}/{safeName}_VRCRainWet.mat");
                            AssetDatabase.CreateAsset(dst, outPath);
                        }
                        else
                        {
                            Undo.RecordObject(orig, "Convert Material to VRCRain LitWetSurface");
                            orig.shader = wetShader;
                            dst = orig;
                        }

                        if (albedo != null) dst.SetTexture("_MainTex", albedo);
                        dst.SetTextureScale("_MainTex", texScale);
                        dst.SetTextureOffset("_MainTex", texOffset);
                        dst.SetColor("_Color", tint);
                        if (normalTex != null) dst.SetTexture("_BumpMap", normalTex);
                        dst.SetFloat("_BumpScale", bumpScale);
                        dst.SetFloat("_Glossiness", Mathf.Clamp01(gloss));
                        dst.SetFloat("_Metallic", Mathf.Clamp01(metallic));
                        dst.enableInstancing = true;
                        BindDefaultRainTextures(dst);
                        EditorUtility.SetDirty(dst);

                        convertedMap[orig] = dst;
                    }

                    if (mats[s] != dst)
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
            SceneView.RepaintAll();
            return convertedMap.Count;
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

        private static void BindDefaultRainTextures(Material mat)
        {
            if (mat == null) return;
            Texture2D puddleMask = AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleMaskPath);
            Texture2D puddleWind = AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleWindPath);
            Texture2DArray flowArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(SlopeFlowPath);
            Texture2DArray mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(SlopeMvPath);

            if (puddleMask != null && mat.HasProperty("_PuddleMaskTex")) mat.SetTexture("_PuddleMaskTex", puddleMask);
            if (puddleWind != null && mat.HasProperty("_PuddleWindNormal")) mat.SetTexture("_PuddleWindNormal", puddleWind);
            if (flowArr != null && mat.HasProperty("_FlowRainArray")) mat.SetTexture("_FlowRainArray", flowArr);
            if (mvArr != null && mat.HasProperty("_FlowMotionArray")) mat.SetTexture("_FlowMotionArray", mvArr);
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
