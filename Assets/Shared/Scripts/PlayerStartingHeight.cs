using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>
    /// Ensures the player starts at least a minimum eye height above the rig's authored
    /// base Y so seated or eye-level VR setups can comfortably look over tower cover.
    /// Continuously updates until a floor-level tracked head pose settles (preventing
    /// double-lifting if XR tracking initializes after frame 0), and locks upward lifts
    /// once settled or after a run begins so ducking/crouching is never fought.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerStartingHeight : MonoBehaviour
    {
        [Tooltip("Minimum starting eye height above the rig's authored root Y (meters).")]
        [SerializeField] private float minEyeHeightAboveRoot = 1.25f;

        [Tooltip("Seconds of floor-level tracked head height before locking calibration.")]
        [SerializeField] private float settleSeconds = 0.5f;

        [Tooltip("Minimum local head Y considered a floor-level tracked headset pose.")]
        [SerializeField] private float trackedFloorHeightThreshold = 0.25f;

        [SerializeField] private PlayerRigRefs rigRefs;

        private float baseRootY;
        private float currentLiftY;
        private float trackedElapsed;
        private bool initialized;
        private bool lockedAfterTrackedPose;
        private bool allowUpwardLift = true;

        public float MinEyeHeightAboveRoot
        {
            get => minEyeHeightAboveRoot;
            set => minEyeHeightAboveRoot = Mathf.Max(0f, value);
        }

        public float BaseRootY => baseRootY;
        public float CurrentLiftY => currentLiftY;
        public bool IsLocked => lockedAfterTrackedPose;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            GameSignals.RunStarted += HandleRunStarted;
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
        }

        private void Start()
        {
            ApplyStartupLift(0f);
        }

        private void LateUpdate()
        {
            ApplyStartupLift(Time.unscaledDeltaTime);
        }

        /// <summary>Evaluates and applies startup eye-height lift immediately.</summary>
        public void ApplyStartupLift(float deltaTime)
        {
            InitializeIfNeeded();

            if (lockedAfterTrackedPose)
            {
                return;
            }

            if (GameSignals.CurrentMode != PlayerMode.Tower)
            {
                return;
            }

            Transform root = rigRefs != null && rigRefs.Root != null ? rigRefs.Root : transform;
            Transform head = rigRefs != null ? rigRefs.Head : null;
            if (root == null || head == null)
            {
                return;
            }

            // Head height relative to rig root (independent of current root world Y).
            float headLocalY = head.position.y - root.position.y;
            float neededLift = Mathf.Max(0f, minEyeHeightAboveRoot - headLocalY);

            // Once a run has started, never push the player upward when they duck,
            // but still allow reducing an initial eye-level lift if floor tracking arrives late.
            if (!allowUpwardLift && neededLift > currentLiftY)
            {
                neededLift = currentLiftY;
            }

            if (!Mathf.Approximately(neededLift, currentLiftY))
            {
                currentLiftY = neededLift;
                Vector3 pos = root.position;
                pos.y = baseRootY + currentLiftY;
                root.position = pos;
            }

            if (headLocalY >= trackedFloorHeightThreshold)
            {
                trackedElapsed += Mathf.Max(0f, deltaTime);
                if (trackedElapsed >= settleSeconds)
                {
                    lockedAfterTrackedPose = true;
                }
            }
            else
            {
                trackedElapsed = 0f;
            }
        }

        private void HandleRunStarted()
        {
            InitializeIfNeeded();
            allowUpwardLift = false;

            Transform root = rigRefs != null && rigRefs.Root != null ? rigRefs.Root : transform;
            Transform head = rigRefs != null ? rigRefs.Head : null;
            if (root != null && head != null)
            {
                float headLocalY = head.position.y - root.position.y;
                if (headLocalY >= trackedFloorHeightThreshold)
                {
                    lockedAfterTrackedPose = true;
                }
            }
        }

        private void InitializeIfNeeded()
        {
            if (initialized)
            {
                return;
            }

            if (rigRefs == null)
            {
                rigRefs = GetComponent<PlayerRigRefs>();
            }

            Transform root = rigRefs != null && rigRefs.Root != null ? rigRefs.Root : transform;
            baseRootY = root != null ? root.position.y : transform.position.y;
            currentLiftY = 0f;
            trackedElapsed = 0f;
            lockedAfterTrackedPose = false;
            allowUpwardLift = true;
            initialized = true;
        }
    }
}
