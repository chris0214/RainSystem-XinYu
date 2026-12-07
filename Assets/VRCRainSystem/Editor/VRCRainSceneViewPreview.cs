#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRCRain.Editor
{
    /// <summary>
    /// Keeps VRCRain overhead roof-occlusion, weather uniforms, AND live falling raindrop
    /// particles synchronized in Unity Edit Mode (Scene View) using hidden transient preview
    /// objects (HideFlags.HideAndDontSave -> NEVER dirties scene/prefab assets!).
    /// Also draws a compact SceneView quick-control bar to switch presets or open the full panel.
    /// Automatically yields to VRCRainWeatherController in Play Mode.
    /// </summary>
    [InitializeOnLoad]
    public static class VRCRainSceneViewPreview
    {
        private const string PrefKeyEnabled = "VRCRain_SceneViewLivePreview";
        private const string PrefKeyLiveRain = "VRCRain_SceneViewLiveRainDrops";
        private const string PrefKeySceneHud = "VRCRain_SceneViewQuickHud";
        private const string PrefKeyHudExpanded = "VRCRain_SceneViewHudExpanded";
        private const string PrefKeyShowBlockers = "VRCRain_SceneViewShowBlockers";

        private static double _nextCheckTime;
        private static double _lastRainSimTime;
        private static bool _hasPushedPreview;
        private static bool _forceDirty = true;
        private static bool _particlesNeedSync = true;

        private static Vector3 _lastSnappedOrigin = new Vector3(-99999f, -99999f, -99999f);
        private static float _lastRain = -1f;
        private static float _lastDensMul = -1f;
        private static Vector3 _lastWind;
        private static bool _lastUseOcc;
        private static float _lastOrthoSize = -1f;
        private static int _lastSelBlockerId;
        private static Matrix4x4 _lastSelBlockerMatrix;
        private static bool _lastSelBlockerActive;

        // Edit-Mode interactive Lightning & Footstep test pulses (for instant artist preview!)
        private static double _editorFlashStart = -999.0;
        private static float _editorFlashSeed = 11.7f;
        private static readonly Vector4[] _editorFeet = new Vector4[]
        {
            new Vector4(0,0,0,-999), new Vector4(0,0,0,-999), new Vector4(0,0,0,-999),
            new Vector4(0,0,0,-999), new Vector4(0,0,0,-999), new Vector4(0,0,0,-999)
        };
        private static int _editorFootIdx;

        private static Camera _hiddenPreviewCam;
        private static Shader _occDepthOnlyShader;
        private static Texture3D _fallbackBlack3D;

        // Hidden transient SceneView falling raindrop preview rig (follows SceneView camera upwind!)
        private static GameObject _previewRainRoot;
        private static ParticleSystem _previewStreaks;
        private static ParticleSystem _previewFine;
        private static ParticleSystem _previewJewel;
        private static VRCRainWeatherController _previewBoundCtrl;
        private static bool _previewPrewarmed;

        public static bool IsEnabled
        {
            get => EditorPrefs.GetBool(PrefKeyEnabled, true);
            set
            {
                EditorPrefs.SetBool(PrefKeyEnabled, value);
                if (!value)
                {
                    ClearPreviewUniforms();
                    DestroyPreviewCamera();
                    DestroyPreviewRain();
                }
                else
                {
                    ForceRefreshNow();
                }
            }
        }

        public static bool LiveRainEnabled
        {
            get => EditorPrefs.GetBool(PrefKeyLiveRain, true);
            set
            {
                EditorPrefs.SetBool(PrefKeyLiveRain, value);
                if (!value)
                {
                    DestroyPreviewRain();
                    SceneView.RepaintAll();
                }
                else
                {
                    _particlesNeedSync = true;
                    _previewPrewarmed = false;
                }
            }
        }

        public static bool SceneHudEnabled
        {
            get => EditorPrefs.GetBool(PrefKeySceneHud, true);
            set
            {
                EditorPrefs.SetBool(PrefKeySceneHud, value);
                SceneView.RepaintAll();
            }
        }

        public static bool ShowBlockersInEditor
        {
            get => EditorPrefs.GetBool(PrefKeyShowBlockers, true);
            set
            {
                EditorPrefs.SetBool(PrefKeyShowBlockers, value);
                SceneView.RepaintAll();
            }
        }

        static VRCRainSceneViewPreview()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.update += OnEditorUpdate;
            SceneView.duringSceneGui += OnSceneGUI;
            Camera.onPreCull += OnCameraPreCull;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += CleanupAll;
            EditorApplication.delayCall += ForceRefreshNow;
        }

        private static void OnCameraPreCull(Camera cam)
        {
            if (cam == null) return;
            // Show translucent NoRainBlocker boxes ONLY in Unity Edit-Mode SceneView — 100% hidden in GameView, Play Mode & Depth cameras!
            bool show = !Application.isBatchMode
                && !EditorApplication.isPlayingOrWillChangePlaymode
                && ShowBlockersInEditor
                && cam.cameraType == CameraType.SceneView;
            Shader.SetGlobalFloat("_UdonVRCRain_ShowBlockersInEditor", show ? 1.0f : 0.0f);
        }

        public static bool SceneHudExpanded
        {
            get => EditorPrefs.GetBool(PrefKeyHudExpanded, true);
            set
            {
                EditorPrefs.SetBool(PrefKeyHudExpanded, value);
                SceneView.RepaintAll();
            }
        }

        [MenuItem("Tools/VRCRain/视口预览/实时雨滴", false, 20)]
        public static void ToggleLiveRainMenu()
        {
            LiveRainEnabled = !LiveRainEnabled;
            Debug.Log($"[VRCRain] SceneView Live Raindrops Preview: {(LiveRainEnabled ? "ON" : "OFF")}");
        }

        [MenuItem("Tools/VRCRain/视口预览/实时雨滴", true, 20)]
        private static bool ToggleLiveRainMenuValidate()
        {
            Menu.SetChecked("Tools/VRCRain/视口预览/实时雨滴", LiveRainEnabled);
            return true;
        }

        [MenuItem("Tools/VRCRain/视口预览/屋顶遮挡", false, 21)]
        public static void TogglePreviewMenu()
        {
            IsEnabled = !IsEnabled;
            Debug.Log($"[VRCRain] SceneView Live Roof Occlusion Preview: {(IsEnabled ? "ON" : "OFF")}");
        }

        [MenuItem("Tools/VRCRain/视口预览/屋顶遮挡", true, 21)]
        private static bool TogglePreviewMenuValidate()
        {
            Menu.SetChecked("Tools/VRCRain/视口预览/屋顶遮挡", IsEnabled);
            return true;
        }

        [MenuItem("Tools/VRCRain/视口预览/快捷悬浮条", false, 22)]
        public static void ToggleSceneHudMenu()
        {
            SceneHudEnabled = !SceneHudEnabled;
        }

        [MenuItem("Tools/VRCRain/视口预览/快捷悬浮条", true, 22)]
        private static bool ToggleSceneHudMenuValidate()
        {
            Menu.SetChecked("Tools/VRCRain/视口预览/快捷悬浮条", SceneHudEnabled);
            return true;
        }

        [MenuItem("Tools/VRCRain/视口预览/防雨空气墙", false, 23)]
        public static void ToggleShowBlockersMenu()
        {
            ShowBlockersInEditor = !ShowBlockersInEditor;
        }

        [MenuItem("Tools/VRCRain/视口预览/防雨空气墙", true, 23)]
        private static bool ToggleShowBlockersMenuValidate()
        {
            Menu.SetChecked("Tools/VRCRain/视口预览/防雨空气墙", ShowBlockersInEditor);
            return true;
        }

        [MenuItem("Tools/VRCRain/视口预览/立即刷新遮挡", false, 24)]
        public static void ForceRefreshNow()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            _forceDirty = true;
            _particlesNeedSync = true;
            _nextCheckTime = 0.0;
            RefreshPreviewIfAvailable();
        }

        public static void SyncPreviewParticlesNow()
        {
            _particlesNeedSync = true;
            SceneView.RepaintAll();
        }

        public static void TriggerEditorLightningPreview()
        {
            _editorFlashStart = EditorApplication.timeSinceStartup;
            _editorFlashSeed += 7.31f;
            SceneView.RepaintAll();
        }

        public static void SpawnEditorFootstepPreview(Vector3 worldPos)
        {
            _editorFeet[_editorFootIdx % 6] = new Vector4(worldPos.x, worldPos.y, worldPos.z, 0.005f);
            _editorFootIdx++;
            PushEditorFootstepGlobals();
            SceneView.RepaintAll();
        }

        private static void AdvanceEditorFootsteps(float dt)
        {
            bool anyActive = false;
            for (int k = 0; k < 6; k++)
            {
                if (_editorFeet[k].w >= 0f)
                {
                    _editorFeet[k].w += dt;
                    if (_editorFeet[k].w > 2.3f) _editorFeet[k].w = -1f;
                    else anyActive = true;
                }
            }
            if (anyActive)
            {
                PushEditorFootstepGlobals();
            }
        }

        private static void PushEditorFootstepGlobals()
        {
            Shader.SetGlobalVector("_UdonVRCRain_Foot0", _editorFeet[0]);
            Shader.SetGlobalVector("_UdonVRCRain_Foot1", _editorFeet[1]);
            Shader.SetGlobalVector("_UdonVRCRain_Foot2", _editorFeet[2]);
            Shader.SetGlobalVector("_UdonVRCRain_Foot3", _editorFeet[3]);
            Shader.SetGlobalVector("_UdonVRCRain_Foot4", _editorFeet[4]);
            Shader.SetGlobalVector("_UdonVRCRain_Foot5", _editorFeet[5]);
        }

        private static void PushEditorUmbrellaGlobals(VRCRainWeatherController ctrl)
        {
            for (int k = 0; k < 4; k++)
            {
                Vector4 uv = Vector4.zero;
                if (ctrl != null && ctrl.umbrellaCanopies != null && k < ctrl.umbrellaCanopies.Length)
                {
                    Transform t = ctrl.umbrellaCanopies[k];
                    if (t != null && t.gameObject.activeInHierarchy)
                    {
                        Vector3 p = t.position;
                        uv = new Vector4(p.x, p.y, p.z, Mathf.Clamp(ctrl.umbrellaShelterRadius, 0.05f, 10.0f));
                    }
                }
                Shader.SetGlobalVector("_UdonVRCRain_Umbrella" + k, uv);
            }
        }

        private static void PushEditorAvatarGlobals(VRCRainWeatherController ctrl)
        {
            bool enabled = ctrl != null && ctrl.enableAvatarInteraction;
            float bodyR = ctrl != null ? Mathf.Clamp(ctrl.avatarBodyRadius, 0.05f, 4.0f) : 0.28f;
            float handR = ctrl != null ? Mathf.Clamp(ctrl.avatarHandRadius, 0.02f, 2.0f) : 0.13f;

            for (int k = 0; k < 6; k++)
            {
                Vector4 av = Vector4.zero;
                if (enabled && ctrl.extraAvatarProxies != null && k < ctrl.extraAvatarProxies.Length)
                {
                    Transform t = ctrl.extraAvatarProxies[k];
                    if (t != null && t.gameObject.activeInHierarchy)
                    {
                        Vector3 p = t.position;
                        av = new Vector4(p.x, p.y + 0.04f, p.z, bodyR);
                    }
                }
                Shader.SetGlobalVector("_UdonVRCRain_Avatar" + k, av);
            }

            Vector4 hl = Vector4.zero;
            Vector4 hr = Vector4.zero;
            if (enabled && ctrl.previewHandLeft != null && ctrl.previewHandLeft.gameObject.activeInHierarchy)
            {
                Vector3 p = ctrl.previewHandLeft.position;
                hl = new Vector4(p.x, p.y, p.z, handR);
            }
            if (enabled && ctrl.previewHandRight != null && ctrl.previewHandRight.gameObject.activeInHierarchy)
            {
                Vector3 p = ctrl.previewHandRight.position;
                hr = new Vector4(p.x, p.y, p.z, handR);
            }
            Shader.SetGlobalVector("_UdonVRCRain_HandL", hl);
            Shader.SetGlobalVector("_UdonVRCRain_HandR", hr);
            Shader.SetGlobalVector("_UdonVRCRain_AvatarParams", new Vector4(
                ctrl != null ? Mathf.Clamp(ctrl.curtainPartingStrength, 0f, 2.5f) : 0.20f,
                ctrl != null ? Mathf.Clamp(ctrl.curtainContactSplashRim, 0f, 10.0f) : 1.15f,
                2.25f,
                enabled ? 1.0f : 0.0f));
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            DestroyPreviewRain();
            _forceDirty = true;
            _particlesNeedSync = true;
            _nextCheckTime = 0.0;
        }

        private static void OnHierarchyChanged()
        {
            _forceDirty = true;
            _particlesNeedSync = true;
            _nextCheckTime = EditorApplication.timeSinceStartup + 0.12;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                ClearPreviewUniforms();
                DestroyPreviewCamera();
                DestroyPreviewRain();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                _forceDirty = true;
                _particlesNeedSync = true;
                _previewPrewarmed = false;
                _nextCheckTime = EditorApplication.timeSinceStartup + 0.15;
            }
        }

        private static void CleanupAll()
        {
            Camera.onPreCull -= OnCameraPreCull;
            Shader.SetGlobalFloat("_UdonVRCRain_ShowBlockersInEditor", 0.0f);
            DestroyPreviewCamera();
            DestroyPreviewRain();
            if (_fallbackBlack3D != null)
            {
                Object.DestroyImmediate(_fallbackBlack3D);
                _fallbackBlack3D = null;
            }
        }

        private static void EnsureSafeVRCLVFallbackTexture()
        {
            // Prevent D3D12 unbound Texture3D descriptor hazards when VRC Light Volumes is not installed.
            // Never overrides a real VRCLV atlas if _UdonLightVolumeEnabled > 0.5 or texture is already bound!
            if (Shader.GetGlobalFloat("_UdonLightVolumeEnabled") > 0.5f) return;
            if (Shader.GetGlobalTexture("_UdonLightVolume") != null) return;
            if (_fallbackBlack3D == null)
            {
                _fallbackBlack3D = new Texture3D(1, 1, 1, TextureFormat.RGBA32, false)
                {
                    name = "__VRCRain_FallbackBlack3D",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point
                };
                _fallbackBlack3D.SetPixels32(new[] { new Color32(0, 0, 0, 0) });
                _fallbackBlack3D.Apply(false, true);
            }
            Shader.SetGlobalTexture("_UdonLightVolume", _fallbackBlack3D);
        }

        private static void DestroyPreviewCamera()
        {
            if (_hiddenPreviewCam != null)
            {
                Object.DestroyImmediate(_hiddenPreviewCam.gameObject);
                _hiddenPreviewCam = null;
            }
        }

        private static void DestroyPreviewRain()
        {
            if (_previewRainRoot != null)
            {
                Object.DestroyImmediate(_previewRainRoot);
                _previewRainRoot = null;
            }
            _previewStreaks = null;
            _previewFine = null;
            _previewJewel = null;
            _previewBoundCtrl = null;
            _previewPrewarmed = false;
        }

        private static Camera EnsurePreviewCamera()
        {
            if (_hiddenPreviewCam != null)
            {
                return _hiddenPreviewCam;
            }
            GameObject go = new GameObject("__VRCRain_EditorDepthPreviewCam");
            go.hideFlags = HideFlags.HideAndDontSave;
            _hiddenPreviewCam = go.AddComponent<Camera>();
            _hiddenPreviewCam.enabled = false;
            _hiddenPreviewCam.orthographic = true;
            _hiddenPreviewCam.clearFlags = CameraClearFlags.SolidColor;
            _hiddenPreviewCam.backgroundColor = Color.black;
            _hiddenPreviewCam.stereoTargetEye = StereoTargetEyeMask.None;
            _hiddenPreviewCam.allowHDR = false;
            _hiddenPreviewCam.allowMSAA = false;
            _hiddenPreviewCam.useOcclusionCulling = false;
            _hiddenPreviewCam.depth = -100f;
            return _hiddenPreviewCam;
        }

        private static ParticleSystem ClonePreviewEmitter(ParticleSystem src, Transform parent, string name)
        {
            if (src == null) return null;
            GameObject cloneGO = Object.Instantiate(src.gameObject, parent, false);
            cloneGO.name = name;
            // Strip any child objects (e.g. splash sub-emitters) to keep Edit-Mode preview pure & lightweight
            for (int c = cloneGO.transform.childCount - 1; c >= 0; c--)
            {
                Object.DestroyImmediate(cloneGO.transform.GetChild(c).gameObject);
            }
            cloneGO.hideFlags = HideFlags.HideAndDontSave;
            cloneGO.layer = 1; // TransparentFX: invisible to OverheadOcclusionCamera -> zero GrabPass errors!

            ParticleSystem ps = cloneGO.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

                var col = ps.collision;
                col.enabled = false;

                var sub = ps.subEmitters;
                sub.enabled = false;
            }

            foreach (Component comp in cloneGO.GetComponents<Component>())
            {
                if (comp != null) comp.hideFlags = HideFlags.HideAndDontSave;
            }
            return ps;
        }

        private static void EnsurePreviewRain(VRCRainWeatherController ctrl)
        {
            if (_previewRainRoot != null && _previewBoundCtrl == ctrl)
            {
                return;
            }

            DestroyPreviewRain();
            _previewBoundCtrl = ctrl;

            _previewRainRoot = new GameObject("__VRCRain_EditorRainPreview");
            _previewRainRoot.hideFlags = HideFlags.HideAndDontSave;
            _previewRainRoot.layer = 1;

            _previewStreaks = ClonePreviewEmitter(ctrl.rainStreakParticles, _previewRainRoot.transform, "__Preview_Streaks");
            _previewFine    = ClonePreviewEmitter(ctrl.rainFineFieldParticles, _previewRainRoot.transform, "__Preview_Fine");
            _previewJewel   = ClonePreviewEmitter(ctrl.rainJewelDropParticles, _previewRainRoot.transform, "__Preview_Jewel");

            _particlesNeedSync = true;
            _previewPrewarmed = false;
        }

        private static void SyncSinglePreviewEmitter(
            ParticleSystem preview, ParticleSystem src,
            float rate, Vector3 wind, float minMul, float maxMul)
        {
            if (preview == null || src == null) return;

            var em = preview.emission;
            em.enabled = rate > 0.5f;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(rate);

            var vel = preview.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(wind.x * minMul, wind.x * maxMul);
            // Keep Y strictly TwoConstants matching source (never mismatch curve modes!)
            var srcY = src.velocityOverLifetime.y;
            float yMin = (srcY.mode == ParticleSystemCurveMode.TwoConstants) ? srcY.constantMin : srcY.constant;
            float yMax = (srcY.mode == ParticleSystemCurveMode.TwoConstants) ? srcY.constantMax : srcY.constant;
            vel.y = new ParticleSystem.MinMaxCurve(yMin, yMax);
            vel.z = new ParticleSystem.MinMaxCurve(wind.z * minMul, wind.z * maxMul);

            ParticleSystemRenderer srcR = src.GetComponent<ParticleSystemRenderer>();
            ParticleSystemRenderer dstR = preview.GetComponent<ParticleSystemRenderer>();
            if (srcR != null && dstR != null && dstR.sharedMaterial != srcR.sharedMaterial)
            {
                dstR.sharedMaterial = srcR.sharedMaterial;
            }
        }

        private static bool IsUserSelectingRigParticles(VRCRainWeatherController ctrl)
        {
            GameObject activeGO = Selection.activeGameObject;
            if (activeGO == null || ctrl == null || ctrl.rainEmitterRoot == null) return false;
            return activeGO.GetComponent<ParticleSystem>() != null && activeGO.transform.IsChildOf(ctrl.rainEmitterRoot);
        }

        private static void UpdateLiveRainPreview(VRCRainWeatherController ctrl, double now)
        {
            if (!LiveRainEnabled || ctrl == null || ctrl.targetRainIntensity <= 0.01f)
            {
                if (_previewRainRoot != null)
                {
                    DestroyPreviewRain();
                }
                return;
            }

            // Avoid background CPU work when Unity window is inactive
            if (!InternalEditorUtility.isApplicationActive)
            {
                _lastRainSimTime = now;
                return;
            }

            SceneView sv = SceneView.lastActiveSceneView;
            if (sv == null || sv.camera == null)
            {
                return;
            }

            // Throttle smoothly to ~30 FPS in Edit Mode
            double dt = now - _lastRainSimTime;
            if (_previewPrewarmed && dt < 0.032)
            {
                return;
            }
            _lastRainSimTime = now;
            float simDt = Mathf.Clamp((float)dt, 0.01f, 0.06f);

            EnsurePreviewRain(ctrl);
            if (_previewRainRoot == null) return;

            // Yield cleanly if user explicitly selected the real rain rig particles (avoid double rain!)
            bool hideForRealSelection = IsUserSelectingRigParticles(ctrl);
            if (_previewRainRoot.activeSelf == hideForRealSelection)
            {
                _previewRainRoot.SetActive(!hideForRealSelection);
            }
            if (hideForRealSelection)
            {
                return;
            }

            // Position preview emitter upwind right above the SceneView camera (6.2m height so drops fall ALL the way to floor!)
            Vector3 camPos = sv.camera.transform.position;
            Vector3 wind = ctrl.targetWindVelocity;
            Vector3 targetPos = camPos + new Vector3(
                -wind.x * ctrl.windUpstreamLeadFactor,
                ctrl.emitterHeightOffset,
                -wind.z * ctrl.windUpstreamLeadFactor);
            _previewRainRoot.transform.position = targetPos;

            if (_particlesNeedSync)
            {
                _particlesNeedSync = false;
                float qScale = (ctrl.qualityTier == 1) ? 0.56f : ((ctrl.qualityTier >= 2) ? 0.28f : 1.0f);
                float r = Mathf.Clamp01(ctrl.targetRainIntensity) * Mathf.Clamp(ctrl.rainDensityMultiplier, 0f, 25f) * qScale;
                SyncSinglePreviewEmitter(_previewStreaks, ctrl.rainStreakParticles, r * ctrl.maxStreakEmission, wind, 0.78f, 1.24f);
                SyncSinglePreviewEmitter(_previewFine, ctrl.rainFineFieldParticles, r * ctrl.maxFineFieldEmission, wind, 0.85f, 1.38f);
                SyncSinglePreviewEmitter(_previewJewel, ctrl.rainJewelDropParticles, r * ctrl.maxJewelDropEmission, wind, 0.72f, 1.18f);
            }

            // Update manual / automatic CloudSky-formula lightning pulse & quality tier live in SceneView!
            double mAge = now - _editorFlashStart;
            float densMul = Mathf.Clamp(ctrl.rainDensityMultiplier, 0f, 25f);
            Color ltCol = ctrl.stormLightningColor;
            Shader.SetGlobalVector("_UdonVRCRain_LightningColor", new Vector4(ltCol.r, ltCol.g, ltCol.b, densMul));
            Shader.SetGlobalFloat("_UdonVRCRain_QualityTier", (float)Mathf.Clamp(ctrl.qualityTier, 0, 2));
            if (mAge >= 0.0 && mAge < 0.75)
            {
                float u = (float)(mAge / 0.75);
                float s1 = Mathf.Clamp01((u - 0.12f) / 0.08f) * Mathf.Exp(-Mathf.Max(u - 0.20f, 0f) * 10.0f);
                float s2 = Mathf.Clamp01((u - 0.45f) / 0.05f) * Mathf.Exp(-Mathf.Max(u - 0.50f, 0f) * 16.0f) * 0.75f;
                float pwr = Mathf.Clamp01(Mathf.Max(s1, s2)) * Mathf.Max(1.45f, ctrl.stormLightningIntensity);
                float az = (_editorFlashSeed * 1.73f) % 6.2831853f;
                Shader.SetGlobalVector("_UdonVRCRain_Lightning", new Vector4(Mathf.Sin(az), 0.40f, Mathf.Cos(az), pwr));
            }
            else if (ctrl.enableStormLightning)
            {
                // w = -1 activates exact deterministic CloudSkyStormLightning shader restrike clock in Edit Mode!
                Shader.SetGlobalVector("_UdonVRCRain_Lightning", new Vector4(0.32f, 0.38f, 0.86f, -1.0f));
            }
            else
            {
                Shader.SetGlobalVector("_UdonVRCRain_Lightning", Vector4.zero);
            }

            AdvanceEditorFootsteps(simDt);
            PushEditorUmbrellaGlobals(ctrl);

            if (!_previewPrewarmed)
            {
                _previewPrewarmed = true;
                if (_previewStreaks != null) _previewStreaks.Simulate(2.2f, false, true, false);
                if (_previewFine != null) _previewFine.Simulate(2.2f, false, true, false);
                if (_previewJewel != null) _previewJewel.Simulate(2.2f, false, true, false);
            }
            else
            {
                if (_previewStreaks != null) _previewStreaks.Simulate(simDt, false, false, false);
                if (_previewFine != null) _previewFine.Simulate(simDt, false, false, false);
                if (_previewJewel != null) _previewJewel.Simulate(simDt, false, false, false);
            }

            SceneView.RepaintAll();
        }

        private static void OnEditorUpdate()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                return;
            }

            if (!IsEnabled)
            {
                if (_hasPushedPreview)
                {
                    ClearPreviewUniforms();
                    DestroyPreviewCamera();
                    DestroyPreviewRain();
                }
                return;
            }

            double now = EditorApplication.timeSinceStartup;

            VRCRainWeatherController ctrl = _previewBoundCtrl != null ? _previewBoundCtrl : Object.FindObjectOfType<VRCRainWeatherController>();
            if (ctrl != null && ctrl.isActiveAndEnabled)
            {
                UpdateLiveRainPreview(ctrl, now);
                PushEditorUmbrellaGlobals(ctrl);
                PushEditorAvatarGlobals(ctrl);
            }
            else if (_previewRainRoot != null)
            {
                DestroyPreviewRain();
            }

            if (now < _nextCheckTime)
            {
                return;
            }
            _nextCheckTime = now + 0.10;

            // Live WYSIWYG refresh when user drags/scales/rotates or toggles a NoRainBlocker (or its parent group) in SceneView!
            GameObject activeGO = Selection.activeGameObject;
            if (activeGO != null)
            {
                Renderer blockerR = FindNoRainBlockerRenderer(activeGO);
                if (blockerR != null)
                {
                    int id = activeGO.GetInstanceID();
                    Matrix4x4 mat = activeGO.transform.localToWorldMatrix;
                    bool act = activeGO.activeInHierarchy && blockerR.enabled;
                    if (id != _lastSelBlockerId || mat != _lastSelBlockerMatrix || act != _lastSelBlockerActive)
                    {
                        _lastSelBlockerId = id;
                        _lastSelBlockerMatrix = mat;
                        _lastSelBlockerActive = act;
                        _forceDirty = true;
                    }
                }
            }

            RefreshPreviewIfAvailable();
        }

        private static Renderer FindNoRainBlockerRenderer(GameObject go)
        {
            Renderer direct = go.GetComponent<Renderer>();
            if (direct != null && direct.sharedMaterial != null && direct.sharedMaterial.shader != null
                && direct.sharedMaterial.shader.name == "VRCRain/Utility/NoRainBlocker")
            {
                return direct;
            }
            Renderer[] children = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Renderer r = children[i];
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null
                    && r.sharedMaterial.shader.name == "VRCRain/Utility/NoRainBlocker")
                {
                    return r;
                }
            }
            return null;
        }

        private static void RefreshPreviewIfAvailable()
        {
            VRCRainWeatherController ctrl = Object.FindObjectOfType<VRCRainWeatherController>();
            if (ctrl == null || !ctrl.isActiveAndEnabled)
            {
                if (_hasPushedPreview)
                {
                    ClearPreviewUniforms();
                }
                return;
            }

            Vector3 center = ctrl.transform.position;
            SceneView sv = SceneView.lastActiveSceneView;
            if (sv != null && sv.camera != null)
            {
                if (sv.orthographic)
                {
                    center = sv.pivot;
                }
                else
                {
                    // Anchor on the actual Perspective camera position (NOT sv.pivot, which swings 30-100m away
                    // during WASD flying / head rotation and caused roofs to pop in and out of the depth box!).
                    Vector3 camPos = sv.camera.transform.position;
                    Vector3 camFwd = sv.camera.transform.forward;
                    int solidMask = ~((1 << 1) | (1 << 2) | (1 << 5) | (1 << 13) | (1 << 14));
                    if (Physics.Raycast(camPos, camFwd, out RaycastHit hit, 80f, solidMask))
                    {
                        Vector3 anchor = camPos + camFwd * Mathf.Min(hit.distance * 0.35f, 6f);
                        float refY = Mathf.Min(camPos.y, hit.point.y);
                        center = new Vector3(anchor.x, refY, anchor.z);
                    }
                    else
                    {
                        center = camPos;
                    }
                }
            }
            else if (ctrl.editorFallbackTarget != null)
            {
                center = ctrl.editorFallbackTarget.position;
            }

            int res = Mathf.Max(64, ctrl.occlusionResolution);
            float diam = Mathf.Max(2f, ctrl.occlusionOrthoSize * 2f);
            float texel = diam / res;
            float sx = Mathf.Round(center.x / texel) * texel;
            float sz = Mathf.Round(center.z / texel) * texel;
            float sy = Mathf.Round(center.y * 0.5f) * 2.0f + ctrl.occlusionCameraHeight;
            Vector3 snappedOrigin = new Vector3(sx, sy, sz);

            float rain = Mathf.Clamp01(ctrl.targetRainIntensity);
            float densMul = Mathf.Clamp(ctrl.rainDensityMultiplier, 0f, 25f);
            Vector3 w = ctrl.targetWindVelocity;
            bool rtInvalid = ctrl.occlusionDepthTexture != null && !ctrl.occlusionDepthTexture.IsCreated();

            bool changed = _forceDirty
                || !_hasPushedPreview
                || rtInvalid
                || Vector3.SqrMagnitude(snappedOrigin - _lastSnappedOrigin) > 0.25f
                || Mathf.Abs(rain - _lastRain) > 0.005f
                || Mathf.Abs(densMul - _lastDensMul) > 0.005f
                || Vector3.SqrMagnitude(w - _lastWind) > 0.01f
                || ctrl.useOverheadOcclusion != _lastUseOcc
                || Mathf.Abs(ctrl.occlusionOrthoSize - _lastOrthoSize) > 0.01f;

            if (!changed)
            {
                return;
            }

            _forceDirty = false;
            _particlesNeedSync = true;
            _lastSnappedOrigin = snappedOrigin;
            _lastRain = rain;
            _lastDensMul = densMul;
            _lastWind = w;
            _lastUseOcc = ctrl.useOverheadOcclusion;
            _lastOrthoSize = ctrl.occlusionOrthoSize;

            // Always preview surface wetness/puddles matching targetRainIntensity in Edit Mode
            // (startFullyWet only controls whether Play Mode starts already wet or ramps up from dry on join!)
            float wet = rain > 0.02f ? Mathf.Clamp01(rain * 1.15f) : 0f;
            float puddle = rain > 0.02f ? Mathf.Clamp01(rain * 0.95f) : 0f;

            EnsureSafeVRCLVFallbackTexture();
            Shader.SetGlobalVector("_UdonVRCRain_Params", new Vector4(rain, wet, puddle, 1.0f));
            Shader.SetGlobalVector("_UdonVRCRain_Wind", new Vector4(w.x, w.y, w.z, w.magnitude));
            Color tint = ctrl.targetSkyAmbientTint;
            Shader.SetGlobalVector("_UdonVRCRain_SkyTint", new Vector4(tint.r, tint.g, tint.b, ctrl.targetBacklightBoost));
            Color ltCol = ctrl.stormLightningColor;
            Shader.SetGlobalVector("_UdonVRCRain_LightningColor", new Vector4(ltCol.r, ltCol.g, ltCol.b, densMul));
            Shader.SetGlobalFloat("_UdonVRCRain_QualityTier", (float)Mathf.Clamp(ctrl.qualityTier, 0, 2));
            Shader.SetGlobalVector("_UdonVRCRain_Lightning", ctrl.enableStormLightning ? new Vector4(0.32f, 0.38f, 0.86f, -1.0f) : Vector4.zero);
            PushEditorFootstepGlobals();
            PushEditorUmbrellaGlobals(ctrl);
            PushEditorAvatarGlobals(ctrl);

            Camera srcCam = ctrl.occlusionDepthCamera;
            if (srcCam == null)
            {
                Transform camT = ctrl.transform.Find("OverheadOcclusionCamera");
                if (camT != null) srcCam = camT.GetComponent<Camera>();
                if (srcCam == null) srcCam = ctrl.GetComponentInChildren<Camera>(true);
            }
            RenderTexture occRT = ctrl.occlusionDepthTexture;
            if (occRT == null && srcCam != null) occRT = srcCam.targetTexture;
            if (occRT == null) occRT = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/VRCRainSystem/Textures/RT_VRCRain_HeightDepth.renderTexture");

            bool rtReady = occRT != null && occRT.width > 0 && occRT.height > 0 && (occRT.IsCreated() || occRT.Create());
            if (ctrl.useOverheadOcclusion && srcCam != null && rtReady)
            {
                // Push _UdonVRCRain_OccOrigin BEFORE pCam.Render() so VRCRain_NoRainBlocker's
                // OverheadOcclusionOnly ShadowCaster pass matches _WorldSpaceCameraPos == _UdonVRCRain_OccOrigin!
                Shader.SetGlobalVector("_UdonVRCRain_OccOrigin", new Vector4(sx, sy, sz, 1.0f / diam));
                Shader.SetGlobalVector("_UdonVRCRain_OccRange", new Vector4(
                    srcCam.nearClipPlane,
                    srcCam.farClipPlane,
                    ctrl.occlusionSurfaceBias,
                    ctrl.occlusionVerticalSoftness));

                Camera pCam = EnsurePreviewCamera();
                pCam.orthographicSize = ctrl.occlusionOrthoSize;
                pCam.nearClipPlane = srcCam.nearClipPlane;
                pCam.farClipPlane = srcCam.farClipPlane;
                // Always exclude Layer 4 (Water) in addition to srcCam mask so lake/pool GrabPass shaders never block rain
                pCam.cullingMask = srcCam.cullingMask & ~(1 << 4);
                pCam.targetTexture = occRT;
                pCam.aspect = 1.0f;
                pCam.transform.position = snappedOrigin;
                pCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                if (_occDepthOnlyShader == null)
                {
                    _occDepthOnlyShader = Shader.Find("Hidden/VRCRain/OccDepthOnly");
                }
                if (_occDepthOnlyShader != null)
                {
                    // Pure depth-only replacement pass: skips ALL Transparent & GrabPass shaders (Steamwater / Mochie / lilToon refraction),
                    // preventing RenderTexture.Create failed & DX12 0x887A0001 Device Removed crashes while running ~5x faster!
                    pCam.RenderWithShader(_occDepthOnlyShader, "RenderType");
                }
                else
                {
                    pCam.Render();
                }
                pCam.targetTexture = null;

                Shader.SetGlobalTexture("_UdonVRCRain_OccDepthTex", occRT);
            }
            else
            {
                Shader.SetGlobalVector("_UdonVRCRain_OccOrigin", Vector4.zero);
            }

            _hasPushedPreview = true;
            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView sv)
        {
            if (Application.isBatchMode || !SceneHudEnabled)
            {
                return;
            }

            VRCRainWeatherController ctrl = _previewBoundCtrl != null ? _previewBoundCtrl : Object.FindObjectOfType<VRCRainWeatherController>();
            if (ctrl == null)
            {
                return;
            }

            Handles.BeginGUI();

            bool expanded = SceneHudExpanded;
            float viewH = sv.camera != null
                ? (sv.camera.pixelRect.height / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint))
                : (sv.position.height - 24f);
            float barW = expanded ? 296f : 74f;
            float barH = 24f;
            Rect bar = new Rect(10f, Mathf.Max(8f, viewH - barH - 10f), barW, barH);

            Color bg = EditorGUIUtility.isProSkin
                ? new Color(0.16f, 0.17f, 0.19f, 0.90f)
                : new Color(0.84f, 0.85f, 0.87f, 0.92f);
            Color border = EditorGUIUtility.isProSkin
                ? new Color(0.30f, 0.32f, 0.35f, 0.95f)
                : new Color(0.58f, 0.60f, 0.63f, 0.95f);

            EditorGUI.DrawRect(bar, bg);
            EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width, 1f), border);
            EditorGUI.DrawRect(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), border);
            EditorGUI.DrawRect(new Rect(bar.x, bar.y, 1f, bar.height), border);
            EditorGUI.DrawRect(new Rect(bar.xMax - 1f, bar.y, 1f, bar.height), border);

            GUILayout.BeginArea(new Rect(bar.x + 4f, bar.y + 3f, bar.width - 8f, bar.height - 6f));
            GUILayout.BeginHorizontal();

            if (GUILayout.Button(
                new GUIContent(expanded ? "VRCRain ▾" : "VRCRain ▸", "展开或折叠快捷预览条"),
                EditorStyles.miniLabel,
                GUILayout.Width(64f), GUILayout.Height(18f)))
            {
                SceneHudExpanded = !expanded;
            }

            if (expanded)
            {
                int curPreset = VRCRainEditorUI.InferWeatherPresetIndex(ctrl.targetRainIntensity);
                if (GUILayout.Toggle(curPreset == 0, "晴", EditorStyles.miniButtonLeft, GUILayout.Width(28f), GUILayout.Height(18f)) && curPreset != 0)
                    VRCRainEditorPresets.ApplyClearPresetMenu();
                if (GUILayout.Toggle(curPreset == 1, "细", EditorStyles.miniButtonMid, GUILayout.Width(28f), GUILayout.Height(18f)) && curPreset != 1)
                    VRCRainEditorPresets.ApplyLightRainPresetMenu();
                if (GUILayout.Toggle(curPreset == 2, "大", EditorStyles.miniButtonMid, GUILayout.Width(28f), GUILayout.Height(18f)) && curPreset != 2)
                    VRCRainEditorPresets.ApplyHeavyRainPresetMenu();
                if (GUILayout.Toggle(curPreset == 3, "暴", EditorStyles.miniButtonRight, GUILayout.Width(28f), GUILayout.Height(18f)) && curPreset != 3)
                    VRCRainEditorPresets.ApplyStormPresetMenu();

                GUILayout.Space(4f);
                bool liveRain = LiveRainEnabled;
                bool nextLive = GUILayout.Toggle(liveRain, new GUIContent("雨滴", "开关 Scene 视口实时下落雨滴"), EditorStyles.miniButtonLeft, GUILayout.Width(44f), GUILayout.Height(18f));
                if (nextLive != liveRain)
                    LiveRainEnabled = nextLive;

                if (GUILayout.Button(new GUIContent("面板", "打开 VRCRain 控制面板"), EditorStyles.miniButtonRight, GUILayout.Width(44f), GUILayout.Height(18f)))
                    VRCRainControlPanelWindow.OpenWindow();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private static void ClearPreviewUniforms()
        {
            Shader.SetGlobalVector("_UdonVRCRain_Params", Vector4.zero);
            Shader.SetGlobalVector("_UdonVRCRain_OccOrigin", Vector4.zero);
            Shader.SetGlobalVector("_UdonVRCRain_AvatarParams", Vector4.zero);
            for (int k = 0; k < 6; k++) Shader.SetGlobalVector("_UdonVRCRain_Avatar" + k, Vector4.zero);
            Shader.SetGlobalVector("_UdonVRCRain_HandL", Vector4.zero);
            Shader.SetGlobalVector("_UdonVRCRain_HandR", Vector4.zero);
            Shader.SetGlobalFloat("_UdonVRCRain_ShowBlockersInEditor", 0.0f);
            _hasPushedPreview = false;
            _forceDirty = true;
            SceneView.RepaintAll();
        }
    }
}
#endif
