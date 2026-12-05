using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Quest-friendly camera feed overlay and 2D radio-filtered drone sound (DRN-06).
    /// Renders a single stereo-safe transparent quad in front of the player's Head with
    /// grain, scanlines, light static, mode-switch static bursts, and MapBounds-edge static bursts
    /// (zero URP post-processing). Plays 2D motor hum + wind and static bursts routed to the
    /// Drone mixer group ONLY while in Drone mode.
    /// </summary>
    [DisallowMultipleComponent]
    public class DroneFeedEffects : MonoBehaviour
    {
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static readonly int FeedOpacityId = Shader.PropertyToID("_FeedOpacity");
        private static readonly int ScanlineStrengthId = Shader.PropertyToID("_ScanlineStrength");
        private static readonly int ScanlineCountId = Shader.PropertyToID("_ScanlineCount");
        private static readonly int GrainStrengthId = Shader.PropertyToID("_GrainStrength");
        private static readonly int StaticIntensityId = Shader.PropertyToID("_StaticIntensity");
        private static readonly int EdgeVignetteId = Shader.PropertyToID("_EdgeVignette");

        [Header("Scene References (auto-resolved if unassigned)")]
        [SerializeField] private DroneModeController modeController;
        [SerializeField] private DroneFlightController flightController;
        [SerializeField] private PlayerRigRefs playerRig;
        [SerializeField] private MapBounds mapBounds;

        [Header("Feed Overlay Quad")]
        [SerializeField] private Material feedOverlayMaterial;
        [SerializeField] private float distanceFromHead = 0.25f;
        [SerializeField] private float quadScale = 0.78f;
        [SerializeField] private Color feedTint = new Color(0.68f, 0.86f, 0.82f, 1f);
        [SerializeField, Range(0f, 0.4f)] private float scanlineStrength = 0.055f;
        [SerializeField, Range(40f, 480f)] private float scanlineCount = 240f;
        [SerializeField, Range(0f, 0.4f)] private float grainStrength = 0.05f;
        [SerializeField, Range(0f, 0.4f)] private float edgeVignette = 0.14f;

        [Header("Static Levels & Bursts")]
        [SerializeField, Range(0f, 0.3f)] private float baseStaticIntensity = 0.02f;
        [SerializeField, Range(0f, 1f)] private float switchBurstIntensity = 0.85f;
        [SerializeField, Min(0.05f)] private float enterSwitchBurstDuration = 0.35f;
        [SerializeField, Min(0.05f)] private float exitSwitchBurstDuration = 0.22f;
        [SerializeField, Min(0.5f)] private float edgeWarningDistance = 10f;
        [SerializeField, Range(0f, 1f)] private float maxEdgeStaticIntensity = 0.78f;

        [Header("Drone Audio (2D, Drone Mode Only)")]
        [SerializeField] private AudioSource motorWindSource;
        [SerializeField] private AudioClip motorWindLoopClip;
        [SerializeField] private AudioSource staticBurstSource;
        [SerializeField] private AudioClip staticBurstClip;
        [SerializeField] private AudioMixerGroup droneMixerGroup;
        [SerializeField, Range(0f, 1f)] private float idleMotorVolume = 0.26f;
        [SerializeField, Range(0f, 1f)] private float movingMotorVolume = 0.40f;
        [SerializeField, Range(0.5f, 1.5f)] private float idleMotorPitch = 0.94f;
        [SerializeField, Range(0.5f, 1.5f)] private float movingMotorPitch = 1.16f;
        [SerializeField, Range(0f, 1f)] private float maxStaticAudioVolume = 0.30f;

        private GameObject quadObject;
        private MeshRenderer quadRenderer;
        private Material runtimeMaterial;
        private Camera cachedHeadCamera;
        private float switchBurstTimer;
        private float switchBurstActiveDuration = 0.35f;
        private float currentStaticIntensity;
        private float currentEdgeProximity;
        private float currentSwitchBurst;
        private float currentFeedOpacity;
        private float nextLookupTime;
        private PlayerMode lastMode = PlayerMode.Tower;

        public Material FeedOverlayMaterial => feedOverlayMaterial;
        public AudioSource MotorWindSource => motorWindSource;
        public AudioClip MotorWindLoopClip => motorWindLoopClip;
        public AudioSource StaticBurstSource => staticBurstSource;
        public AudioClip StaticBurstClip => staticBurstClip;
        public AudioMixerGroup DroneMixerGroup => droneMixerGroup;
        public float DistanceFromHead => distanceFromHead;
        public float QuadScale => quadScale;
        public float ScanlineStrength => scanlineStrength;
        public float GrainStrength => grainStrength;
        public float BaseStaticIntensity => baseStaticIntensity;
        public float EdgeWarningDistance => edgeWarningDistance;
        public float EnterSwitchBurstDuration => enterSwitchBurstDuration;
        public float ExitSwitchBurstDuration => exitSwitchBurstDuration;

        public bool IsOverlayVisible => quadRenderer != null && quadRenderer.enabled;
        public Renderer OverlayRenderer => quadRenderer;
        public float CurrentStaticIntensity => currentStaticIntensity;
        public float CurrentEdgeProximity => currentEdgeProximity;
        public float CurrentSwitchBurst => currentSwitchBurst;
        public float CurrentFeedOpacity => currentFeedOpacity;
        public bool IsDroneAudioPlaying => motorWindSource != null && motorWindSource.isPlaying;

        /// <summary>
        /// Computes normalized proximity (0 = safe interior, 1 = at or beyond boundary) to the
        /// horizontal perimeter (min/max X, min/max Z) and ceiling (max Y) of MapBounds.
        /// Lower Y floor is intentionally excluded so normal low-altitude street flight does not
        /// trigger perimeter static.
        /// </summary>
        public static float EvaluateEdgeProximity(Vector3 worldPosition, Bounds bounds, float warningDistance)
        {
            if (warningDistance <= 0.001f)
            {
                return 0f;
            }

            float distMinX = worldPosition.x - bounds.min.x;
            float distMaxX = bounds.max.x - worldPosition.x;
            float distMinZ = worldPosition.z - bounds.min.z;
            float distMaxZ = bounds.max.z - worldPosition.z;
            float distMaxY = bounds.max.y - worldPosition.y;

            float minClearance = Mathf.Min(
                Mathf.Min(distMinX, distMaxX),
                Mathf.Min(Mathf.Min(distMinZ, distMaxZ), distMaxY));

            if (minClearance >= warningDistance)
            {
                return 0f;
            }

            return Mathf.Clamp01(1f - (minClearance / warningDistance));
        }

        private void Awake()
        {
            ResolveReferences(forceLookup: true);
            ConfigureAudioSources();
        }

        private void OnEnable()
        {
            ResolveReferences(forceLookup: true);
            ConfigureAudioSources();

            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.RunStarted += HandleRunReset;
            GameSignals.RunEnded += HandleRunEnded;

            lastMode = GameSignals.CurrentMode;
            switchBurstTimer = 0f;
            currentSwitchBurst = 0f;
            currentEdgeProximity = 0f;
            currentStaticIntensity = 0f;
            currentFeedOpacity = 0f;

            if (GameSignals.CurrentMode == PlayerMode.Drone)
            {
                TriggerSwitchBurst(enterSwitchBurstDuration);
                StepEffects(0f);
            }
            else
            {
                DisableAllImmediate();
            }
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.RunStarted -= HandleRunReset;
            GameSignals.RunEnded -= HandleRunEnded;
            DisableAllImmediate();
        }

        private void OnDestroy()
        {
            if (quadObject != null)
            {
                Destroy(quadObject);
                quadObject = null;
            }

            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
                runtimeMaterial = null;
            }
        }

        private void LateUpdate()
        {
            StepEffects(Time.deltaTime);
        }

        public void SetReferences(PlayerRigRefs rig, MapBounds bounds = null)
        {
            playerRig = rig;
            if (bounds != null)
            {
                mapBounds = bounds;
            }

            if (playerRig != null && playerRig.Head != null)
            {
                EnsureQuad(playerRig.Head);
            }
        }

        /// <summary>
        /// Advances overlay static/grain, MapBounds edge detection, and 2D drone audio by dt seconds.
        /// Exposed for deterministic PlayMode tests.
        /// </summary>
        public void StepEffects(float dt)
        {
            float stepDt = Mathf.Max(0f, dt);
            ResolveReferences(forceLookup: false);

            PlayerMode currentMode = GameSignals.CurrentMode;
            if (currentMode != lastMode)
            {
                HandleModeTransition(currentMode);
            }

            if (switchBurstTimer > 0f && stepDt > 0f)
            {
                switchBurstTimer = Mathf.Max(0f, switchBurstTimer - stepDt);
            }

            currentSwitchBurst = (switchBurstTimer > 0f && switchBurstActiveDuration > 0.001f)
                ? Mathf.Clamp01(switchBurstTimer / switchBurstActiveDuration)
                : 0f;

            bool inDrone = currentMode == PlayerMode.Drone && GameSignals.RunState != RunState.GameOver;

            if (inDrone)
            {
                if (playerRig != null && playerRig.Head != null)
                {
                    EnsureQuad(playerRig.Head);
                }

                currentEdgeProximity = mapBounds != null
                    ? EvaluateEdgeProximity(transform.position, mapBounds.Bounds, edgeWarningDistance)
                    : 0f;

                float edgeStatic = currentEdgeProximity * currentEdgeProximity * maxEdgeStaticIntensity;
                float burstStatic = currentSwitchBurst * switchBurstIntensity;
                currentStaticIntensity = Mathf.Clamp01(Mathf.Max(baseStaticIntensity, Mathf.Max(edgeStatic, burstStatic)));
                currentFeedOpacity = 1f;

                ApplyOverlayMaterial(visible: true);
                UpdateDroneAudio(inDrone: true, edgeStatic: edgeStatic, burstStatic: burstStatic);
            }
            else if (currentSwitchBurst > 0.001f && GameSignals.RunState != RunState.GameOver)
            {
                // Brief closing-feed static flash when switching back to Tower; drone audio stops immediately
                if (playerRig != null && playerRig.Head != null)
                {
                    EnsureQuad(playerRig.Head);
                }

                currentEdgeProximity = 0f;
                currentStaticIntensity = Mathf.Clamp01(currentSwitchBurst * switchBurstIntensity);
                currentFeedOpacity = currentSwitchBurst;

                ApplyOverlayMaterial(visible: true);
                UpdateDroneAudio(inDrone: false, edgeStatic: 0f, burstStatic: 0f);
            }
            else
            {
                currentEdgeProximity = 0f;
                currentStaticIntensity = 0f;
                currentFeedOpacity = 0f;

                ApplyOverlayMaterial(visible: false);
                UpdateDroneAudio(inDrone: false, edgeStatic: 0f, burstStatic: 0f);
            }
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            HandleModeTransition(mode);
            StepEffects(0f);
        }

        private void HandleModeTransition(PlayerMode newMode)
        {
            lastMode = newMode;
            if (GameSignals.RunState == RunState.GameOver)
            {
                DisableAllImmediate();
                return;
            }

            if (newMode == PlayerMode.Drone)
            {
                TriggerSwitchBurst(enterSwitchBurstDuration);
            }
            else
            {
                TriggerSwitchBurst(exitSwitchBurstDuration);
            }
        }

        private void TriggerSwitchBurst(float duration)
        {
            switchBurstActiveDuration = Mathf.Max(0.05f, duration);
            switchBurstTimer = switchBurstActiveDuration;
            currentSwitchBurst = 1f;
        }

        private void HandleRunReset()
        {
            lastMode = GameSignals.CurrentMode;
            DisableAllImmediate();
        }

        private void HandleRunEnded(RunResult _)
        {
            lastMode = GameSignals.CurrentMode;
            DisableAllImmediate();
        }

        private void DisableAllImmediate()
        {
            switchBurstTimer = 0f;
            currentSwitchBurst = 0f;
            currentEdgeProximity = 0f;
            currentStaticIntensity = 0f;
            currentFeedOpacity = 0f;

            ApplyOverlayMaterial(visible: false);
            UpdateDroneAudio(inDrone: false, edgeStatic: 0f, burstStatic: 0f);
        }

        private void ApplyOverlayMaterial(bool visible)
        {
            if (quadRenderer == null)
            {
                return;
            }

            quadRenderer.enabled = visible;
            if (!visible || runtimeMaterial == null)
            {
                return;
            }

            runtimeMaterial.SetColor(TintColorId, feedTint);
            runtimeMaterial.SetFloat(FeedOpacityId, currentFeedOpacity);
            runtimeMaterial.SetFloat(ScanlineStrengthId, scanlineStrength);
            runtimeMaterial.SetFloat(ScanlineCountId, scanlineCount);
            runtimeMaterial.SetFloat(GrainStrengthId, grainStrength);
            runtimeMaterial.SetFloat(StaticIntensityId, currentStaticIntensity);
            runtimeMaterial.SetFloat(EdgeVignetteId, edgeVignette);
        }

        private void UpdateDroneAudio(bool inDrone, float edgeStatic, float burstStatic)
        {
            if (!inDrone)
            {
                if (motorWindSource != null)
                {
                    if (motorWindSource.isPlaying)
                    {
                        motorWindSource.Stop();
                    }

                    motorWindSource.volume = 0f;
                }

                if (staticBurstSource != null)
                {
                    if (staticBurstSource.isPlaying)
                    {
                        staticBurstSource.Stop();
                    }

                    staticBurstSource.volume = 0f;
                }

                return;
            }

            // 2D muffled motor hum + wind (pitch and volume respond lightly to flight speed)
            float speedFactor = 0f;
            if (flightController != null && flightController.Config != null)
            {
                float maxSpeed = Mathf.Max(0.5f, flightController.Config.maxHorizontalSpeed);
                speedFactor = Mathf.Clamp01(flightController.Velocity.magnitude / maxSpeed);
            }

            if (motorWindSource != null)
            {
                motorWindSource.volume = Mathf.Lerp(idleMotorVolume, movingMotorVolume, speedFactor);
                motorWindSource.pitch = Mathf.Lerp(idleMotorPitch, movingMotorPitch, speedFactor);
                if (!motorWindSource.isPlaying && motorWindSource.clip != null)
                {
                    motorWindSource.Play();
                }
            }

            // 2D radio static audio rises during switch burst or near MapBounds edge
            if (staticBurstSource != null)
            {
                float staticAudioLevel = Mathf.Clamp01(Mathf.Max(edgeStatic, burstStatic));
                float targetVol = staticAudioLevel * maxStaticAudioVolume;
                staticBurstSource.volume = targetVol;
                if (targetVol > 0.005f)
                {
                    if (!staticBurstSource.isPlaying && staticBurstSource.clip != null)
                    {
                        staticBurstSource.Play();
                    }
                }
                else if (staticBurstSource.isPlaying)
                {
                    staticBurstSource.Stop();
                }
            }
        }

        private void ConfigureAudioSources()
        {
            Configure2DSource(motorWindSource, motorWindLoopClip, loop: true);
            Configure2DSource(staticBurstSource, staticBurstClip, loop: true);
        }

        private void Configure2DSource(AudioSource source, AudioClip clip, bool loop)
        {
            if (source == null)
            {
                return;
            }

            if (clip != null && source.clip == null)
            {
                source.clip = clip;
            }

            if (droneMixerGroup != null && source.outputAudioMixerGroup == null)
            {
                source.outputAudioMixerGroup = droneMixerGroup;
            }

            source.spatialBlend = 0f;
            source.spatialize = false;
            source.dopplerLevel = 0f;
            source.loop = loop;
            source.playOnAwake = false;
            source.volume = 0f;
        }

        private void EnsureQuad(Transform head)
        {
            if (quadObject == null)
            {
                quadObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadObject.name = "DroneFeedOverlayQuad";

                Collider col = quadObject.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                quadRenderer = quadObject.GetComponent<MeshRenderer>();
                quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                quadRenderer.receiveShadows = false;
                quadRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                quadRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                if (feedOverlayMaterial != null)
                {
                    runtimeMaterial = new Material(feedOverlayMaterial);
                }
                else
                {
                    Shader shader = Shader.Find("BlindSpot/DroneFeedOverlay");
                    if (shader != null)
                    {
                        runtimeMaterial = new Material(shader);
                    }
                }

                if (runtimeMaterial != null)
                {
                    quadRenderer.sharedMaterial = runtimeMaterial;
                }

                quadRenderer.enabled = false;
            }

            if (quadObject.transform.parent != head)
            {
                quadObject.transform.SetParent(head, false);
                cachedHeadCamera = head.GetComponent<Camera>();
            }
            else if (cachedHeadCamera == null)
            {
                cachedHeadCamera = head.GetComponent<Camera>();
            }

            float quadHeight = quadScale;
            float quadWidth = quadScale;
            if (cachedHeadCamera != null && cachedHeadCamera.aspect > 1.25f)
            {
                float halfVert = distanceFromHead * Mathf.Tan(cachedHeadCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float requiredWidth = 2f * halfVert * cachedHeadCamera.aspect * 1.04f;
                quadWidth = Mathf.Max(quadScale, requiredWidth);
            }

            quadObject.transform.localPosition = new Vector3(0f, 0f, distanceFromHead);
            quadObject.transform.localRotation = Quaternion.identity;
            quadObject.transform.localScale = new Vector3(quadWidth, quadHeight, 1f);
        }

        private void ResolveReferences(bool forceLookup)
        {
            if (modeController == null)
            {
                modeController = GetComponent<DroneModeController>();
            }

            if (flightController == null)
            {
                flightController = GetComponent<DroneFlightController>();
            }

            bool allowLookup = forceLookup || Time.unscaledTime >= nextLookupTime;
            if (!allowLookup)
            {
                return;
            }

            if (playerRig == null)
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }

            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<MapBounds>();
            }

            nextLookupTime = Time.unscaledTime + 0.5f;
        }
    }
}
