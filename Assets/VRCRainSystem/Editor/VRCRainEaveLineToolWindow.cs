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
    /// Reusable Eave Water Curtain line & curve tool hosted inside the unified VRCRain Control Panel
    /// (and kept compatible with standalone VRCRainEaveLineToolWindow layouts).
    /// Supports straight eaves, 3D curved Chinese sweeping eaves (vertical upturned arch + horizontal curve),
    /// and multi-point smooth Catmull-Rom / polygonal closed-loop eaves (circular & octagonal pavilions).
    /// </summary>
    internal sealed class VRCRainEaveToolDrawer
    {
        private enum CurveMode
        {
            TwoPointArc = 0,
            MultiPointSpline = 1
        }

        private struct EaveSample
        {
            public Vector3 WorldPos;
            public Vector3 TangentXZ;
            public Vector3 OutNormalXZ;
            public float ArcDist;
            public float DropHeight;
        }

        private const string MatDir = "Assets/VRCRainSystem/Materials";
        private const string GenMeshDir = "Assets/VRCRainSystem/Prefabs/GeneratedEaves";

        private static readonly GUIContent[] ModeItems =
        {
            new GUIContent("两点弧线 (A → B)", "点选屋檐两端 A/B，调节竖向飞檐拱度与水平弧度，或拖动中点手柄 M 贴合弧形屋檐。"),
            new GUIContent("多点曲线", "在场景中沿任意异形、S 形、圆形或八角亭屋檐连续点选多个控制点生成水帘。")
        };

        private CurveMode _curveMode = CurveMode.TwoPointArc;
        private bool _pickModeActive;
        private bool _showPreviewGizmo = true;
        private bool _hasPointA;

        // Mode 0: Two-Point Straight / 3D Bezier Arc (passes strictly through Midpoint M!)
        private Vector3 _pointA = new Vector3(-4f, 4.02f, -4.24f);
        private Vector3 _pointB = new Vector3( 4f, 4.02f, -4.24f);
        private float _arcVerticalArch = 0.0f;      // Negative = Chinese upturned corners (center dips down); Positive = arched up
        private float _arcHorizontalBulge = 0.0f;   // Positive = bulges outward along outDir; Negative = curves inward

        // Mode 1: Multi-Point Catmull-Rom / Polyline Spline
        private readonly List<Vector3> _splinePoints = new List<Vector3>
        {
            new Vector3(-4f, 4.30f, -4.24f),
            new Vector3( 0f, 3.95f, -4.65f),
            new Vector3( 4f, 4.30f, -4.24f)
        };
        private bool _smoothSpline = true;
        private bool _closedLoop = false;

        // Common Eave Settings
        private bool _autoRaycastDropHeight = true;
        private bool _perColumnGroundFit = true;
        private float _manualDropHeight = 4.0f;
        private float _eaveOutwardOffset = 0.02f;
        private bool _includeFallingDropParticles = true;
        private bool _flipOutwardNormal = false;
        private bool _allowSlopedEave = true;
        private Transform _parentTransform;

        public void CancelPickMode()
        {
            _pickModeActive = false;
        }

        private static int SolidRaycastMask => ~((1 << 1) | (1 << 2) | (1 << 5) | (1 << 13) | (1 << 14));

        private Vector3 ComputeTwoPointOutDir()
        {
            Vector3 horiz = new Vector3(_pointB.x - _pointA.x, 0f, _pointB.z - _pointA.z);
            if (horiz.sqrMagnitude < 1e-5f) return Vector3.forward;
            Vector3 outDir = Vector3.Cross(Vector3.up, horiz.normalized).normalized;
            if (_flipOutwardNormal) outDir = -outDir;
            return outDir;
        }

        private Vector3 ComputeTwoPointVisualMidpoint()
        {
            Vector3 chordMid = (_pointA + _pointB) * 0.5f;
            Vector3 outDir = ComputeTwoPointOutDir();
            return chordMid + Vector3.up * _arcVerticalArch + outDir * _arcHorizontalBulge;
        }

        private void ApplyVisualMidpointHandle(Vector3 newMid)
        {
            Vector3 chordMid = (_pointA + _pointB) * 0.5f;
            Vector3 delta = newMid - chordMid;
            Vector3 outDir = ComputeTwoPointOutDir();
            _arcVerticalArch = Mathf.Clamp(delta.y, -4.0f, 4.0f);
            _arcHorizontalBulge = Mathf.Clamp(Vector3.Dot(new Vector3(delta.x, 0f, delta.z), outDir), -8.0f, 8.0f);
        }

        private bool IsCurvedGeometry()
        {
            if (_curveMode == CurveMode.MultiPointSpline) return true;
            return Mathf.Abs(_arcVerticalArch) > 0.005f || Mathf.Abs(_arcHorizontalBulge) > 0.005f;
        }

        private List<EaveSample> SampleCurvePoints(bool measureDropHeights)
        {
            List<Vector3> rawPts = new List<Vector3>();

            if (_curveMode == CurveMode.TwoPointArc)
            {
                Vector3 chordMid = (_pointA + _pointB) * 0.5f;
                Vector3 visualMid = ComputeTwoPointVisualMidpoint();
                // Quadratic Bezier control point C such that P(0.5) == visualMid exactly!
                Vector3 ctrlC = 2f * visualMid - chordMid;

                bool isCurved = Mathf.Abs(_arcVerticalArch) > 0.004f || Mathf.Abs(_arcHorizontalBulge) > 0.004f;
                int steps = isCurved ? 32 : 8;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float u = 1f - t;
                    Vector3 p = (u * u) * _pointA + (2f * u * t) * ctrlC + (t * t) * _pointB;
                    rawPts.Add(p);
                }
            }
            else
            {
                int n = _splinePoints.Count;
                if (n < 2) return new List<EaveSample>();

                if (!_smoothSpline || n == 2)
                {
                    int segCount = _closedLoop && n >= 3 ? n : (n - 1);
                    for (int s = 0; s < segCount; s++)
                    {
                        Vector3 p0 = _splinePoints[s];
                        Vector3 p1 = _splinePoints[(s + 1) % n];
                        int sub = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p0, p1) / 0.35f), 2, 16);
                        for (int k = 0; k < sub; k++)
                        {
                            rawPts.Add(Vector3.Lerp(p0, p1, k / (float)sub));
                        }
                    }
                    rawPts.Add(_closedLoop && n >= 3 ? _splinePoints[0] : _splinePoints[n - 1]);
                }
                else
                {
                    // Centripetal Catmull-Rom Spline (no overshoot or self-intersection on tight Chinese corners!)
                    int segCount = _closedLoop ? n : (n - 1);
                    for (int s = 0; s < segCount; s++)
                    {
                        Vector3 p0 = GetSplinePointClamped(s - 1);
                        Vector3 p1 = GetSplinePointClamped(s);
                        Vector3 p2 = GetSplinePointClamped(s + 1);
                        Vector3 p3 = GetSplinePointClamped(s + 2);
                        int sub = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.25f), 4, 20);
                        for (int k = 0; k < sub; k++)
                        {
                            rawPts.Add(EvalCatmullRomCentripetal(p0, p1, p2, p3, k / (float)sub));
                        }
                    }
                    rawPts.Add(_closedLoop ? _splinePoints[0] : _splinePoints[n - 1]);
                }
            }

            List<EaveSample> samples = new List<EaveSample>(rawPts.Count);
            float accumArc = 0f;
            int count = rawPts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 cur = rawPts[i];
                if (i > 0)
                {
                    Vector3 d = cur - rawPts[i - 1];
                    accumArc += new Vector2(d.x, d.z).magnitude;
                }

                Vector3 prev = (i > 0) ? rawPts[i - 1] : (_closedLoop && count > 2 ? rawPts[count - 2] : cur);
                Vector3 next = (i < count - 1) ? rawPts[i + 1] : (_closedLoop && count > 2 ? rawPts[1] : cur);
                Vector3 tan = next - prev;
                Vector3 tanXZ = new Vector3(tan.x, 0f, tan.z);
                if (tanXZ.sqrMagnitude < 1e-6f)
                {
                    tanXZ = (i > 0) ? samples[i - 1].TangentXZ : Vector3.right;
                }
                else
                {
                    tanXZ.Normalize();
                }

                Vector3 outN = Vector3.Cross(Vector3.up, tanXZ).normalized;
                if (_flipOutwardNormal) outN = -outN;

                samples.Add(new EaveSample
                {
                    WorldPos = cur,
                    TangentXZ = tanXZ,
                    OutNormalXZ = outN,
                    ArcDist = accumArc,
                    DropHeight = Mathf.Max(0.4f, _manualDropHeight)
                });
            }

            if (measureDropHeights && samples.Count > 0)
            {
                FillDropHeights(samples);
            }
            return samples;
        }

        private Vector3 GetSplinePointClamped(int idx)
        {
            int n = _splinePoints.Count;
            if (_closedLoop)
            {
                int m = ((idx % n) + n) % n;
                return _splinePoints[m];
            }
            return _splinePoints[Mathf.Clamp(idx, 0, n - 1)];
        }

        private static Vector3 EvalCatmullRomCentripetal(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            const float alpha = 0.5f;
            float t0 = 0f;
            float t1 = t0 + Mathf.Pow(Mathf.Max(1e-4f, Vector3.Distance(p0, p1)), alpha);
            float t2 = t1 + Mathf.Pow(Mathf.Max(1e-4f, Vector3.Distance(p1, p2)), alpha);
            float t3 = t2 + Mathf.Pow(Mathf.Max(1e-4f, Vector3.Distance(p2, p3)), alpha);

            float tt = Mathf.Lerp(t1, t2, t);
            Vector3 A1 = ((t1 - tt) * p0 + (tt - t0) * p1) / Mathf.Max(1e-5f, t1 - t0);
            Vector3 A2 = ((t2 - tt) * p1 + (tt - t1) * p2) / Mathf.Max(1e-5f, t2 - t1);
            Vector3 A3 = ((t3 - tt) * p2 + (tt - t2) * p3) / Mathf.Max(1e-5f, t3 - t2);

            Vector3 B1 = ((t2 - tt) * A1 + (tt - t0) * A2) / Mathf.Max(1e-5f, t2 - t0);
            Vector3 B2 = ((t3 - tt) * A2 + (tt - t1) * A3) / Mathf.Max(1e-5f, t3 - t1);

            return ((t2 - tt) * B1 + (tt - t1) * B2) / Mathf.Max(1e-5f, t2 - t1);
        }

        private void FillDropHeights(List<EaveSample> samples)
        {
            int n = samples.Count;
            if (!_autoRaycastDropHeight)
            {
                float h = Mathf.Max(0.4f, _manualDropHeight);
                for (int i = 0; i < n; i++)
                {
                    EaveSample s = samples[i];
                    s.DropHeight = h;
                    samples[i] = s;
                }
                return;
            }

            float[] rawH = new float[n];
            bool[] valid = new bool[n];
            float sumGroundY = 0f;
            int hits = 0;
            int mask = SolidRaycastMask;

            for (int i = 0; i < n; i++)
            {
                EaveSample s = samples[i];
                Vector3 probe = s.WorldPos + s.OutNormalXZ * Mathf.Max(0.06f, _eaveOutwardOffset + 0.04f) + Vector3.down * 0.08f;
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 30f, mask))
                {
                    rawH[i] = Mathf.Clamp(hit.distance + 0.08f, 0.45f, 25f);
                    valid[i] = true;
                    sumGroundY += hit.point.y;
                    hits++;
                }
            }

            float fallbackGroundY = hits > 0 ? (sumGroundY / hits) : 0f;

            for (int i = 0; i < n; i++)
            {
                if (!valid[i])
                {
                    rawH[i] = Mathf.Clamp(samples[i].WorldPos.y - fallbackGroundY, 0.5f, 25f);
                }
            }

            if (_perColumnGroundFit)
            {
                // Light 3-tap smoothing prevents isolated thin fence/pillar hits from causing spikes
                for (int i = 0; i < n; i++)
                {
                    int i0 = Mathf.Max(0, i - 1);
                    int i2 = Mathf.Min(n - 1, i + 1);
                    EaveSample s = samples[i];
                    s.DropHeight = (rawH[i0] + rawH[i] * 2f + rawH[i2]) * 0.25f;
                    samples[i] = s;
                }
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    EaveSample s = samples[i];
                    s.DropHeight = Mathf.Clamp(s.WorldPos.y - fallbackGroundY, 0.5f, 25f);
                    samples[i] = s;
                }
            }
        }

        private static EaveSample SampleByArcDist(List<EaveSample> samples, float targetArc, bool closedLoop)
        {
            int n = samples.Count;
            if (n == 0) return default;
            if (n == 1) return samples[0];

            float totalArc = Mathf.Max(1e-4f, samples[n - 1].ArcDist);
            float d = closedLoop ? Mathf.Repeat(targetArc, totalArc) : Mathf.Clamp(targetArc, 0f, totalArc);

            int lo = 0;
            int hi = n - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (samples[mid].ArcDist <= d) lo = mid;
                else hi = mid;
            }

            EaveSample a = samples[lo];
            EaveSample b = samples[hi];
            float span = Mathf.Max(1e-5f, b.ArcDist - a.ArcDist);
            float t = Mathf.Clamp01((d - a.ArcDist) / span);

            Vector3 tan = Vector3.Lerp(a.TangentXZ, b.TangentXZ, t);
            if (tan.sqrMagnitude > 1e-6f) tan.Normalize(); else tan = a.TangentXZ;
            Vector3 outN = Vector3.Lerp(a.OutNormalXZ, b.OutNormalXZ, t);
            if (outN.sqrMagnitude > 1e-6f) outN.Normalize(); else outN = a.OutNormalXZ;

            return new EaveSample
            {
                WorldPos = Vector3.Lerp(a.WorldPos, b.WorldPos, t),
                TangentXZ = tan,
                OutNormalXZ = outN,
                ArcDist = d,
                DropHeight = Mathf.Lerp(a.DropHeight, b.DropHeight, t)
            };
        }

        public void DrawGUI()
        {
            // Shape mode selector
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("屋檐形状", "两点弧线适合直线、中式飞檐翘角与单段圆弧；多点曲线适合 S 形、八角亭与整圈圆形凉亭。"));
            int nextMode = VRCRainEditorUI.DrawSegmentedButtons((int)_curveMode, ModeItems, 20f);
            if (nextMode >= 0 && nextMode != (int)_curveMode)
            {
                _pickModeActive = false;
                if (nextMode == (int)CurveMode.MultiPointSpline && _splinePoints.Count < 3)
                {
                    _splinePoints.Clear();
                    _splinePoints.Add(_pointA);
                    _splinePoints.Add(ComputeTwoPointVisualMidpoint());
                    _splinePoints.Add(_pointB);
                }
                _curveMode = (CurveMode)nextMode;
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(3f);

            // Pick action bar
            EditorGUILayout.BeginHorizontal();
            string pickLabel = _curveMode == CurveMode.TwoPointArc
                ? (_pickModeActive ? "正在点选 A → B（点击退出）" : "在场景中点选 A → B")
                : (_pickModeActive ? "正在连续点选控制点（右键/Esc 结束）" : "在场景中连续点选屋檐");
            GUIContent pickContent = new GUIContent(
                pickLabel,
                _curveMode == CurveMode.TwoPointArc
                    ? "在 Scene 视口左键依次点击屋檐起点 A 与终点 B，按 Esc 可随时取消。"
                    : "在 Scene 视口沿屋檐边缘依次左键点选多个控制点，右键或按 Esc 结束点选。");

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
                new GUIContent("预览框", "在 Scene 视口显示可拖拽的控制手柄与曲面水帘预览。"),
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
                string hint;
                if (_curveMode == CurveMode.TwoPointArc)
                {
                    hint = !_hasPointA
                        ? "步骤 1/2：请在 Scene 视口左键点击屋檐起点 A（按 Esc 取消）。"
                        : "步骤 2/2：请继续点击屋檐终点 B，随后可拖中点 M 或调拱度贴合飞檐。";
                }
                else
                {
                    hint = $"连续点选模式：左键沿屋檐添加控制点（当前 {_splinePoints.Count} 个），右键或按 Esc 完成。";
                }
                EditorGUILayout.LabelField(hint, VRCRainEditorUI.WordWrapMiniStyle);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            if (_curveMode == CurveMode.TwoPointArc)
            {
                EditorGUI.BeginChangeCheck();
                _pointA = EditorGUILayout.Vector3Field(new GUIContent("起点 A", "屋檐起点世界坐标，也可在 Scene 视口直接拖拽手柄。"), _pointA);
                _pointB = EditorGUILayout.Vector3Field(new GUIContent("终点 B", "屋檐终点世界坐标，也可在 Scene 视口直接拖拽手柄。"), _pointB);
                EditorGUILayout.Space(2f);
                _arcVerticalArch = EditorGUILayout.Slider(
                    new GUIContent("竖向拱度 (m)", "中式飞檐翘角请拖为负值（中间低、两端翘起）；拱门/弧顶拖为正值。也可直接在 Scene 视口拖动中点 M。"),
                    _arcVerticalArch, -3.5f, 3.5f);
                _arcHorizontalBulge = EditorGUILayout.Slider(
                    new GUIContent("水平弧度 (m)", "沿水平面往外拱出或往内凹进，适配弧形屋檐、圆形凉亭与曲桥。"),
                    _arcHorizontalBulge, -6.0f, 6.0f);

                if (Mathf.Abs(_arcVerticalArch) > 0.001f || Mathf.Abs(_arcHorizontalBulge) > 0.001f)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("归零拉直", EditorStyles.miniButton, GUILayout.Width(64f)))
                    {
                        _arcVerticalArch = 0f;
                        _arcHorizontalBulge = 0f;
                    }
                    EditorGUILayout.EndHorizontal();
                }

                if (EditorGUI.EndChangeCheck())
                {
                    SceneView.RepaintAll();
                }
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent("删末点", "移除最后一个控制点"), EditorStyles.miniButtonLeft) && _splinePoints.Count > 0)
                {
                    _splinePoints.RemoveAt(_splinePoints.Count - 1);
                    SceneView.RepaintAll();
                }
                if (GUILayout.Button(new GUIContent("清空重画", "清空当前曲线控制点并进入场景连续点选"), EditorStyles.miniButtonMid))
                {
                    _splinePoints.Clear();
                    _pickModeActive = true;
                    _showPreviewGizmo = true;
                    SceneView.RepaintAll();
                }
                if (GUILayout.Button(new GUIContent("反转顺序", "反转控制点顺序"), EditorStyles.miniButtonRight) && _splinePoints.Count >= 2)
                {
                    _splinePoints.Reverse();
                    SceneView.RepaintAll();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(2f);
                EditorGUI.BeginChangeCheck();
                _smoothSpline = EditorGUILayout.Toggle(
                    new GUIContent("平滑曲线", "开启后用 Catmull-Rom 拟合圆滑弧线；关闭则按折线尖角连接（适合八角亭/方亭转角）。"),
                    _smoothSpline);
                using (new EditorGUI.DisabledScope(_splinePoints.Count < 3))
                {
                    _closedLoop = EditorGUILayout.Toggle(
                        new GUIContent("闭合环形", "首尾自动闭合，一键围出整圈圆形或八角形凉亭屋檐水帘。"),
                        _closedLoop);
                }

                if (VRCRainEditorUI.DrawSubFoldout("EaveSplinePts", $"控制点列表 ({_splinePoints.Count})", false))
                {
                    EditorGUI.indentLevel++;
                    for (int i = 0; i < _splinePoints.Count; i++)
                    {
                        _splinePoints[i] = EditorGUILayout.Vector3Field($"P{i}", _splinePoints[i]);
                    }
                    EditorGUI.indentLevel--;
                }

                if (EditorGUI.EndChangeCheck())
                {
                    SceneView.RepaintAll();
                }
            }

            List<EaveSample> previewSamples = SampleCurvePoints(true);
            float totalArc = previewSamples.Count > 1 ? previewSamples[previewSamples.Count - 1].ArcDist : 0f;
            float minH = float.MaxValue, maxH = 0f;
            for (int i = 0; i < previewSamples.Count; i++)
            {
                if (previewSamples[i].DropHeight < minH) minH = previewSamples[i].DropHeight;
                if (previewSamples[i].DropHeight > maxH) maxH = previewSamples[i].DropHeight;
            }
            if (previewSamples.Count == 0) minH = 0f;

            EditorGUILayout.Space(2f);
            string hText = Mathf.Abs(maxH - minH) > 0.15f ? $"{minH:F2}~{maxH:F2} m" : $"{maxH:F2} m";
            EditorGUILayout.LabelField($"水帘尺寸：弧长 {totalArc:F2} m  ·  下落高度 {hText}", VRCRainEditorUI.MiniMutedStyle);

            VRCRainEditorUI.DrawDivider(4f);

            EditorGUI.BeginChangeCheck();
            _autoRaycastDropHeight = EditorGUILayout.Toggle(
                new GUIContent("自动测高", "沿屋檐曲线逐段向下射线检测，自动贴合下方地面或台阶高度。"),
                _autoRaycastDropHeight);
            if (_autoRaycastDropHeight)
            {
                EditorGUI.indentLevel++;
                _perColumnGroundFit = EditorGUILayout.Toggle(
                    new GUIContent("逐段贴合起伏地面", "开启后水帘底边自动贴合斜坡、台阶或高低地面；关闭则拉平为统一平均高度。"),
                    _perColumnGroundFit);
                EditorGUI.indentLevel--;
            }
            else
            {
                EditorGUI.indentLevel++;
                _manualDropHeight = EditorGUILayout.Slider(
                    new GUIContent("下落高度 (m)", "手动指定水帘从檐口到地面的垂直长度。"),
                    _manualDropHeight, 0.5f, 20.0f);
                EditorGUI.indentLevel--;
            }

            _eaveOutwardOffset = EditorGUILayout.Slider(
                new GUIContent("外推偏移 (m)", "沿屋檐外法线微微外移，避免与瓦片/檐口模型穿模。"),
                _eaveOutwardOffset, 0.0f, 0.30f);
            _flipOutwardNormal = EditorGUILayout.Toggle(
                new GUIContent("翻转朝向", "反转水帘外推方向与水平弧度朝向。"),
                _flipOutwardNormal);
            if (_curveMode == CurveMode.TwoPointArc)
            {
                _allowSlopedEave = EditorGUILayout.Toggle(
                    new GUIContent("允许斜屋檐", "允许点 A 与点 B 保持不同高度，适配单坡/飞檐高差。"),
                    _allowSlopedEave);
            }
            _includeFallingDropParticles = EditorGUILayout.Toggle(
                new GUIContent("附带下落水滴", "沿屋檐曲线同步生成稀疏自由落体水滴粒子。"),
                _includeFallingDropParticles);
            _parentTransform = (Transform)EditorGUILayout.ObjectField(
                new GUIContent("父物体", "可选：将生成的屋檐水帘挂载到指定建筑节点下。"),
                _parentTransform, typeof(Transform), true);

            if (EditorGUI.EndChangeCheck())
            {
                SceneView.RepaintAll();
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(totalArc < 0.25f || previewSamples.Count < 2))
            {
                if (GUILayout.Button("生成屋檐水帘", GUILayout.Height(26f)))
                {
                    GenerateCurvedEaveCurtain(previewSamples);
                }
            }
        }

        public void OnSceneGUI(SceneView sv, EditorWindow hostWindow)
        {
            if (!_pickModeActive && !_showPreviewGizmo) return;

            Event e = Event.current;
            if (_pickModeActive)
            {
                if ((e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                    || (_curveMode == CurveMode.MultiPointSpline && e.type == EventType.MouseDown && e.button == 1 && !e.alt))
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
                    if (Physics.Raycast(ray, out RaycastHit hit, 250f, SolidRaycastMask))
                    {
                        hitPos = hit.point;
                    }
                    else
                    {
                        float fallbackY = _curveMode == CurveMode.TwoPointArc
                            ? (_hasPointA ? _pointA.y : 4.0f)
                            : (_splinePoints.Count > 0 ? _splinePoints[_splinePoints.Count - 1].y : 4.0f);
                        Plane fallbackPlane = new Plane(Vector3.up, new Vector3(0f, fallbackY, 0f));
                        fallbackPlane.Raycast(ray, out float enter);
                        hitPos = ray.GetPoint(Mathf.Clamp(enter, 1f, 80f));
                    }

                    if (_curveMode == CurveMode.TwoPointArc)
                    {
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
                    }
                    else
                    {
                        _splinePoints.Add(hitPos);
                    }

                    e.Use();
                    if (hostWindow != null) hostWindow.Repaint();
                }
            }

            if (!_showPreviewGizmo) return;

            // Interactive draggable handles
            if (_curveMode == CurveMode.TwoPointArc)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 newA = Handles.PositionHandle(_pointA, Quaternion.identity);
                Vector3 newB = Handles.PositionHandle(_pointB, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    _pointA = newA;
                    _pointB = newB;
                    if (hostWindow != null) hostWindow.Repaint();
                }

                // Draggable 3D Midpoint M handle for instant Chinese upturned eave / horizontal arc shaping!
                Vector3 visMid = ComputeTwoPointVisualMidpoint();
                EditorGUI.BeginChangeCheck();
                float handleSz = HandleUtility.GetHandleSize(visMid) * 0.14f;
                Handles.color = new Color(0.55f, 0.90f, 0.65f, 0.95f);
                Vector3 newMid = Handles.FreeMoveHandle(visMid, handleSz, Vector3.zero, Handles.SphereHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    ApplyVisualMidpointHandle(newMid);
                    if (hostWindow != null) hostWindow.Repaint();
                }

                Handles.Label(_pointA + Vector3.up * 0.22f, "A");
                Handles.Label(visMid + Vector3.up * 0.24f, $"M (拱度 {_arcVerticalArch:+0.00;-0.00;0.00}m, 弧 {_arcHorizontalBulge:+0.00;-0.00;0.00}m)");
                Handles.Label(_pointB + Vector3.up * 0.22f, "B");
            }
            else
            {
                for (int i = 0; i < _splinePoints.Count; i++)
                {
                    EditorGUI.BeginChangeCheck();
                    Vector3 np = Handles.PositionHandle(_splinePoints[i], Quaternion.identity);
                    if (EditorGUI.EndChangeCheck())
                    {
                        _splinePoints[i] = np;
                        if (hostWindow != null) hostWindow.Repaint();
                    }
                    Handles.Label(_splinePoints[i] + Vector3.up * 0.22f, $"P{i}");
                }
            }

            // Draw curved translucent preview sheet in SceneView
            List<EaveSample> samples = SampleCurvePoints(true);
            if (samples.Count < 2) return;

            Vector3[] topLine = new Vector3[samples.Count];
            Vector3[] botLine = new Vector3[samples.Count];
            for (int i = 0; i < samples.Count; i++)
            {
                Vector3 top = samples[i].WorldPos + samples[i].OutNormalXZ * _eaveOutwardOffset;
                topLine[i] = top;
                botLine[i] = top + Vector3.down * samples[i].DropHeight;
            }

            Handles.color = new Color(0.42f, 0.78f, 0.96f, 0.92f);
            Handles.DrawAAPolyLine(3f, topLine);

            Color fillCol = new Color(0.32f, 0.68f, 0.92f, 0.11f);
            Color edgeCol = new Color(0.45f, 0.80f, 0.96f, 0.45f);
            for (int i = 0; i < samples.Count - 1; i++)
            {
                Handles.DrawSolidRectangleWithOutline(
                    new Vector3[] { topLine[i], topLine[i + 1], botLine[i + 1], botLine[i] },
                    fillCol,
                    Color.clear);
            }

            Handles.color = edgeCol;
            Handles.DrawAAPolyLine(1.5f, botLine);
            Handles.DrawDottedLine(topLine[0], botLine[0], 3f);
            Handles.DrawDottedLine(topLine[samples.Count - 1], botLine[samples.Count - 1], 3f);
        }

        private void GenerateCurvedEaveCurtain(List<EaveSample> samples)
        {
            if (samples == null || samples.Count < 2) return;
            float totalArc = samples[samples.Count - 1].ArcDist;
            if (totalArc < 0.2f)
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
            bool isClosed = (_curveMode == CurveMode.MultiPointSpline && _closedLoop && _splinePoints.Count >= 3);

            // Place root pivot cleanly at the average top eave center with identity rotation (clean world-aligned local space!)
            Vector3 rootPos = Vector3.zero;
            float avgDrop = 0f;
            for (int i = 0; i < samples.Count; i++)
            {
                rootPos += samples[i].WorldPos + samples[i].OutNormalXZ * _eaveOutwardOffset;
                avgDrop += samples[i].DropHeight;
            }
            rootPos /= samples.Count;
            avgDrop /= samples.Count;

            Mesh ribbonMesh = BuildCurvedEaveRibbonMesh(samples, rootPos, _eaveOutwardOffset, isClosed, tag);
            Mesh splashMesh = BuildCurvedEaveSplashMesh(samples, rootPos, _eaveOutwardOffset, isClosed, false, tag);
            Mesh beadMesh   = BuildCurvedEaveSplashMesh(samples, rootPos, _eaveOutwardOffset, isClosed, true, tag);

            string shapeTag = IsCurvedGeometry() ? "Curved" : "Straight";
            GameObject root = new GameObject($"VRCRain_Eave{shapeTag}_{totalArc:F1}m_{tag}");
            if (_parentTransform != null) root.transform.SetParent(_parentTransform, false);
            root.transform.position = rootPos;
            root.transform.rotation = Quaternion.identity;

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
                Mesh emitStripMesh = BuildCurvedTopEmitterMesh(samples, rootPos, _eaveOutwardOffset, isClosed, tag);
                GameObject dropsGO = new GameObject("PS_EaveFallingDrops");
                dropsGO.transform.SetParent(root.transform, false);
                dropsGO.transform.localPosition = new Vector3(0f, -0.02f, 0f);
                ParticleSystem ps = dropsGO.AddComponent<ParticleSystem>();
                ParticleSystemRenderer psr = dropsGO.GetComponent<ParticleSystemRenderer>();

                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                float fallSec = Mathf.Sqrt(2f * Mathf.Max(0.5f, avgDrop) / 9.81f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(fallSec * 0.85f, fallSec * 1.15f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.50f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.013f, 0.021f);
                main.gravityModifier = new ParticleSystem.MinMaxCurve(1.0f);
                main.maxParticles = Mathf.Clamp(Mathf.RoundToInt(totalArc * 85f), 120, 2200);

                var em = ps.emission;
                em.enabled = true;
                em.rateOverTime = new ParticleSystem.MinMaxCurve(Mathf.Clamp(totalArc * 28f, 35f, 650f));

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Mesh;
                shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
                shape.mesh = emitStripMesh;
                shape.normalOffset = 0f;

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

            Undo.RegisterCreatedObjectUndo(root, "Create Curved Eave Water Curtain");
            Selection.activeGameObject = root;
            AssetDatabase.SaveAssets();
            Debug.Log($"[VRCRain] Generated {shapeTag} Eave Water Curtain: arc={totalArc:F2}m, avgDrop={avgDrop:F2}m -> {root.name}");
        }

        private static Mesh BuildCurvedEaveRibbonMesh(
            List<EaveSample> samples, Vector3 rootPos, float outwardOffset, bool closedLoop, string tag)
        {
            string meshPath = $"{GenMeshDir}/Mesh_EaveRibbon_{tag}.asset";
            Mesh mesh = new Mesh { name = $"Mesh_EaveRibbon_{tag}" };

            float totalArc = Mathf.Max(0.2f, samples[samples.Count - 1].ArcDist);
            float maxDrop = 0.5f;
            for (int i = 0; i < samples.Count; i++) maxDrop = Mathf.Max(maxDrop, samples[i].DropHeight);

            int segY = Mathf.Clamp(Mathf.RoundToInt(maxDrop * 5f), 10, 32);
            int numStrips = Mathf.Clamp(Mathf.RoundToInt(totalArc / 0.62f), 2, 96);
            float stripArcWidth = (totalArc / numStrips) * 1.24f;
            const int subU = 3; // 3 horizontal subdivisions per strip -> silky-smooth wrap around tight upturned eaves!

            int colsPerStrip = subU + 1;
            int rowsPerStrip = segY + 1;
            int vertsPerStrip = colsPerStrip * rowsPerStrip;
            int trisPerStrip = subU * segY * 6;

            Vector3[] verts = new Vector3[numStrips * vertsPerStrip];
            Vector3[] norms = new Vector3[verts.Length];
            Vector4[] tangs = new Vector4[verts.Length];
            Vector2[] uv0   = new Vector2[verts.Length];
            Vector2[] uv1   = new Vector2[verts.Length];
            Color[] cols    = new Color[verts.Length];
            int[] tris      = new int[numStrips * trisPerStrip];

            if (verts.Length > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            int ti = 0;
            for (int st = 0; st < numStrips; st++)
            {
                float centerArc = ((st + 0.5f) / numStrips) * totalArc;
                float sStart = centerArc - stripArcWidth * 0.5f;
                float sEnd   = centerArc + stripArcWidth * 0.5f;
                if (!closedLoop)
                {
                    sStart = Mathf.Max(0f, sStart);
                    sEnd   = Mathf.Min(totalArc, sEnd);
                }

                float zJitter = ((st % 3) - 1) * 0.011f;
                float phase = ((st * 0.371f) % 1.0f);
                float flipU = (st % 2 == 1) ? 1.0f : 0.0f;
                float flowW = 0.72f + 0.26f * Mathf.Abs(Mathf.Sin(st * 1.93f + 0.5f));
                Color c = new Color(phase, flipU, flowW, 1.0f);

                // Pre-sample the curved top lip across the strip's horizontal subdivisions
                EaveSample[] colSamples = new EaveSample[colsPerStrip];
                for (int ku = 0; ku <= subU; ku++)
                {
                    float uFrac = ku / (float)subU;
                    colSamples[ku] = SampleByArcDist(samples, Mathf.Lerp(sStart, sEnd, uFrac), closedLoop);
                }

                int vb = st * vertsPerStrip;
                for (int j = 0; j <= segY; j++)
                {
                    float vFrac = j / (float)segY; // 0 at roof lip -> 1 at ground
                    float gY01 = 1.0f - vFrac;

                    for (int ku = 0; ku <= subU; ku++)
                    {
                        float uFrac = ku / (float)subU;
                        EaveSample sp = colSamples[ku];
                        Vector3 topLocal = (sp.WorldPos + sp.OutNormalXZ * (outwardOffset + zJitter)) - rootPos;
                        float distM = vFrac * sp.DropHeight;
                        Vector3 posLocal = topLocal + Vector3.down * distM;

                        Vector3 outN = sp.OutNormalXZ;
                        Vector3 tanD = sp.TangentXZ;
                        float wSign = Vector3.Dot(Vector3.Cross(outN, tanD), Vector3.up) >= 0f ? 1f : -1f;

                        int idx = vb + j * colsPerStrip + ku;
                        verts[idx] = posLocal;
                        norms[idx] = outN;
                        tangs[idx] = new Vector4(tanD.x, tanD.y, tanD.z, wSign);
                        uv0[idx]   = new Vector2(uFrac, distM);
                        uv1[idx]   = new Vector2(gY01, 1f);
                        cols[idx]  = c;
                    }
                }

                for (int j = 0; j < segY; j++)
                {
                    for (int ku = 0; ku < subU; ku++)
                    {
                        int i0 = vb + j * colsPerStrip + ku;
                        int i1 = i0 + 1;
                        int i2 = i0 + colsPerStrip;
                        int i3 = i2 + 1;
                        tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                        tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                    }
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tangs;
            mesh.uv = uv0;
            mesh.uv2 = uv1;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            Bounds b = mesh.bounds;
            b.Expand(new Vector3(2.5f, 1.5f, 2.5f));
            mesh.bounds = b;
            mesh.UploadMeshData(false);
            AssetDatabase.CreateAsset(mesh, meshPath);
            return mesh;
        }

        private static Mesh BuildCurvedEaveSplashMesh(
            List<EaveSample> samples, Vector3 rootPos, float outwardOffset, bool closedLoop, bool isBead, string tag)
        {
            // Matches VRCRain/Particle/GroundSplash Modes 5 & 6 vertex contract:
            //   POSITION  : normalized unit billboard corner (-0.5..+0.5, 0..1, zFlag: 0=side crown, 1=top-down crown)
            //   TEXCOORD0 : quad UV (0..1)
            //   TEXCOORD1 : Vector3 local-space ground anchor directly underneath the curved eave
            //   COLOR     : (phase, sizeVar, speedVar, mirrorFlag)
            string kind = isBead ? "Bead" : "Splash";
            string meshPath = $"{GenMeshDir}/Mesh_Eave{kind}_{tag}.asset";
            Mesh mesh = new Mesh { name = $"Mesh_Eave{kind}_{tag}" };

            float totalArc = Mathf.Max(0.2f, samples[samples.Count - 1].ArcDist);
            int count = Mathf.Clamp(Mathf.RoundToInt(totalArc * (isBead ? 8.5f : 6.5f)), 8, 320);
            int copiesPerImpact = isBead ? 1 : 2;
            int totalQuads = count * copiesPerImpact;

            Vector3[] verts = new Vector3[totalQuads * 4 + 2];
            Vector2[] uv0   = new Vector2[totalQuads * 4 + 2];
            List<Vector3> uv1 = new List<Vector3>(totalQuads * 4 + 2);
            Color[] cols    = new Color[totalQuads * 4 + 2];
            int[] tris      = new int[totalQuads * 6 + 6];

            System.Random rng = new System.Random((isBead ? 918273 : 372819) ^ tag.GetHashCode());

            Vector3 minB = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxB = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            int qOut = 0;
            for (int q = 0; q < count; q++)
            {
                float arcPos = ((q + 0.5f) / count) * totalArc + (float)(rng.NextDouble() - 0.5) * 0.12f;
                EaveSample sp = SampleByArcDist(samples, arcPos, closedLoop);
                float outJitter = (float)(rng.NextDouble() - 0.5) * 0.18f;
                Vector3 groundWorld = sp.WorldPos + sp.OutNormalXZ * (outwardOffset + outJitter) + Vector3.down * sp.DropHeight;
                Vector3 anchor = groundWorld - rootPos;

                minB = Vector3.Min(minB, anchor);
                maxB = Vector3.Max(maxB, anchor);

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

            // 2 degenerate bounds-anchor vertices covering the entire curved splash footprint for accurate frustum culling
            int bv = totalQuads * 4;
            verts[bv + 0] = minB + new Vector3(-0.8f, -0.3f, -0.8f);
            verts[bv + 1] = maxB + new Vector3( 0.8f,  1.0f,  0.8f);
            uv0[bv + 0] = Vector2.zero;
            uv0[bv + 1] = Vector2.zero;
            Vector3 midAnchor = (minB + maxB) * 0.5f;
            uv1.Add(midAnchor);
            uv1.Add(midAnchor);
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

        private static Mesh BuildCurvedTopEmitterMesh(
            List<EaveSample> samples, Vector3 rootPos, float outwardOffset, bool closedLoop, string tag)
        {
            string meshPath = $"{GenMeshDir}/Mesh_EaveEmit_{tag}.asset";
            Mesh mesh = new Mesh { name = $"Mesh_EaveEmit_{tag}" };

            float totalArc = Mathf.Max(0.2f, samples[samples.Count - 1].ArcDist);
            int segs = Mathf.Clamp(Mathf.RoundToInt(totalArc / 0.35f), 4, 128);
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            int[] tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float d = (i / (float)segs) * totalArc;
                EaveSample sp = SampleByArcDist(samples, d, closedLoop);
                Vector3 c = (sp.WorldPos + sp.OutNormalXZ * outwardOffset) - rootPos;
                Vector3 halfW = sp.OutNormalXZ * 0.03f;
                verts[i * 2 + 0] = c - halfW;
                verts[i * 2 + 1] = c + halfW;
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2;
                tris[ti++] = i0;     tris[ti++] = i0 + 2; tris[ti++] = i0 + 1;
                tris[ti++] = i0 + 1; tris[ti++] = i0 + 2; tris[ti++] = i0 + 3;
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false); // keep readable for ParticleSystem ShapeModule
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
