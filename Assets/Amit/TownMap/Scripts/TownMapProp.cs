using System.Collections.Generic;
using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

namespace BlindSpot.TownMap
{
    /// <summary>
    /// One-hand grabbable paper town map resting on a small table/crate in the nest (POL-06).
    /// Uses the same Interaction SDK GrabInteractable + HandGrabInteractable selection pattern as
    /// the weapons, disables grabbing in Drone mode, and smoothly snaps back to the table ~1 s after release.
    /// </summary>
    public class TownMapProp : MonoBehaviour
    {
        public const float DefaultSnapBackDelaySeconds = 1.0f;
        public const float DefaultReturnDurationSeconds = 0.25f;

        [Header("Parts")]
        [SerializeField] private Transform mapRoot;
        [SerializeField] private Transform restAnchor;
        [SerializeField] private Collider grabCollider;
        [Tooltip("Interaction SDK interactables on the map (GrabInteractable, HandGrabInteractable).")]
        [SerializeField] private MonoBehaviour[] interactables = new MonoBehaviour[0];

        [Header("Hand Pose & Return")]
        [SerializeField] private Vector3 heldLocalPositionOffset = new Vector3(0f, 0.04f, 0.14f);
        [SerializeField] private Vector3 heldLocalEulerOffset = new Vector3(52f, 0f, 0f);
        [SerializeField] private float snapBackDelaySeconds = DefaultSnapBackDelaySeconds;
        [SerializeField] private float returnDurationSeconds = DefaultReturnDurationSeconds;

        private readonly List<IInteractableView> views = new List<IInteractableView>();
        private IInteractorView activeInteractor;
        private IController activeController;
        private Transform activeHolderTransform;
        private Transform testHoldTransform;

        private Vector3 restLocalPos;
        private Quaternion restLocalRot = Quaternion.identity;
        private bool hasCachedRest;

        private bool wasHeld;
        private bool waitingToSnapBack;
        private float snapBackCountdown;
        private bool isReturning;
        private float returnElapsed;
        private Vector3 returnStartPos;
        private Quaternion returnStartRot = Quaternion.identity;
        private bool grabbableEnabled = true;

        public Transform MapRoot => mapRoot != null ? mapRoot : transform;
        public Transform RestAnchor => restAnchor;
        public Collider GrabCollider => grabCollider;
        public float SnapBackDelaySeconds => snapBackDelaySeconds;
        public float ReturnDurationSeconds => returnDurationSeconds;
        public bool IsGrabbable => grabbableEnabled && GameSignals.CurrentMode != PlayerMode.Drone;
        public bool IsHeld => IsGrabbable && (activeInteractor != null || testHoldTransform != null);
        public bool IsWaitingToSnapBack => waitingToSnapBack;
        public bool IsReturning => isReturning;

        public bool IsAtRest
        {
            get
            {
                if (IsHeld) return false;
                GetRestWorldPose(out Vector3 targetPos, out Quaternion targetRot);
                Transform root = MapRoot;
                return Vector3.Distance(root.position, targetPos) <= 0.005f
                    && Quaternion.Angle(root.rotation, targetRot) <= 1.0f;
            }
        }

        private void Awake()
        {
            CacheViews();
            CacheRestPose();
        }

        private void OnEnable()
        {
            CacheViews();
            CacheRestPose();
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.RunStarted += HandleRunStarted;
            ApplyModeGate(GameSignals.CurrentMode);
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.RunStarted -= HandleRunStarted;
            testHoldTransform = null;
            activeInteractor = null;
            activeController = null;
            activeHolderTransform = null;
        }

        private void Update()
        {
            bool allowGrab = GameSignals.CurrentMode != PlayerMode.Drone;
            if (allowGrab != grabbableEnabled)
            {
                ApplyModeGate(GameSignals.CurrentMode);
            }

            if (!grabbableEnabled)
            {
                return;
            }

            RefreshInteractorSelection();

            bool heldNow = IsHeld;
            if (heldNow)
            {
                waitingToSnapBack = false;
                isReturning = false;
                snapBackCountdown = 0f;
                FollowHand();
            }
            else
            {
                if (wasHeld)
                {
                    // Just released: wait snapBackDelaySeconds before snapping smoothly back to table
                    waitingToSnapBack = true;
                    isReturning = false;
                    snapBackCountdown = Mathf.Max(0f, snapBackDelaySeconds);
                }

                if (waitingToSnapBack)
                {
                    snapBackCountdown -= Time.deltaTime;
                    if (snapBackCountdown <= 0f)
                    {
                        waitingToSnapBack = false;
                        BeginReturnToTable();
                    }
                }
                else if (isReturning)
                {
                    StepReturnToTable(Time.deltaTime);
                }
            }

            wasHeld = heldNow;
        }

        /// <summary>Starts a deterministic hold for PlayMode tests. Returns false when not grabbable (e.g., Drone mode).</summary>
        public bool TryBeginTestHold(Transform handTransform)
        {
            if (!IsGrabbable || handTransform == null)
            {
                return false;
            }

            testHoldTransform = handTransform;
            waitingToSnapBack = false;
            isReturning = false;
            wasHeld = true;
            FollowHand();
            return true;
        }

        /// <summary>Releases a deterministic test hold, starting the ~1 s snap-back timer.</summary>
        public void EndTestHold()
        {
            if (testHoldTransform == null)
            {
                return;
            }

            testHoldTransform = null;
            if (activeInteractor == null)
            {
                wasHeld = false;
                waitingToSnapBack = true;
                isReturning = false;
                snapBackCountdown = Mathf.Max(0f, snapBackDelaySeconds);
            }
        }

        public void SnapToRestImmediate()
        {
            testHoldTransform = null;
            activeInteractor = null;
            activeController = null;
            activeHolderTransform = null;
            wasHeld = false;
            waitingToSnapBack = false;
            isReturning = false;
            snapBackCountdown = 0f;
            returnElapsed = 0f;

            GetRestWorldPose(out Vector3 pos, out Quaternion rot);
            Transform root = MapRoot;
            root.SetPositionAndRotation(pos, rot);
        }

        public void SetTimingForTesting(float delaySeconds, float returnSeconds)
        {
            snapBackDelaySeconds = Mathf.Max(0f, delaySeconds);
            returnDurationSeconds = Mathf.Max(0.01f, returnSeconds);
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            ApplyModeGate(mode);
        }

        private void HandleRunStarted()
        {
            SnapToRestImmediate();
        }

        private void ApplyModeGate(PlayerMode mode)
        {
            bool allowGrab = mode != PlayerMode.Drone;
            grabbableEnabled = allowGrab;

            if (grabCollider != null)
            {
                grabCollider.enabled = allowGrab;
            }

            if (interactables != null)
            {
                for (int i = 0; i < interactables.Length; i++)
                {
                    if (interactables[i] != null)
                    {
                        interactables[i].enabled = allowGrab;
                    }
                }
            }

            if (!allowGrab)
            {
                SnapToRestImmediate();
            }
        }

        private void CacheViews()
        {
            views.Clear();
            if (interactables == null)
            {
                return;
            }

            for (int i = 0; i < interactables.Length; i++)
            {
                if (interactables[i] is IInteractableView view)
                {
                    views.Add(view);
                }
            }
        }

        private void CacheRestPose()
        {
            if (hasCachedRest)
            {
                return;
            }

            hasCachedRest = true;
            Transform root = MapRoot;
            restLocalPos = root.localPosition;
            restLocalRot = root.localRotation;
        }

        private void GetRestWorldPose(out Vector3 pos, out Quaternion rot)
        {
            if (restAnchor != null)
            {
                pos = restAnchor.position;
                rot = restAnchor.rotation;
                return;
            }

            Transform root = MapRoot;
            if (root.parent != null)
            {
                pos = root.parent.TransformPoint(restLocalPos);
                rot = root.parent.rotation * restLocalRot;
            }
            else
            {
                pos = restLocalPos;
                rot = restLocalRot;
            }
        }

        private void RefreshInteractorSelection()
        {
            IInteractorView current = null;
            for (int i = 0; i < views.Count; i++)
            {
                foreach (IInteractorView interactor in views[i].SelectingInteractorViews)
                {
                    current = interactor;
                    break;
                }

                if (current != null)
                {
                    break;
                }
            }

            if (!ReferenceEquals(current, activeInteractor))
            {
                activeInteractor = current;
                activeHolderTransform = (current as Component) != null ? ((Component)current).transform : null;
                activeController = activeHolderTransform != null ? activeHolderTransform.GetComponentInParent<IController>() : null;
            }
        }

        private void FollowHand()
        {
            Pose handPose;
            if (testHoldTransform != null)
            {
                handPose = new Pose(testHoldTransform.position, testHoldTransform.rotation);
            }
            else if (activeController != null && activeController.TryGetPose(out Pose ctrlPose))
            {
                handPose = ctrlPose;
            }
            else if (activeHolderTransform != null)
            {
                handPose = new Pose(activeHolderTransform.position, activeHolderTransform.rotation);
            }
            else
            {
                return;
            }

            Vector3 targetPos = handPose.position + handPose.rotation * heldLocalPositionOffset;
            Quaternion targetRot = handPose.rotation * Quaternion.Euler(heldLocalEulerOffset);
            MapRoot.SetPositionAndRotation(targetPos, targetRot);
        }

        private void BeginReturnToTable()
        {
            Transform root = MapRoot;
            returnStartPos = root.position;
            returnStartRot = root.rotation;
            returnElapsed = 0f;
            isReturning = true;

            if (returnDurationSeconds <= 0.005f)
            {
                SnapToRestImmediate();
            }
        }

        private void StepReturnToTable(float dt)
        {
            returnElapsed += dt;
            float duration = Mathf.Max(0.01f, returnDurationSeconds);
            float t = Mathf.Clamp01(returnElapsed / duration);
            float eased = t * t * (3f - 2f * t);

            GetRestWorldPose(out Vector3 targetPos, out Quaternion targetRot);
            Transform root = MapRoot;
            root.SetPositionAndRotation(
                Vector3.Lerp(returnStartPos, targetPos, eased),
                Quaternion.Slerp(returnStartRot, targetRot, eased));

            if (t >= 1f)
            {
                isReturning = false;
                root.SetPositionAndRotation(targetPos, targetRot);
            }
        }
    }
}
