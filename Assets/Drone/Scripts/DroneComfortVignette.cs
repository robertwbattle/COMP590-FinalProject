using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Quest-friendly comfort vignette overlay for drone flight (DRN-03).
    /// Renders a single stereo-safe transparent quad in front of the player's Head
    /// (zero URP post-processing overhead, disabled completely when stopped, Off, or in Tower mode).
    /// Narrows smoothly as the drone moves or turns, and opens back up when stopped.
    /// </summary>
    [DisallowMultipleComponent]
    public class DroneComfortVignette : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int ApertureRadiusId = Shader.PropertyToID("_ApertureRadius");
        private static readonly int FeatherId = Shader.PropertyToID("_Feather");

        [Header("Config & References")]
        [SerializeField] private DroneComfortConfig config;
        [SerializeField] private DroneFlightController flightController;
        [SerializeField] private DroneModeController modeController;
        [SerializeField] private PlayerRigRefs playerRig;

        [Header("Overlay Quad")]
        [SerializeField] private Material vignetteMaterial;
        [SerializeField] private float distanceFromHead = 0.24f;
        [SerializeField] private float quadScale = 2.0f;

        private DroneComfortConfig runtimeFallbackConfig;
        private GameObject quadObject;
        private MeshRenderer quadRenderer;
        private Material runtimeMaterial;
        private float currentIntensity;
        private float currentApertureRadius = 1.0f;
        private float snapTurnImpulseTimer;
        private float nextRigLookupTime;

        public DroneComfortConfig Config => config != null ? config : EnsureFallbackConfig();
        public float CurrentIntensity => currentIntensity;
        public float CurrentApertureRadius => currentApertureRadius;
        public bool IsOverlayVisible => quadRenderer != null && quadRenderer.enabled;
        public Renderer VignetteRenderer => quadRenderer;

        private void Awake()
        {
            ResolveReferences(forceLookup: true);
        }

        private void OnEnable()
        {
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.RunStarted += HandleRunReset;
            GameSignals.RunEnded += HandleRunEnded;
            ResetVignetteImmediate();
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.RunStarted -= HandleRunReset;
            GameSignals.RunEnded -= HandleRunEnded;
            ResetVignetteImmediate();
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

            if (runtimeFallbackConfig != null)
            {
                Destroy(runtimeFallbackConfig);
                runtimeFallbackConfig = null;
            }
        }

        private void LateUpdate()
        {
            StepVignette(Time.deltaTime);
        }

        public void SetReferences(PlayerRigRefs rig, DroneComfortConfig comfortConfig = null)
        {
            playerRig = rig;
            if (comfortConfig != null)
            {
                config = comfortConfig;
            }

            if (flightController == null)
            {
                flightController = GetComponent<DroneFlightController>();
            }

            if (playerRig != null && playerRig.Head != null)
            {
                EnsureQuad(playerRig.Head);
            }
        }

        public void SetConfig(DroneComfortConfig comfortConfig)
        {
            config = comfortConfig;
        }

        /// <summary>
        /// Advances vignette narrowing/opening for dt seconds. Exposed for deterministic PlayMode testing.
        /// </summary>
        public void StepVignette(float dt)
        {
            ResolveReferences(forceLookup: false);

            DroneComfortConfig cfg = Config;
            bool activeInDrone = GameSignals.CurrentMode == PlayerMode.Drone
                                 && cfg.vignetteStrength != DroneVignetteStrength.Off
                                 && (modeController == null || !modeController.IsTransitioning);

            if (!activeInDrone)
            {
                snapTurnImpulseTimer = 0f;
                ResetVignetteImmediate();
                return;
            }

            if (playerRig != null && playerRig.Head != null)
            {
                EnsureQuad(playerRig.Head);
            }

            if (flightController != null && flightController.ConsumeSnapTurnTriggered())
            {
                snapTurnImpulseTimer = Mathf.Max(snapTurnImpulseTimer, cfg.snapTurnImpulseDuration);
            }
            else if (snapTurnImpulseTimer > 0f && dt > 0f)
            {
                snapTurnImpulseTimer = Mathf.Max(0f, snapTurnImpulseTimer - dt);
            }

            float speedFactor = 0f;
            float turnFactor = 0f;
            if (flightController != null)
            {
                float maxSpeed = Mathf.Max(0.5f, flightController.Config.maxHorizontalSpeed);
                speedFactor = Mathf.Clamp01(flightController.Velocity.magnitude / maxSpeed);

                float smoothTurnRef = Mathf.Max(15f, cfg.smoothTurnDegreesPerSecond);
                turnFactor = Mathf.Clamp01(flightController.LastTurnSpeedDegreesPerSecond / smoothTurnRef);
            }

            float snapFactor = cfg.snapTurnImpulseDuration > 0.001f
                ? Mathf.Clamp01(snapTurnImpulseTimer / cfg.snapTurnImpulseDuration)
                : 0f;

            float combinedTurn = Mathf.Max(turnFactor, snapFactor);
            float motionFactor = Mathf.Clamp01(Mathf.Max(speedFactor, combinedTurn * cfg.turnWeight));

            float targetIntensity = motionFactor * cfg.GetMaxIntensity();
            float targetAperture = Mathf.Lerp(cfg.openApertureRadius, cfg.GetMinApertureRadius(), motionFactor);

            if (dt > 0f)
            {
                float intensityRate = targetIntensity > currentIntensity ? cfg.closeSpeed : cfg.openSpeed;
                float apertureRate = targetAperture < currentApertureRadius ? cfg.closeSpeed : cfg.openSpeed;

                float ti = 1f - Mathf.Exp(-intensityRate * dt);
                float ta = 1f - Mathf.Exp(-apertureRate * dt);
                currentIntensity = Mathf.Lerp(currentIntensity, targetIntensity, ti);
                currentApertureRadius = Mathf.Lerp(currentApertureRadius, targetAperture, ta);

                if (targetIntensity <= 0.0001f && currentIntensity < 0.002f)
                {
                    currentIntensity = 0f;
                    currentApertureRadius = cfg.openApertureRadius;
                }
            }

            ApplyToQuad(cfg);
        }

        private void ResetVignetteImmediate()
        {
            DroneComfortConfig cfg = config != null ? config : runtimeFallbackConfig;
            currentIntensity = 0f;
            currentApertureRadius = cfg != null ? cfg.openApertureRadius : 1.0f;
            ApplyToQuad(cfg);
        }

        private void ApplyToQuad(DroneComfortConfig cfg)
        {
            if (quadRenderer == null)
            {
                return;
            }

            bool visible = currentIntensity > 0.001f;
            quadRenderer.enabled = visible;

            if (!visible || runtimeMaterial == null)
            {
                return;
            }

            runtimeMaterial.SetColor(ColorId, Color.black);
            runtimeMaterial.SetFloat(IntensityId, currentIntensity);
            runtimeMaterial.SetFloat(ApertureRadiusId, currentApertureRadius);
            runtimeMaterial.SetFloat(FeatherId, cfg != null ? cfg.featherWidth : 0.22f);
        }

        private void EnsureQuad(Transform head)
        {
            if (quadObject == null)
            {
                quadObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadObject.name = "DroneComfortVignetteQuad";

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

                if (vignetteMaterial != null)
                {
                    runtimeMaterial = new Material(vignetteMaterial);
                }
                else
                {
                    Shader shader = Shader.Find("BlindSpot/DroneComfortVignette");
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
            }

            quadObject.transform.localPosition = new Vector3(0f, 0f, distanceFromHead);
            quadObject.transform.localRotation = Quaternion.identity;
            quadObject.transform.localScale = new Vector3(quadScale, quadScale, 1f);
        }

        private void ResolveReferences(bool forceLookup)
        {
            if (flightController == null)
            {
                flightController = GetComponent<DroneFlightController>();
            }

            if (modeController == null)
            {
                modeController = GetComponent<DroneModeController>();
            }

            if (playerRig == null && (forceLookup || Time.unscaledTime >= nextRigLookupTime))
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
                nextRigLookupTime = Time.unscaledTime + 0.5f;
            }
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            snapTurnImpulseTimer = 0f;
            ResetVignetteImmediate();
        }

        private void HandleRunReset()
        {
            snapTurnImpulseTimer = 0f;
            ResetVignetteImmediate();
        }

        private void HandleRunEnded(RunResult _)
        {
            snapTurnImpulseTimer = 0f;
            ResetVignetteImmediate();
        }

        private DroneComfortConfig EnsureFallbackConfig()
        {
            if (runtimeFallbackConfig == null)
            {
                runtimeFallbackConfig = ScriptableObject.CreateInstance<DroneComfortConfig>();
            }

            return runtimeFallbackConfig;
        }
    }
}
