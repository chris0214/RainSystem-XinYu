using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace VRCRain
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class VRCRainWeatherController : UdonSharpBehaviour
    {
        [Header("1. Weather Target State (Can be driven by CloudSky / CloudSkyLite)")]
        [Range(0f, 1f)] public float targetRainIntensity = 1.0f;
        [Min(0f)] public float rainDensityMultiplier = 2.35f;
        public Vector3 targetWindVelocity = new Vector3(5.6f, 0f, 2.5f);
        public Color targetSkyAmbientTint = new Color(0.60f, 0.70f, 0.85f, 1f);
        [Min(0f)] public float targetBacklightBoost = 1.48f;

        [Header("2. Physical Wetting & Drying Rates")]
        public float rainTransitionSpeed = 0.65f;
        public float surfaceWetSpeed = 0.25f;
        public float puddleFillSpeed = 0.14f;
        public float surfaceDrySpeed = 0.08f;
        public float puddleEvaporateSpeed = 0.05f;
        public bool startFullyWet = true;

        [Header("3. Camera-Centric Follow Rig")]
        public Transform rainEmitterRoot;
        public Transform groundSplashAnchor;
        public float emitterHeightOffset = 6.2f;
        public float windUpstreamLeadFactor = 0.65f;
        public Transform editorFallbackTarget;

        [Header("4. Particle Systems")]
        public ParticleSystem rainStreakParticles;
        public float maxStreakEmission = 19000f;
        public ParticleSystem rainFineFieldParticles;
        public float maxFineFieldEmission = 9200f;
        public ParticleSystem rainJewelDropParticles;
        public float maxJewelDropEmission = 5800f;
        public ParticleSystem rainCurtainParticles;
        public float maxCurtainEmission = 0f;
        public ParticleSystem groundSplashParticles;
        public float maxGroundSplashEmission = 0f;
        public ParticleSystem groundSplashMidParticles;
        public float maxGroundSplashMidEmission = 0f;
        public ParticleSystem groundSplashBeadsParticles;
        public float maxGroundBeadsEmission = 0f;

        [Header("5. Overhead Height-Depth Roof Occlusion")]
        public bool useOverheadOcclusion = true;
        public Camera occlusionDepthCamera;
        public RenderTexture occlusionDepthTexture;
        public float occlusionCameraHeight = 32f;
        public float occlusionOrthoSize = 22f;
        public int occlusionResolution = 512;
        public float occlusionRefreshInterval = 0.15f;
        public float occlusionSurfaceBias = 0.24f;
        public float occlusionVerticalSoftness = 0.30f;

        [Header("6. CloudSky / CloudSkyLite Atmosphere Bridge (Zero Hard Dependency)")]
        [Tooltip("0 = Standalone, 1 = VRCRain drives CloudSky/CloudSkyLite, 2 = Follow CloudSky/CloudSkyLite")]
        [Range(0, 2)] public int cloudSkySyncMode = 1;
        [Tooltip("Optional skybox override; leaves null to auto-use RenderSettings.skybox")]
        public Material linkedSkyMaterial;
        [Tooltip("Optional directional sun/moon light for subtle synchronized storm lightning flashes")]
        public Light directionalSkyLight;

        [Header("7. CloudSky-Synchronized Multi-Stroke Storm Lightning")]
        public bool enableStormLightning = true;
        [Min(0f)] public float stormLightningIntensity = 1.45f;
        [Min(0.01f)] public float stormLightningFrequency = 0.16f;
        public Color stormLightningColor = new Color(0.74f, 0.86f, 1.0f, 1f);

        [Header("8. Avatar Footstep Puddle Ripples")]
        public bool enableFootstepRipples = true;
        public float footstepStrideDistance = 0.56f;
        public float footstepMinInterval = 0.22f;

        [Header("9. Multiplayer Network Sync & Local Quality Tier")]
        [Tooltip("Sync weather presets, density, wind & manual lightning across all players in VRChat room")]
        public bool syncWeatherOverNetwork = true;
        [Tooltip("Local per-player performance tier (NEVER synced): 0=Ultra, 1=Balanced, 2=VR Lite")]
        [Range(0, 2)] public int qualityTier = 0;
        public Renderer volumetricFogRenderer;
        public Renderer parallaxShellsRenderer;

        [Header("10. Dynamic Handheld Umbrella Shelter (Up to 4 Umbrellas)")]
        [Tooltip("Assign umbrella canopy rim center Transforms (e.g. ClearUmbrella/ShelterCenter) for instant waterproof rain shelter!")]
        public Transform[] umbrellaCanopies;
        [Min(0.05f)] public float umbrellaShelterRadius = 0.66f;

        [Header("11. Multiplayer Avatar & Hand Interaction (Rain & Eave Curtain)")]
        [Tooltip("Enable real-time avatar head/shoulders & local hands blocking/parting roof eave curtains and air rain (never blow-dries wet streets!)")]
        public bool enableAvatarInteraction = true;
        [Min(0.05f)] public float avatarBodyRadius = 0.28f;
        [Min(0.02f)] public float avatarHandRadius = 0.13f;
        [Min(0f)] public float curtainPartingStrength = 0.20f;
        [Min(0f)] public float curtainContactSplashRim = 1.15f;
        [Tooltip("Optional extra head/NPC/test-character Transforms (also used for Editor & Demo preview without VRChat ClientSim)")]
        public Transform[] extraAvatarProxies;
        [Tooltip("Optional preview Left Hand Transform (Editor / Demo curtain hand-catching preview)")]
        public Transform previewHandLeft;
        [Tooltip("Optional preview Right Hand Transform (Editor / Demo curtain hand-catching preview)")]
        public Transform previewHandRight;

        // Editor Play-Mode sky material snapshot (restores original CloudSky material cleanly on Play exit!)
        private Material _modifiedSkySnapshotMat;
        private bool _hasSkySnapshot;
        private Vector4 _origSkyWind;
        private float _origSkyCoverage;
        private Vector4 _origSkyPrecip;
        private Vector4 _origSkyLightning;
        private Color _origSkyLightningCol;
        private Color _origSkyCloudTint;

        // Multiplayer Manual-Synced Weather State (0 continuous bandwidth; syncs only on change!)
        [UdonSynced] private float _syncedRainIntensity = 1.0f;
        [UdonSynced] private float _syncedDensityMultiplier = 2.25f;
        [UdonSynced] private Vector3 _syncedWindVelocity = new Vector3(5.6f, 0f, 2.5f);
        [UdonSynced] private Color _syncedSkyAmbientTint = new Color(0.60f, 0.70f, 0.85f, 1f);
        [UdonSynced] private float _syncedBacklightBoost = 1.48f;
        [UdonSynced] private int _syncedManualFlashCounter;
        private int _appliedManualFlashCounter;
        private float _baseOcclusionRefreshInterval = 0.15f;

        // Runtime smoothed weather states
        private float _currentRain;
        private float _currentWetness;
        private float _currentPuddle;
        private Vector3 _currentWind;
        private Color _currentSkyTint;
        private float _currentBacklight;

        // Lightning runtime state
        private Vector3 _currentFlashDir = new Vector3(0.25f, 0.40f, 0.88f);
        private float _currentFlashPower;
        private float _manualFlashStart = -999f;
        private float _manualFlashSeed = 17.3f;
        private float _baseSunIntensity = 0.78f;
        private bool _hasBaseSunIntensity;

        // Footstep ripple ring buffer (6 concurrent impulses, 100% UdonSharp safe!)
        private Vector4 _foot0 = new Vector4(0f, 0f, 0f, -999f);
        private Vector4 _foot1 = new Vector4(0f, 0f, 0f, -999f);
        private Vector4 _foot2 = new Vector4(0f, 0f, 0f, -999f);
        private Vector4 _foot3 = new Vector4(0f, 0f, 0f, -999f);
        private Vector4 _foot4 = new Vector4(0f, 0f, 0f, -999f);
        private Vector4 _foot5 = new Vector4(0f, 0f, 0f, -999f);
        private int _footWriteIndex;
        private Vector3 _lastLeftFootPos;
        private Vector3 _lastRightFootPos;
        private float _lastLeftStepTime = -10f;
        private float _lastRightStepTime = -10f;
        private bool _feetInitialized;

        // Overhead camera throttling & frame-exact snapshot origin synchronization
        private float _occTimer;
        private float _lastSnappedX = -99999f;
        private float _lastSnappedY = -99999f;
        private float _lastSnappedZ = -99999f;
        private Vector3 _pendingCaptureOrigin;
        private Vector3 _committedCaptureOrigin;
        private bool _hasCommittedOrigin;
        private bool _cameraRenderedThisFrame;

        // Cached VRCShader global property IDs (MUST start with _Udon)
        private bool _idsInitialized;
        private int _idParams;
        private int _idWind;
        private int _idSkyTint;
        private int _idLightning;
        private int _idLightningColor;
        private int _idQualityTier;
        private int _idOccOrigin;
        private int _idOccRange;
        private int _idOccDepthTex;
        private int _idFoot0;
        private int _idFoot1;
        private int _idFoot2;
        private int _idFoot3;
        private int _idFoot4;
        private int _idFoot5;
        private int _idUmbrella0;
        private int _idUmbrella1;
        private int _idUmbrella2;
        private int _idUmbrella3;
        private int _idAvatar0;
        private int _idAvatar1;
        private int _idAvatar2;
        private int _idAvatar3;
        private int _idAvatar4;
        private int _idAvatar5;
        private int _idHandL;
        private int _idHandR;
        private int _idAvatarParams;

        // Zero-GC multiplayer avatar tracking buffers (up to 6 nearest players + local hands, 100% UdonSharp safe!)
        private VRCPlayerApi[] _playersBuf;
        private float[] _nearDistSq;
        private Vector3[] _nearHeadPos;
        private Vector4 _av0;
        private Vector4 _av1;
        private Vector4 _av2;
        private Vector4 _av3;
        private Vector4 _av4;
        private Vector4 _av5;
        private Vector4 _handL;
        private Vector4 _handR;

        private VRCPlayerApi _localPlayer;

        private void Start()
        {
            InitShaderPropertyIDs();
            _localPlayer = Networking.LocalPlayer;

            if (directionalSkyLight != null)
            {
                _baseSunIntensity = directionalSkyLight.intensity;
                _hasBaseSunIntensity = true;
            }

            _baseOcclusionRefreshInterval = Mathf.Max(0.05f, occlusionRefreshInterval);
            // Resolve followers before seeding particles, surface wetness and accumulated snow.
            if (cloudSkySyncMode == 2) SyncCloudSkyAtmosphere();

            // Bug #2 Fix: Only Owner (or standalone Editor) initializes [UdonSynced] fields so late joiners never overwrite synced room weather!
            if (Networking.LocalPlayer == null || Networking.IsOwner(gameObject))
            {
                _syncedRainIntensity = targetRainIntensity;
                _syncedDensityMultiplier = rainDensityMultiplier;
                _syncedWindVelocity = targetWindVelocity;
                _syncedSkyAmbientTint = targetSkyAmbientTint;
                _syncedBacklightBoost = targetBacklightBoost;
            }
            _appliedManualFlashCounter = _syncedManualFlashCounter;

            _currentRain = targetRainIntensity;
            _currentWind = targetWindVelocity;
            _currentSkyTint = targetSkyAmbientTint;
            _currentBacklight = targetBacklightBoost;

            if (startFullyWet && targetRainIntensity > 0.05f)
            {
                _currentWetness = Mathf.Clamp01(targetRainIntensity * 1.15f);
                _currentPuddle = Mathf.Clamp01(targetRainIntensity * 0.95f);
            }
            else
            {
                _currentWetness = 0f;
                _currentPuddle = 0f;
            }

            ConfigureOcclusionCameraInitial();
            ApplyQualityTierInternal();
            UpdateTrackingAndOcclusion(true);
            UpdateAvatarInteraction();
            if (cloudSkySyncMode == 1) SyncCloudSkyAtmosphere();
            UpdateStormLightning();
            ApplyParticleRates();
            PushGlobalShaderUniforms();
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (syncWeatherOverNetwork && Networking.LocalPlayer != null && Networking.IsOwner(gameObject))
            {
                _syncedRainIntensity = targetRainIntensity;
                _syncedDensityMultiplier = rainDensityMultiplier;
                _syncedWindVelocity = targetWindVelocity;
                _syncedSkyAmbientTint = targetSkyAmbientTint;
                _syncedBacklightBoost = targetBacklightBoost;
                RequestSerialization();
            }
        }

        public override void OnDeserialization()
        {
            if (!syncWeatherOverNetwork) return;

            targetRainIntensity = Mathf.Clamp01(_syncedRainIntensity);
            rainDensityMultiplier = Mathf.Clamp(_syncedDensityMultiplier, 0f, 25f);
            targetWindVelocity = _syncedWindVelocity;
            targetSkyAmbientTint = _syncedSkyAmbientTint;
            targetBacklightBoost = Mathf.Max(0f, _syncedBacklightBoost);
            if (cloudSkySyncMode == 2) SyncCloudSkyAtmosphere();

            if (_syncedManualFlashCounter != _appliedManualFlashCounter)
            {
                _appliedManualFlashCounter = _syncedManualFlashCounter;
                _manualFlashStart = Time.time;
                _manualFlashSeed = 17.3f + _syncedManualFlashCounter * 7.31f;
            }
        }

        private void PublishNetworkState()
        {
            if (!syncWeatherOverNetwork || Networking.LocalPlayer == null) return;

            if (!Networking.IsOwner(gameObject))
            {
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
            }

            _syncedRainIntensity = targetRainIntensity;
            _syncedDensityMultiplier = rainDensityMultiplier;
            _syncedWindVelocity = targetWindVelocity;
            _syncedSkyAmbientTint = targetSkyAmbientTint;
            _syncedBacklightBoost = targetBacklightBoost;
            RequestSerialization();
        }

        private float GetQualityParticleScale()
        {
            if (qualityTier == 1) return 0.56f;
            if (qualityTier >= 2) return 0.28f;
            return 1.0f;
        }

        private void ApplyQualityTierInternal()
        {
            _fogParked = false;
            qualityTier = Mathf.Clamp(qualityTier, 0, 2);
            if (volumetricFogRenderer != null)
            {
                volumetricFogRenderer.enabled = (qualityTier <= 1);
            }
            if (parallaxShellsRenderer != null)
            {
                parallaxShellsRenderer.enabled = true;
            }

            if (qualityTier == 0) occlusionRefreshInterval = _baseOcclusionRefreshInterval;
            else if (qualityTier == 1) occlusionRefreshInterval = Mathf.Max(_baseOcclusionRefreshInterval, 0.26f);
            else occlusionRefreshInterval = Mathf.Max(_baseOcclusionRefreshInterval, 0.45f);
        }

        private void InitShaderPropertyIDs()
        {
            if (_idsInitialized) return;
            _idParams = VRCShader.PropertyToID("_UdonVRCRain_Params");
            _idWind = VRCShader.PropertyToID("_UdonVRCRain_Wind");
            _idSkyTint = VRCShader.PropertyToID("_UdonVRCRain_SkyTint");
            _idLightning = VRCShader.PropertyToID("_UdonVRCRain_Lightning");
            _idLightningColor = VRCShader.PropertyToID("_UdonVRCRain_LightningColor");
            _idQualityTier = VRCShader.PropertyToID("_UdonVRCRain_QualityTier");
            _idOccOrigin = VRCShader.PropertyToID("_UdonVRCRain_OccOrigin");
            _idOccRange = VRCShader.PropertyToID("_UdonVRCRain_OccRange");
            _idOccDepthTex = VRCShader.PropertyToID("_UdonVRCRain_OccDepthTex");
            _idFoot0 = VRCShader.PropertyToID("_UdonVRCRain_Foot0");
            _idFoot1 = VRCShader.PropertyToID("_UdonVRCRain_Foot1");
            _idFoot2 = VRCShader.PropertyToID("_UdonVRCRain_Foot2");
            _idFoot3 = VRCShader.PropertyToID("_UdonVRCRain_Foot3");
            _idFoot4 = VRCShader.PropertyToID("_UdonVRCRain_Foot4");
            _idFoot5 = VRCShader.PropertyToID("_UdonVRCRain_Foot5");
            _idUmbrella0 = VRCShader.PropertyToID("_UdonVRCRain_Umbrella0");
            _idUmbrella1 = VRCShader.PropertyToID("_UdonVRCRain_Umbrella1");
            _idUmbrella2 = VRCShader.PropertyToID("_UdonVRCRain_Umbrella2");
            _idUmbrella3 = VRCShader.PropertyToID("_UdonVRCRain_Umbrella3");
            _idAvatar0 = VRCShader.PropertyToID("_UdonVRCRain_Avatar0");
            _idAvatar1 = VRCShader.PropertyToID("_UdonVRCRain_Avatar1");
            _idAvatar2 = VRCShader.PropertyToID("_UdonVRCRain_Avatar2");
            _idAvatar3 = VRCShader.PropertyToID("_UdonVRCRain_Avatar3");
            _idAvatar4 = VRCShader.PropertyToID("_UdonVRCRain_Avatar4");
            _idAvatar5 = VRCShader.PropertyToID("_UdonVRCRain_Avatar5");
            _idHandL = VRCShader.PropertyToID("_UdonVRCRain_HandL");
            _idHandR = VRCShader.PropertyToID("_UdonVRCRain_HandR");
            _idAvatarParams = VRCShader.PropertyToID("_UdonVRCRain_AvatarParams");
            _idsInitialized = true;
        }

        private void ConfigureOcclusionCameraInitial()
        {
            // Runtime self-healing: recover child OverheadOcclusionCamera & targetTexture if Udon proxy refs were cleared during upgrade
            if (occlusionDepthCamera == null)
            {
                Transform camT = transform.Find("OverheadOcclusionCamera");
                if (camT != null)
                {
                    occlusionDepthCamera = camT.GetComponent<Camera>();
                }
            }
            if (occlusionDepthCamera == null) return;
            if (!occlusionDepthCamera.gameObject.activeSelf)
            {
                occlusionDepthCamera.gameObject.SetActive(true);
            }
            if (occlusionDepthTexture == null && occlusionDepthCamera.targetTexture != null)
            {
                occlusionDepthTexture = occlusionDepthCamera.targetTexture;
            }
            occlusionDepthCamera.orthographic = true;
            occlusionDepthCamera.orthographicSize = occlusionOrthoSize;
            occlusionDepthCamera.depth = -100f;
            if (occlusionDepthTexture != null)
            {
                occlusionDepthCamera.targetTexture = occlusionDepthTexture;
            }
            occlusionDepthCamera.aspect = 1.0f;
            // Always exclude TransparentFX(1) & Water(4) at runtime so water/glass GrabPass shaders never block rain or fail depth RT creation
            occlusionDepthCamera.cullingMask &= ~((1 << 1) | (1 << 4));
            occlusionDepthCamera.enabled = false;
            _cameraRenderedThisFrame = false;
        }

        // The SDK drains its unregister queue after dispatching Update. The last
        // queued tick must not publish weather again after OnDisable cleared it.
        private bool _weatherDisabled;

        private void OnEnable()
        {
            _weatherDisabled = false;
        }

        private void Update()
        {
            if (_weatherDisabled) return;
            float dt = Time.deltaTime;

            if (_cameraRenderedThisFrame && occlusionDepthCamera != null)
            {
                occlusionDepthCamera.enabled = false;
                _cameraRenderedThisFrame = false;
                _committedCaptureOrigin = _pendingCaptureOrigin;
                _hasCommittedOrigin = true;
            }

            // 1. Optional bidirectional CloudSky / CloudSkyLite sync (Mode 2 reads targets before smoothing)
            if (cloudSkySyncMode == 2)
            {
                SyncCloudSkyAtmosphere();
            }

            // 2. Smoothly advance weather & surface wetness state machine
            _currentRain = Mathf.MoveTowards(_currentRain, Mathf.Clamp01(targetRainIntensity), rainTransitionSpeed * dt);
            _currentWind = Vector3.Lerp(_currentWind, targetWindVelocity, Mathf.Clamp01(dt * 2.5f));
            _currentSkyTint = Color.Lerp(_currentSkyTint, targetSkyAmbientTint, Mathf.Clamp01(dt * 2.5f));
            _currentBacklight = Mathf.Lerp(_currentBacklight, targetBacklightBoost, Mathf.Clamp01(dt * 2.5f));

            if (_currentRain > 0.02f)
            {
                float wetTarget = Mathf.Clamp01(0.25f + _currentRain * 0.85f);
                float puddleTarget = Mathf.Clamp01(_currentRain * 1.05f);
                _currentWetness = Mathf.MoveTowards(_currentWetness, wetTarget, surfaceWetSpeed * (0.4f + _currentRain) * dt);
                _currentPuddle = Mathf.MoveTowards(_currentPuddle, puddleTarget, puddleFillSpeed * _currentRain * dt);
            }
            else
            {
                _currentWetness = Mathf.MoveTowards(_currentWetness, 0f, surfaceDrySpeed * dt);
                _currentPuddle = Mathf.MoveTowards(_currentPuddle, 0f, puddleEvaporateSpeed * dt);
            }

            // Mode 1 drives CloudSky / CloudSkyLite smoothly with current rain/wind/lightning
            if (cloudSkySyncMode == 1)
            {
                SyncCloudSkyAtmosphere();
            }

            // 3. Track local player head, footsteps, multiplayer avatars & overhead depth rig
            UpdateTrackingAndOcclusion(false);
            UpdateFootstepRipples();
            UpdateAvatarInteraction();
            UpdateStormLightning();

            // 4. Drive Particle Systems & Global VRCShader Uniforms
            ApplyParticleRates();
            PushGlobalShaderUniforms();
        }

        private Material GetActiveSkyMaterial()
        {
            if (linkedSkyMaterial != null) return linkedSkyMaterial;
            return RenderSettings.skybox;
        }

        private float SmoothStep01(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(1e-5f, e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private float PhaseWindow(float p, float r0, float r1, float f0, float f1)
        {
            return SmoothStep01(r0, r1, p) * (1f - SmoothStep01(f0, f1, p));
        }

        private float ReadSkyIntensity(Material sky, bool full)
        {
            if (full)
            {
                float rainOut = sky.GetVector("_WeatherPrecip").x;
                if (sky.HasProperty("_WeatherCycleParams"))
                {
                    Vector4 cyc = sky.GetVector("_WeatherCycleParams");
                    if (cyc.x > 0.5f && cyc.w <= 0.5f)
                    {
                        float period = Mathf.Max(30f, cyc.y);
                        float p = (cyc.z >= 0f) ? (cyc.z - Mathf.Floor(cyc.z)) : ((Time.time / period) - Mathf.Floor(Time.time / period));
                        float rainEnv = PhaseWindow(p, 0.38f, 0.48f, 0.70f, 0.85f);
                        float clearBow = PhaseWindow(p, 0.70f, 0.76f, 0.85f, 0.94f);
                        rainOut = Mathf.Clamp01(rainEnv * 0.92f + clearBow * 0.20f);
                    }
                }
                return Mathf.Clamp01(rainOut);
            }
            if (sky.HasProperty("_CloudSkyExplicitPrecip") && sky.GetFloat("_CloudSkyExplicitPrecip") > 0.5f)
                return Mathf.Clamp01(sky.GetFloat("_CloudSkyRain"));
            // Legacy Lite infers precipitation from coverage.
            return Mathf.Clamp01((sky.GetFloat("_CloudCoverage") - 6.0f) / 3.8f);
        }

        private Vector3 ReadGroundWind(Material sky)
        {
            Vector4 w = sky.GetVector("_Wind");
            Vector2 dir = new Vector2(w.x, w.y);
            if (dir.sqrMagnitude <= 0.0001f || w.z <= 0f) return Vector3.zero;
            dir.Normalize();
            float speed = Mathf.Clamp(w.z * 0.28f, 0f, 8.0f);
            return new Vector3(dir.x * speed, 0f, dir.y * speed);
        }

#if UNITY_EDITOR && !COMPILER_UDONSHARP
        // Inspect the same material as the runtime without writing to the scene or the proxy.
        public void ReadPreviewWeather(out float intensity, out Vector3 wind)
        {
            ReadPreviewWeather(out intensity, out wind, out _);
        }

        public void ReadPreviewWeather(out float intensity, out Vector3 wind, out Color tint)
        {
            tint = targetSkyAmbientTint;
            intensity = Mathf.Clamp01(targetRainIntensity);
            wind = targetWindVelocity;
            if (cloudSkySyncMode != 2) return;
            Material sky = GetActiveSkyMaterial();
            if (sky == null) return;
            bool full = sky.HasProperty("_WeatherPrecip") && sky.HasProperty("_StormLightning");
            if (!full && !(sky.HasProperty("_Cloud25DFormTex") && sky.HasProperty("_CloudCoverage"))) return;
            intensity = ReadSkyIntensity(sky, full);
            if (sky.HasProperty("_Wind")) wind = ReadGroundWind(sky);
            if (sky.HasProperty("_SunColor")) tint = ReadCloudLight(sky, full, sky.GetColor("_SunColor"));
        }
#endif

        // Same inputs and weights in both standalone packages. Keep the fog's
        // material tint and the wet surface highlights under one ambient light.
        private Color ReadCloudLight(Material sky, bool full, Color sun)
        {
            Color cloud = sky.HasProperty("_CloudTint") ? sky.GetColor("_CloudTint") : Color.white;
            float rain;
            if (full) rain = sky.GetVector("_WeatherPrecip").x;
            else if (sky.HasProperty("_CloudSkyExplicitPrecip") && sky.GetFloat("_CloudSkyExplicitPrecip") > 0.5f)
                rain = sky.GetFloat("_CloudSkyRain");
            else rain = (sky.GetFloat("_CloudCoverage") - 6f) / 3.8f;
            // Overcast rain reduces the directional contribution. Do not feed
            // unbounded HDR sun energy into both layers of scattering.
            float storm = Mathf.Clamp01(rain);
            Color ambient = Color.Lerp(cloud, sun, Mathf.Lerp(0.32f, 0.08f, storm));
            float light = 1f - 0.16f * storm;
            return new Color(Mathf.Clamp(ambient.r, 0f, 1.5f) * 0.85f * light,
                Mathf.Clamp(ambient.g, 0f, 1.5f) * 0.92f * light,
                Mathf.Clamp(ambient.b, 0f, 1.5f) * light, 1f);
        }

        private void SyncCloudSkyAtmosphere()
        {
            if (cloudSkySyncMode == 0) return;
            Material sky = GetActiveSkyMaterial();
            if (sky == null) return;

            bool isFullCloudSky = sky.HasProperty("_StormLightning") && sky.HasProperty("_WeatherPrecip");
            bool isCloudSkyLite = !isFullCloudSky && sky.HasProperty("_Cloud25DFormTex") && sky.HasProperty("_CloudCoverage");
            if (!isFullCloudSky && !isCloudSkyLite) return;

            if (cloudSkySyncMode == 2)
            {
                // Follow CloudSky / CloudSkyLite -> Drive VRCRain automatically!
                targetRainIntensity = ReadSkyIntensity(sky, isFullCloudSky);
                if (isFullCloudSky)
                {
                    Vector4 st = sky.GetVector("_StormLightning");
                    stormLightningIntensity = Mathf.Max(0f, st.x);
                    if (st.y > 0.01f) stormLightningFrequency = st.y;
                    if (sky.HasProperty("_StormLightningColor"))
                    {
                        stormLightningColor = sky.GetColor("_StormLightningColor");
                    }
                }
                if (sky.HasProperty("_Wind")) targetWindVelocity = ReadGroundWind(sky);
                if (sky.HasProperty("_SunColor"))
                {
                    Color sc = sky.GetColor("_SunColor");
                    targetSkyAmbientTint = ReadCloudLight(sky, isFullCloudSky, sc);
                }
            }
            else if (cloudSkySyncMode == 1)
            {
                // Bug #5 Fix: Snapshot original CloudSky material properties before first write so Editor Play-Mode exit restores them cleanly!
                if (!_hasSkySnapshot || _modifiedSkySnapshotMat != sky)
                {
                    _modifiedSkySnapshotMat = sky;
                    _hasSkySnapshot = true;
                    if (sky.HasProperty("_Wind")) _origSkyWind = sky.GetVector("_Wind");
                    if (sky.HasProperty("_CloudCoverage")) _origSkyCoverage = sky.GetFloat("_CloudCoverage");
                    if (sky.HasProperty("_WeatherPrecip")) _origSkyPrecip = sky.GetVector("_WeatherPrecip");
                    if (sky.HasProperty("_StormLightning")) _origSkyLightning = sky.GetVector("_StormLightning");
                    if (sky.HasProperty("_StormLightningColor")) _origSkyLightningCol = sky.GetColor("_StormLightningColor");
                    if (sky.HasProperty("_CloudTint")) _origSkyCloudTint = sky.GetColor("_CloudTint");
                }

                // VRCRain drives CloudSky / CloudSkyLite!
                float windMag = Mathf.Sqrt(_currentWind.x * _currentWind.x + _currentWind.z * _currentWind.z);
                float wx = windMag > 0.05f ? (_currentWind.x / windMag) : 0.8f;
                float wz = windMag > 0.05f ? (_currentWind.z / windMag) : 0.6f;

                if (sky.HasProperty("_Wind"))
                {
                    sky.SetVector("_Wind", new Vector4(wx, wz, Mathf.Clamp(windMag * 3.2f, 2.0f, 36.0f), 0f));
                }
                if (sky.HasProperty("_CloudCoverage"))
                {
                    sky.SetFloat("_CloudCoverage", Mathf.Lerp(2.4f, 9.8f, _currentRain));
                }
                if (isFullCloudSky)
                {
                    float stormGate = SmoothStep01(0.70f, 0.98f, _currentRain);
                    float ltInt = enableStormLightning ? (stormLightningIntensity * stormGate) : 0f;
                    sky.SetVector("_WeatherPrecip", new Vector4(_currentRain, sky.GetVector("_WeatherPrecip").y, _currentRain * 0.72f, Mathf.Clamp01(windMag / 7.0f)));
                    sky.SetVector("_StormLightning", new Vector4(ltInt, stormLightningFrequency, 0.85f, 3800f));
                    if (sky.HasProperty("_StormLightningColor"))
                    {
                        sky.SetColor("_StormLightningColor", stormLightningColor);
                    }
                }
                else if (isCloudSkyLite)
                {
                    if (sky.HasProperty("_CloudTint"))
                    {
                        sky.SetColor("_CloudTint", Color.Lerp(new Color(0.98f, 0.99f, 1.0f, 1f), new Color(0.58f, 0.64f, 0.74f, 1f), _currentRain));
                    }
                }
            }
        }

        // Exact CloudSkyStormLightning.cginc multi-stroke restrike math (100% synced with CloudSky bolts!)
        private float LightningHash11(float p)
        {
            p = (p * 0.1031f) - Mathf.Floor(p * 0.1031f);
            p *= p + 33.33f;
            p *= p + p;
            return p - Mathf.Floor(p);
        }

        private float EvalRestrikeEnvelope(float phase01, float seed)
        {
            const float activeWin = 0.30f;
            if (phase01 <= 0f || phase01 >= activeWin) return 0f;
            float u = phase01 / activeWin;
            float r = LightningHash11(seed * 29.7f + 3.1f);
            float s0 = SmoothStep01(0.14f, 0.20f, u) * Mathf.Exp(-Mathf.Max(u - 0.20f, 0f) * 26.0f) * 0.42f;
            float s1 = SmoothStep01(0.53f, 0.595f, u) * Mathf.Exp(-Mathf.Max(u - 0.595f, 0f) * 14.5f);
            float s2 = SmoothStep01(0.75f, 0.78f, u) * Mathf.Exp(-Mathf.Max(u - 0.78f, 0f) * 28.0f) * Mathf.Lerp(0.55f, 0.85f, r);
            float s3 = (r > 0.32f) ? (SmoothStep01(0.88f, 0.905f, u) * Mathf.Exp(-Mathf.Max(u - 0.905f, 0f) * 32.0f) * 0.48f) : 0f;
            return Mathf.Clamp01(Mathf.Max(Mathf.Max(s0, s1), Mathf.Max(s2, s3)));
        }

        private void UpdateStormLightning()
        {
            float pwr = 0f;
            Vector3 fDir = _currentFlashDir;

            // 1. Automatic CloudSky-synchronized multi-stroke storm lightning (active during heavy storm)
            float stormGate = SmoothStep01(0.72f, 0.98f, _currentRain);
            if (enableStormLightning && stormGate > 0.01f && stormLightningIntensity > 0.01f)
            {
                float t = Time.time;
                float freq = Mathf.Max(0.03f, stormLightningFrequency);
                float clock0 = t * freq + 13.18f;
                float id0 = Mathf.Floor(clock0);
                float p0 = EvalRestrikeEnvelope(clock0 - id0, id0 + 11.0f) * stormLightningIntensity * stormGate;
                if (p0 > pwr)
                {
                    pwr = p0;
                    float az0 = ((id0 * 0.61803399f) - Mathf.Floor(id0 * 0.61803399f)) * 6.2831853f;
                    fDir = new Vector3(Mathf.Sin(az0), 0.38f, Mathf.Cos(az0)).normalized;
                }

                float clock1 = t * (freq * 0.73f) + 3.64f;
                float id1 = Mathf.Floor(clock1);
                float p1 = EvalRestrikeEnvelope(clock1 - id1, id1 + 73.0f) * stormLightningIntensity * stormGate * 0.78f;
                if (p1 > pwr)
                {
                    pwr = p1;
                    float az1 = ((id1 * 0.61803399f + 0.47f) - Mathf.Floor(id1 * 0.61803399f + 0.47f)) * 6.2831853f;
                    fDir = new Vector3(Mathf.Sin(az1), 0.36f, Mathf.Cos(az1)).normalized;
                }
            }

            // 2. Manual trigger burst (callable from Control Panel / Udon events anytime!)
            float mAge = Time.time - _manualFlashStart;
            if (mAge >= 0f && mAge < 0.75f)
            {
                float mPhase = (mAge / 0.75f) * 0.30f;
                float mPwr = EvalRestrikeEnvelope(mPhase, _manualFlashSeed) * Mathf.Max(1.35f, stormLightningIntensity);
                if (mPwr > pwr)
                {
                    pwr = mPwr;
                    float azM = (_manualFlashSeed * 1.73f) % 6.2831853f;
                    fDir = new Vector3(Mathf.Sin(azM), 0.40f, Mathf.Cos(azM)).normalized;
                }
            }

            _currentFlashPower = pwr;
            _currentFlashDir = fDir;

            if (directionalSkyLight != null && _hasBaseSunIntensity)
            {
                directionalSkyLight.intensity = _baseSunIntensity + _currentFlashPower * 0.95f;
            }
        }

        private Vector4 AdvanceFootAge(Vector4 f, float dt)
        {
            if (f.w >= 0f)
            {
                f.w += dt;
                if (f.w > 2.3f) f.w = -1f;
            }
            return f;
        }

        private void UpdateFootstepRipples()
        {
            float dt = Time.deltaTime;
            _foot0 = AdvanceFootAge(_foot0, dt);
            _foot1 = AdvanceFootAge(_foot1, dt);
            _foot2 = AdvanceFootAge(_foot2, dt);
            _foot3 = AdvanceFootAge(_foot3, dt);
            _foot4 = AdvanceFootAge(_foot4, dt);
            _foot5 = AdvanceFootAge(_foot5, dt);

            if (!enableFootstepRipples || _currentPuddle < 0.05f) return;

            Vector3 leftPos;
            Vector3 rightPos;
            if (Utilities.IsValid(_localPlayer))
            {
                // Bug #6 Fix: Prevent mid-air jumps or seated foot swinging from spawning puddle footsteps!
                if (!_localPlayer.IsPlayerGrounded()) return;
                leftPos = _localPlayer.GetBonePosition(HumanBodyBones.LeftFoot);
                rightPos = _localPlayer.GetBonePosition(HumanBodyBones.RightFoot);
                if (leftPos == Vector3.zero && rightPos == Vector3.zero)
                {
                    Vector3 p = _localPlayer.GetPosition();
                    leftPos = p;
                    rightPos = p;
                }
            }
            else
            {
                Vector3 obs = GetObserverPosition();
                leftPos = new Vector3(obs.x, obs.y - 1.55f, obs.z);
                rightPos = leftPos;
            }

            if (!_feetInitialized)
            {
                _lastLeftFootPos = leftPos;
                _lastRightFootPos = rightPos;
                _feetInitialized = true;
                return;
            }

            float now = Time.time;
            float strideSq = footstepStrideDistance * footstepStrideDistance;
            if ((leftPos - _lastLeftFootPos).sqrMagnitude >= strideSq && (now - _lastLeftStepTime) >= footstepMinInterval)
            {
                _lastLeftFootPos = leftPos;
                _lastLeftStepTime = now;
                SpawnFootstepRipple(leftPos);
            }
            if ((rightPos - _lastRightFootPos).sqrMagnitude >= strideSq && (now - _lastRightStepTime) >= footstepMinInterval)
            {
                _lastRightFootPos = rightPos;
                _lastRightStepTime = now;
                SpawnFootstepRipple(rightPos);
            }
        }

        public void SpawnFootstepRipple(Vector3 worldPos)
        {
            Vector4 v = new Vector4(worldPos.x, worldPos.y, worldPos.z, 0.005f);
            int slot = _footWriteIndex % 6;
            _footWriteIndex++;
            if (slot == 0) _foot0 = v;
            else if (slot == 1) _foot1 = v;
            else if (slot == 2) _foot2 = v;
            else if (slot == 3) _foot3 = v;
            else if (slot == 4) _foot4 = v;
            else _foot5 = v;
        }

        private void UpdateAvatarInteraction()
        {
            _av0 = Vector4.zero;
            _av1 = Vector4.zero;
            _av2 = Vector4.zero;
            _av3 = Vector4.zero;
            _av4 = Vector4.zero;
            _av5 = Vector4.zero;
            _handL = Vector4.zero;
            _handR = Vector4.zero;

            if (!enableAvatarInteraction) return;

            float bodyR = Mathf.Clamp(avatarBodyRadius, 0.05f, 4.0f);
            float handR = Mathf.Clamp(avatarHandRadius, 0.02f, 2.0f);
            int filledSlots = 0;

            if (!Utilities.IsValid(_localPlayer))
            {
                _localPlayer = Networking.LocalPlayer;
            }

            if (Utilities.IsValid(_localPlayer))
            {
                // Slot 0: Local player's head/shoulder dome
                Vector3 localHead = _localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
                Vector3 localHeadBone = _localPlayer.GetBonePosition(HumanBodyBones.Head);
                if (localHeadBone != Vector3.zero)
                {
                    localHead = localHeadBone;
                }
                _av0 = new Vector4(localHead.x, localHead.y + 0.04f, localHead.z, bodyR);
                filledSlots = 1;

                // Local player's Left & Right hands (for reaching into eave curtains in VR or animated gestures!)
                Vector3 lh = _localPlayer.GetBonePosition(HumanBodyBones.LeftHand);
                if (lh == Vector3.zero) lh = _localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand).position;
                if (lh != Vector3.zero) _handL = new Vector4(lh.x, lh.y, lh.z, handR);

                Vector3 rh = _localPlayer.GetBonePosition(HumanBodyBones.RightHand);
                if (rh == Vector3.zero) rh = _localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).position;
                if (rh != Vector3.zero) _handR = new Vector4(rh.x, rh.y, rh.z, handR);

                // Slots 1..5: Up to 5 nearest remote players within 24m (zero per-frame GC!)
                if (_playersBuf == null) _playersBuf = new VRCPlayerApi[32];
                if (_nearDistSq == null) _nearDistSq = new float[5];
                if (_nearHeadPos == null) _nearHeadPos = new Vector3[5];

                for (int k = 0; k < 5; k++)
                {
                    _nearDistSq[k] = 576f; // 24m squared cutoff
                }
                int remoteCount = 0;
                int pCount = VRCPlayerApi.GetPlayerCount();
                if (pCount > _playersBuf.Length)
                {
                    _playersBuf = new VRCPlayerApi[Mathf.Min(pCount + 8, 82)];
                }
                VRCPlayerApi.GetPlayers(_playersBuf);
                int localId = _localPlayer.playerId;

                for (int i = 0; i < _playersBuf.Length; i++)
                {
                    VRCPlayerApi p = _playersBuf[i];
                    if (!Utilities.IsValid(p) || p.playerId == localId) continue;

                    Vector3 rHead = p.GetBonePosition(HumanBodyBones.Head);
                    if (rHead == Vector3.zero) rHead = p.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
                    if (rHead == Vector3.zero) rHead = p.GetPosition() + new Vector3(0f, 1.45f, 0f);

                    float dSq = (rHead - localHead).sqrMagnitude;
                    if (dSq >= 576f) continue;

                    // Insertion into sorted 5-nearest remote slots
                    int insertAt = -1;
                    for (int k = 0; k < 5; k++)
                    {
                        if (dSq < _nearDistSq[k])
                        {
                            insertAt = k;
                            break;
                        }
                    }
                    if (insertAt >= 0)
                    {
                        for (int s = 4; s > insertAt; s--)
                        {
                            _nearDistSq[s] = _nearDistSq[s - 1];
                            _nearHeadPos[s] = _nearHeadPos[s - 1];
                        }
                        _nearDistSq[insertAt] = dSq;
                        _nearHeadPos[insertAt] = rHead;
                        if (remoteCount < 5) remoteCount++;
                    }
                }

                for (int k = 0; k < remoteCount; k++)
                {
                    Vector3 rp = _nearHeadPos[k];
                    Vector4 v = new Vector4(rp.x, rp.y + 0.04f, rp.z, bodyR);
                    if (filledSlots == 1) _av1 = v;
                    else if (filledSlots == 2) _av2 = v;
                    else if (filledSlots == 3) _av3 = v;
                    else if (filledSlots == 4) _av4 = v;
                    else if (filledSlots == 5) _av5 = v;
                    filledSlots++;
                }
            }
            else
            {
                // Standalone Editor / Demo fallback for hand previews
                if (previewHandLeft != null && previewHandLeft.gameObject.activeInHierarchy)
                {
                    Vector3 lh = previewHandLeft.position;
                    _handL = new Vector4(lh.x, lh.y, lh.z, handR);
                }
                if (previewHandRight != null && previewHandRight.gameObject.activeInHierarchy)
                {
                    Vector3 rh = previewHandRight.position;
                    _handR = new Vector4(rh.x, rh.y, rh.z, handR);
                }
            }

            // Fill remaining avatar slots with optional NPC / test-character proxies
            if (extraAvatarProxies != null)
            {
                int exLen = extraAvatarProxies.Length;
                for (int i = 0; i < exLen && filledSlots < 6; i++)
                {
                    Transform t = extraAvatarProxies[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    Vector3 p = t.position;
                    Vector4 v = new Vector4(p.x, p.y + 0.04f, p.z, bodyR);
                    if (filledSlots == 0) _av0 = v;
                    else if (filledSlots == 1) _av1 = v;
                    else if (filledSlots == 2) _av2 = v;
                    else if (filledSlots == 3) _av3 = v;
                    else if (filledSlots == 4) _av4 = v;
                    else if (filledSlots == 5) _av5 = v;
                    filledSlots++;
                }
            }
        }

        private Vector3 GetObserverPosition()
        {
            if (!Utilities.IsValid(_localPlayer))
            {
                _localPlayer = Networking.LocalPlayer;
            }
            if (Utilities.IsValid(_localPlayer))
            {
                return _localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
            }
            if (editorFallbackTarget != null)
            {
                return editorFallbackTarget.position;
            }
            return transform.position;
        }

        private bool _roofIdle;
        private bool _fogParked;

        private void UpdateTrackingAndOcclusion(bool forceSnapshot)
        {
            Vector3 headPos = GetObserverPosition();

            if (rainEmitterRoot != null)
            {
                Vector3 upwindLead = new Vector3(
                    -_currentWind.x * windUpstreamLeadFactor,
                    emitterHeightOffset,
                    -_currentWind.z * windUpstreamLeadFactor);
                rainEmitterRoot.position = headPos + upwindLead;
            }

            if (groundSplashAnchor != null)
            {
                groundSplashAnchor.position = new Vector3(headPos.x, headPos.y - 1.35f, headPos.z);
            }

            if (!useOverheadOcclusion || occlusionDepthCamera == null || occlusionDepthTexture == null)
            {
                return;
            }
            // Keep tracking the emitter. Sleep only the depth pass, and only
            // after the surface has fully dried/melted. Refresh on wake-up.
            if (cloudSkySyncMode == 2 && _currentRain <= 0f && _currentWetness <= 0f && _currentPuddle <= 0f)
            {
                _roofIdle = true;
                return;
            }
            if (_roofIdle)
            {
                forceSnapshot = true;
                _roofIdle = false;
            }

            int res = Mathf.Max(32, occlusionResolution);
            float diameter = Mathf.Max(2f, occlusionOrthoSize * 2f);
            float texelSize = diameter / res;

            float snappedX = Mathf.Round(headPos.x / texelSize) * texelSize;
            float snappedZ = Mathf.Round(headPos.z / texelSize) * texelSize;
            float snappedY = Mathf.Round(headPos.y * 0.5f) * 2.0f + occlusionCameraHeight;

            _occTimer += Time.deltaTime;
            bool movedCell = (Mathf.Abs(snappedX - _lastSnappedX) > texelSize * 0.5f)
                          || (Mathf.Abs(snappedZ - _lastSnappedZ) > texelSize * 0.5f)
                          || (Mathf.Abs(snappedY - _lastSnappedY) > 0.5f);

            if (forceSnapshot || (!_cameraRenderedThisFrame && (movedCell || _occTimer >= occlusionRefreshInterval)))
            {
                _occTimer = 0f;
                _lastSnappedX = snappedX;
                _lastSnappedY = snappedY;
                _lastSnappedZ = snappedZ;

                Vector3 snapOrigin = new Vector3(snappedX, snappedY, snappedZ);
                Transform camTr = occlusionDepthCamera.transform;
                camTr.position = snapOrigin;
                camTr.rotation = Quaternion.Euler(90f, 0f, 0f);

                _pendingCaptureOrigin = snapOrigin;
                // OverheadOcclusionCamera (depth=-100) renders BEFORE MainCamera in this same frame,
                // so commit the exact capture origin immediately to prevent 1-frame wet/dry edge swim!
                _committedCaptureOrigin = snapOrigin;
                _hasCommittedOrigin = true;

                occlusionDepthCamera.enabled = true;
                _cameraRenderedThisFrame = true;
            }
        }

        private void ApplyParticleRates()
        {
            float dens = Mathf.Clamp(rainDensityMultiplier, 0f, 25f);
            float effRate = _currentRain * dens * GetQualityParticleScale();

            if (rainStreakParticles != null)
            {
                ParticleSystem.EmissionModule em = rainStreakParticles.emission;
                em.rateOverTime = new ParticleSystem.MinMaxCurve(effRate * maxStreakEmission);

                ParticleSystem.VelocityOverLifetimeModule vel = rainStreakParticles.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(_currentWind.x * 0.78f, _currentWind.x * 1.24f);
                vel.z = new ParticleSystem.MinMaxCurve(_currentWind.z * 0.78f, _currentWind.z * 1.24f);
            }

            if (rainFineFieldParticles != null)
            {
                ParticleSystem.EmissionModule fem = rainFineFieldParticles.emission;
                fem.rateOverTime = new ParticleSystem.MinMaxCurve(effRate * maxFineFieldEmission);

                ParticleSystem.VelocityOverLifetimeModule fvel = rainFineFieldParticles.velocityOverLifetime;
                fvel.x = new ParticleSystem.MinMaxCurve(_currentWind.x * 0.85f, _currentWind.x * 1.38f);
                fvel.z = new ParticleSystem.MinMaxCurve(_currentWind.z * 0.85f, _currentWind.z * 1.38f);
            }

            if (rainJewelDropParticles != null)
            {
                ParticleSystem.EmissionModule jem = rainJewelDropParticles.emission;
                jem.rateOverTime = new ParticleSystem.MinMaxCurve(effRate * maxJewelDropEmission);

                ParticleSystem.VelocityOverLifetimeModule jvel = rainJewelDropParticles.velocityOverLifetime;
                jvel.x = new ParticleSystem.MinMaxCurve(_currentWind.x * 0.72f, _currentWind.x * 1.18f);
                jvel.z = new ParticleSystem.MinMaxCurve(_currentWind.z * 0.72f, _currentWind.z * 1.18f);
            }

            if (rainCurtainParticles != null)
            {
                ParticleSystem.EmissionModule cem = rainCurtainParticles.emission;
                cem.rateOverTime = new ParticleSystem.MinMaxCurve(effRate * maxCurtainEmission);
            }

            if (groundSplashParticles != null)
            {
                ParticleSystem.EmissionModule sem = groundSplashParticles.emission;
                sem.rateOverTime = new ParticleSystem.MinMaxCurve(_currentRain * maxGroundSplashEmission);
            }

            if (groundSplashMidParticles != null)
            {
                ParticleSystem.EmissionModule smem = groundSplashMidParticles.emission;
                smem.rateOverTime = new ParticleSystem.MinMaxCurve(_currentRain * maxGroundSplashMidEmission);
            }

            if (groundSplashBeadsParticles != null)
            {
                ParticleSystem.EmissionModule bem = groundSplashBeadsParticles.emission;
                bem.rateOverTime = new ParticleSystem.MinMaxCurve(_currentRain * maxGroundBeadsEmission);
            }
        }

        private void PushGlobalShaderUniforms()
        {
            if (_weatherDisabled) return;
            InitShaderPropertyIDs();

            // Skip both transparent fog passes only when they contribute nothing.
            bool parkFog = cloudSkySyncMode == 2 && _currentRain <= 0f && _currentWetness <= 0f;
            if (volumetricFogRenderer != null && parkFog != _fogParked)
            {
                _fogParked = parkFog;
                volumetricFogRenderer.enabled = !parkFog && qualityTier <= 1;
            }
            VRCShader.SetGlobalVector(_idParams, new Vector4(_currentRain, _currentWetness, _currentPuddle, 1.0f));
            float windMag = _currentWind.magnitude;
            VRCShader.SetGlobalVector(_idWind, new Vector4(_currentWind.x, _currentWind.y, _currentWind.z, windMag));
            VRCShader.SetGlobalVector(_idSkyTint, new Vector4(_currentSkyTint.r, _currentSkyTint.g, _currentSkyTint.b, _currentBacklight));

            VRCShader.SetGlobalVector(_idLightning, new Vector4(_currentFlashDir.x, _currentFlashDir.y, _currentFlashDir.z, _currentFlashPower));
            VRCShader.SetGlobalVector(_idLightningColor, new Vector4(stormLightningColor.r, stormLightningColor.g, stormLightningColor.b, Mathf.Clamp(rainDensityMultiplier, 0f, 25f)));
            VRCShader.SetGlobalFloat(_idQualityTier, (float)qualityTier);

            VRCShader.SetGlobalVector(_idFoot0, _foot0);
            VRCShader.SetGlobalVector(_idFoot1, _foot1);
            VRCShader.SetGlobalVector(_idFoot2, _foot2);
            VRCShader.SetGlobalVector(_idFoot3, _foot3);
            VRCShader.SetGlobalVector(_idFoot4, _foot4);
            VRCShader.SetGlobalVector(_idFoot5, _foot5);

            // Push up to 4 dynamic handheld umbrella shelter cones
            Vector4 u0 = Vector4.zero;
            Vector4 u1 = Vector4.zero;
            Vector4 u2 = Vector4.zero;
            Vector4 u3 = Vector4.zero;
            if (umbrellaCanopies != null)
            {
                int uLen = umbrellaCanopies.Length;
                float rUmb = Mathf.Clamp(umbrellaShelterRadius, 0.05f, 10.0f);
                if (uLen > 0 && umbrellaCanopies[0] != null && umbrellaCanopies[0].gameObject.activeInHierarchy)
                {
                    Vector3 p = umbrellaCanopies[0].position; u0 = new Vector4(p.x, p.y, p.z, rUmb);
                }
                if (uLen > 1 && umbrellaCanopies[1] != null && umbrellaCanopies[1].gameObject.activeInHierarchy)
                {
                    Vector3 p = umbrellaCanopies[1].position; u1 = new Vector4(p.x, p.y, p.z, rUmb);
                }
                if (uLen > 2 && umbrellaCanopies[2] != null && umbrellaCanopies[2].gameObject.activeInHierarchy)
                {
                    Vector3 p = umbrellaCanopies[2].position; u2 = new Vector4(p.x, p.y, p.z, rUmb);
                }
                if (uLen > 3 && umbrellaCanopies[3] != null && umbrellaCanopies[3].gameObject.activeInHierarchy)
                {
                    Vector3 p = umbrellaCanopies[3].position; u3 = new Vector4(p.x, p.y, p.z, rUmb);
                }
            }
            VRCShader.SetGlobalVector(_idUmbrella0, u0);
            VRCShader.SetGlobalVector(_idUmbrella1, u1);
            VRCShader.SetGlobalVector(_idUmbrella2, u2);
            VRCShader.SetGlobalVector(_idUmbrella3, u3);

            VRCShader.SetGlobalVector(_idAvatar0, _av0);
            VRCShader.SetGlobalVector(_idAvatar1, _av1);
            VRCShader.SetGlobalVector(_idAvatar2, _av2);
            VRCShader.SetGlobalVector(_idAvatar3, _av3);
            VRCShader.SetGlobalVector(_idAvatar4, _av4);
            VRCShader.SetGlobalVector(_idAvatar5, _av5);
            VRCShader.SetGlobalVector(_idHandL, _handL);
            VRCShader.SetGlobalVector(_idHandR, _handR);
            VRCShader.SetGlobalVector(_idAvatarParams, new Vector4(
                Mathf.Clamp(curtainPartingStrength, 0f, 2.5f),
                Mathf.Clamp(curtainContactSplashRim, 0f, 10.0f),
                2.25f,
                enableAvatarInteraction ? 1.0f : 0.0f));

            if (useOverheadOcclusion && occlusionDepthCamera != null && occlusionDepthTexture != null && _hasCommittedOrigin)
            {
                Vector3 camPos = _committedCaptureOrigin;
                float invDiam = 1.0f / Mathf.Max(2.0f, occlusionOrthoSize * 2.0f);
                VRCShader.SetGlobalVector(_idOccOrigin, new Vector4(camPos.x, camPos.y, camPos.z, invDiam));
                VRCShader.SetGlobalVector(_idOccRange, new Vector4(
                    occlusionDepthCamera.nearClipPlane,
                    occlusionDepthCamera.farClipPlane,
                    occlusionSurfaceBias,
                    occlusionVerticalSoftness));
                VRCShader.SetGlobalTexture(_idOccDepthTex, occlusionDepthTexture);
            }
            else
            {
                VRCShader.SetGlobalVector(_idOccOrigin, Vector4.zero);
            }
        }

        private void OnDisable()
        {
            _weatherDisabled = true;
            if (occlusionDepthCamera != null) occlusionDepthCamera.enabled = false;
            _cameraRenderedThisFrame = false;
            _roofIdle = true;
            if (_idsInitialized)
            {
                VRCShader.SetGlobalVector(_idParams, Vector4.zero);
                VRCShader.SetGlobalVector(_idOccOrigin, Vector4.zero);
                VRCShader.SetGlobalVector(_idLightning, Vector4.zero);
                VRCShader.SetGlobalVector(_idUmbrella0, Vector4.zero);
                VRCShader.SetGlobalVector(_idUmbrella1, Vector4.zero);
                VRCShader.SetGlobalVector(_idUmbrella2, Vector4.zero);
                VRCShader.SetGlobalVector(_idUmbrella3, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatar0, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatar1, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatar2, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatar3, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatar4, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatar5, Vector4.zero);
                VRCShader.SetGlobalVector(_idHandL, Vector4.zero);
                VRCShader.SetGlobalVector(_idHandR, Vector4.zero);
                VRCShader.SetGlobalVector(_idAvatarParams, Vector4.zero);
            }
            if (directionalSkyLight != null && _hasBaseSunIntensity)
            {
                directionalSkyLight.intensity = _baseSunIntensity;
            }
            #if UNITY_EDITOR
            if (_hasSkySnapshot && _modifiedSkySnapshotMat != null)
            {
                if (_modifiedSkySnapshotMat.HasProperty("_Wind")) _modifiedSkySnapshotMat.SetVector("_Wind", _origSkyWind);
                if (_modifiedSkySnapshotMat.HasProperty("_CloudCoverage")) _modifiedSkySnapshotMat.SetFloat("_CloudCoverage", _origSkyCoverage);
                if (_modifiedSkySnapshotMat.HasProperty("_WeatherPrecip")) _modifiedSkySnapshotMat.SetVector("_WeatherPrecip", _origSkyPrecip);
                if (_modifiedSkySnapshotMat.HasProperty("_StormLightning")) _modifiedSkySnapshotMat.SetVector("_StormLightning", _origSkyLightning);
                if (_modifiedSkySnapshotMat.HasProperty("_StormLightningColor")) _modifiedSkySnapshotMat.SetColor("_StormLightningColor", _origSkyLightningCol);
                if (_modifiedSkySnapshotMat.HasProperty("_CloudTint")) _modifiedSkySnapshotMat.SetColor("_CloudTint", _origSkyCloudTint);
                _hasSkySnapshot = false;
            }
            #endif
        }

        // ====================================================================
        // Public Integration API (Also callable via Udon SendCustomEvent!)
        // ====================================================================
        public void SetWeatherState(float rainIntensity, Vector3 windVelocity, Color skyAmbientTint, float backlightBoost)
        {
            targetRainIntensity = Mathf.Clamp01(rainIntensity);
            targetWindVelocity = windVelocity;
            targetSkyAmbientTint = skyAmbientTint;
            targetBacklightBoost = Mathf.Max(0f, backlightBoost);
            PublishNetworkState();
        }

        public void SetRainIntensity(float rainIntensity)
        {
            targetRainIntensity = Mathf.Clamp01(rainIntensity);
            PublishNetworkState();
        }

        public void SetRainDensityMultiplier(float multiplier)
        {
            rainDensityMultiplier = Mathf.Clamp(multiplier, 0f, 25f);
            PublishNetworkState();
        }

        public void SetWindVelocity(Vector3 windVelocity)
        {
            targetWindVelocity = windVelocity;
            PublishNetworkState();
        }

        public void SetSkyTint(Color skyAmbientTint, float backlightBoost)
        {
            targetSkyAmbientTint = skyAmbientTint;
            targetBacklightBoost = Mathf.Max(0f, backlightBoost);
            PublishNetworkState();
        }

        public void TriggerLightningNow()
        {
            _manualFlashStart = Time.time;
            _syncedManualFlashCounter++;
            _appliedManualFlashCounter = _syncedManualFlashCounter;
            _manualFlashSeed = 17.3f + _syncedManualFlashCounter * 7.31f;
            PublishNetworkState();
        }

        // Local per-player quality switches (NEVER overwrite other players' performance settings!)
        public void SetQualityTier(int tier)
        {
            qualityTier = Mathf.Clamp(tier, 0, 2);
            ApplyQualityTierInternal();
            ApplyParticleRates();
            PushGlobalShaderUniforms();
        }

        public void CycleQualityTier()
        {
            SetQualityTier((qualityTier + 1) % 3);
        }

        public void ApplyQualityUltra()
        {
            SetQualityTier(0);
        }

        public void ApplyQualityBalanced()
        {
            SetQualityTier(1);
        }

        public void ApplyQualityVRLite()
        {
            SetQualityTier(2);
        }

        public void SetRoofOcclusionEnabled(bool enabledState)
        {
            useOverheadOcclusion = enabledState;
            if (enabledState)
            {
                UpdateTrackingAndOcclusion(true);
            }
            else
            {
                if (occlusionDepthCamera != null)
                {
                    occlusionDepthCamera.enabled = false;
                }
                _cameraRenderedThisFrame = false;
            }
            PushGlobalShaderUniforms();
        }

        public void ToggleRoofOcclusion()
        {
            SetRoofOcclusionEnabled(!useOverheadOcclusion);
        }

        public void SetAvatarInteractionEnabled(bool enabledState)
        {
            enableAvatarInteraction = enabledState;
            UpdateAvatarInteraction();
            PushGlobalShaderUniforms();
        }

        public void ToggleAvatarInteraction()
        {
            SetAvatarInteractionEnabled(!enableAvatarInteraction);
        }

        // ====================================================================
        // Built-in Weather Presets (Also callable via SendCustomEvent!)
        // ====================================================================
        public void ApplyPresetClear()
        {
            rainDensityMultiplier = 1.0f;
            SetWeatherState(0.0f, new Vector3(0.4f, 0f, 0.2f), new Color(0.95f, 0.96f, 1.0f, 1f), 1.0f);
        }

        public void ApplyPresetLightRain()
        {
            rainDensityMultiplier = 1.00f;
            SetWeatherState(0.35f, new Vector3(0.8f, 0f, 0.4f), new Color(0.80f, 0.86f, 0.95f, 1f), 1.05f);
        }

        public void ApplyPresetHeavyRain()
        {
            rainDensityMultiplier = 1.85f;
            SetWeatherState(0.78f, new Vector3(1.8f, 0f, 0.9f), new Color(0.72f, 0.80f, 0.92f, 1f), 1.20f);
        }

        public void ApplyPresetStorm()
        {
            rainDensityMultiplier = 2.35f;
            SetWeatherState(1.0f, new Vector3(5.6f, 0f, 2.5f), new Color(0.60f, 0.70f, 0.85f, 1f), 1.48f);
        }
    }
}
