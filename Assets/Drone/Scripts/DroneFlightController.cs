using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// 6DoF-style VR thumbstick flight controller for the Drone (DRN-02 + DRN-03).
    /// Active only in Drone mode: left stick moves horizontally relative to head look,
    /// right stick Y changes altitude, right stick X turns via Snap (30 deg, default) or
    /// Smooth turning from DroneComfortConfig, collides and slides with a 0.3 m sphere,
    /// maintains 0.5 m ground clearance, softly stops inside MapBounds, and turns
    /// DroneVisuals to face the horizontal travel direction.
    /// </summary>
    [DisallowMultipleComponent]
    public class DroneFlightController : MonoBehaviour
    {
        [Header("Config")]
        [SerializeField] private DroneFlightConfig config;
        [SerializeField] private DroneComfortConfig comfortConfig;

        [Header("References (auto-resolved if unassigned)")]
        [SerializeField] private DroneModeController modeController;
        [SerializeField] private PlayerRigRefs playerRig;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private Transform bodyVisuals;

        [Header("Collision Layers")]
        [Tooltip("If 0, automatically collides with all layers except Player, Drone, Enemy, and Ignore Raycast.")]
        [SerializeField] private LayerMask collisionMaskOverride;

        [Header("Editor Testing")]
        [SerializeField] private bool allowKeyboardInEditor = true;

        private DroneFlightConfig runtimeFallbackConfig;
        private int resolvedCollisionMask;
        private Vector3 velocity;
        private bool snapTurnReady = true;
        private bool hasSimulatedInput;
        private Vector2 simulatedLeftStick;
        private Vector2 simulatedRightStick;
        private float lastTurnSpeedDegreesPerSecond;
        private bool snapTurnTriggeredPending;

        public DroneFlightConfig Config => config != null ? config : EnsureFallbackConfig();
        public DroneComfortConfig ComfortConfig => comfortConfig;
        public DroneTurnMode ActiveTurnMode => comfortConfig != null ? comfortConfig.turnMode : DroneTurnMode.Snap;
        public Vector3 Velocity => velocity;
        public float HorizontalSpeed => new Vector3(velocity.x, 0f, velocity.z).magnitude;
        public float VerticalSpeed => velocity.y;
        public float LastTurnSpeedDegreesPerSecond => lastTurnSpeedDegreesPerSecond;
        public Transform BodyVisuals => bodyVisuals != null
            ? bodyVisuals
            : (modeController != null && modeController.DroneVisualsRoot != null
                ? modeController.DroneVisualsRoot.transform
                : null);

        private void Awake()
        {
            ResolveReferences();
            ResolveCollisionMask();
        }

        private void OnEnable()
        {
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.RunStarted += HandleRunStarted;
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.RunStarted -= HandleRunStarted;
        }

        private void OnDestroy()
        {
            if (runtimeFallbackConfig != null)
            {
                Destroy(runtimeFallbackConfig);
                runtimeFallbackConfig = null;
            }
        }

        private void Update()
        {
            if (!IsFlightActive())
            {
                velocity = Vector3.zero;
                lastTurnSpeedDegreesPerSecond = 0f;
                snapTurnTriggeredPending = false;
                snapTurnReady = true;
                return;
            }

            ResolveReferences();
            ReadInput(out Vector2 leftStick, out Vector2 rightStick);
            StepFlight(leftStick, rightStick, Time.deltaTime);
        }

        /// <summary>Consumes the one-shot snap-turn flag so DroneComfortVignette can pulse briefly.</summary>
        public bool ConsumeSnapTurnTriggered()
        {
            if (!snapTurnTriggeredPending)
            {
                return false;
            }

            snapTurnTriggeredPending = false;
            return true;
        }

        /// <summary>Injects a DroneComfortConfig at runtime (tests or tools).</summary>
        public void SetComfortConfig(DroneComfortConfig cfg)
        {
            comfortConfig = cfg;
        }

        /// <summary>Injects deterministic thumbstick inputs (tests or tools).</summary>
        public void SetSimulatedInput(Vector2 leftStick, Vector2 rightStick)
        {
            hasSimulatedInput = true;
            simulatedLeftStick = Vector2.ClampMagnitude(leftStick, 1f);
            simulatedRightStick = new Vector2(
                Mathf.Clamp(rightStick.x, -1f, 1f),
                Mathf.Clamp(rightStick.y, -1f, 1f));
        }

        /// <summary>Clears simulated input override so hardware/editor input resumes.</summary>
        public void ClearSimulatedInput()
        {
            hasSimulatedInput = false;
            simulatedLeftStick = Vector2.zero;
            simulatedRightStick = Vector2.zero;
        }

        /// <summary>Allows tests or scene tools to inject explicit scene references.</summary>
        public void SetReferences(PlayerRigRefs rig, MapBounds bounds)
        {
            playerRig = rig;
            mapBounds = bounds;
            ResolveCollisionMask();
        }

        /// <summary>Overrides collision layer mask explicitly.</summary>
        public void SetCollisionMask(LayerMask mask)
        {
            collisionMaskOverride = mask;
            ResolveCollisionMask();
        }

        /// <summary>Advances one flight step with given stick inputs and delta time.</summary>
        public void StepFlight(Vector2 rawLeftStick, Vector2 rawRightStick, float dt)
        {
            if (!IsFlightActive() || dt <= 0f)
            {
                return;
            }

            DroneFlightConfig cfg = Config;
            ResolveCollisionMask();

            // 1. Right stick X turning (Snap 30 deg default, or Smooth from DroneComfortConfig)
            ProcessTurning(rawRightStick.x, dt, cfg);

            // 2. Compute desired velocity (horizontal relative to head look, vertical from right stick Y)
            Vector2 left = ApplyDeadzone(rawLeftStick, cfg.stickDeadzone);
            float verticalInput = ApplyAxisDeadzone(rawRightStick.y, cfg.stickDeadzone);

            GetHeadHorizontalBasis(out Vector3 headForward, out Vector3 headRight);
            Vector3 desiredHorizontal = (headRight * left.x + headForward * left.y) * cfg.maxHorizontalSpeed;
            float desiredVertical = verticalInput * cfg.maxVerticalSpeed;

            // Soft-stop scaling near MapBounds edges so the drone cushions gently into the boundary
            ApplyBoundsSoftStop(ref desiredHorizontal, ref desiredVertical, cfg);

            // 3. Smooth acceleration / deceleration (~0.3 s ramp)
            Vector3 currentHoriz = new Vector3(velocity.x, 0f, velocity.z);
            bool horizAccel = desiredHorizontal.sqrMagnitude > currentHoriz.sqrMagnitude;
            float horizRate = cfg.maxHorizontalSpeed / Mathf.Max(0.01f, horizAccel ? cfg.accelerationTime : cfg.decelerationTime);
            currentHoriz = Vector3.MoveTowards(currentHoriz, desiredHorizontal, horizRate * dt);

            bool vertAccel = Mathf.Abs(desiredVertical) > Mathf.Abs(velocity.y);
            float vertRate = cfg.maxVerticalSpeed / Mathf.Max(0.01f, vertAccel ? cfg.accelerationTime : cfg.decelerationTime);
            float nextVert = Mathf.MoveTowards(velocity.y, desiredVertical, vertRate * dt);

            velocity = new Vector3(currentHoriz.x, nextVert, currentHoriz.z);

            // 4. Collide-and-slide movement with 0.3 m sphere
            Vector3 nextPos = MoveWithCollideAndSlide(transform.position, ref velocity, dt, cfg);

            // 5. Enforce ground clearance (>= 0.5 m above ground) and strict MapBounds clamp
            nextPos = EnforceGroundClearance(nextPos, ref velocity, cfg);
            nextPos = EnforceMapBoundsClamp(nextPos, ref velocity, cfg);

            transform.position = nextPos;

            // 6. Rotate DroneVisuals smoothly toward horizontal travel direction (independent of camera turn)
            UpdateBodyFacing(dt, cfg);
        }

        private bool IsFlightActive()
        {
            if (GameSignals.CurrentMode != PlayerMode.Drone)
            {
                return false;
            }

            if (modeController != null && modeController.IsTransitioning)
            {
                return false;
            }

            return true;
        }

        private void ProcessTurning(float stickX, float dt, DroneFlightConfig cfg)
        {
            if (ActiveTurnMode == DroneTurnMode.Smooth)
            {
                snapTurnReady = true;
                float turnInput = ApplyAxisDeadzone(stickX, cfg.stickDeadzone);
                float speedDeg = comfortConfig != null ? comfortConfig.smoothTurnDegreesPerSecond : 90f;
                float yawDelta = turnInput * speedDeg * dt;
                lastTurnSpeedDegreesPerSecond = Mathf.Abs(turnInput) * speedDeg;

                if (Mathf.Abs(yawDelta) > 0.0001f)
                {
                    RotateDroneYawPreservingVisuals(yawDelta);
                }

                return;
            }

            lastTurnSpeedDegreesPerSecond = 0f;
            ProcessSnapTurn(stickX, cfg);
        }

        private void ProcessSnapTurn(float stickX, DroneFlightConfig cfg)
        {
            float absX = Mathf.Abs(stickX);
            if (!snapTurnReady)
            {
                if (absX <= cfg.snapTurnResetThreshold)
                {
                    snapTurnReady = true;
                }

                return;
            }

            if (absX >= cfg.snapTurnThreshold)
            {
                float sign = Mathf.Sign(stickX);
                RotateDroneYawPreservingVisuals(sign * cfg.snapTurnDegrees);
                snapTurnReady = false;
                snapTurnTriggeredPending = true;
            }
        }

        private void RotateDroneYawPreservingVisuals(float yawDeltaDegrees)
        {
            Transform visuals = BodyVisuals;
            Quaternion savedVisualWorldRot = visuals != null ? visuals.rotation : Quaternion.identity;

            transform.Rotate(0f, yawDeltaDegrees, 0f, Space.World);

            if (visuals != null)
            {
                visuals.rotation = savedVisualWorldRot;
            }
        }

        private void GetHeadHorizontalBasis(out Vector3 forward, out Vector3 right)
        {
            Transform basisTransform = (playerRig != null && playerRig.Head != null)
                ? playerRig.Head
                : transform;

            forward = basisTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = transform.forward;
                forward.y = 0f;
            }

            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            right = new Vector3(forward.z, 0f, -forward.x);
        }

        private void ApplyBoundsSoftStop(ref Vector3 desiredHoriz, ref float desiredVert, DroneFlightConfig cfg)
        {
            if (mapBounds == null)
            {
                return;
            }

            Bounds b = mapBounds.Bounds;
            float r = cfg.collisionRadius;
            float minY = b.min.y + cfg.minGroundClearance;
            float margin = Mathf.Max(0.1f, cfg.boundsSoftMargin);
            Vector3 p = transform.position;

            if (desiredHoriz.x < 0f)
            {
                float dist = p.x - (b.min.x + r);
                desiredHoriz.x *= Mathf.Clamp01(dist / margin);
            }
            else if (desiredHoriz.x > 0f)
            {
                float dist = (b.max.x - r) - p.x;
                desiredHoriz.x *= Mathf.Clamp01(dist / margin);
            }

            if (desiredHoriz.z < 0f)
            {
                float dist = p.z - (b.min.z + r);
                desiredHoriz.z *= Mathf.Clamp01(dist / margin);
            }
            else if (desiredHoriz.z > 0f)
            {
                float dist = (b.max.z - r) - p.z;
                desiredHoriz.z *= Mathf.Clamp01(dist / margin);
            }

            if (desiredVert < 0f)
            {
                float dist = p.y - minY;
                desiredVert *= Mathf.Clamp01(dist / margin);
            }
            else if (desiredVert > 0f)
            {
                float dist = (b.max.y - r) - p.y;
                desiredVert *= Mathf.Clamp01(dist / margin);
            }
        }

        private Vector3 MoveWithCollideAndSlide(Vector3 startPos, ref Vector3 vel, float dt, DroneFlightConfig cfg)
        {
            Vector3 pos = startPos;
            Vector3 remaining = vel * dt;
            float radius = cfg.collisionRadius;
            float skin = cfg.collisionSkin;
            int maxIter = Mathf.Clamp(cfg.maxSlideIterations, 1, 8);

            for (int i = 0; i < maxIter && remaining.sqrMagnitude > 1e-8f; i++)
            {
                float dist = remaining.magnitude;
                Vector3 dir = remaining / dist;

                if (Physics.SphereCast(pos, radius, dir, out RaycastHit hit, dist + skin,
                        resolvedCollisionMask, QueryTriggerInteraction.Ignore))
                {
                    float travel = Mathf.Max(0f, hit.distance - skin);
                    pos += dir * travel;

                    Vector3 leftover = remaining - dir * travel;
                    remaining = Vector3.ProjectOnPlane(leftover, hit.normal);

                    float vn = Vector3.Dot(vel, hit.normal);
                    if (vn < 0f)
                    {
                        vel -= hit.normal * vn;
                    }
                }
                else
                {
                    pos += remaining;
                    break;
                }
            }

            return pos;
        }

        private Vector3 EnforceGroundClearance(Vector3 pos, ref Vector3 vel, DroneFlightConfig cfg)
        {
            float probeRadius = cfg.collisionRadius * 0.75f;
            float lift = 0.25f;
            Vector3 origin = pos + Vector3.up * lift;

            if (Physics.SphereCast(origin, probeRadius, Vector3.down, out RaycastHit hit,
                    cfg.groundCheckDistance + lift, resolvedCollisionMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.5f)
                {
                    float minY = hit.point.y + cfg.minGroundClearance;
                    if (pos.y < minY)
                    {
                        pos.y = minY;
                        if (vel.y < 0f)
                        {
                            vel.y = 0f;
                        }
                    }
                }
            }

            return pos;
        }

        private Vector3 EnforceMapBoundsClamp(Vector3 pos, ref Vector3 vel, DroneFlightConfig cfg)
        {
            if (mapBounds == null)
            {
                return pos;
            }

            Bounds b = mapBounds.Bounds;
            float r = cfg.collisionRadius;
            float minX = b.min.x + r;
            float maxX = b.max.x - r;
            float minY = b.min.y + cfg.minGroundClearance;
            float maxY = b.max.y - r;
            float minZ = b.min.z + r;
            float maxZ = b.max.z - r;

            if (minX > maxX) minX = maxX = b.center.x;
            if (minY > maxY) minY = maxY = b.center.y;
            if (minZ > maxZ) minZ = maxZ = b.center.z;

            if (pos.x <= minX) { pos.x = minX; if (vel.x < 0f) vel.x = 0f; }
            else if (pos.x >= maxX) { pos.x = maxX; if (vel.x > 0f) vel.x = 0f; }

            if (pos.y <= minY) { pos.y = minY; if (vel.y < 0f) vel.y = 0f; }
            else if (pos.y >= maxY) { pos.y = maxY; if (vel.y > 0f) vel.y = 0f; }

            if (pos.z <= minZ) { pos.z = minZ; if (vel.z < 0f) vel.z = 0f; }
            else if (pos.z >= maxZ) { pos.z = maxZ; if (vel.z > 0f) vel.z = 0f; }

            return pos;
        }

        private void UpdateBodyFacing(float dt, DroneFlightConfig cfg)
        {
            Transform visuals = BodyVisuals;
            if (visuals == null)
            {
                return;
            }

            Vector3 horiz = new Vector3(velocity.x, 0f, velocity.z);
            if (horiz.sqrMagnitude < cfg.minSpeedToTurnBody * cfg.minSpeedToTurnBody)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(horiz.normalized, Vector3.up);
            float t = 1f - Mathf.Exp(-cfg.bodyTurnSpeed * dt);
            visuals.rotation = Quaternion.Slerp(visuals.rotation, targetRot, t);
        }

        private void ReadInput(out Vector2 leftStick, out Vector2 rightStick)
        {
            if (hasSimulatedInput)
            {
                leftStick = simulatedLeftStick;
                rightStick = simulatedRightStick;
                return;
            }

            leftStick = OVRInput.Get(OVRInput.RawAxis2D.LThumbstick);
            rightStick = OVRInput.Get(OVRInput.RawAxis2D.RThumbstick);

#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
            if (allowKeyboardInEditor && leftStick.sqrMagnitude < 0.0001f && rightStick.sqrMagnitude < 0.0001f)
            {
                float lx = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                float ly = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                leftStick = Vector2.ClampMagnitude(new Vector2(lx, ly), 1f);

                float rx = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                float ry = (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Space) ? 1f : 0f)
                           - (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl) ? 1f : 0f);
                rightStick = new Vector2(rx, ry);
            }
#endif
        }

        private static Vector2 ApplyDeadzone(Vector2 input, float deadzone)
        {
            float mag = input.magnitude;
            if (mag <= deadzone)
            {
                return Vector2.zero;
            }

            float scaled = Mathf.Clamp01((mag - deadzone) / Mathf.Max(0.001f, 1f - deadzone));
            return (input / mag) * scaled;
        }

        private static float ApplyAxisDeadzone(float value, float deadzone)
        {
            float abs = Mathf.Abs(value);
            if (abs <= deadzone)
            {
                return 0f;
            }

            return Mathf.Sign(value) * Mathf.Clamp01((abs - deadzone) / Mathf.Max(0.001f, 1f - deadzone));
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            velocity = Vector3.zero;
            lastTurnSpeedDegreesPerSecond = 0f;
            snapTurnTriggeredPending = false;
            snapTurnReady = true;
        }

        private void HandleRunStarted()
        {
            velocity = Vector3.zero;
            lastTurnSpeedDegreesPerSecond = 0f;
            snapTurnTriggeredPending = false;
            snapTurnReady = true;
            Transform visuals = BodyVisuals;
            if (visuals != null)
            {
                visuals.localRotation = Quaternion.identity;
            }
        }

        private void ResolveReferences()
        {
            if (modeController == null)
            {
                modeController = GetComponent<DroneModeController>();
            }

            if (playerRig == null)
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }

            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<MapBounds>();
            }

            if (bodyVisuals == null && modeController != null && modeController.DroneVisualsRoot != null)
            {
                bodyVisuals = modeController.DroneVisualsRoot.transform;
            }
        }

        private void ResolveCollisionMask()
        {
            if (collisionMaskOverride.value != 0)
            {
                resolvedCollisionMask = collisionMaskOverride.value;
                return;
            }

            int excluded = 0;
            ExcludeLayer(ref excluded, "Player");
            ExcludeLayer(ref excluded, "Drone");
            ExcludeLayer(ref excluded, "Enemy");
            ExcludeLayer(ref excluded, "Ignore Raycast");
            resolvedCollisionMask = ~excluded;
        }

        private static void ExcludeLayer(ref int mask, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0)
            {
                mask |= 1 << layer;
            }
        }

        private DroneFlightConfig EnsureFallbackConfig()
        {
            if (runtimeFallbackConfig == null)
            {
                runtimeFallbackConfig = ScriptableObject.CreateInstance<DroneFlightConfig>();
            }

            return runtimeFallbackConfig;
        }
    }
}
