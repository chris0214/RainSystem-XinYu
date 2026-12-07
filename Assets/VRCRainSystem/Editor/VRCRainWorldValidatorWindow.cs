#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UdonSharpEditor;
using VRC.SDK3.Components;

namespace VRCRain.Editor
{
    /// <summary>
    /// Reusable VRChat World Setup Validator & UnityPackage Exporter drawer
    /// hosted inside the unified VRCRain Control Panel (and backwards-compatible standalone window).
    /// </summary>
    internal sealed class VRCRainValidatorDrawer
    {
        private struct CheckItem
        {
            public string Title;
            public VRCRainEditorUI.StatusKind Status;
            public string Detail;
            public string FixButtonLabel;
            public Action FixAction;
        }

        private readonly List<CheckItem> _checks = new List<CheckItem>();
        private bool _includeRainWindowInExport = false;
        private bool _includeDemoSceneInExport = false;
        private bool _hasScanned = false;

        public void RunScan()
        {
            _checks.Clear();
            _hasScanned = true;

            // 1. VRCRainWeatherController & Occlusion Rig
            VRCRainWeatherController ctrl = UnityEngine.Object.FindObjectOfType<VRCRainWeatherController>();
            if (ctrl == null)
            {
                _checks.Add(new CheckItem
                {
                    Title = "雨天主控",
                    Status = VRCRainEditorUI.StatusKind.Error,
                    Detail = "场景中未找到 VRCRainWeatherController，请添加 VRCRainWeatherRig.prefab。",
                    FixButtonLabel = "添加主控",
                    FixAction = () =>
                    {
                        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRCRainSystem/Prefabs/VRCRainWeatherRig.prefab");
                        if (prefab != null)
                        {
                            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                            Undo.RegisterCreatedObjectUndo(inst, "Add VRCRainWeatherRig");
                            Selection.activeGameObject = inst;
                        }
                    }
                });
            }
            else
            {
                bool occOk = VRCRainQuickSetupDrawer.IsWeatherRigOcclusionHealthy(ctrl, out string occDiag);
                _checks.Add(new CheckItem
                {
                    Title = "雨天主控",
                    Status = occOk ? VRCRainEditorUI.StatusKind.Ok : VRCRainEditorUI.StatusKind.Error,
                    Detail = occOk
                        ? $"已就绪（{ctrl.gameObject.name}），顶视深度相机绑定完整，多人同步：{(ctrl.syncWeatherOverNetwork ? "开" : "关")}。"
                        : occDiag,
                    FixButtonLabel = occOk ? null : "一键修复",
                    FixAction = occOk ? (Action)null : (() =>
                    {
                        VRCRainQuickSetupDrawer.AutoRepairWeatherRigOcclusion(ctrl);
                    })
                });
            }

            // 2. DepthLight (_CameraDepthTexture)
            Light[] allLights = UnityEngine.Object.FindObjectsOfType<Light>();
            Light shadowDirLight = null;
            foreach (Light l in allLights)
            {
                if (l.enabled && l.gameObject.activeInHierarchy && l.type == LightType.Directional && l.shadows != LightShadows.None)
                {
                    shadowDirLight = l;
                    break;
                }
            }
            if (shadowDirLight == null)
            {
                _checks.Add(new CheckItem
                {
                    Title = "深度图光源",
                    Status = VRCRainEditorUI.StatusKind.Error,
                    Detail = "缺少开启实时阴影的方向光，VRChat 内将无法激活 _CameraDepthTexture（体积雾与软粒子异常）。",
                    FixButtonLabel = "创建光源",
                    FixAction = () =>
                    {
                        GameObject go = new GameObject("VRCRain_DepthLight");
                        go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                        Light dl = go.AddComponent<Light>();
                        dl.type = LightType.Directional;
                        dl.intensity = 0.001f;
                        dl.shadows = LightShadows.Hard;
                        dl.cullingMask = 1 << 0;
                        Undo.RegisterCreatedObjectUndo(go, "Create VRCRain DepthLight");
                        Selection.activeGameObject = go;
                    }
                });
            }
            else
            {
                _checks.Add(new CheckItem
                {
                    Title = "深度图光源",
                    Status = VRCRainEditorUI.StatusKind.Ok,
                    Detail = $"已检测到阴影方向光：{shadowDirLight.gameObject.name}（{shadowDirLight.shadows}）。"
                });
            }

            // 3. Layer 1 / Layer 13-14 protection for GrabPass objects
            List<GameObject> wrongLayerObjs = new List<GameObject>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null) continue;
                int ly = r.gameObject.layer;
                if (ly == 1 || ly == 13 || ly == 14) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null) continue;
                foreach (Material m in mats)
                {
                    if (m == null || m.shader == null) continue;
                    string sn = m.shader.name;
                    if (sn.Contains("ClearUmbrellaCanopy") || sn.Contains("RainWindow") || sn.Contains("RoofEaveDrip") || sn.Contains("UmbrellaRimCurtain") || sn.Contains("WetRainOverlay"))
                    {
                        wrongLayerObjs.Add(r.gameObject);
                        break;
                    }
                }
            }
            if (wrongLayerObjs.Count > 0)
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明分层保护",
                    Status = VRCRainEditorUI.StatusKind.Warning,
                    Detail = $"有 {wrongLayerObjs.Count} 个水帘/雨窗/伞面物体不在 Layer 1 或 Layer 13（如 {wrongLayerObjs[0].name}），可能被屋顶深度相机误扫。",
                    FixButtonLabel = "自动分层",
                    FixAction = () =>
                    {
                        foreach (GameObject go in wrongLayerObjs)
                        {
                            if (go == null) continue;
                            bool isPickup = go.GetComponentInParent<VRC.SDKBase.VRC_Pickup>() != null;
                            Undo.RecordObject(go, "Move VRCRain GrabPass Object to Safe Layer");
                            go.layer = isPickup ? 13 : 1;
                            EditorUtility.SetDirty(go);
                        }
                    }
                });
            }
            else
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明分层保护",
                    Status = VRCRainEditorUI.StatusKind.Ok,
                    Detail = "所有水帘、雨窗（Layer 1）及透明雨伞（Layer 13）均处于安全层。"
                });
            }

            // 4. Umbrellas
            VRCRainUmbrellaController[] umbs = UnityEngine.Object.FindObjectsOfType<VRCRainUmbrellaController>();
            List<VRCRainUmbrellaController> missingSync = new List<VRCRainUmbrellaController>();
            foreach (VRCRainUmbrellaController u in umbs)
            {
                if (u.GetComponent<VRCObjectSync>() == null)
                {
                    missingSync.Add(u);
                }
            }
            int regCount = (ctrl != null && ctrl.umbrellaCanopies != null) ? ctrl.umbrellaCanopies.Length : 0;
            if (missingSync.Count > 0)
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明雨伞同步",
                    Status = VRCRainEditorUI.StatusKind.Warning,
                    Detail = $"发现 {missingSync.Count} 把透明伞缺少 VRCObjectSync，多人房间下位置不会同步。",
                    FixButtonLabel = "补挂同步",
                    FixAction = () =>
                    {
                        foreach (VRCRainUmbrellaController u in missingSync)
                        {
                            if (u == null) continue;
                            Undo.AddComponent<VRCObjectSync>(u.gameObject);
                        }
                    }
                });
            }
            else if (regCount > 4)
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明雨伞同步",
                    Status = VRCRainEditorUI.StatusKind.Warning,
                    Detail = $"主控注册了 {regCount} 把雨伞，Shader 全局避雨槽位最多同时生效前 4 把，请精简。"
                });
            }
            else
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明雨伞同步",
                    Status = VRCRainEditorUI.StatusKind.Ok,
                    Detail = $"检测到 {umbs.Length} 把透明伞，已注册 {regCount}/4 个动态避雨槽位。"
                });
            }

            // 5. Sky & Directional Light
            if (ctrl != null)
            {
                Material sky = ctrl.linkedSkyMaterial != null ? ctrl.linkedSkyMaterial : RenderSettings.skybox;
                string skyStatus = "独立天空盒";
                if (sky != null && sky.HasProperty("_StormLightning") && sky.HasProperty("_WeatherPrecip"))
                    skyStatus = "CloudSky 完整版";
                else if (sky != null && sky.HasProperty("_Cloud25DFormTex") && sky.HasProperty("_CloudCoverage"))
                    skyStatus = "CloudSkyLite 轻享版";

                bool missingDirRef = ctrl.directionalSkyLight == null && shadowDirLight != null;
                _checks.Add(new CheckItem
                {
                    Title = "天空与主光联动",
                    Status = missingDirRef ? VRCRainEditorUI.StatusKind.Warning : VRCRainEditorUI.StatusKind.Ok,
                    Detail = missingDirRef
                        ? $"识别天空：{skyStatus}（模式 {ctrl.cloudSkySyncMode}），尚未绑定主方向光，闪电时主光不会联动闪烁。"
                        : $"识别天空：{skyStatus}（模式 {ctrl.cloudSkySyncMode}），主光联动正常。",
                    FixButtonLabel = missingDirRef ? "自动绑定" : null,
                    FixAction = missingDirRef ? (Action)(() =>
                    {
                        Undo.RecordObject(ctrl, "Assign Directional Sky Light");
                        ctrl.directionalSkyLight = shadowDirLight;
                        UdonSharpEditorUtility.CopyProxyToUdon(ctrl);
                        EditorUtility.SetDirty(ctrl);
                    }) : null
                });
            }

            // 6. Transparent Glass Roof / Skylight Occlusion Check
            List<MeshRenderer> unsealedGlassRoofs = VRCRainQuickSetupDrawer.FindUnsealedTransparentRoofs();
            if (unsealedGlassRoofs.Count > 0)
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明玻璃屋顶防漏",
                    Status = VRCRainEditorUI.StatusKind.Warning,
                    Detail = $"发现 {unsealedGlassRoofs.Count} 个透明玻璃屋顶（如 {unsealedGlassRoofs[0].gameObject.name}）。透明材质（Queue ≥ 3000 / ZWrite Off）默认不写入屋顶深度图，雨水会穿透进入室内。",
                    FixButtonLabel = "一键封顶",
                    FixAction = () =>
                    {
                        VRCRainQuickSetupDrawer.ApplyGlassRoofBlockerToTargets(unsealedGlassRoofs);
                    }
                });
            }
            else
            {
                _checks.Add(new CheckItem
                {
                    Title = "透明玻璃屋顶防漏",
                    Status = VRCRainEditorUI.StatusKind.Ok,
                    Detail = "未发现未封顶的透明玻璃屋顶（或已由贴合防漏层 / 防雨空气墙覆盖）。"
                });
            }
        }

        public void DrawGUI()
        {
            if (!_hasScanned)
            {
                RunScan();
            }

            int issueCount = 0;
            for (int i = 0; i < _checks.Count; i++)
            {
                if (_checks[i].Status != VRCRainEditorUI.StatusKind.Ok) issueCount++;
            }

            // Compact summary row
            EditorGUILayout.BeginHorizontal();
            string summary = issueCount == 0
                ? $"场景检查全部通过（{_checks.Count}/{_checks.Count}）"
                : $"发现 {issueCount} 项需要处理（共 {_checks.Count} 项）";
            EditorGUILayout.LabelField(
                summary,
                VRCRainEditorUI.GetStatusStyle(issueCount == 0 ? VRCRainEditorUI.StatusKind.Ok : VRCRainEditorUI.StatusKind.Warning));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("重新扫描", EditorStyles.miniButton, GUILayout.Width(64f)))
            {
                RunScan();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(3f);

            // Clean compact checklist inside one container
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            for (int i = 0; i < _checks.Count; i++)
            {
                CheckItem item = _checks[i];
                if (i > 0)
                {
                    VRCRainEditorUI.DrawDivider(4f);
                }

                EditorGUILayout.BeginHorizontal();
                string tag = item.Status == VRCRainEditorUI.StatusKind.Ok ? "正常"
                           : (item.Status == VRCRainEditorUI.StatusKind.Warning ? "注意" : "缺失");
                GUILayout.Label(tag, VRCRainEditorUI.GetStatusStyle(item.Status), GUILayout.Width(32f));
                GUILayout.Label(item.Title, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                if (!string.IsNullOrEmpty(item.FixButtonLabel) && item.FixAction != null)
                {
                    if (GUILayout.Button(item.FixButtonLabel, EditorStyles.miniButton, GUILayout.Width(68f)))
                    {
                        item.FixAction.Invoke();
                        RunScan();
                        GUIUtility.ExitGUI();
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField(item.Detail, VRCRainEditorUI.WordWrapMiniStyle);
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6f);

            // Export section
            if (VRCRainEditorUI.DrawSectionHeader("ValidatorExport", "导出 UnityPackage", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(
                    "Assets/VRCRainSystem 已完全自包含（零外部依赖），可直接导出用于任意 VRChat PCVR 世界。",
                    VRCRainEditorUI.WordWrapMiniStyle);

                bool hasRainWindow = AssetDatabase.IsValidFolder("Assets/RainWindow");
                bool hasDemo = File.Exists(Path.Combine(Application.dataPath, "VRCRainSystem/Scenes/VRCRain_DemoScene.unity"));
                if (hasRainWindow || hasDemo)
                {
                    EditorGUILayout.Space(3f);
                    if (hasRainWindow)
                    {
                        _includeRainWindowInExport = EditorGUILayout.ToggleLeft("一并包含 Assets/RainWindow", _includeRainWindowInExport);
                    }
                    if (hasDemo)
                    {
                        _includeDemoSceneInExport = EditorGUILayout.ToggleLeft("包含演示场景 VRCRain_DemoScene", _includeDemoSceneInExport);
                    }
                }

                EditorGUILayout.Space(4f);
                if (GUILayout.Button("导出 UnityPackage...", GUILayout.Height(26f)))
                {
                    ExportCleanUnityPackage();
                }
                EditorGUILayout.EndVertical();
            }
        }

        private void ExportCleanUnityPackage()
        {
            string outPath = EditorUtility.SaveFilePanel(
                "导出 VRCRainSystem UnityPackage",
                Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath,
                "VRCRainSystem-v1.5.0-PCVR-Core.unitypackage",
                "unitypackage");
            if (string.IsNullOrEmpty(outPath)) return;

            List<string> roots = new List<string>();
            string[] guids = AssetDatabase.FindAssets("", new[] { "Assets/VRCRainSystem" });
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (string.IsNullOrEmpty(p) || AssetDatabase.IsValidFolder(p)) continue;
                if (!_includeDemoSceneInExport && p.EndsWith("VRCRain_DemoScene.unity", StringComparison.OrdinalIgnoreCase))
                    continue;
                roots.Add(p);
            }

            if (_includeRainWindowInExport && AssetDatabase.IsValidFolder("Assets/RainWindow"))
            {
                roots.Add("Assets/RainWindow");
            }

            AssetDatabase.ExportPackage(roots.ToArray(), outPath, ExportPackageOptions.Recurse);
            EditorUtility.RevealInFinder(outPath);
            Debug.Log($"[VRCRain] Exported clean package ({roots.Count} roots) -> {outPath}");
        }
    }

    /// <summary>
    /// Backwards-compatible standalone Validator window; menu opens the unified VRCRain Control Panel on the Validator tab.
    /// </summary>
    public class VRCRainWorldValidatorWindow : EditorWindow
    {
        private readonly VRCRainValidatorDrawer _drawer = new VRCRainValidatorDrawer();
        private Vector2 _scroll;

        [MenuItem("Tools/VRCRain/世界体检与导出", false, 4)]
        public static void OpenWindow()
        {
            VRCRainControlPanelWindow.OpenTab(VRCRainControlPanelWindow.StudioTab.Validator);
        }

        private void OnEnable() => _drawer.RunScan();
        private void OnFocus() => _drawer.RunScan();

        private void OnGUI()
        {
            EditorGUILayout.Space(4f);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            _drawer.DrawGUI();
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
