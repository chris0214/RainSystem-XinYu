#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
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
        private static readonly Dictionary<Shader, bool> ShaderGrabPassCache = new Dictionary<Shader, bool>();
        private bool _includeRainWindowInExport = false;
        private bool _includeDemoSceneInExport = false;
        private bool _hasScanned = false;

        private static bool ShaderUsesGrabPass(Shader sh)
        {
            if (sh == null) return false;
            if (ShaderGrabPassCache.TryGetValue(sh, out bool cached)) return cached;

            bool hasGrab = false;
            try
            {
                string path = AssetDatabase.GetAssetPath(sh);
                if (!string.IsNullOrEmpty(path) && path.EndsWith(".shader", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                {
                    string src = File.ReadAllText(path);
                    hasGrab = Regex.IsMatch(src, @"\bGrabPass\b");
                }
            }
            catch
            {
                hasGrab = false;
            }
            ShaderGrabPassCache[sh] = hasGrab;
            return hasGrab;
        }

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

            // 7. Third-Party GrabPass (Water / Glass / Refraction) & DX12 Occlusion Camera Safety
            Camera occCam = ctrl != null ? ctrl.occlusionDepthCamera : null;
            int occMask = occCam != null ? occCam.cullingMask : ~((1 << 1) | (1 << 2) | (1 << 4) | (1 << 5) | (1 << 13) | (1 << 14));
            bool occIncludesWater = occCam != null && (occCam.cullingMask & (1 << 4)) != 0;
            List<GameObject> grabConflictObjs = new List<GameObject>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                int ly = r.gameObject.layer;
                if ((occMask & (1 << ly)) == 0) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null) continue;
                foreach (Material m in mats)
                {
                    if (m == null || m.shader == null) continue;
                    string sn = m.shader.name;
                    if (sn.StartsWith("VRCRain/", StringComparison.OrdinalIgnoreCase) || sn.Contains("RainWindow")) continue;
                    if (ShaderUsesGrabPass(m.shader))
                    {
                        grabConflictObjs.Add(r.gameObject);
                        break;
                    }
                }
            }

            bool isDX12 = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12;
            if (occIncludesWater || grabConflictObjs.Count > 0)
            {
                string detail;
                if (grabConflictObjs.Count > 0)
                {
                    detail = $"检测到 {grabConflictObjs.Count} 个第三方 GrabPass 抓屏材质物体（如 {grabConflictObjs[0].name}）处于防漏雨相机可见层"
                           + (occIncludesWater ? "，且旧版防漏雨相机尚未排除 Water 层" : "")
                           + "。编辑态已自动通过纯深度替换避免报错，但 Play Mode / VRChat 运行态（尤其是 DX12）可能报 RenderTexture.Create failed 或闪退，建议一键隔离。";
                }
                else
                {
                    detail = "旧版防漏雨相机尚未排除 Layer 4（Water 水体层），建议一键排除以防湖面/泳池抓屏材质在运行态干扰深度图。";
                }

                _checks.Add(new CheckItem
                {
                    Title = "抓屏水体 / DX12 防护",
                    Status = VRCRainEditorUI.StatusKind.Warning,
                    Detail = detail,
                    FixButtonLabel = "一键隔离",
                    FixAction = () =>
                    {
                        Undo.IncrementCurrentGroup();
                        int grp = Undo.GetCurrentGroup();
                        Undo.SetCurrentGroupName("Isolate GrabPass & Water Layer from Occlusion Camera");
                        if (occCam != null)
                        {
                            Undo.RecordObject(occCam, "Exclude Water Layer from OverheadOcclusionCamera");
                            occCam.cullingMask &= ~((1 << 1) | (1 << 4));
                            EditorUtility.SetDirty(occCam);
                        }
                        foreach (GameObject go in grabConflictObjs)
                        {
                            if (go == null) continue;
                            if (go.layer == 4 || go.layer == 1) continue;
                            string lowerName = go.name.ToLowerInvariant();
                            bool looksLikeWater = lowerName.Contains("water") || lowerName.Contains("lake") || lowerName.Contains("pool") || lowerName.Contains("river") || lowerName.Contains("sea") || lowerName.Contains("水") || lowerName.Contains("湖");
                            Undo.RecordObject(go, "Move GrabPass Object to Safe Layer");
                            go.layer = looksLikeWater ? 4 : 1;
                            EditorUtility.SetDirty(go);
                        }
                        Undo.CollapseUndoOperations(grp);
                        VRCRainSceneViewPreview.ForceRefreshNow();
                    }
                });
            }
            else
            {
                _checks.Add(new CheckItem
                {
                    Title = "抓屏水体 / DX12 防护",
                    Status = VRCRainEditorUI.StatusKind.Ok,
                    Detail = isDX12
                        ? "当前为 DX12 编辑器：纯深度替换渲染与 Water 层排除均已启用，未发现 GrabPass 冲突（提示：VRChat PCVR 实机运行在 DX11）。"
                        : "防漏雨相机已排除 Water / TransparentFX 层，未发现第三方 GrabPass 抓屏冲突。"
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
                "VRCRainSystem-v1.5.1-PCVR-Core.unitypackage",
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
