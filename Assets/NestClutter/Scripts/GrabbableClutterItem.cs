using System.Collections.Generic;
using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

namespace BlindSpot.NestClutter
{
    /// <summary>
    /// Small grabbable and droppable nest prop (radio, ration tin, storm lantern) for POL-07.
    /// Uses Interaction SDK GrabInteractable + HandGrabInteractable, plays pitch-varied impact
    /// sounds on collision (routed to the SFX mixer group), respawns if dropped off the tower
    /// or tossed out of reach, and resets cleanly on GameSignals.RunStarted.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GrabbableClutterItem : MonoBehaviour
    {
        public const float DefaultMaxReachRadius = 4.9f;
        public const float DefaultFallBelowStartY = 1.4f;
        public const float DefaultMinImpactSpeed = 0.45f;

        [Header("Grabbing")]
        [SerializeField] private MonoBehaviour[] interactables = new MonoBehaviour[0];
        [SerializeField] private Vector3 heldLocalPositionOffset = new Vector3(0f, -0.02f, 0.05f);
        [SerializeField] private Vector3 heldLocalEulerOffset = Vector3.zero;

        [Header("Audio (SFX Group)")]
        [SerializeField] private AudioSource impactAudioSource;
        [SerializeField] private AudioClip impactClip;
        [SerializeField] private float minImpactSpeed = DefaultMinImpactSpeed;
        [SerializeField] private float maxImpactSpeed = 5.5f;
        [SerializeField] private float minPitch = 0.86f;
        [SerializeField] private float maxPitch = 1.16f;
        [SerializeField] private float impactCooldownSeconds = 0.09f;

        [Header("Respawn Bounds")]
        [SerializeField] private Vector3 nestCenterWorld = new Vector3(0f, 15.0f, 3.8f);
        [SerializeField] private float maxReachRadius = DefaultMaxReachRadius;
        [SerializeField] private float fallBelowStartY = DefaultFallBelowStartY;

        private readonly List<IInteractableView> views = new List<IInteractableView>();
        private Rigidbody body;
        private IInteractorView activeInteractor;
        private IController activeController;
        private Transform activeHolderTransform;
        private Transform testHoldTransform;

        private Vector3 startLocalPos;
        private Quaternion startLocalRot = Quaternion.identity;
        private Vector3 startWorldPos;
        private bool hasCachedStart;

        private bool wasHeld;
        private bool grabbableEnabled = true;
        private Vector3 lastHeldPos;
        private Vector3 smoothedHandVelocity;
        private float lastImpactTime = -10f;
        private int impactSoundCount;
        private float lastImpactPitch = 1f;
        private int respawnCount;

        public Rigidbody Body => body;
        public AudioSource ImpactAudioSource => impactAudioSource;
        public AudioClip ImpactClip => impactClip;
        public bool IsGrabbable => grabbableEnabled && GameSignals.CurrentMode != PlayerMode.Drone;
        public bool IsHeld => IsGrabbable && (activeInteractor != null || testHoldTransform != null);
        public int ImpactSoundCount => impactSoundCount;
        public float LastImpactPitch => lastImpactPitch;
        public int RespawnCount => respawnCount;
        public Vector3 StartWorldPosition => startWorldPos;

        public bool IsAtStartPose
        {
            get
            {
                Vector3 expectedPos = transform.parent != null
                    ? transform.parent.TransformPoint(startLocalPos)
                    : startLocalPos;
                return Vector3.Distance(transform.position, expectedPos) <= 0.02f;
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            CacheViews();
            CacheStartPose();
            ConfigureSafeCollisionLayers();
        }

        private void OnEnable()
        {
            CacheViews();
            CacheStartPose();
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

            if (grabbableEnabled)
            {
                RefreshInteractorSelection();
            }

            bool heldNow = IsHeld;
            if (heldNow)
            {
                if (!wasHeld)
                {
                    body.isKinematic = true;
                    lastHeldPos = transform.position;
                    smoothedHandVelocity = Vector3.zero;
                }

                FollowHand(Time.deltaTime);
            }
            else
            {
                if (wasHeld)
                {
                    ReleaseWithVelocity(Vector3.ClampMagnitude(smoothedHandVelocity, 8f));
                }

                CheckOutOfBoundsRespawn();
            }

            wasHeld = heldNow;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsHeld || collision == null)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            TryPlayImpactSound(speed);
        }

        /// <summary>Starts a deterministic hold for PlayMode tests.</summary>
        public bool TryBeginTestHold(Transform handTransform)
        {
            if (!IsGrabbable || handTransform == null)
            {
                return false;
            }

            testHoldTransform = handTransform;
            body.isKinematic = true;
            wasHeld = true;
            lastHeldPos = transform.position;
            smoothedHandVelocity = Vector3.zero;
            FollowHand(Time.deltaTime);
            return true;
        }

        /// <summary>Releases a deterministic test hold with the supplied throw velocity.</summary>
        public void EndTestHold(Vector3 releaseVelocity)
        {
            testHoldTransform = null;
            wasHeld = false;
            ReleaseWithVelocity(releaseVelocity);
        }

        public void RespawnAtStart()
        {
            CacheStartPose();
            testHoldTransform = null;
            activeInteractor = null;
            activeController = null;
            activeHolderTransform = null;
            wasHeld = false;
            smoothedHandVelocity = Vector3.zero;

            if (body != null)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = false;
                body.Sleep();
            }

            if (transform.parent != null)
            {
                transform.localPosition = startLocalPos;
                transform.localRotation = startLocalRot;
            }
            else
            {
                transform.SetPositionAndRotation(startLocalPos, startLocalRot);
            }

            respawnCount++;
        }

        public void ResetForNewRun()
        {
            RespawnAtStart();
        }

        public bool TryPlayImpactSound(float impactSpeed)
        {
            if (impactSpeed < minImpactSpeed)
            {
                return false;
            }

            if (Time.time - lastImpactTime < impactCooldownSeconds)
            {
                return false;
            }

            lastImpactTime = Time.time;
            float t = Mathf.InverseLerp(minImpactSpeed, Mathf.Max(minImpactSpeed + 0.1f, maxImpactSpeed), impactSpeed);
            float volume = Mathf.Lerp(0.28f, 0.92f, t);
            lastImpactPitch = Random.Range(minPitch, maxPitch);
            impactSoundCount++;

            if (impactAudioSource != null && impactClip != null)
            {
                impactAudioSource.pitch = lastImpactPitch;
                impactAudioSource.PlayOneShot(impactClip, volume);
            }

            return true;
        }

        private void CheckOutOfBoundsRespawn()
        {
            Vector3 pos = transform.position;
            float fallThresholdY = startWorldPos.y - Mathf.Max(0.4f, fallBelowStartY);
            Vector2 horizDelta = new Vector2(pos.x - nestCenterWorld.x, pos.z - nestCenterWorld.z);

            if (pos.y < fallThresholdY || horizDelta.magnitude > maxReachRadius)
            {
                RespawnAtStart();
            }
        }

        private void ReleaseWithVelocity(Vector3 velocity)
        {
            if (body == null)
            {
                return;
            }

            body.isKinematic = false;
            body.linearVelocity = velocity;
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            ApplyModeGate(mode);
        }

        private void HandleRunStarted()
        {
            ResetForNewRun();
        }

        private void ApplyModeGate(PlayerMode mode)
        {
            bool allowGrab = mode != PlayerMode.Drone;
            grabbableEnabled = allowGrab;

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

            if (!allowGrab && (activeInteractor != null || testHoldTransform != null))
            {
                testHoldTransform = null;
                activeInteractor = null;
                activeController = null;
                activeHolderTransform = null;
                wasHeld = false;
                ReleaseWithVelocity(Vector3.zero);
            }
        }

        private void CacheStartPose()
        {
            if (hasCachedStart)
            {
                return;
            }

            hasCachedStart = true;
            startLocalPos = transform.localPosition;
            startLocalRot = transform.localRotation;
            startWorldPos = transform.position;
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

        private void ConfigureSafeCollisionLayers()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            int droneLayer = LayerMask.NameToLayer("Drone");
            int enemyLayer = LayerMask.NameToLayer("Enemy");

            int exclude = 0;
            if (playerLayer >= 0) exclude |= 1 << playerLayer;
            if (droneLayer >= 0) exclude |= 1 << droneLayer;
            if (enemyLayer >= 0) exclude |= 1 << enemyLayer;

            if (body != null)
            {
                body.excludeLayers = exclude;
            }

            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                cols[i].excludeLayers = exclude;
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

        private void FollowHand(float dt)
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

            if (dt > 0.0001f)
            {
                Vector3 instVel = (targetPos - lastHeldPos) / dt;
                smoothedHandVelocity = Vector3.Lerp(smoothedHandVelocity, instVel, 0.35f);
            }
            lastHeldPos = targetPos;
            transform.SetPositionAndRotation(targetPos, targetRot);
        }
    }
}
