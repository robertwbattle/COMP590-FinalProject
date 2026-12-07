using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using Oculus.Interaction;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Handles Tower &lt;-&gt; Drone mode switching with a quick fade, clean item release,
    /// zero-drift return to the nest, hand/controller hiding, and nest-anchored audio listener.
    /// </summary>
    public class DroneModeController : MonoBehaviour
    {
        [Header("Scene References (auto-resolved if left unassigned)")]
        [SerializeField] private PlayerRigRefs playerRig;
        [SerializeField] private TowerAnchors towerAnchors;

        [Header("Drone Parts")]
        [SerializeField] private Transform cameraPoint;
        [SerializeField] private GameObject droneVisualsRoot;
        [SerializeField] private DroneScreenFader screenFader;

        [Header("Transition")]
        [SerializeField] private float fadeDurationSeconds = 0.15f;

        [Header("Debug Testing")]
        [SerializeField] private bool startAtDebugTownSpot;
        [SerializeField] private Vector3 debugTownSpotPosition = new Vector3(0f, 18f, 32f);
        [SerializeField] private Vector3 debugTownSpotEuler = new Vector3(0f, 180f, 0f);
        [SerializeField] private bool allowKeyboardYInEditor = true;

        private NestAudioListener nestAudioListener;
        private Vector3 nestRootPosition;
        private Quaternion nestRootRotation = Quaternion.identity;
        private bool hasStoredNestPose;
        private bool isTransitioning;
        private Coroutine transitionRoutine;

        private readonly List<Renderer> hiddenTowerRenderers = new List<Renderer>();
        private readonly List<Behaviour> disabledTowerInteractors = new List<Behaviour>();

        public PlayerMode CurrentMode => GameSignals.CurrentMode;
        public bool IsTransitioning => isTransitioning;
        public Transform CameraPoint => cameraPoint != null ? cameraPoint : transform;
        public GameObject DroneVisualsRoot => droneVisualsRoot;
        public NestAudioListener NestAudioListener => nestAudioListener;
        public Vector3 StoredNestRootPosition => nestRootPosition;
        public Quaternion StoredNestRootRotation => nestRootRotation;
        public int HiddenTowerRendererCount => hiddenTowerRenderers.Count;
        public int DisabledTowerInteractorCount => disabledTowerInteractors.Count;

        public float FadeDurationSeconds
        {
            get => fadeDurationSeconds;
            set => fadeDurationSeconds = Mathf.Max(0f, value);
        }

        private void Awake()
        {
            ResolveReferences();
            InitializeState();
        }

        private void OnEnable()
        {
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
        }

        private void Update()
        {
            if (WasTogglePressed())
            {
                ToggleMode();
            }
        }

        private void LateUpdate()
        {
            if (GameSignals.CurrentMode == PlayerMode.Drone && !isTransitioning)
            {
                PositionRigAtDrone();
            }
        }

        /// <summary>Toggles between Tower and Drone when allowed (Ready or Playing).</summary>
        [ContextMenu("Toggle Mode")]
        public bool ToggleMode()
        {
            if (!CanToggleInCurrentState())
            {
                return false;
            }

            PlayerMode nextMode = GameSignals.CurrentMode == PlayerMode.Tower
                ? PlayerMode.Drone
                : PlayerMode.Tower;

            return RequestMode(nextMode);
        }

        /// <summary>Requests a fade transition to targetMode if not already in it or transitioning.</summary>
        public bool RequestMode(PlayerMode targetMode)
        {
            if (isTransitioning)
            {
                return false;
            }

            if (targetMode == PlayerMode.Drone && !CanToggleInCurrentState())
            {
                return false;
            }

            if (GameSignals.CurrentMode == targetMode)
            {
                return false;
            }

            ResolveReferences();
            EnsureNestPoseCaptured();

            if (fadeDurationSeconds <= 0.0001f || !isActiveAndEnabled)
            {
                ApplyModeSwitch(targetMode);
                return true;
            }

            transitionRoutine = StartCoroutine(FadeAndSwitchCoroutine(targetMode));
            return true;
        }

        /// <summary>Immediately switches mode without fade (used for RunStarted/RunEnded resets or deterministic tests).</summary>
        public void SwitchModeImmediate(PlayerMode targetMode)
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
                isTransitioning = false;
            }

            ResolveReferences();
            EnsureNestPoseCaptured();

            if (screenFader != null)
            {
                screenFader.SetAlpha(0f);
            }

            if (GameSignals.CurrentMode != targetMode)
            {
                ApplyModeSwitch(targetMode);
            }
            else if (targetMode == PlayerMode.Tower)
            {
                CaptureCurrentNestPose();
                RestoreTowerPoseAndHands();
            }
        }

        /// <summary>Moves the drone body to TowerAnchors.DroneLaunch if available.</summary>
        [ContextMenu("Reset Drone To Launch")]
        public void ResetDroneToLaunch()
        {
            ResolveReferences();
            if (towerAnchors != null && towerAnchors.DroneLaunch != null)
            {
                transform.SetPositionAndRotation(
                    towerAnchors.DroneLaunch.position,
                    towerAnchors.DroneLaunch.rotation);
            }
        }

        /// <summary>Places the drone at a fixed debug vantage point out in town (for testing prior to DRN-02 flight).</summary>
        [ContextMenu("Place Drone At Debug Town Spot")]
        public void PlaceAtDebugTownSpot()
        {
            transform.SetPositionAndRotation(debugTownSpotPosition, Quaternion.Euler(debugTownSpotEuler));
            if (GameSignals.CurrentMode == PlayerMode.Drone)
            {
                PositionRigAtDrone();
            }
        }

        /// <summary>Allows tests or scene builders to inject references explicitly.</summary>
        public void SetReferences(PlayerRigRefs rig, TowerAnchors anchors)
        {
            playerRig = rig;
            towerAnchors = anchors;
            hasStoredNestPose = false;
            InitializeState();
        }

        private void InitializeState()
        {
            EnsureNestPoseCaptured();
            SetupScreenFader();
            SetupNestAudioListener();

            if (startAtDebugTownSpot)
            {
                PlaceAtDebugTownSpot();
            }
            else
            {
                ResetDroneToLaunch();
            }

            if (droneVisualsRoot != null)
            {
                droneVisualsRoot.SetActive(GameSignals.CurrentMode == PlayerMode.Tower);
            }
        }

        private void HandleRunStarted()
        {
            ResolveReferences();
            ResetDroneToLaunch();
            SwitchModeImmediate(PlayerMode.Tower);
        }

        private void HandleRunEnded(RunResult _)
        {
            ResolveReferences();
            if (GameSignals.CurrentMode == PlayerMode.Drone)
            {
                if (fadeDurationSeconds > 0.0001f && isActiveAndEnabled && !isTransitioning)
                {
                    transitionRoutine = StartCoroutine(FadeAndSwitchCoroutine(PlayerMode.Tower));
                }
                else
                {
                    SwitchModeImmediate(PlayerMode.Tower);
                }
            }
        }

        private IEnumerator FadeAndSwitchCoroutine(PlayerMode targetMode)
        {
            isTransitioning = true;
            SetupScreenFader();

            float duration = Mathf.Max(0.01f, fadeDurationSeconds);

            // 1. Fade to black (~0.15 s)
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (screenFader != null)
                {
                    screenFader.SetAlpha(Mathf.Clamp01(elapsed / duration));
                }

                yield return null;
            }

            if (screenFader != null)
            {
                screenFader.SetAlpha(1f);
            }

            // 2-4. Perform mode swap while fully obscured
            ApplyModeSwitch(targetMode);

            // 5. Fade back in (~0.15 s)
            elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (screenFader != null)
                {
                    screenFader.SetAlpha(1f - Mathf.Clamp01(elapsed / duration));
                }

                yield return null;
            }

            if (screenFader != null)
            {
                screenFader.SetAlpha(0f);
            }

            isTransitioning = false;
            transitionRoutine = null;
        }

        private void ApplyModeSwitch(PlayerMode targetMode)
        {
            if (targetMode == PlayerMode.Drone)
            {
                // Capture the active tower rig pose (including any startup height lift) before teleporting.
                CaptureCurrentNestPose();

                // Release held items before moving the rig so rifle/sidearm detach cleanly.
                ReleaseHeldItemsAndDisableInteractors();
                HideTowerHandsAndControllers();
                PositionRigAtDrone();

                if (droneVisualsRoot != null)
                {
                    droneVisualsRoot.SetActive(false);
                }
            }
            else
            {
                RestoreTowerPoseAndHands();

                if (droneVisualsRoot != null)
                {
                    droneVisualsRoot.SetActive(true);
                }
            }

            GameSignals.RaiseModeChanged(targetMode);

            if (nestAudioListener != null)
            {
                nestAudioListener.SyncPose();
            }
        }

        private void PositionRigAtDrone()
        {
            if (playerRig == null || playerRig.Root == null)
            {
                return;
            }

            Transform camTarget = CameraPoint;
            Quaternion targetRootRot = camTarget.rotation;

            Vector3 headLocalOffset = Vector3.zero;
            if (playerRig.Head != null)
            {
                headLocalOffset = playerRig.Root.InverseTransformPoint(playerRig.Head.position);
            }

            Vector3 targetRootPos = camTarget.position - (targetRootRot * headLocalOffset);
            playerRig.Root.SetPositionAndRotation(targetRootPos, targetRootRot);
        }

        private void RestoreTowerPoseAndHands()
        {
            if (playerRig != null && playerRig.Root != null && hasStoredNestPose)
            {
                playerRig.Root.SetPositionAndRotation(nestRootPosition, nestRootRotation);
            }

            RestoreTowerHandsAndControllers();
            RestoreTowerInteractors();
        }

        private void ReleaseHeldItemsAndDisableInteractors()
        {
            disabledTowerInteractors.Clear();
            if (playerRig == null || playerRig.Root == null)
            {
                return;
            }

            MonoBehaviour[] components = playerRig.Root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < components.Length; i++)
            {
                MonoBehaviour mb = components[i];
                if (mb is IInteractor interactor)
                {
                    interactor.Unselect();
                    if (mb.enabled)
                    {
                        mb.enabled = false;
                        disabledTowerInteractors.Add(mb);
                    }
                }
            }
        }

        private void RestoreTowerInteractors()
        {
            for (int i = 0; i < disabledTowerInteractors.Count; i++)
            {
                Behaviour b = disabledTowerInteractors[i];
                if (b != null)
                {
                    b.enabled = true;
                }
            }

            disabledTowerInteractors.Clear();
        }

        private void HideTowerHandsAndControllers()
        {
            hiddenTowerRenderers.Clear();
            if (playerRig == null || playerRig.Root == null)
            {
                return;
            }

            Renderer fadeRenderer = screenFader != null ? screenFader.FadeRenderer : null;
            Renderer[] renderers = playerRig.Root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r == fadeRenderer)
                {
                    continue;
                }

                if (r.enabled)
                {
                    r.enabled = false;
                    hiddenTowerRenderers.Add(r);
                }
            }
        }

        private void RestoreTowerHandsAndControllers()
        {
            for (int i = 0; i < hiddenTowerRenderers.Count; i++)
            {
                Renderer r = hiddenTowerRenderers[i];
                if (r != null)
                {
                    r.enabled = true;
                }
            }

            hiddenTowerRenderers.Clear();
        }

        private void CaptureCurrentNestPose()
        {
            if (GameSignals.CurrentMode != PlayerMode.Tower)
            {
                return;
            }

            if (playerRig != null && playerRig.Root != null)
            {
                nestRootPosition = playerRig.Root.position;
                nestRootRotation = playerRig.Root.rotation;
                hasStoredNestPose = true;

                if (nestAudioListener != null)
                {
                    nestAudioListener.UpdateNestAnchor(nestRootPosition, nestRootRotation);
                }
            }
        }

        private void EnsureNestPoseCaptured()
        {
            if (hasStoredNestPose)
            {
                return;
            }

            if (playerRig != null && playerRig.Root != null)
            {
                nestRootPosition = playerRig.Root.position;
                nestRootRotation = playerRig.Root.rotation;
                hasStoredNestPose = true;
            }
            else if (towerAnchors != null && towerAnchors.Nest != null)
            {
                nestRootPosition = towerAnchors.Nest.position;
                nestRootRotation = towerAnchors.Nest.rotation;
                hasStoredNestPose = true;
            }
        }

        private void SetupScreenFader()
        {
            if (screenFader == null)
            {
                screenFader = GetComponent<DroneScreenFader>();
                if (screenFader == null)
                {
                    screenFader = gameObject.AddComponent<DroneScreenFader>();
                }
            }

            if (playerRig != null && playerRig.Head != null)
            {
                screenFader.AttachToHead(playerRig.Head);
            }
        }

        private void SetupNestAudioListener()
        {
            if (nestAudioListener == null)
            {
                GameObject listenerGo = new GameObject("NestAudioListener");
                listenerGo.transform.SetParent(null, false);
                nestAudioListener = listenerGo.AddComponent<NestAudioListener>();
            }

            if (playerRig != null && hasStoredNestPose)
            {
                nestAudioListener.Configure(playerRig, nestRootPosition, nestRootRotation);
            }
        }

        private void ResolveReferences()
        {
            if (playerRig == null)
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }

            if (towerAnchors == null)
            {
                towerAnchors = FindFirstObjectByType<TowerAnchors>();
            }
        }

        private bool CanToggleInCurrentState()
        {
            RunState state = GameSignals.RunState;
            return state == RunState.Ready || state == RunState.Playing;
        }

        private bool WasTogglePressed()
        {
            if (OVRInput.GetDown(OVRInput.RawButton.Y))
            {
                return true;
            }

#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
            if (allowKeyboardYInEditor && Input.GetKeyDown(KeyCode.Y))
            {
                return true;
            }
#endif
            return false;
        }

        private void OnDestroy()
        {
            if (nestAudioListener != null)
            {
                Destroy(nestAudioListener.gameObject);
            }
        }
    }
}
