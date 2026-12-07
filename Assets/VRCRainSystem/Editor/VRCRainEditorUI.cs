#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Shared native-Unity Pro UI primitives for VRCRainSystem Editor windows,
    /// component inspectors, and custom ShaderGUIs. Restrained styling with zero emoji
    /// or tinted button noise, matching Unity native Inspector visual language.
    /// </summary>
    internal static class VRCRainEditorUI
    {
        public enum StatusKind
        {
            Ok,
            Warning,
            Error
        }

        private static GUIStyle _miniMutedStyle;
        private static GUIStyle _wordWrapMiniStyle;
        private static GUIStyle _tagOkStyle;
        private static GUIStyle _tagWarnStyle;
        private static GUIStyle _tagErrorStyle;
        private static GUIStyle _tabStyle;
        private static GUIStyle _sectionTitleStyle;

        public static GUIStyle MiniMutedStyle
        {
            get
            {
                if (_miniMutedStyle == null)
                {
                    _miniMutedStyle = new GUIStyle(EditorStyles.miniLabel);
                    Color c = EditorGUIUtility.isProSkin
                        ? new Color(0.65f, 0.67f, 0.70f, 1f)
                        : new Color(0.36f, 0.38f, 0.41f, 1f);
                    _miniMutedStyle.normal.textColor = c;
                }
                return _miniMutedStyle;
            }
        }

        public static GUIStyle WordWrapMiniStyle
        {
            get
            {
                if (_wordWrapMiniStyle == null)
                {
                    _wordWrapMiniStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel);
                    Color c = EditorGUIUtility.isProSkin
                        ? new Color(0.74f, 0.76f, 0.79f, 1f)
                        : new Color(0.26f, 0.28f, 0.31f, 1f);
                    _wordWrapMiniStyle.normal.textColor = c;
                }
                return _wordWrapMiniStyle;
            }
        }

        private static GUIStyle SectionTitleStyle
        {
            get
            {
                if (_sectionTitleStyle == null)
                {
                    _sectionTitleStyle = new GUIStyle(EditorStyles.foldout);
                    _sectionTitleStyle.fontStyle = FontStyle.Bold;
                }
                return _sectionTitleStyle;
            }
        }

        private static GUIStyle TabStyle
        {
            get
            {
                if (_tabStyle == null)
                {
                    _tabStyle = new GUIStyle(EditorStyles.toolbarButton)
                    {
                        fixedHeight = 24f,
                        fontStyle = FontStyle.Normal
                    };
                }
                return _tabStyle;
            }
        }

        public static GUIStyle GetStatusStyle(StatusKind kind)
        {
            bool pro = EditorGUIUtility.isProSkin;
            switch (kind)
            {
                case StatusKind.Ok:
                    if (_tagOkStyle == null)
                    {
                        _tagOkStyle = new GUIStyle(EditorStyles.miniBoldLabel);
                        _tagOkStyle.normal.textColor = pro
                            ? new Color(0.52f, 0.80f, 0.58f, 1f)
                            : new Color(0.14f, 0.48f, 0.22f, 1f);
                    }
                    return _tagOkStyle;

                case StatusKind.Warning:
                    if (_tagWarnStyle == null)
                    {
                        _tagWarnStyle = new GUIStyle(EditorStyles.miniBoldLabel);
                        _tagWarnStyle.normal.textColor = pro
                            ? new Color(0.92f, 0.76f, 0.36f, 1f)
                            : new Color(0.68f, 0.44f, 0.04f, 1f);
                    }
                    return _tagWarnStyle;

                default:
                    if (_tagErrorStyle == null)
                    {
                        _tagErrorStyle = new GUIStyle(EditorStyles.miniBoldLabel);
                        _tagErrorStyle.normal.textColor = pro
                            ? new Color(0.92f, 0.46f, 0.44f, 1f)
                            : new Color(0.72f, 0.16f, 0.14f, 1f);
                    }
                    return _tagErrorStyle;
            }
        }

        public static bool DrawSectionHeader(string stateKey, string title, bool defaultOpen)
        {
            string fullKey = "VRCRain_Sec_" + stateKey;
            bool isOpen = SessionState.GetBool(fullKey, defaultOpen);

            EditorGUILayout.Space(2f);
            Rect rect = GUILayoutUtility.GetRect(16f, 22f, GUILayout.ExpandWidth(true));
            Color bg = EditorGUIUtility.isProSkin
                ? new Color(0.18f, 0.19f, 0.21f, 1f)
                : new Color(0.82f, 0.84f, 0.86f, 1f);
            Color line = EditorGUIUtility.isProSkin
                ? new Color(0.30f, 0.32f, 0.35f, 1f)
                : new Color(0.65f, 0.67f, 0.70f, 1f);

            EditorGUI.DrawRect(rect, bg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), line);

            Rect foldRect = new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, rect.height - 4f);
            bool nextOpen = EditorGUI.Foldout(foldRect, isOpen, title, true, SectionTitleStyle);
            if (nextOpen != isOpen)
            {
                SessionState.SetBool(fullKey, nextOpen);
            }

            return nextOpen;
        }

        public static bool DrawSubFoldout(string stateKey, string title, bool defaultOpen = false)
        {
            string fullKey = "VRCRain_Sub_" + stateKey;
            bool isOpen = SessionState.GetBool(fullKey, defaultOpen);
            bool nextOpen = EditorGUILayout.Foldout(isOpen, title, true);
            if (nextOpen != isOpen)
            {
                SessionState.SetBool(fullKey, nextOpen);
            }
            return nextOpen;
        }

        public static void DrawSubHeader(string title)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
        }

        public static void DrawDivider(float verticalPadding = 4f)
        {
            EditorGUILayout.Space(verticalPadding);
            Rect r = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            Color line = EditorGUIUtility.isProSkin
                ? new Color(0.28f, 0.29f, 0.32f, 1f)
                : new Color(0.68f, 0.70f, 0.73f, 1f);
            EditorGUI.DrawRect(r, line);
            EditorGUILayout.Space(verticalPadding);
        }

        public static int DrawTabToolbar(int selected, string[] tabs)
        {
            Rect barRect = GUILayoutUtility.GetRect(16f, 24f, GUILayout.ExpandWidth(true));
            Color bg = EditorGUIUtility.isProSkin
                ? new Color(0.16f, 0.17f, 0.19f, 1f)
                : new Color(0.78f, 0.80f, 0.82f, 1f);
            EditorGUI.DrawRect(barRect, bg);

            int next = GUI.Toolbar(barRect, selected, tabs, TabStyle);

            // Subtle bottom accent line under active tab
            if (tabs != null && tabs.Length > 0)
            {
                float w = barRect.width / tabs.Length;
                Rect accent = new Rect(barRect.x + next * w + 1f, barRect.yMax - 2f, w - 2f, 2f);
                Color accentCol = EditorGUIUtility.isProSkin
                    ? new Color(0.45f, 0.64f, 0.88f, 0.95f)
                    : new Color(0.20f, 0.45f, 0.78f, 0.95f);
                EditorGUI.DrawRect(accent, accentCol);
            }

            return next;
        }

        /// <summary>
        /// Draws a native Unity segmented toggle bar (miniButtonLeft / Mid / Right)
        /// without garish background color tinting. Returns the clicked index or -1 if unchanged.
        /// </summary>
        public static int DrawSegmentedButtons(int activeIndex, GUIContent[] items, float height = 22f)
        {
            int clicked = -1;
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < items.Length; i++)
            {
                GUIStyle style = items.Length == 1
                    ? EditorStyles.miniButton
                    : (i == 0 ? EditorStyles.miniButtonLeft
                        : (i == items.Length - 1 ? EditorStyles.miniButtonRight : EditorStyles.miniButtonMid));

                bool wasActive = (i == activeIndex);
                bool nextActive = GUILayout.Toggle(wasActive, items[i], style, GUILayout.Height(height));
                if (nextActive && !wasActive)
                {
                    clicked = i;
                }
            }
            EditorGUILayout.EndHorizontal();
            return clicked;
        }

        /// <summary>
        /// Draws a compact two-float inline field (e.g., Wind X / Z) aligned to Unity's label column.
        /// </summary>
        public static Vector2 DrawCompactVector2Row(GUIContent prefix, string labelX, float valX, string labelY, float valY)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(prefix);
            float prevLW = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 18f;
            float nx = EditorGUILayout.FloatField(labelX, valX);
            GUILayout.Space(4f);
            float ny = EditorGUILayout.FloatField(labelY, valY);
            EditorGUIUtility.labelWidth = prevLW;
            EditorGUILayout.EndHorizontal();
            return new Vector2(nx, ny);
        }

        public static bool DrawMatToggle(Material mat, string prop, string label, string tooltip = "")
        {
            if (mat == null || !mat.HasProperty(prop)) return false;
            bool cur = mat.GetFloat(prop) > 0.5f;
            EditorGUI.BeginChangeCheck();
            bool next = EditorGUILayout.Toggle(new GUIContent(label, tooltip), cur);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(mat, "Toggle " + prop);
                mat.SetFloat(prop, next ? 1f : 0f);
                EditorUtility.SetDirty(mat);
                SceneView.RepaintAll();
            }
            return next;
        }

        /// <summary>
        /// Blender/Houdini-style soft slider: dragging smoothly stays inside [softMin, softMax],
        /// while typing in the right-hand numeric box accepts any custom/extreme value within [hardMin, hardMax].
        /// Out-of-slider custom values tint the numeric box subtly warm gold and never snap back on repaint.
        /// </summary>
        public static float DrawSoftSlider(
            GUIContent label, float value, float softMin, float softMax,
            float hardMin = 0f, float hardMax = float.PositiveInfinity)
        {
            Rect line = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            Rect controlRect = EditorGUI.PrefixLabel(line, label);

            const float fieldWidth = 54f;
            const float gap = 5f;
            float sliderWidth = Mathf.Max(20f, controlRect.width - fieldWidth - gap);
            Rect sliderRect = new Rect(controlRect.x, controlRect.y + 1f, sliderWidth, controlRect.height - 2f);
            Rect fieldRect = new Rect(sliderRect.xMax + gap, controlRect.y, fieldWidth, controlRect.height);

            int prevIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            float thumbCur = Mathf.Clamp(value, softMin, softMax);
            EditorGUI.BeginChangeCheck();
            float thumbNext = GUI.HorizontalSlider(sliderRect, thumbCur, softMin, softMax);
            bool sliderMoved = EditorGUI.EndChangeCheck();

            bool isCustomExtreme = (value < softMin - 1e-4f) || (value > softMax + 1e-4f);
            Color prevContentColor = GUI.contentColor;
            if (isCustomExtreme)
            {
                GUI.contentColor = EditorGUIUtility.isProSkin
                    ? new Color(1.0f, 0.84f, 0.48f, 1f)
                    : new Color(0.72f, 0.36f, 0.04f, 1f);
            }

            EditorGUI.BeginChangeCheck();
            float typedVal = EditorGUI.FloatField(fieldRect, value);
            bool fieldEdited = EditorGUI.EndChangeCheck();

            GUI.contentColor = prevContentColor;
            EditorGUI.indentLevel = prevIndent;

            if (sliderMoved)
            {
                return thumbNext;
            }
            if (fieldEdited)
            {
                if (float.IsNaN(typedVal) || float.IsInfinity(typedVal)) return value;
                return Mathf.Clamp(typedVal, hardMin, hardMax);
            }
            return value;
        }

        public static void DrawMatSlider(
            Material mat, string prop, string label, float softMin, float softMax, string tooltip = "",
            float hardMin = float.NegativeInfinity, float hardMax = float.PositiveInfinity)
        {
            if (mat == null || !mat.HasProperty(prop)) return;
            float effHardMin = float.IsNegativeInfinity(hardMin) ? softMin : hardMin;
            EditorGUI.BeginChangeCheck();
            float v = DrawSoftSlider(new GUIContent(label, tooltip), mat.GetFloat(prop), softMin, softMax, effHardMin, hardMax);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(mat, "Edit " + prop);
                mat.SetFloat(prop, v);
                EditorUtility.SetDirty(mat);
                SceneView.RepaintAll();
            }
        }

        public static void DrawMatAlphaSlider(Material mat, string colorProp, string label, string tooltip = "")
        {
            if (mat == null || !mat.HasProperty(colorProp)) return;
            Color c = mat.GetColor(colorProp);
            EditorGUI.BeginChangeCheck();
            float a = EditorGUILayout.Slider(new GUIContent(label, tooltip), c.a, 0f, 1f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(mat, "Edit " + colorProp);
                c.a = a;
                mat.SetColor(colorProp, c);
                EditorUtility.SetDirty(mat);
                SceneView.RepaintAll();
            }
        }

        public static void DrawMatColor(Material mat, string colorProp, string label, string tooltip = "")
        {
            if (mat == null || !mat.HasProperty(colorProp)) return;
            EditorGUI.BeginChangeCheck();
            Color c = EditorGUILayout.ColorField(new GUIContent(label, tooltip), mat.GetColor(colorProp));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(mat, "Edit " + colorProp);
                mat.SetColor(colorProp, c);
                EditorUtility.SetDirty(mat);
                SceneView.RepaintAll();
            }
        }

        public static int InferWeatherPresetIndex(float rainIntensity)
        {
            if (rainIntensity <= 0.08f) return 0;
            if (rainIntensity <= 0.52f) return 1;
            if (rainIntensity <= 0.88f) return 2;
            return 3;
        }
    }
}
#endif
