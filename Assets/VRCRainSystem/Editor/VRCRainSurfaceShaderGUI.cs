#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Native-Unity-styled ShaderGUI for VRCRain/Surface/LitWetSurface and VRCRain/Terrain/LitWetTerrain.
    /// </summary>
    public class VRCRainSurfaceShaderGUI : ShaderGUI
    {
        private const string TexDir = "Assets/VRCRainSystem/Textures";
        private const string PuddleMaskPath = TexDir + "/T_VRCRain_PuddleMask.png";
        private const string PuddleWindPath = TexDir + "/T_VRCRain_PuddleWind_N.png";
        private const string SlopeFlowPath  = TexDir + "/T_VRCRain_SlopeFlowArray_2K.png";
        private const string SlopeMvPath    = TexDir + "/T_VRCRain_SlopeMotionArray_1K.png";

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
                DrawProp(materialEditor, props, "_PuddleTint", "积水色调", "深洼处积水微弱染色。");
                DrawProp(materialEditor, props, "_PuddleTintStrength", "水色浓度", "积水染色与底色的混合比例。");
                EditorGUILayout.EndVertical();
            }

            // 3. Ripples & Wind Waves
            if (VRCRainEditorUI.DrawSectionHeader("SurfRipples", "雨滴涟漪与风纹", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawProp(materialEditor, props, "_RippleTiling", "涟漪密度", "世界空间雨滴落水涟漪的网格密度。");
                DrawProp(materialEditor, props, "_RippleSpeed", "扩散频率", "涟漪向外扩散与消散的速度（Hz）。");
                DrawProp(materialEditor, props, "_RippleStrength", "涟漪强度", "积水表面涟漪法线凹凸幅度。");
                DrawProp(materialEditor, props, "_RippleCrestHighlight", "波峰高光", "雨滴砸击水面的瞬时亮环高光。");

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
            if (VRCRainEditorUI.DrawSectionHeader("SurfRunoff", "立面与斜坡流水", false))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawProp(materialEditor, props, "_EnableWallDrips", "启用动态流水", "在墙面、立柱与斜坡表面启用 5 层 Houdini 光流滑落水流。");
                bool dripsOn = !mat.HasProperty("_EnableWallDrips") || mat.GetFloat("_EnableWallDrips") > 0.5f;
                if (dripsOn)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_DripScale", "水路密度", "数值越大，斜坡与墙面水流分布越细密。");
                    DrawProp(materialEditor, props, "_DripSpeed", "滑落速度", "水滴顺重力向下滑落的播放倍率。");
                    DrawProp(materialEditor, props, "_DripStrength", "立体凹凸", "水流轨迹的法线高光与湿润厚度。");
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

        private static bool IsMissingRainTextures(Material mat)
        {
            if (mat.HasProperty("_PuddleMaskTex") && mat.GetTexture("_PuddleMaskTex") == null) return true;
            if (mat.HasProperty("_FlowRainArray") && mat.GetTexture("_FlowRainArray") == null) return true;
            if (mat.HasProperty("_FlowMotionArray") && mat.GetTexture("_FlowMotionArray") == null) return true;
            return false;
        }

        private static void AssignDefaultRainTexturesAll(MaterialEditor editor)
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

        private static void SetQualityAll(MaterialEditor editor, int mode)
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

        private static void SyncKeywords(Material m)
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
}
#endif
