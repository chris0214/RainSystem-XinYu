#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Native-Unity-styled ShaderGUI for VRCRain/Props/ClearUmbrellaCanopy.
    /// Keeps umbrella vinyl rainwater, optical flow, and refraction controls front and center
    /// while tucking secondary architectural glass options into a collapsed advanced section.
    /// </summary>
    public class VRCRainCanopyShaderGUI : ShaderGUI
    {
        private const string TexDir = "Assets/VRCRainSystem/Textures";
        private const string FlowArrPath   = TexDir + "/T_VRCRain_UmbrellaFlowArray_2K.png";
        private const string MotionArrPath = TexDir + "/T_VRCRain_UmbrellaMotionArray_1K.png";
        private const string ImpactTexPath = TexDir + "/T_VRCRain_UmbrellaImpact_2K.png";

        private static readonly string[] kCoordModeLabels     = { "模型 UV", "物体缩放 UV", "世界坐标投影" };
        private static readonly string[] kImpactQualityLabels = { "省电 (1 层)", "均衡 (2 层)", "高密 (3 层)" };
        private static readonly string[] kBlurQualityLabels   = { "关闭", "快速 (4-Tap)", "均衡 (8-Tap)", "高质量 (16-Tap)" };
        private static readonly string[] kGlassPatternLabels  = { "平滑透明", "微波动膜", "长虹竖纹", "压花方格", "锤纹水波", "空心玻璃砖" };
        private static readonly string[] kFlowTierNames       = { "极细微雨", "稀疏小雨", "常规中雨", "密集大雨", "倾盆暴雨" };
        private static readonly float[]  kFlowIntrinsicFPS    = { 15.0f, 18.0f, 22.0f, 26.0f, 30.0f };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
        {
            Material mat = materialEditor.target as Material;
            if (mat == null)
            {
                base.OnGUI(materialEditor, props);
                return;
            }

            EditorGUI.BeginChangeCheck();

            DrawTopToolbar(materialEditor, mat);
            DrawRainStatusBar(materialEditor, props, mat);

            // 1. Umbrella Rain Flow & Impact Splashes
            if (VRCRainEditorUI.DrawSectionHeader("CanopyRain", "伞面水流与拍打", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                DrawPopupProp(materialEditor, props, "_COORD_MODE", "坐标方式", kCoordModeLabels, "透明伞面通常使用物体缩放 UV 或模型 UV，确保随手部旋转时水珠固定在伞面上。");
                DrawProp(materialEditor, props, "_RainSpeed", "全局速度", "水流与拍打动画的整体播放速度。");
                DrawProp(materialEditor, props, "_RainScale", "整体缩放", "数值越大，伞面水滴分布越细密。");
                DrawProp(materialEditor, props, "_RainAspect", "横向比例", "微调水滴纵向/横向拉伸比例。");
                DrawProp(materialEditor, props, "_RainAngle", "重力倾角", "微调水流方向角度（度）。");
                DrawProp(materialEditor, props, "_WindGustStrength", "阵风偏摆", "随时间起伏的阵风偏斜幅度。");
                if (mat.HasProperty("_WindGustStrength") && mat.GetFloat("_WindGustStrength") > 0.005f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_WindGustSpeed", "阵风频率", "阵风强弱交替频率。");
                    EditorGUI.indentLevel--;
                }
                DrawFadeRangeRow(props);

                VRCRainEditorUI.DrawDivider(4f);
                VRCRainEditorUI.DrawSubHeader("连续水流与光流补帧");
                DrawSingleLineTex(materialEditor, props, "_FlowRainArray", "水流数组贴图", "5 层伞面循环水流 2DArray。");
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_FlowStrength", "水流强度");
                DrawProp(materialEditor, props, "_FlowNormalScale", "法线深度");
                DrawProp(materialEditor, props, "_FlowSpeedScale", "流速倍率");
                DrawProp(materialEditor, props, "_FlowLayerBias", "流态偏移", "在不改雨量前提下向稀疏(-4)或密集(+4)偏移。");
                DrawProp(materialEditor, props, "_FlowWipeFeather", "水痕羽化");
                DrawProp(materialEditor, props, "_FlipbookEdgeSharpness", "水珠锐度");
                DrawProp(materialEditor, props, "_FlipbookFrameBlend", "帧间插值", "慢速流动时平滑相邻帧。");
                bool frameBlendOn = !mat.HasProperty("_FlipbookFrameBlend") || mat.GetFloat("_FlipbookFrameBlend") > 0.5f;
                if (frameBlendOn && mat.HasProperty("_FlowOpticalFlow"))
                {
                    DrawProp(materialEditor, props, "_FlowOpticalFlow", "光流补帧", "采样 1K 运动矢量数组做光流位移补偿，消除慢速滑落重影。");
                    if (mat.GetFloat("_FlowOpticalFlow") > 0.5f)
                    {
                        EditorGUI.indentLevel++;
                        DrawSingleLineTex(materialEditor, props, "_FlowMotionArray", "光流数组贴图", "5 层 1K 光流运动矢量 2DArray。");
                        DrawProp(materialEditor, props, "_FlowMotionScale", "补偿强度", "默认 1.0 精确匹配物理烘焙位移。");
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUI.indentLevel--;

                VRCRainEditorUI.DrawDivider(4f);
                VRCRainEditorUI.DrawSubHeader("随机拍打水花");
                DrawPopupProp(materialEditor, props, "_IMPACT_QUALITY", "水花层数", kImpactQualityLabels);
                DrawSingleLineTex(materialEditor, props, "_ImpactSplashTex", "拍打水花图集");
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_ImpactStrength", "水花强度");
                DrawProp(materialEditor, props, "_ImpactDensity", "拍打密度");
                DrawProp(materialEditor, props, "_ImpactScale", "水滴大小");
                DrawProp(materialEditor, props, "_ImpactRate", "拍打频率");
                DrawProp(materialEditor, props, "_ImpactSlideChance", "滑落概率");
                DrawProp(materialEditor, props, "_ImpactSlideLength", "滑落距离");

                if (VRCRainEditorUI.DrawSubFoldout("CanopyImpactAdv", "细分水花参数", false))
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_ImpactSplashBoost", "溅射幅度");
                    DrawProp(materialEditor, props, "_ImpactRippleRefract", "冲击折射");
                    DrawProp(materialEditor, props, "_ImpactSplashDuration", "水花占比");
                    DrawProp(materialEditor, props, "_ImpactHoldRatio", "挂珠停留");
                    DrawProp(materialEditor, props, "_ImpactCluster", "疏密留白");
                    DrawProp(materialEditor, props, "_FlowEatImpact", "水流冲刷");
                    EditorGUI.indentLevel--;
                }
                EditorGUI.indentLevel--;

                EditorGUILayout.EndVertical();
            }

            // 2. Canopy PVC Optics & Surface Mist
            if (VRCRainEditorUI.DrawSectionHeader("CanopyOptics", "伞面光学与雾气", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawSingleLineTexColor(materialEditor, props, "_MainTex", "_GlassTint", "伞面着色", "透明 PVC 伞面的轻微底色与贴图。");
                DrawProp(materialEditor, props, "_GlassAlpha", "底色浓度", "PVC 伞膜的本体不透明度，通常保持 0.04 ~ 0.12。");
                DrawProp(materialEditor, props, "_GlassRoughness", "基础粗糙度");
                DrawProp(materialEditor, props, "_GlassEdgeTint", "斜视边色", "大角度观察伞面弧边时的菲涅尔微着色。");
                DrawProp(materialEditor, props, "_GlassEdgePower", "边色衰减");

                VRCRainEditorUI.DrawDivider(4f);
                DrawProp(materialEditor, props, "_Refraction", "水珠折射", "雨滴对背后画面的折射偏移量。");
                DrawProp(materialEditor, props, "_DistanceRefractScale", "远距收敛", "避免远处观看时折射产生高频闪烁。");
                DrawProp(materialEditor, props, "_ChromaticToggle", "水珠色散");
                if (mat.HasProperty("_ChromaticToggle") && mat.GetFloat("_ChromaticToggle") > 0.5f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_ChromaticAberration", "色散幅度");
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.Space(2f);
                DrawProp(materialEditor, props, "_DropEdgeDarken", "外缘暗环", "水滴边缘接触角暗边，增强亮背景下的可读性。");
                DrawProp(materialEditor, props, "_DropInnerGlint", "下缘内反光", "水滴底部汇聚的全内反射亮弧。");
                DrawProp(materialEditor, props, "_DropRimBoost", "环境亮边");
                DrawProp(materialEditor, props, "_ReflectionStrength", "环境反射");
                DrawProp(materialEditor, props, "_FresnelPower", "菲涅尔指数");
                DrawProp(materialEditor, props, "_FresnelBias", "正面反射");
                DrawProp(materialEditor, props, "_DropSpecular", "直接光高光");
                DrawProp(materialEditor, props, "_DropSpecPower", "高光锐度");

                VRCRainEditorUI.DrawDivider(4f);
                DrawPopupProp(materialEditor, props, "_BLUR_QUALITY", "模糊采样", kBlurQualityLabels, "伞面起雾或磨砂时的散景采样点数。");
                DrawProp(materialEditor, props, "_FogBlur", "表面水雾", "伞面凝结的轻微水汽，会被滑落水痕擦透。");
                if (mat.HasProperty("_FogBlur") && mat.GetFloat("_FogBlur") > 0.0005f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_FogTint", "水雾色调");
                    DrawProp(materialEditor, props, "_WipeStrength", "水痕擦除");
                    DrawProp(materialEditor, props, "_WipeWetReflectBoost", "湿痕提亮");
                    DrawProp(materialEditor, props, "_RainFogLink", "随雨起雾");
                    DrawProp(materialEditor, props, "_EdgeFog", "边缘结雾");
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.EndVertical();
            }

            // 3. Advanced Pattern, Frost & Render States
            if (VRCRainEditorUI.DrawSectionHeader("CanopyAdvanced", "高级材质与渲染状态", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawPopupProp(materialEditor, props, "_GLASS_PATTERN", "表面纹路", kGlassPatternLabels);
                if (mat.HasProperty("_GLASS_PATTERN") && Mathf.RoundToInt(mat.GetFloat("_GLASS_PATTERN")) != 0)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_GlassPatternStrength", "纹路深度");
                    DrawProp(materialEditor, props, "_GlassPatternScale", "纹路密度");
                    DrawProp(materialEditor, props, "_GlassPatternAngle", "纹路角度");
                    EditorGUI.indentLevel--;
                }
                DrawProp(materialEditor, props, "_FrostBlur", "常驻磨砂");
                if (mat.HasProperty("_FrostBlur") && mat.GetFloat("_FrostBlur") > 0.0005f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_FrostGrain", "磨砂颗粒");
                    DrawProp(materialEditor, props, "_BlurAnisotropy", "拉丝方向");
                    DrawProp(materialEditor, props, "_WetClearFactor", "落水通透");
                    DrawProp(materialEditor, props, "_FrostBacklightGlow", "逆光漫射");
                    DrawProp(materialEditor, props, "_DepthGuard", "深度防渗色");
                    if (mat.HasProperty("_DepthGuard") && mat.GetFloat("_DepthGuard") > 0.5f)
                    {
                        EditorGUI.indentLevel++;
                        DrawProp(materialEditor, props, "_BlurDepthScale", "远近虚实");
                        EditorGUI.indentLevel--;
                    }
                    EditorGUI.indentLevel--;
                }
                DrawSingleLineTex(materialEditor, props, "_FrostMask", "雾气遮罩 (R)");
                DrawProp(materialEditor, props, "_DoublePaneOffset", "双层重影");
                DrawProp(materialEditor, props, "_IridescenceStrength", "薄膜虹彩");
                if (mat.HasProperty("_IridescenceStrength") && mat.GetFloat("_IridescenceStrength") > 0.005f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_IridescenceScale", "虹彩相位");
                    EditorGUI.indentLevel--;
                }
                DrawProp(materialEditor, props, "_CornerGrime", "边缘做旧");

                VRCRainEditorUI.DrawDivider(4f);
                DrawProp(materialEditor, props, "_Cull", "剔除模式", "透明伞需保持 Off（正反双面可见）。");
                DrawProp(materialEditor, props, "_ZWrite", "深度写入");
                DrawProp(materialEditor, props, "_MaxGrabHDR", "抓屏 HDR 上限");
                materialEditor.RenderQueueField();
                materialEditor.EnableInstancingField();
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck())
            {
                foreach (Object obj in materialEditor.targets)
                {
                    if (obj is Material m)
                    {
                        SyncAllKeywords(m);
                        EditorUtility.SetDirty(m);
                    }
                }
            }
        }

        private static void DrawTopToolbar(MaterialEditor editor, Material mat)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("VRCRain · 透明雨伞", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();

            bool missingTex = (mat.HasProperty("_FlowRainArray") && mat.GetTexture("_FlowRainArray") == null)
                           || (mat.HasProperty("_FlowMotionArray") && mat.GetTexture("_FlowMotionArray") == null)
                           || (mat.HasProperty("_ImpactSplashTex") && mat.GetTexture("_ImpactSplashTex") == null);
            if (missingTex)
            {
                if (GUILayout.Button("补全伞面贴图", EditorStyles.miniButton, GUILayout.Width(82f)))
                {
                    AssignDefaultTexturesAll(editor);
                }
                GUILayout.Space(4f);
            }

            if (EditorGUILayout.DropdownButton(new GUIContent("伞面预设"), FocusType.Passive, EditorStyles.miniPullDown, GUILayout.Width(68f)))
            {
                GenericMenu menu = new GenericMenu();
                menu.AddItem(new GUIContent("清晰透明 PVC 伞"), false, () => ApplyCanopyPresetAll(editor, 0));
                menu.AddItem(new GUIContent("微雾柔光雨伞"), false, () => ApplyCanopyPresetAll(editor, 1));
                menu.AddItem(new GUIContent("暴雨急流色散伞"), false, () => ApplyCanopyPresetAll(editor, 2));
                menu.ShowAsContext();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(2f);
        }

        private static void DrawRainStatusBar(MaterialEditor editor, MaterialProperty[] props, Material mat)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawProp(editor, props, "_LinkVRCRainWeather", "联动全局天气", "开启后雨势自动跟随场景 VRCRainWeatherController。");
            DrawProp(editor, props, "_VRCRainRoofMaskWeight", "屋顶遮蔽权重", "透明伞自带独立开合，通常设为 0 避免与建筑屋顶重复遮蔽。");
            DrawProp(editor, props, "_RainLevel", "基础雨势 (0-10)", "未联动全局天气时的雨势等级。");

            if (mat.HasProperty("_RainLevel"))
            {
                float lvl = Mathf.Clamp(mat.GetFloat("_RainLevel"), 0f, 10f);
                string status;
                if (lvl <= 0.01f)
                {
                    status = "水流层：晴天休眠";
                }
                else
                {
                    float bias = mat.HasProperty("_FlowLayerBias") ? mat.GetFloat("_FlowLayerBias") : 0f;
                    float spd = (mat.HasProperty("_FlowSpeedScale") ? mat.GetFloat("_FlowSpeedScale") : 1f)
                              * (mat.HasProperty("_RainSpeed") ? mat.GetFloat("_RainSpeed") : 1f);
                    float normLvl = Mathf.Clamp01((lvl - 0.5f) / 9.5f);
                    float layerPos = Mathf.Clamp(normLvl * 4.0f + bias, 0.0f, 4.0f);
                    int a = Mathf.FloorToInt(layerPos);
                    int b = Mathf.Min(a + 1, 4);
                    float w = layerPos - a;
                    float fps = Mathf.Lerp(kFlowIntrinsicFPS[a], kFlowIntrinsicFPS[b], w) * spd;
                    status = (w < 0.01f || a == b)
                        ? $"水流层：{kFlowTierNames[a]} · {fps:F1} FPS"
                        : $"水流层：{kFlowTierNames[a]} {Mathf.RoundToInt((1f - w) * 100f)}% + {kFlowTierNames[b]} {Mathf.RoundToInt(w * 100f)}% · {fps:F1} FPS";
                }
                EditorGUILayout.LabelField(status, VRCRainEditorUI.MiniMutedStyle);
            }
            EditorGUILayout.EndVertical();
        }

        private static void DrawFadeRangeRow(MaterialProperty[] props)
        {
            MaterialProperty pStart = FindProperty("_RainFadeStart", props, false);
            MaterialProperty pEnd = FindProperty("_RainFadeEnd", props, false);
            if (pStart == null || pEnd == null) return;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("远距淡出 (m)", "超出结束距离后自动跳过伞面雨水计算。"));
            float prevLW = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 28f;
            EditorGUI.BeginChangeCheck();
            float s = EditorGUILayout.FloatField("起", pStart.floatValue);
            float e = EditorGUILayout.FloatField("止", pEnd.floatValue);
            if (EditorGUI.EndChangeCheck())
            {
                pStart.floatValue = Mathf.Max(0f, s);
                pEnd.floatValue = Mathf.Max(pStart.floatValue + 0.5f, e);
            }
            EditorGUIUtility.labelWidth = prevLW;
            EditorGUILayout.EndHorizontal();
        }

        private static void AssignDefaultTexturesAll(MaterialEditor editor)
        {
            Texture2DArray flow = AssetDatabase.LoadAssetAtPath<Texture2DArray>(FlowArrPath);
            Texture2DArray mv   = AssetDatabase.LoadAssetAtPath<Texture2DArray>(MotionArrPath);
            Texture2D impact    = AssetDatabase.LoadAssetAtPath<Texture2D>(ImpactTexPath);

            Undo.RecordObjects(editor.targets, "Assign Umbrella Rain Textures");
            foreach (Object obj in editor.targets)
            {
                if (obj is Material m)
                {
                    if (flow != null && m.HasProperty("_FlowRainArray")) m.SetTexture("_FlowRainArray", flow);
                    if (mv != null && m.HasProperty("_FlowMotionArray")) m.SetTexture("_FlowMotionArray", mv);
                    if (impact != null && m.HasProperty("_ImpactSplashTex")) m.SetTexture("_ImpactSplashTex", impact);
                    SyncAllKeywords(m);
                    EditorUtility.SetDirty(m);
                }
            }
        }

        private static void ApplyCanopyPresetAll(MaterialEditor editor, int kind)
        {
            Undo.RecordObjects(editor.targets, "Apply Umbrella Canopy Preset");
            foreach (Object obj in editor.targets)
            {
                if (!(obj is Material m)) continue;
                m.SetFloat("_GLASS_PATTERN", 0f);
                m.SetFloat("_FrostBlur", 0f);
                m.SetFloat("_FlipbookFrameBlend", 1f);
                m.SetFloat("_FlowOpticalFlow", 1f);
                m.SetFloat("_FlowMotionScale", 1f);

                if (kind == 0)
                {
                    m.SetFloat("_GlassAlpha", 0.05f);
                    m.SetFloat("_FogBlur", 0.008f);
                    m.SetFloat("_Refraction", 0.075f);
                    m.SetFloat("_ChromaticToggle", 0f);
                }
                else if (kind == 1)
                {
                    m.SetFloat("_GlassAlpha", 0.08f);
                    m.SetFloat("_FogBlur", 0.022f);
                    m.SetFloat("_Refraction", 0.078f);
                    m.SetFloat("_ChromaticToggle", 0f);
                }
                else
                {
                    m.SetFloat("_GlassAlpha", 0.06f);
                    m.SetFloat("_FogBlur", 0.015f);
                    m.SetFloat("_Refraction", 0.086f);
                    m.SetFloat("_ChromaticToggle", 1f);
                    m.SetFloat("_ChromaticAberration", 0.06f);
                }
                SyncAllKeywords(m);
                EditorUtility.SetDirty(m);
            }
        }

        private static void SyncAllKeywords(Material m)
        {
            if (m.HasProperty("_GLASS_PATTERN"))
            {
                int mode = Mathf.RoundToInt(m.GetFloat("_GLASS_PATTERN"));
                m.DisableKeyword("_GLASS_PATTERN_FLATCLEAR");
                m.DisableKeyword("_GLASS_PATTERN_TEMPEREDWAVE");
                m.DisableKeyword("_GLASS_PATTERN_FLUTEDREEDED");
                m.DisableKeyword("_GLASS_PATTERN_CROSSRIBBED");
                m.DisableKeyword("_GLASS_PATTERN_HAMMEREDRIPPLE");
                m.DisableKeyword("_GLASS_PATTERN_GLASSBLOCK");
                switch (mode)
                {
                    case 0: m.EnableKeyword("_GLASS_PATTERN_FLATCLEAR"); break;
                    case 2: m.EnableKeyword("_GLASS_PATTERN_FLUTEDREEDED"); break;
                    case 3: m.EnableKeyword("_GLASS_PATTERN_CROSSRIBBED"); break;
                    case 4: m.EnableKeyword("_GLASS_PATTERN_HAMMEREDRIPPLE"); break;
                    case 5: m.EnableKeyword("_GLASS_PATTERN_GLASSBLOCK"); break;
                    default: m.EnableKeyword("_GLASS_PATTERN_TEMPEREDWAVE"); break;
                }
            }
            if (m.HasProperty("_IMPACT_QUALITY"))
            {
                int q = Mathf.RoundToInt(m.GetFloat("_IMPACT_QUALITY"));
                m.DisableKeyword("_IMPACT_QUALITY_FAST_1LAYER");
                m.DisableKeyword("_IMPACT_QUALITY_BALANCED_2LAYER");
                m.DisableKeyword("_IMPACT_QUALITY_ULTRA_3LAYER");
                m.EnableKeyword(q == 0 ? "_IMPACT_QUALITY_FAST_1LAYER" : (q == 2 ? "_IMPACT_QUALITY_ULTRA_3LAYER" : "_IMPACT_QUALITY_BALANCED_2LAYER"));
            }
            if (m.HasProperty("_BLUR_QUALITY"))
            {
                int b = Mathf.RoundToInt(m.GetFloat("_BLUR_QUALITY"));
                m.DisableKeyword("_BLUR_QUALITY_OFF");
                m.DisableKeyword("_BLUR_QUALITY_FAST_4TAP");
                m.DisableKeyword("_BLUR_QUALITY_BALANCED_8TAP");
                m.DisableKeyword("_BLUR_QUALITY_HIGH_16TAP");
                switch (b)
                {
                    case 0: m.EnableKeyword("_BLUR_QUALITY_OFF"); break;
                    case 1: m.EnableKeyword("_BLUR_QUALITY_FAST_4TAP"); break;
                    case 3: m.EnableKeyword("_BLUR_QUALITY_HIGH_16TAP"); break;
                    default: m.EnableKeyword("_BLUR_QUALITY_BALANCED_8TAP"); break;
                }
            }
            if (m.HasProperty("_COORD_MODE"))
            {
                int c = Mathf.RoundToInt(m.GetFloat("_COORD_MODE"));
                m.DisableKeyword("_COORD_MODE_MESHUV");
                m.DisableKeyword("_COORD_MODE_OBJECTSCALEUV");
                m.DisableKeyword("_COORD_MODE_WORLDPROJECTION");
                m.EnableKeyword(c == 0 ? "_COORD_MODE_MESHUV" : (c == 1 ? "_COORD_MODE_OBJECTSCALEUV" : "_COORD_MODE_WORLDPROJECTION"));
            }
            SetKeyword(m, "_FLIPBOOK_FRAMEBLEND_ON", m.HasProperty("_FlipbookFrameBlend") && m.GetFloat("_FlipbookFrameBlend") > 0.5f);
            SetKeyword(m, "_FLOW_OPTICALFLOW_ON", m.HasProperty("_FlowOpticalFlow") && m.GetFloat("_FlowOpticalFlow") > 0.5f);
            SetKeyword(m, "_DEPTH_GUARD_ON", m.HasProperty("_DepthGuard") && m.GetFloat("_DepthGuard") > 0.5f);
            SetKeyword(m, "_CHROMATIC_ON", m.HasProperty("_ChromaticToggle") && m.GetFloat("_ChromaticToggle") > 0.5f);
        }

        private static void SetKeyword(Material m, string kw, bool on)
        {
            if (on) m.EnableKeyword(kw);
            else m.DisableKeyword(kw);
        }

        private static void DrawProp(MaterialEditor editor, MaterialProperty[] props, string name, string label, string tooltip = "")
        {
            MaterialProperty p = FindProperty(name, props, false);
            if (p != null) editor.ShaderProperty(p, new GUIContent(label, tooltip));
        }

        private static void DrawPopupProp(MaterialEditor editor, MaterialProperty[] props, string name, string label, string[] options, string tooltip = "")
        {
            MaterialProperty p = FindProperty(name, props, false);
            if (p == null) return;
            int cur = Mathf.Clamp(Mathf.RoundToInt(p.floatValue), 0, options.Length - 1);
            EditorGUI.BeginChangeCheck();
            EditorGUI.showMixedValue = p.hasMixedValue;
            int next = EditorGUILayout.Popup(new GUIContent(label, tooltip), cur, options);
            EditorGUI.showMixedValue = false;
            if (EditorGUI.EndChangeCheck()) p.floatValue = next;
        }

        private static void DrawSingleLineTex(MaterialEditor editor, MaterialProperty[] props, string texName, string label, string tooltip = "")
        {
            MaterialProperty p = FindProperty(texName, props, false);
            if (p != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), p);
        }

        private static void DrawSingleLineTexColor(MaterialEditor editor, MaterialProperty[] props, string texName, string colorName, string label, string tooltip = "")
        {
            MaterialProperty t = FindProperty(texName, props, false);
            MaterialProperty c = FindProperty(colorName, props, false);
            if (t != null && c != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), t, c);
            else if (t != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), t);
        }
    }
}
#endif
