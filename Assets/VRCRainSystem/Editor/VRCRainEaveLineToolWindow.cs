#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRCRain.Editor
{
    /// <summary>
    /// Reusable Eave Water Curtain line-draw drawer hosted inside the unified VRCRain Control Panel
    /// (and kept compatible with standalone VRCRainEaveLineToolWindow layouts).
    /// </summary>
    internal sealed class VRCRainEaveToolDrawer
    {
        private const string MatDir = "Assets/VRCRainSystem/Materials";
        private const string GenMeshDir = "Assets/VRCRainSystem/Prefabs/GeneratedEaves";

        private bool _pickModeActive;
        private bool _showPreviewGizmo = true;
        private bool _hasPointA;
        private Vector3 _pointA = new Vector3(-4f, 4.02f, -4.24f);
        private Vector3 _pointB = new Vector3( 4f, 4.02f, -4.24f);

        private bool _autoRaycastDropHeight = true;
        private float _manualDropHeight = 4.0f;
        private float _eaveOutwardOffset = 0.02f;
        private bool _includeFallingDropParticles = true;
        private bool _flipOutwardNormal = false;
        private bool _allowSlopedEave = false;
        private Transform _parentTransform;

        public void CancelPickMode()
        {
            _pickModeActive = false;
        }

        private float MeasureEffectiveDropHeight(Vector3 a, Vector3 b)
        {
            if (!_autoRaycastDropHeight) return Mathf.Max(0.4f, _manualDropHeight);

            float sumH = 0f;
            int hits = 0;
            int layerMask = ~((1 << 1) | (1 << 2) | (1 << 5) | (1 << 13) | (1 << 14));
            Vector3 horiz = new Vector3(b.x - a.x, 0f, b.z - a.z);
            Vector3 outDir = horiz.sqrMagnitude > 1e-4f
                ? Vector3.Cross(Vector3.up, horiz.normalized).normalized * (_flipOutwardNormal ? -1f : 1f)
                : Vector3.zero;
            Vector3 sampleOffset = outDir * Mathf.Max(0.06f, _eaveOutwardOffset + 0.04f) + Vector3.down * 0.08f;

            for (int k = 0; k < 5; k++)
            {
                float t = (k + 0.5f) / 5f;
                Vector3 samplePt = Vector3.Lerp(a, b, t) + sampleOffset;
                if (Physics.Raycast(samplePt, Vector3.down, out RaycastHit hit, 30f, layerMask))
                {
                    sumH += (hit.distance + 0.08f);
                    hits++;
                }
            }
            if (hits > 0) return Mathf.Clamp(sumH / hits, 0.5f, 25f);
            return Mathf.Max(0.5f, Mathf.Min(a.y, b.y));
        }

        public void DrawGUI()
        {
            // Action bar
            EditorGUILayout.BeginHorizontal();
            GUIContent pickContent = new GUIContent(
                _pickModeActive ? "正在场景点选 A → B（点击退出）" : "在场景中点选 A → B",
                "开启后在 Scene 视口左键依次点击屋檐起点 A 与终点 B，按 Esc 可随时取消。");
            bool nextPick = GUILayout.Toggle(_pickModeActive, pickContent, EditorStyles.miniButtonLeft, GUILayout.Height(24f));
            if (nextPick != _pickModeActive)
            {
                _pickModeActive = nextPick;
                if (_pickModeActive)
                {
                    _hasPointA = false;
                    _showPreviewGizmo = true;
                }
                SceneView.RepaintAll();
            }

            bool nextPreview = GUILayout.Toggle(
                _showPreviewGizmo,
                new GUIContent("预览框", "在 Scene 视口显示可拖拽的 A/B 端点与水帘范围预览。"),
                EditorStyles.miniButtonRight,
                GUILayout.Width(58f),
                GUILayout.Height(24f));
            if (nextPreview != _showPreviewGizmo)
            {
                _showPreviewGizmo = nextPreview;
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            if (_pickModeActive)
            {
                EditorGUILayout.Space(2f);
                string hint = !_hasPointA
                    ? "步骤 1/2：请在 Scene 视口左键点击屋檐起点 A（按 Esc 取消）。"
                    : "步骤 2/2：请继续点击屋檐终点 B，自动测算离地高度（按 Esc 取消）。";
                EditorGUILayout.LabelField(hint, VRCRainEditorUI.WordWrapMiniStyle);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();
            _pointA = EditorGUILayout.Vector3Field(new GUIContent("起点 A", "屋檐水帘起点世界坐标，也可在 Scene 视口直接拖拽手柄。"), _pointA);
            _pointB = EditorGUILayout.Vector3Field(new GUIContent("终点 B", "屋檐水帘终点世界坐标，也可在 Scene 视口直接拖拽手柄。"), _pointB);
            if (EditorGUI.EndChangeCheck())
            {
                SceneView.RepaintAll();
            }

            float segWidth = Vector3.Distance(new Vector3(_pointA.x, 0f, _pointA.z), new Vector3(_pointB.x, 0f, _pointB.z));
            float estHeight = MeasureEffectiveDropHeight(_pointA, _pointB);
            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField($"水帘尺寸：{segWidth:F2} m × {estHeight:F2} m", VRCRainEditorUI.MiniMutedStyle);

            VRCRainEditorUI.DrawDivider(4f);

            _autoRaycastDropHeight = EditorGUILayout.Toggle(
                new GUIContent("自动测高", "沿屋檐线段向下做 5 点射线检测，自动贴合下方地面高度。"),
                _autoRaycastDropHeight);
            if (!_autoRaycastDropHeight)
            {
                EditorGUI.indentLevel++;
                _manualDropHeight = EditorGUILayout.Slider(
                    new GUIContent("下落高度 (m)", "手动指定水帘从檐口到地面的垂直长度。"),
                    _manualDropHeight, 0.5f, 20.0f);
                EditorGUI.indentLevel--;
            }

            _eaveOutwardOffset = EditorGUILayout.Slider(
                new GUIContent("外推偏移 (m)", "沿屋檐外法线微微外移，避免与檐口模型穿模。"),
                _eaveOutwardOffset, 0.0f, 0.25f);
            _flipOutwardNormal = EditorGUILayout.Toggle(
                new GUIContent("翻转朝向", "反转水帘外推和朝向方向。"),
                _flipOutwardNormal);
            _allowSlopedEave = EditorGUILayout.Toggle(
                new GUIContent("允许斜屋檐", "开启后允许点 A 与点 B 保持不同高度，适配人字坡屋檐。"),
                _allowSlopedEave);
            _includeFallingDropParticles = EditorGUILayout.Toggle(
                new GUIContent("附带下落水滴", "在屋檐下方同步生成稀疏自由落体水滴粒子。"),
                _includeFallingDropParticles);
            _parentTransform = (Transform)EditorGUILayout.ObjectField(
                new GUIContent("父物体", "可选：将生成的屋檐水帘挂载到指定建筑节点下。"),
                _parentTransform, typeof(Transform), true);

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(segWidth < 0.25f))
            {
                if (GUILayout.Button("生成屋檐水帘", GUILayout.Height(26f)))
                {
                    GenerateEaveCurtain(_pointA, _pointB, estHeight);
                }
            }
        }

        public void OnSceneGUI(SceneView sv, EditorWindow hostWindow)
        {
            if (!_pickModeActive && !_showPreviewGizmo) return;

            Event e = Event.current;
            if (_pickModeActive)
            {
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    _pickModeActive = false;
                    e.Use();
                    if (hostWindow != null) hostWindow.Repaint();
                    SceneView.RepaintAll();
                    return;
                }

                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
                {
                    Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                    Vector3 hitPos;
                    int mask = ~((1 << 1) | (1 << 2) | (1 << 5));
                    if (Physics.Raycast(ray, out RaycastHit hit, 250f, mask))
                    {
                        hitPos = hit.point;
                    }
                    else
                    {
                        Plane fallbackPlane = new Plane(Vector3.up, new Vector3(0f, _hasPointA ? _pointA.y : 4.0f, 0f));
                        fallbackPlane.Raycast(ray, out float enter);
                        hitPos = ray.GetPoint(Mathf.Clamp(enter, 1f, 80f));
                    }

                    if (!_hasPointA)
                    {
                        _pointA = hitPos;
                        _hasPointA = true;
                    }
                    else
                    {
                        _pointB = _allowSlopedEave ? hitPos : new Vector3(hitPos.x, _pointA.y, hitPos.z);
                        _pickModeActive = false;
                    }
                    e.Use();
                    if (hostWindow != null) hostWindow.Repaint();
                }
            }

            if (!_showPreviewGizmo) return;

            EditorGUI.BeginChangeCheck();
            Vector3 newA = Handles.PositionHandle(_pointA, Quaternion.identity);
            Vector3 newB = Handles.PositionHandle(_pointB, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                _pointA = newA;
                _pointB = newB;
                if (hostWindow != null) hostWindow.Repaint();
            }

            float dropH = MeasureEffectiveDropHeight(_pointA, _pointB);
            Vector3 aBot = _pointA + Vector3.down * dropH;
            Vector3 bBot = _pointB + Vector3.down * dropH;

            Handles.color = new Color(0.42f, 0.78f, 0.96f, 0.90f);
            Handles.DrawAAPolyLine(3f, _pointA, _pointB);
            Handles.DrawDottedLine(_pointA, aBot, 3f);
            Handles.DrawDottedLine(_pointB, bBot, 3f);
            Handles.DrawDottedLine(aBot, bBot, 3f);

            Handles.DrawSolidRectangleWithOutline(
                new Vector3[] { _pointA, _pointB, bBot, aBot },
                new Color(0.32f, 0.68f, 0.92f, 0.10f),
                new Color(0.45f, 0.80f, 0.96f, 0.60f));

            Handles.Label(_pointA + Vector3.up * 0.22f, "A");
            Handles.Label(_pointB + Vector3.up * 0.22f, $"B ({Vector3.Distance(_pointA, _pointB):F2}m × {dropH:F2}m)");
        }

        private void GenerateEaveCurtain(Vector3 ptA, Vector3 ptB, float dropHeight)
        {
            Vector3 span = ptB - ptA;
            Vector3 horizSpan = new Vector3(span.x, 0f, span.z);
            float width = horizSpan.magnitude;
            if (width < 0.2f)
            {
                Debug.LogWarning("[VRCRain] Eave segment is too short (< 0.2m).");
                return;
            }

            Material matRoofDrip       = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_RoofDrip.mat");
            Material matEaveSplashLine = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_EaveSplashLine.mat");
            Material matEaveBeadLine   = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_EaveBeadLine.mat");
            Material matStreak         = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_VRCRain_Streak.mat");

            if (matRoofDrip == null || matEaveSplashLine == null || matEaveBeadLine == null)
            {
                EditorUtility.DisplayDialog("VRCRain", "未找到屋檐水帘材质（Assets/VRCRainSystem/Materials/M_VRCRain_RoofDrip.mat）。", "确定");
                return;
            }

            Directory.CreateDirectory(GenMeshDir);
            string tag = DateTime.Now.ToString("HHmmss");

            Vector3 rightDir = horizSpan.normalized;
            Vector3 outDir = Vector3.Cross(Vector3.up, rightDir).normalized;
            if (_flipOutwardNormal) outDir = -outDir;

            Vector3 midTop = (ptA + ptB) * 0.5f + outDir * _eaveOutwardOffset;
            Quaternion rot = Quaternion.LookRotation(outDir, Vector3.up);
            // Match local +X direction so sloped eaves always align ptA -> ptB even when outward normal flips
            float localSlopeDeltaY = Vector3.Dot(rot * Vector3.right, rightDir) >= 0f ? (ptB.y - ptA.y) : (ptA.y - ptB.y);

            Mesh ribbonMesh = BuildCustomEaveRibbonMesh(width, dropHeight, localSlopeDeltaY, tag);
            Mesh splashMesh = BuildCustomEaveSplashMesh(width, dropHeight, false, tag);
            Mesh beadMesh   = BuildCustomEaveSplashMesh(width, dropHeight, true, tag);

            GameObject root = new GameObject($"VRCRain_EaveCurtain_{width:F1}m_{tag}");
            if (_parentTransform != null) root.transform.SetParent(_parentTransform, false);
            root.transform.position = midTop;
            root.transform.rotation = rot;

            GameObject ribGO = new GameObject("EaveWaterCurtain_Ribbon");
            ribGO.transform.SetParent(root.transform, false);
            ribGO.AddComponent<MeshFilter>().sharedMesh = ribbonMesh;
            MeshRenderer ribMR = ribGO.AddComponent<MeshRenderer>();
            ribMR.sharedMaterial = matRoofDrip;
            ribMR.shadowCastingMode = ShadowCastingMode.Off;
            ribMR.receiveShadows = false;

            GameObject spGO = new GameObject("EaveGroundImpactSplashes");
            spGO.transform.SetParent(root.transform, false);
            spGO.AddComponent<MeshFilter>().sharedMesh = splashMesh;
            MeshRenderer spMR = spGO.AddComponent<MeshRenderer>();
            spMR.sharedMaterial = matEaveSplashLine;
            spMR.shadowCastingMode = ShadowCastingMode.Off;
            spMR.receiveShadows = false;

            GameObject bdGO = new GameObject("EaveGroundImpactBeads");
            bdGO.transform.SetParent(root.transform, false);
            bdGO.AddComponent<MeshFilter>().sharedMesh = beadMesh;
            MeshRenderer bdMR = bdGO.AddComponent<MeshRenderer>();
            bdMR.sharedMaterial = matEaveBeadLine;
            bdMR.shadowCastingMode = ShadowCastingMode.Off;
            bdMR.receiveShadows = false;

            if (_includeFallingDropParticles && matStreak != null)
            {
                GameObject dropsGO = new GameObject("PS_EaveFallingDrops");
                dropsGO.transform.SetParent(root.transform, false);
                dropsGO.transform.localPosition = new Vector3(0f, -0.02f, 0f);
                ParticleSystem ps = dropsGO.AddComponent<ParticleSystem>();
                ParticleSystemRenderer psr = dropsGO.GetComponent<ParticleSystemRenderer>();

                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                float fallSec = Mathf.Sqrt(2f * dropHeight / 9.81f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(fallSec * 0.85f, fallSec * 1.15f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.50f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.013f, 0.021f);
                main.gravityModifier = new ParticleSystem.MinMaxCurve(1.0f);
                main.maxParticles = Mathf.Clamp(Mathf.RoundToInt(width * 85f), 120, 1800);

                var em = ps.emission;
                em.enabled = true;
                em.rateOverTime = new ParticleSystem.MinMaxCurve(Mathf.Clamp(width * 28f, 35f, 550f));

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(width, 0.02f, 0.08f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.velocityScale = 0.019f;
                psr.lengthScale = 1.15f;
                psr.sharedMaterial = matStreak;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position,
                    ParticleSystemVertexStream.Color,
                    ParticleSystemVertexStream.UV,
                    ParticleSystemVertexStream.StableRandomX
                });
            }

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 1;
            }

            Undo.RegisterCreatedObjectUndo(root, "Create Eave Water Curtain");
            Selection.activeGameObject = root;
            AssetDatabase.SaveAssets();
            Debug.Log($"[VRCRain] Generated custom Eave Water Curtain: {width:F2}m wide x {dropHeight:F2}m tall -> {root.name}");
        }

        private static Mesh BuildCustomEaveRibbonMesh(float totalWidth, float height, float slopeDeltaY, string tag)
        {
            string meshPath = $"{GenMeshDir}/Mesh_EaveRibbon_{tag}.asset";
            Mesh mesh = new Mesh { name = $"Mesh_EaveRibbon_{tag}" };

            int segY = Mathf.Clamp(Mathf.RoundToInt((height + Mathf.Abs(slopeDeltaY)) * 5f), 8, 32);
            int numStrips = Mathf.Clamp(Mathf.RoundToInt(totalWidth / 0.62f), 2, 48);
            float stripWidth = (totalWidth / numStrips) * 1.24f;
            int vertsPerStrip = (segY + 1) * 2;
            int trisPerStrip = segY * 6;

            Vector3[] verts = new Vector3[numStrips * vertsPerStrip];
            Vector3[] norms = new Vector3[verts.Length];
            Vector4[] tangs = new Vector4[verts.Length];
            Vector2[] uv0 = new Vector2[verts.Length];
            Vector2[] uv1 = new Vector2[verts.Length];
            Color[] cols = new Color[verts.Length];
            int[] tris = new int[numStrips * trisPerStrip];

            int ti = 0;
            for (int st = 0; st < numStrips; st++)
            {
                float fracX = (st + 0.5f) / numStrips;
                float cx = (fracX - 0.5f) * totalWidth;
                float xMin = Mathf.Max(-totalWidth * 0.5f, cx - stripWidth * 0.5f);
                float xMax = Mathf.Min( totalWidth * 0.5f, cx + stripWidth * 0.5f);
                float topYMin = (xMin / Mathf.Max(0.01f, totalWidth)) * slopeDeltaY;
                float topYMax = (xMax / Mathf.Max(0.01f, totalWidth)) * slopeDeltaY;
                float botY = -height;
                float zOff = ((st % 3) - 1) * 0.011f;
                float phase = ((st * 0.371f) % 1.0f);
                float flipU = (st % 2 == 1) ? 1.0f : 0.0f;
                float flowW = 0.72f + 0.26f * Mathf.Abs(Mathf.Sin(st * 1.93f + 0.5f));
                Color c = new Color(phase, flipU, flowW, 1.0f);

                int vb = st * vertsPerStrip;
                for (int j = 0; j <= segY; j++)
                {
                    float t = j / (float)segY;
                    float y0 = Mathf.Lerp(topYMin, botY, t);
                    float y1 = Mathf.Lerp(topYMax, botY, t);
                    float distM0 = Mathf.Max(0f, topYMin - y0);
                    float distM1 = Mathf.Max(0f, topYMax - y1);
                    float gY01 = 1.0f - t;
                    int idx = vb + j * 2;
                    verts[idx + 0] = new Vector3(xMin, y0, zOff);
                    verts[idx + 1] = new Vector3(xMax, y1, zOff);
                    norms[idx + 0] = Vector3.forward;
                    norms[idx + 1] = Vector3.forward;
                    tangs[idx + 0] = new Vector4(1f, 0f, 0f, 1f);
                    tangs[idx + 1] = new Vector4(1f, 0f, 0f, 1f);
                    uv0[idx + 0] = new Vector2(0f, distM0);
                    uv0[idx + 1] = new Vector2(1f, distM1);
                    uv1[idx + 0] = new Vector2(gY01, 1f);
                    uv1[idx + 1] = new Vector2(gY01, 1f);
                    cols[idx + 0] = c;
                    cols[idx + 1] = c;
                }
                for (int j = 0; j < segY; j++)
                {
                    int i0 = vb + j * 2;
                    tris[ti++] = i0; tris[ti++] = i0 + 2; tris[ti++] = i0 + 1;
                    tris[ti++] = i0 + 1; tris[ti++] = i0 + 2; tris[ti++] = i0 + 3;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tangs;
            mesh.uv = uv0;
            mesh.uv2 = uv1;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, -height * 0.5f, 0f), new Vector3(totalWidth + 2f, height + 2f, 4f));
            mesh.UploadMeshData(false);
            AssetDatabase.CreateAsset(mesh, meshPath);
            return mesh;
        }

        private static Mesh BuildCustomEaveSplashMesh(float totalWidth, float dropHeight, bool isBead, string tag)
        {
            // Must match VRCRain/Particle/GroundSplash Modes 5 & 6 vertex contract:
            //   POSITION  : normalized unit billboard corner (-0.5..+0.5, 0..1, zFlag: 0=side crown, 1=top-down crown)
            //   TEXCOORD0 : quad UV (0..1)
            //   TEXCOORD1 : Vector3 local-space ground anchor (lx, -dropHeight, lz)
            //   COLOR     : (phase, sizeVar, speedVar, mirrorFlag)
            string kind = isBead ? "Bead" : "Splash";
            string meshPath = $"{GenMeshDir}/Mesh_Eave{kind}_{tag}.asset";
            Mesh mesh = new Mesh { name = $"Mesh_Eave{kind}_{tag}" };

            int count = Mathf.Clamp(Mathf.RoundToInt(totalWidth * (isBead ? 8.5f : 6.5f)), 8, 220);
            int copiesPerImpact = isBead ? 1 : 2; // Side + 90-deg Top-Down paired crowns
            int totalQuads = count * copiesPerImpact;

            Vector3[] verts = new Vector3[totalQuads * 4 + 2];
            Vector2[] uv0 = new Vector2[totalQuads * 4 + 2];
            List<Vector3> uv1 = new List<Vector3>(totalQuads * 4 + 2);
            Color[] cols = new Color[totalQuads * 4 + 2];
            int[] tris = new int[totalQuads * 6 + 6];

            System.Random rng = new System.Random((isBead ? 918273 : 372819) ^ tag.GetHashCode());
            float usableWidth = Mathf.Max(0.15f, totalWidth - 0.16f);

            int qOut = 0;
            for (int q = 0; q < count; q++)
            {
                float t = (q + 0.5f) / count;
                float lx = (t - 0.5f) * usableWidth + (float)(rng.NextDouble() - 0.5) * 0.12f;
                float lz = (float)(rng.NextDouble() - 0.5) * 0.18f;
                float ly = -dropHeight;

                Vector3 anchor = new Vector3(lx, ly, lz);
                Color meta = new Color(
                    (float)rng.NextDouble(),
                    (float)rng.NextDouble(),
                    (float)rng.NextDouble(),
                    rng.NextDouble() > 0.5 ? 1f : 0f
                );

                for (int cIdx = 0; cIdx < copiesPerImpact; cIdx++)
                {
                    float zFlag = (cIdx == 1) ? 1f : 0f;
                    int v = qOut * 4;
                    verts[v + 0] = new Vector3(-0.5f, 0f, zFlag);
                    verts[v + 1] = new Vector3( 0.5f, 0f, zFlag);
                    verts[v + 2] = new Vector3(-0.5f, 1f, zFlag);
                    verts[v + 3] = new Vector3( 0.5f, 1f, zFlag);

                    uv0[v + 0] = new Vector2(0f, 0f);
                    uv0[v + 1] = new Vector2(1f, 0f);
                    uv0[v + 2] = new Vector2(0f, 1f);
                    uv0[v + 3] = new Vector2(1f, 1f);

                    uv1.Add(anchor); uv1.Add(anchor); uv1.Add(anchor); uv1.Add(anchor);
                    cols[v + 0] = meta; cols[v + 1] = meta; cols[v + 2] = meta; cols[v + 3] = meta;

                    int ti = qOut * 6;
                    tris[ti + 0] = v + 0; tris[ti + 1] = v + 2; tris[ti + 2] = v + 1;
                    tris[ti + 3] = v + 1; tris[ti + 4] = v + 2; tris[ti + 5] = v + 3;
                    qOut++;
                }
            }

            // 2 degenerate bounds-anchor vertices so frustum culling covers the entire ground splash strip
            int bv = totalQuads * 4;
            verts[bv + 0] = new Vector3(-totalWidth * 0.55f, -dropHeight - 0.2f, -0.5f);
            verts[bv + 1] = new Vector3( totalWidth * 0.55f, -dropHeight + 0.8f,  0.5f);
            uv0[bv + 0] = Vector2.zero;
            uv0[bv + 1] = Vector2.zero;
            uv1.Add(new Vector3(0f, -dropHeight, 0f));
            uv1.Add(new Vector3(0f, -dropHeight, 0f));
            cols[bv + 0] = Color.clear;
            cols[bv + 1] = Color.clear;

            int bt = totalQuads * 6;
            tris[bt + 0] = bv;     tris[bt + 1] = bv;     tris[bt + 2] = bv;
            tris[bt + 3] = bv + 1; tris[bt + 4] = bv + 1; tris[bt + 5] = bv + 1;

            mesh.vertices = verts;
            mesh.uv = uv0;
            mesh.SetUVs(1, uv1);
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            AssetDatabase.CreateAsset(mesh, meshPath);
            return mesh;
        }
    }

    /// <summary>
    /// Backwards-compatible standalone Eave Line Tool window; menu opens the unified VRCRain Control Panel on the Eave tab.
    /// </summary>
    public class VRCRainEaveLineToolWindow : EditorWindow
    {
        private readonly VRCRainEaveToolDrawer _drawer = new VRCRainEaveToolDrawer();
        private Vector2 _scroll;

        [MenuItem("Tools/VRCRain/屋檐拉线工具", false, 2)]
        public static void OpenWindow()
        {
            VRCRainControlPanelWindow.OpenTab(VRCRainControlPanelWindow.StudioTab.EaveTool);
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += HandleSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= HandleSceneGUI;
            _drawer.CancelPickMode();
        }

        private void HandleSceneGUI(SceneView sv)
        {
            _drawer.OnSceneGUI(sv, this);
        }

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
