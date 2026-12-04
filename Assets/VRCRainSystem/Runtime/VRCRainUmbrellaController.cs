using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace VRCRain
{
    /// <summary>
    /// Multiplayer-synchronized interactive Clear Vinyl Umbrella controller (V1.3.1).
    /// Press Trigger (VR) or Left-Click (Desktop) while holding to smoothly open or fold the umbrella
    /// using Houdini 22 kinematic multi-frame BlendShapes (true constant-length rib swing + 4-bar
    /// sliding runner + sleek 8-pleat closed vinyl cylinder).
    /// Automatically toggles the dynamic waterproof shelter cone, 8-rib-tip hanging drips, and
    /// weather-coupled rim droplet particle emission across all players in the VRChat instance.
    /// Pair with VRC_Pickup (ExactGripPoint) + VRCObjectSync on the same GameObject.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class VRCRainUmbrellaController : UdonSharpBehaviour
    {
        [Header("Synchronized Umbrella State")]
        [UdonSynced] public bool isOpen = true;
        [Tooltip("Smooth open/fold animation speed (higher = snappier spring action).")]
        public float foldAnimSpeed = 4.8f;

        [Header("Kinematic BlendShape Renderers (Fold BlendShape Index 0: 0=Open, 100=Folded)")]
        public SkinnedMeshRenderer canopySkinnedMesh;
        public SkinnedMeshRenderer ribsSkinnedMesh;

        [Header("Shelter & Drip Child References")]
        [Tooltip("ShelterCenter child transform registered inside VRCRainWeatherController.umbrellaCanopies.")]
        public GameObject shelterCenterObject;
        [Tooltip("3D hanging rib-tip drip mesh child (disabled automatically when folded closed).")]
        public GameObject rimCurtainObject;
        [Tooltip("Optional PS_UmbrellaRimDrops particle system (emission scaled by live rain intensity).")]
        public ParticleSystem rimDropsParticles;
        [Tooltip("Maximum rim droplet emission rate in full Torrential Storm when umbrella is open.")]
        public float maxRimDropRate = 28f;

        [Header("Optional Weather Controller Reference (Drives Rim Drop Rate)")]
        public VRCRainWeatherController weatherController;

        private float _openT = 1.0f;
        private bool _initialized;

        private void Start()
        {
            _openT = isOpen ? 1.0f : 0.0f;
            _initialized = true;
            ApplyVisualState(true);
        }

        public override void OnPickupUseDown()
        {
            ToggleUmbrella();
        }

        public void ToggleUmbrella()
        {
            SetUmbrellaOpen(!isOpen);
        }

        public void OpenUmbrella()
        {
            SetUmbrellaOpen(true);
        }

        public void CloseUmbrella()
        {
            SetUmbrellaOpen(false);
        }

        public void SetUmbrellaOpen(bool open)
        {
            if (Networking.LocalPlayer != null && !Networking.IsOwner(gameObject))
            {
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
            }
            isOpen = open;
            if (Networking.LocalPlayer != null)
            {
                RequestSerialization();
            }
            ApplyVisualState(false);
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (Networking.LocalPlayer != null && Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }
        }

        public override void OnDeserialization()
        {
            ApplyVisualState(false);
        }

        private void Update()
        {
            if (!_initialized) return;

            float target = isOpen ? 1.0f : 0.0f;
            bool animating = Mathf.Abs(_openT - target) > 0.001f;
            if (animating)
            {
                _openT = Mathf.MoveTowards(_openT, target, Time.deltaTime * Mathf.Max(1.0f, foldAnimSpeed));
                ApplyVisualState(false);
            }

            UpdateRimDropEmission();
        }

        private void ApplyVisualState(bool immediate)
        {
            if (immediate)
            {
                _openT = isOpen ? 1.0f : 0.0f;
            }

            // Smooth spring-like S-curve across true 2-frame BlendShape swing (Open 0 -> Mid 50 -> Folded 100)
            float t = Mathf.Clamp01(_openT);
            float ease = t * t * (3.0f - 2.0f * t);
            float foldWeight = (1.0f - ease) * 100.0f;

            if (canopySkinnedMesh != null)
            {
                canopySkinnedMesh.SetBlendShapeWeight(0, foldWeight);
            }
            if (ribsSkinnedMesh != null)
            {
                ribsSkinnedMesh.SetBlendShapeWeight(0, foldWeight);
            }

            bool shelterActive = ease > 0.45f;
            if (shelterCenterObject != null && shelterCenterObject.activeSelf != shelterActive)
            {
                shelterCenterObject.SetActive(shelterActive);
            }

            bool dripsActive = ease > 0.68f;
            if (rimCurtainObject != null && rimCurtainObject.activeSelf != dripsActive)
            {
                rimCurtainObject.SetActive(dripsActive);
            }

            UpdateRimDropEmission();
        }

        private void UpdateRimDropEmission()
        {
            if (rimDropsParticles == null) return;

            float rate = 0f;
            if (_openT > 0.68f)
            {
                float rainAmt = 0.85f;
                if (weatherController != null)
                {
                    rainAmt = Mathf.Clamp01(weatherController.targetRainIntensity);
                }
                rate = (rainAmt > 0.03f) ? (rainAmt * maxRimDropRate * Mathf.Clamp01((_openT - 0.68f) / 0.32f)) : 0f;
            }

            ParticleSystem.EmissionModule em = rimDropsParticles.emission;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
        }
    }
}
