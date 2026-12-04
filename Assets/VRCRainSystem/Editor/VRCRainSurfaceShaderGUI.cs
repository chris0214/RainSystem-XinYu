#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Native-Unity-styled ShaderGUI for VRCRain/Surface/LitWetSurface and VRCRain/Terrain/LitWetTerrain.
    /// Exposes complete artist controls for wetness, puddle smoothness/flattening, ripples, footsteps,
    /// and 5-layer Houdini downhill wall/slope flow density, tier bias, stretch, darkness, and gloss.
    /// </summary>
    public class VRCRainSurfaceShaderGUI : ShaderGUI
    {
        private const string TexDir = "Assets/VRCRainSystem/Textures";
        private const string PuddleMaskPath = TexDir + "/T_VRCRain_PuddleMask.png";
        private const string PuddleWindPath = TexDir + "/T_VRCRain_PuddleWind_N.png";
        private const string SlopeFlowPath  = TexDir + "/T_VRCRain_SlopeFlowArray_2K.png";
        private const string SlopeMvPath    = TexDir + "/T_VRCRain_SlopeMotionArray_1K.png";

        private static readonly string[] kFlowTierNames = { "极细微雨", "稀疏小雨", "常规中雨", "密集大雨", "倾盆暴雨" };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
        {
            Material mat = materialEditor.target as Material;
            if (mat == null)
            {
                base.OnGUI(materialEditor, props);
                return;
            }

            bool isTerrain = mat.HasProperty("_Control");

            EditorGUI.BeginChangeCheck();

            DrawTopToolbar(materialEditor, mat, isTerrain);

            // 1. Base Surface / Terrain Normal Scales
            if (VRCRainEditorUI.DrawSectionHeader(isTerrain ? "TerrainBase" : "SurfBase", isTerrain ? "地形图层法线" : "基础表面", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (isTerrain)
                {
                    EditorGUILayout.LabelField("地形贴图由 Unity Terrain 组件自动绑定，此处可微调各层法线凹凸。", VRCRainEditorUI.WordWrapMiniStyle);
                    EditorGUILayout.Space(2f);
                    DrawProp(materialEditor, props, "_NormalScale0", "图层 0 法线", "第 1 层 Terrain Layer 的法线强度。");
                    DrawProp(materialEditor, props, "_NormalScale1", "图层 1 法线", "第 2 层 Terrain Layer 的法线强度。");
                    DrawProp(materialEditor, props, "_NormalScale2", "图层 2 法线", "第 3 层 Terrain Layer 的法线强度。");
                    DrawProp(materialEditor, props, "_NormalScale3", "图层 3 法线", "第 4 层 Terrain Layer 的法线强度。");
                }
                else
                {
                    DrawSingleLineTexColor(materialEditor, props, "_MainTex", "_Color", "基础色 (Albedo)", "表面基础反照率贴图与主色调。");
                    DrawSingleLineTexScale(materialEditor, props, "_BumpMap", "_BumpScale", "法线贴图", "表面微凹凸法线贴图与强度。");
                    MaterialProperty mainTex = FindProperty("_MainTex", props, false);
                    if (mainTex != null)
                    {
                        materialEditor.TextureScaleOffsetProperty(mainTex);
                    }
                    EditorGUILayout.Space(2f);
                    DrawProp(materialEditor, props, "_Glossiness", "干燥光滑度", "未淋雨时的基础光滑度。");
                    DrawProp(materialEditor, props, "_Metallic", "金属度", "PBR 金属度权重。");
                }
                EditorGUILayout.EndVertical();
            }

            // 2. Wetness & Puddles
            if (VRCRainEditorUI.DrawSectionHeader("SurfPuddles", "积水与潮湿", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawProp(materialEditor, props, "_UseRoofOcclusion", "屋顶自动防漏", "采样顶视屋顶深度图，使建筑屋顶下方自动保持干燥。");
                if (!isTerrain)
                {
                    DrawProp(materialEditor, props, "_UseLocalUV", "移动物体锁 UV", "用于电梯、载具等可移动物体，避免世界坐标雨纹漂移。");
                }
                EditorGUILayout.Space(2f);
                DrawProp(materialEditor, props, "_PuddleCoverage", "积水覆盖率", "地面积水最大面积占比，0 为仅湿润不积水。");
                DrawProp(materialEditor, props, "_PuddleScale", "积水分布尺度", "世界空间低洼积水噪波的尺寸频率。");
                DrawProp(materialEditor, props, "_PuddleSharpness", "水岸边缘锐度", "数值越大，积水与潮湿地面的边界越清晰。");
                DrawProp(materialEditor, props, "_SlopeCutoff", "斜坡积水阈值", "表面法线 Y 低于此值的斜坡不再蓄水（改为流动水痕）。");
                DrawProp(materialEditor, props, "_SlopeFalloff", "斜坡过渡宽", "积水区向斜坡流水区过渡的柔化宽度。");
                EditorGUILayout.Space(2f);
                DrawProp(materialEditor, props, "_WetDarkening", "潮湿变暗", "多孔材质吸湿后反照率压暗比例（越小越深）。");
                DrawProp(materialEditor, props, "_WetSmoothness", "潮湿光滑度", "无积水但已被雨水打湿区域的表面光滑度。");
                DrawProp(materialEditor, props, "_PuddleSmoothness", "积水光滑度", "积水洼镜面反射清晰度（0.98 接近纯镜面，泥土路可调低至 0.85）。");
                DrawProp(materialEditor, props, "_PuddleFlatten", "积水平整度", "积水压平底层石材/地砖凹凸法线的比例。");
                DrawProp(materialEditor, props, "_PuddleTint", "积水色调", "深洼处积水微弱染色。");
                DrawProp(materialEditor, props, "_PuddleTintStrength", "水色浓度", "积水染色与底色的混合比例。");
                EditorGUILayout.EndVertical();
            }

            // 3. Ripples, Footsteps & Wind Waves
            if (VRCRainEditorUI.DrawSectionHeader("SurfRipples", "雨滴涟漪与风纹", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawProp(materialEditor, props, "_RippleTiling", "涟漪密度", "世界空间雨滴落水涟漪的网格密度。");
                DrawProp(materialEditor, props, "_RippleSpeed", "扩散频率", "涟漪向外扩散与消散的速度（Hz）。");
                DrawProp(materialEditor, props, "_RippleStrength", "涟漪强度", "积水表面涟漪法线凹凸幅度。");
                DrawProp(materialEditor, props, "_RippleCrestHighlight", "波峰高光", "雨滴砸击水面的瞬时亮环高光。");
                DrawProp(materialEditor, props, "_FootRippleStrength", "踩水波纹强度", "玩家踩过该材质积水时产生扩散涟漪的强度倍率（屋顶可设为 0）。");

                EditorGUILayout.Space(3f);
                DrawProp(materialEditor, props, "_WindRippleStrength", "微风波纹张力", "设为 0 保持镜面静止积水；略微提高可增加强风吹拂的细波。");
                if (mat.HasProperty("_WindRippleStrength") && mat.GetFloat("_WindRippleStrength") > 0.0005f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_WindRippleTiling", "风纹密度", "风吹细波的世界空间平铺尺度。");
                    DrawProp(materialEditor, props, "_WindRippleSpeed", "风纹速度", "细波随风滚动的速度。");
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.EndVertical();
            }

            // 4. Wall & Slope Optical Flow Runoff
            if (VRCRainEditorUI.DrawSectionHeader("SurfRunoff", "立面与斜坡流水", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUILayout.BeginHorizontal();
                DrawProp(materialEditor, props, "_EnableWallDrips", "启用动态流水", "在墙面、立柱与斜坡表面启用 5 层 Houdini 光流滑落水流。");
                EditorGUILayout.EndHorizontal();

                bool dripsOn = !mat.HasProperty("_EnableWallDrips") || mat.GetFloat("_EnableWallDrips") > 0.5f;
                if (dripsOn)
                {
                    // Quick density presets row
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PrefixLabel(new GUIContent("流态快选", "快速切换稀疏水珠、常规中雨或暴雨急流效果。"));
                    if (GUILayout.Button("稀疏水珠", EditorStyles.miniButtonLeft, GUILayout.Height(18f)))
                        ApplyWallFlowPresetAll(materialEditor, 0.35f, -1.2f, 1.0f);
                    if (GUILayout.Button("常规", EditorStyles.miniButtonMid, GUILayout.Height(18f)))
                        ApplyWallFlowPresetAll(materialEditor, 1.0f, 0.0f, 1.0f);
                    if (GUILayout.Button("暴雨急流", EditorStyles.miniButtonRight, GUILayout.Height(18f)))
                        ApplyWallFlowPresetAll(materialEditor, 1.55f, 1.0f, 1.25f);
                    EditorGUILayout.EndHorizontal();

                    DrawFlowTierReadout(mat, isTerrain);

                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_DripDensity", "水流密度", "控制墙面与斜坡水路多少和稀疏度（0=关闭，0.3=稀疏独立水珠，1.0=跟随雨量，>1=暴雨加浓）。");
                    DrawProp(materialEditor, props, "_FlowLayerBias", "流态档位偏移", "在 5 层 Houdini 烘焙流态间手动偏移（-4 偏极稀疏微雨，+4 偏密集暴雨）。");
                    DrawProp(materialEditor, props, "_DripScale", "水珠尺寸", "调整水滴与水痕的空间平铺缩放，数值越大水滴越细小。");
                    DrawProp(materialEditor, props, "_DripAspect", "纵向拉伸", ">1 将水痕拉成细长竖流，<1 偏圆润短水珠。");
                    DrawProp(materialEditor, props, "_DripSpeed", "滑落速度", "水滴顺重力向下滑落的播放速度倍率。");
                    DrawProp(materialEditor, props, "_DripStrength", "立体凹凸", "水珠与水流轨迹的法线凹凸强度。");
                    DrawProp(materialEditor, props, "_DripTrailDarken", "水痕压暗", "水流经过处压暗多孔墙面的比例（光滑金属或漆面可调低至 0）。");
                    DrawProp(materialEditor, props, "_DripTrailGloss", "水痕光滑度", "湿润水流轨迹的镜面高光光滑度。");
                    DrawProp(materialEditor, props, "_DripSlopeStart", "斜坡起始角", "表面倾斜阈值（0.08≈15°缓坡起效，0.35≈仅陡坡与立墙起效）。");
                    DrawProp(materialEditor, props, "_FlowMotionScale", "光流补帧强度", "默认 1.0 精确匹配烘焙运动矢量，消除慢速流动重影。");
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.Space(3f);
                if (VRCRainEditorUI.DrawSubFoldout("SurfRainTex", "雨效贴图槽位", false))
                {
                    EditorGUI.indentLevel++;
                    DrawSingleLineTex(materialEditor, props, "_PuddleMaskTex", "积水洼地遮罩", "控制低洼积水形态的灰度贴图。");
                    DrawSingleLineTex(materialEditor, props, "_PuddleWindNormal", "水面微风法线", "用于积水微风波纹的法线贴图。");
                    DrawSingleLineTex(materialEditor, props, "_FlowRainArray", "5 层水流数组", "Houdini 烘焙的 5 层斜坡/墙面循环水流 2DArray。");
                    DrawSingleLineTex(materialEditor, props, "_FlowMotionArray", "5 层光流数组", "Houdini 烘焙的 1K 光流运动矢量 2DArray。");
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.EndVertical();
            }

            // 5. Fallback & Rendering
            if (VRCRainEditorUI.DrawSectionHeader("SurfFallback", "无主控回退与渲染", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("场景未放置 VRCRainWeatherController 时使用以下默认值：", VRCRainEditorUI.WordWrapMiniStyle);
                if (isTerrain)
                {
                    DrawProp(materialEditor, props, "_LocalRainFallback", "默认雨量");
                    DrawProp(materialEditor, props, "_LocalWetnessFallback", "默认湿润");
                    DrawProp(materialEditor, props, "_LocalPuddleFallback", "默认积水");
                }
                else
                {
                    DrawProp(materialEditor, props, "_FallbackRain", "默认雨量");
                    DrawProp(materialEditor, props, "_FallbackWetness", "默认湿润");
                    DrawProp(materialEditor, props, "_FallbackPuddle", "默认积水");
                }
                EditorGUILayout.Space(2f);
                materialEditor.EnableInstancingField();
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck())
            {
                foreach (Object obj in materialEditor.targets)
                {
                    if (obj is Material m)
                    {
                        SyncKeywords(m);
                        EditorUtility.SetDirty(m);
                    }
                }
            }
        }

        internal static void DrawFlowTierReadout(Material mat, bool isTerrain)
        {
            float rain = 0.8f;
            VRCRainWeatherController ctrl = Object.FindObjectOfType<VRCRainWeatherController>();
            if (ctrl != null)
            {
                rain = Mathf.Clamp01(ctrl.targetRainIntensity);
            }
            else
            {
                string fbProp = isTerrain ? "_LocalRainFallback" : "_FallbackRain";
                if (mat.HasProperty(fbProp)) rain = Mathf.Clamp01(mat.GetFloat(fbProp));
            }

            float dens = mat.HasProperty("_DripDensity") ? Mathf.Max(0f, mat.GetFloat("_DripDensity")) : 1f;
            float bias = mat.HasProperty("_FlowLayerBias") ? mat.GetFloat("_FlowLayerBias") : 0f;
            float eff = Mathf.Clamp01(rain * dens);

            string status;
            if (eff <= 0.005f)
            {
                status = "当前流态：休眠（水流密度或降雨为 0）";
            }
            else
            {
                float layerPos = Mathf.Clamp(eff * 4.0f + bias, 0f, 4f);
                int a = Mathf.FloorToInt(layerPos);
                int b = Mathf.Min(a + 1, 4);
                float w = layerPos - a;
                status = (w < 0.02f || a == b)
                    ? $"当前流态：{kFlowTierNames[a]}（第 {a + 1}/5 层）"
                    : $"当前流态：{kFlowTierNames[a]} {Mathf.RoundToInt((1f - w) * 100f)}% + {kFlowTierNames[b]} {Mathf.RoundToInt(w * 100f)}%";
            }
            EditorGUILayout.LabelField(status, VRCRainEditorUI.MiniMutedStyle);
        }

        internal static void ApplyWallFlowPresetAll(MaterialEditor editor, float density, float bias, float aspect)
        {
            Undo.RecordObjects(editor.targets, "Apply Wall Flow Density Preset");
            foreach (Object obj in editor.targets)
            {
                if (obj is Material m)
                {
                    if (m.HasProperty("_DripDensity")) m.SetFloat("_DripDensity", density);
                    if (m.HasProperty("_FlowLayerBias")) m.SetFloat("_FlowLayerBias", bias);
                    if (m.HasProperty("_DripAspect")) m.SetFloat("_DripAspect", aspect);
                    EditorUtility.SetDirty(m);
                }
            }
            SceneView.RepaintAll();
        }

        private static void DrawTopToolbar(MaterialEditor editor, Material mat, bool isTerrain)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(isTerrain ? "VRCRain · 湿润地形" : "VRCRain · 湿润表面", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();

            if (!isTerrain && mat.HasProperty("_VRCRAIN_QUALITY"))
            {
                bool isLite = Mathf.RoundToInt(mat.GetFloat("_VRCRAIN_QUALITY")) == 1;
                if (GUILayout.Toggle(!isLite, new GUIContent("高画质", "完整涟漪、斜坡光流与高精度积水计算"), EditorStyles.miniButtonLeft, GUILayout.Width(48f)) && isLite)
                    SetQualityAll(editor, 0);
                if (GUILayout.Toggle(isLite, new GUIContent("轻量", "精简部分采样，适合大面积远景建筑"), EditorStyles.miniButtonRight, GUILayout.Width(40f)) && !isLite)
                    SetQualityAll(editor, 1);
            }

            bool missingTex = IsMissingRainTextures(mat);
            if (missingTex)
            {
                GUILayout.Space(4f);
                if (GUILayout.Button(new GUIContent("补全雨效贴图", "自动填入 VRCRainSystem 默认积水遮罩与 5 层光流贴图"), EditorStyles.miniButton, GUILayout.Width(82f)))
                {
                    AssignDefaultRainTexturesAll(editor);
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(2f);
        }

        internal static bool IsMissingRainTextures(Material mat)
        {
            if (mat.HasProperty("_PuddleMaskTex") && mat.GetTexture("_PuddleMaskTex") == null) return true;
            if (mat.HasProperty("_FlowRainArray") && mat.GetTexture("_FlowRainArray") == null) return true;
            if (mat.HasProperty("_FlowMotionArray") && mat.GetTexture("_FlowMotionArray") == null) return true;
            return false;
        }

        internal static void AssignDefaultRainTexturesAll(MaterialEditor editor)
        {
            Texture2D puddleMask = AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleMaskPath);
            Texture2D puddleWind = AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleWindPath);
            Texture2DArray flowArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(SlopeFlowPath);
            Texture2DArray mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(SlopeMvPath);

            Undo.RecordObjects(editor.targets, "Assign Default VRCRain Surface Textures");
            foreach (Object obj in editor.targets)
            {
                if (obj is Material m)
                {
                    if (puddleMask != null && m.HasProperty("_PuddleMaskTex") && m.GetTexture("_PuddleMaskTex") == null)
                        m.SetTexture("_PuddleMaskTex", puddleMask);
                    if (puddleWind != null && m.HasProperty("_PuddleWindNormal") && m.GetTexture("_PuddleWindNormal") == null)
                        m.SetTexture("_PuddleWindNormal", puddleWind);
                    if (flowArr != null && m.HasProperty("_FlowRainArray") && m.GetTexture("_FlowRainArray") == null)
                        m.SetTexture("_FlowRainArray", flowArr);
                    if (mvArr != null && m.HasProperty("_FlowMotionArray") && m.GetTexture("_FlowMotionArray") == null)
                        m.SetTexture("_FlowMotionArray", mvArr);
                    EditorUtility.SetDirty(m);
                }
            }
        }

        internal static void SetQualityAll(MaterialEditor editor, int mode)
        {
            Undo.RecordObjects(editor.targets, "Set VRCRain Surface Quality");
            foreach (Object obj in editor.targets)
            {
                if (obj is Material m && m.HasProperty("_VRCRAIN_QUALITY"))
                {
                    m.SetFloat("_VRCRAIN_QUALITY", mode);
                    SyncKeywords(m);
                    EditorUtility.SetDirty(m);
                }
            }
        }

        internal static void SyncKeywords(Material m)
        {
            if (m.HasProperty("_VRCRAIN_QUALITY"))
            {
                int q = Mathf.RoundToInt(m.GetFloat("_VRCRAIN_QUALITY"));
                m.DisableKeyword("_VRCRAIN_QUALITY_HIGH");
                m.DisableKeyword("_VRCRAIN_QUALITY_LITE");
                m.EnableKeyword(q == 1 ? "_VRCRAIN_QUALITY_LITE" : "_VRCRAIN_QUALITY_HIGH");
            }
        }

        internal static void DrawProp(MaterialEditor editor, MaterialProperty[] props, string name, string label, string tooltip = "")
        {
            MaterialProperty p = FindProperty(name, props, false);
            if (p != null) editor.ShaderProperty(p, new GUIContent(label, tooltip));
        }

        internal static void DrawSingleLineTex(MaterialEditor editor, MaterialProperty[] props, string texName, string label, string tooltip = "")
        {
            MaterialProperty p = FindProperty(texName, props, false);
            if (p != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), p);
        }

        internal static void DrawSingleLineTexColor(MaterialEditor editor, MaterialProperty[] props, string texName, string colorName, string label, string tooltip = "")
        {
            MaterialProperty tex = FindProperty(texName, props, false);
            MaterialProperty col = FindProperty(colorName, props, false);
            if (tex != null && col != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), tex, col);
            else if (tex != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), tex);
        }

        internal static void DrawSingleLineTexScale(MaterialEditor editor, MaterialProperty[] props, string texName, string scaleName, string label, string tooltip = "")
        {
            MaterialProperty tex = FindProperty(texName, props, false);
            MaterialProperty scl = FindProperty(scaleName, props, false);
            if (tex != null && scl != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), tex, scl);
            else if (tex != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), tex);
        }
    }

    /// <summary>
    /// Native-Unity-styled ShaderGUI for VRCRain/Foliage/LitWetFoliage.
    /// </summary>
    public class VRCRainFoliageShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
        {
            Material mat = materialEditor.target as Material;
            if (mat == null)
            {
                base.OnGUI(materialEditor, props);
                return;
            }

            EditorGUILayout.LabelField("VRCRain · 湿润植物叶片", EditorStyles.boldLabel);
            EditorGUILayout.Space(2f);

            if (VRCRainEditorUI.DrawSectionHeader("FolBase", "叶片基础", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawSingleLineTexColor(materialEditor, props, "_MainTex", "_Color", "叶片贴图 (RGBA)", "RGB 为叶色，Alpha 为镂空遮罩。");
                VRCRainSurfaceShaderGUI.DrawSingleLineTexScale(materialEditor, props, "_BumpMap", "_BumpScale", "叶脉法线", "叶片表面法线凹凸与强度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_Cutoff", "镂空阈值", "Alpha Cutout 裁剪阈值。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_Glossiness", "干燥光滑度", "未淋雨时的叶面基础光滑度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_Metallic", "金属度", "通常保持为 0。");
                EditorGUILayout.EndVertical();
            }

            if (VRCRainEditorUI.DrawSectionHeader("FolMotion", "风雨摆动与雨滴敲打", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WindSwayStrength", "风摆幅度 (m)", "随全局风速倾斜摆动的顶点位移距离。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WindFlutterFreq", "叶片抖频", "枝叶在风中抖动的节奏快慢。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_RainPatterStrength", "敲打颤动 (m)", "大雨滴砸中叶面瞬间向下的微颤幅度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_RainPatterFreq", "敲打频率", "雨滴敲打叶面的触发频率。");
                EditorGUILayout.EndVertical();
            }

            if (VRCRainEditorUI.DrawSectionHeader("FolWet", "湿润光泽与透光", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_UseRoofOcclusion", "屋顶自动防漏", "室内或屋檐下的盆栽保持干燥与平静。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WetDarkening", "湿润变暗", "叶面浸湿后的反照率压暗比例。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WetSmoothness", "湿润光泽", "淋雨后叶面的油亮镜面光滑度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_TranslucencyColor", "逆光透色", "背光时的次表面散射透光色调。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_TranslucencyStrength", "透光强度", "雨天湿润叶面的背光散射亮度。");
                EditorGUILayout.EndVertical();
            }

            if (VRCRainEditorUI.DrawSectionHeader("FolFallback", "无主控回退与渲染", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FallbackRain", "默认雨量");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FallbackWetness", "默认湿润");
                materialEditor.EnableInstancingField();
                EditorGUILayout.EndVertical();
            }
        }
    }

    /// <summary>
    /// Native-Unity-styled ShaderGUI for VRCRain/Overlay/WetRainOverlay.
    /// Non-destructive single-pass rain overlay that layers wet darkening, reflection, ripples,
    /// and 5-layer Houdini downhill wall/slope runoff onto lilToon / lilPBR / Poiyomi / custom shaders.
    /// </summary>
    public class VRCRainOverlayShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
        {
            Material mat = materialEditor.target as Material;
            if (mat == null)
            {
                base.OnGUI(materialEditor, props);
                return;
            }

            EditorGUI.BeginChangeCheck();

            // Top Toolbar
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("VRCRain · 叠加雨水层", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();

            if (mat.HasProperty("_VRCRAIN_QUALITY"))
            {
                bool isLite = Mathf.RoundToInt(mat.GetFloat("_VRCRAIN_QUALITY")) == 1;
                if (GUILayout.Toggle(!isLite, new GUIContent("高画质", "完整涟漪、斜坡光流与高精度积水计算"), EditorStyles.miniButtonLeft, GUILayout.Width(48f)) && isLite)
                    VRCRainSurfaceShaderGUI.SetQualityAll(materialEditor, 0);
                if (GUILayout.Toggle(isLite, new GUIContent("轻量", "精简部分采样，适合大面积远景建筑"), EditorStyles.miniButtonRight, GUILayout.Width(40f)) && !isLite)
                    VRCRainSurfaceShaderGUI.SetQualityAll(materialEditor, 1);
            }

            if (VRCRainSurfaceShaderGUI.IsMissingRainTextures(mat))
            {
                GUILayout.Space(4f);
                if (GUILayout.Button(new GUIContent("补全雨效贴图", "自动填入 VRCRainSystem 默认积水遮罩与 5 层光流贴图"), EditorStyles.miniButton, GUILayout.Width(82f)))
                {
                    VRCRainSurfaceShaderGUI.AssignDefaultRainTexturesAll(materialEditor);
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(2f);

            // 1. Overlay Blending Strength
            if (VRCRainEditorUI.DrawSectionHeader("OvBlend", "叠加混合强度", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("非破坏性叠加在原 Shader（lilToon / lilPBR / 自定义等）表面，晴天时自动完全隐形。", VRCRainEditorUI.WordWrapMiniStyle);
                EditorGUILayout.Space(2f);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_OverlayMasterOpacity", "总叠加权重", "整体缩放雨水叠加层的变暗与反光强度（0 = 完全透明）。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_OverlayDarkenStrength", "潮湿压暗强度", "模拟多孔石材/木质吸水变暗的叠加深度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_OverlayReflectStrength", "水膜环境反射", "积水与湿润水膜对环境反射探针与闪电的镜面反射倍率。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_OverlaySpecularBoost", "灯光高光倍率", "方向光与 4 盏实时点光源在涟漪与墙面水流上的高光强度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_Cull", "剔除模式", "默认 Back；若底层模型为双面无厚度纸片可改为 Off。");
                EditorGUILayout.EndVertical();
            }

            // 2. Wetness & Puddles
            if (VRCRainEditorUI.DrawSectionHeader("OvPuddles", "积水与潮湿", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_UseRoofOcclusion", "屋顶与空气墙防漏", "采样顶视深度图，使屋顶与防雨空气墙下方保持干燥隐形。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_UseLocalUV", "移动物体锁 UV", "用于电梯、载具等可移动物体，避免世界坐标雨纹漂移。");
                EditorGUILayout.Space(2f);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_PuddleCoverage", "积水覆盖率", "水平地面/桌面最大积水面积占比，0 为仅湿润与立面流水。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_PuddleScale", "积水分布尺度", "世界空间低洼积水噪波的尺寸频率。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_PuddleSharpness", "水岸边缘锐度", "数值越大，积水与潮湿区边界越清晰。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_SlopeCutoff", "斜坡积水阈值", "表面法线 Y 低于此值的斜坡不再蓄水（改为流动水痕）。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_SlopeFalloff", "斜坡过渡宽", "积水区向斜坡流水区过渡的柔化宽度。");
                EditorGUILayout.Space(2f);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WetSmoothness", "潮湿光滑度", "无积水但已淋湿区域的水膜高光光滑度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_PuddleSmoothness", "积水光滑度", "积水洼镜面反射清晰度（越高越像镜面）。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_PuddleTint", "积水色调", "深洼处积水微弱染色。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_PuddleTintStrength", "水色浓度", "积水染色叠加深度。");
                EditorGUILayout.EndVertical();
            }

            // 3. Ripples & Wind
            if (VRCRainEditorUI.DrawSectionHeader("OvRipples", "雨滴涟漪与风纹", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_RippleTiling", "涟漪密度", "世界空间雨滴落水涟漪网格密度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_RippleSpeed", "扩散频率", "涟漪向外扩散与消散的速度（Hz）。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_RippleStrength", "涟漪强度", "积水表面涟漪法线凹凸幅度。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_RippleCrestHighlight", "波峰高光", "雨滴砸击水面的瞬时亮环高光。");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FootRippleStrength", "踩水波纹强度", "玩家踩过积水时产生扩散涟漪的强度倍率。");
                EditorGUILayout.Space(3f);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WindRippleStrength", "微风波纹张力", "设为 0 保持镜面静止积水；略微提高增加微风细波。");
                if (mat.HasProperty("_WindRippleStrength") && mat.GetFloat("_WindRippleStrength") > 0.0005f)
                {
                    EditorGUI.indentLevel++;
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WindRippleTiling", "风纹密度");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_WindRippleSpeed", "风纹速度");
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.EndVertical();
            }

            // 4. Wall & Slope Optical Flow Runoff
            if (VRCRainEditorUI.DrawSectionHeader("OvRunoff", "立面与斜坡流水", true))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_EnableWallDrips", "启用动态流水", "在墙面、立柱、角色服饰或建筑外墙启用 5 层 Houdini 光流滑落水流。");
                bool dripsOn = !mat.HasProperty("_EnableWallDrips") || mat.GetFloat("_EnableWallDrips") > 0.5f;
                if (dripsOn)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PrefixLabel(new GUIContent("流态快选", "快速切换稀疏水珠、常规中雨或暴雨急流效果。"));
                    if (GUILayout.Button("稀疏水珠", EditorStyles.miniButtonLeft, GUILayout.Height(18f)))
                        VRCRainSurfaceShaderGUI.ApplyWallFlowPresetAll(materialEditor, 0.35f, -1.2f, 1.0f);
                    if (GUILayout.Button("常规", EditorStyles.miniButtonMid, GUILayout.Height(18f)))
                        VRCRainSurfaceShaderGUI.ApplyWallFlowPresetAll(materialEditor, 1.0f, 0.0f, 1.0f);
                    if (GUILayout.Button("暴雨急流", EditorStyles.miniButtonRight, GUILayout.Height(18f)))
                        VRCRainSurfaceShaderGUI.ApplyWallFlowPresetAll(materialEditor, 1.55f, 1.0f, 1.25f);
                    EditorGUILayout.EndHorizontal();

                    VRCRainSurfaceShaderGUI.DrawFlowTierReadout(mat, false);

                    EditorGUI.indentLevel++;
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripDensity", "水流密度", "控制立面与斜坡水流疏密（0=关闭，0.3=稀疏水珠，1.0=跟随雨量，>1=暴雨加浓）。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FlowLayerBias", "流态档位偏移", "在 5 层 Houdini 烘焙流态间手动偏移（-4 极稀疏，+4 暴雨密集）。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripScale", "水珠尺寸", "数值越大，水滴与水痕越细小。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripAspect", "纵向拉伸", ">1 拉长为细竖流，<1 偏圆润水珠。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripSpeed", "滑落速度", "水滴顺重力向下滑落的速度倍率。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripStrength", "立体凹凸", "水珠与水流轨迹的法线凹凸强度。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripTrailDarken", "水痕压暗", "水流轨迹的深色湿印强度。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripTrailGloss", "水痕光滑度", "湿润水流轨迹的镜面高光锐度。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_DripSlopeStart", "斜坡起始角", "表面倾斜阈值（0.08≈15°缓坡起效，0.35≈仅陡坡与立墙起效）。");
                    VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FlowMotionScale", "光流补帧强度", "默认 1.0 精确匹配烘焙运动矢量。");
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.Space(3f);
                if (VRCRainEditorUI.DrawSubFoldout("OvRainTex", "雨效贴图槽位", false))
                {
                    EditorGUI.indentLevel++;
                    VRCRainSurfaceShaderGUI.DrawSingleLineTex(materialEditor, props, "_PuddleMaskTex", "积水洼地遮罩");
                    VRCRainSurfaceShaderGUI.DrawSingleLineTex(materialEditor, props, "_PuddleWindNormal", "水面微风法线");
                    VRCRainSurfaceShaderGUI.DrawSingleLineTex(materialEditor, props, "_FlowRainArray", "5 层水流数组");
                    VRCRainSurfaceShaderGUI.DrawSingleLineTex(materialEditor, props, "_FlowMotionArray", "5 层光流数组");
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.EndVertical();
            }

            // 5. Fallback & Rendering
            if (VRCRainEditorUI.DrawSectionHeader("OvFallback", "无主控回退与渲染", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FallbackRain", "默认雨量");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FallbackWetness", "默认湿润");
                VRCRainSurfaceShaderGUI.DrawProp(materialEditor, props, "_FallbackPuddle", "默认积水");
                materialEditor.EnableInstancingField();
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck())
            {
                foreach (Object obj in materialEditor.targets)
                {
                    if (obj is Material m)
                    {
                        VRCRainSurfaceShaderGUI.SyncKeywords(m);
                        EditorUtility.SetDirty(m);
                    }
                }
            }
        }
    }
}
#endif
