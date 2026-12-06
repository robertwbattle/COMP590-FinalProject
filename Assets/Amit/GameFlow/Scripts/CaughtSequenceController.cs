using BlindSpot.Haptics;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.GameFlow
{
    /// <summary>
    /// Plays the ~1.2 s grab-from-behind sequence on PlayerCaught before the game-over panel appears:
    /// close breath + footsteps spatialized right behind the head, sharp grab/hit, strong two-hand
    /// rumble through HapticsArbitrator, and a hard cut to black. Never moves or rotates the camera.
    /// </summary>
    public class CaughtSequenceController : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private RunScreensController runScreens;
        [SerializeField] private PlayerRigRefs playerRig;

        [Header("Audio")]
        [SerializeField] private AudioMixerGroup enemiesMixerGroup;
        [SerializeField] private AudioSource behindHeadBreathSource;
        [SerializeField] private AudioSource behindHeadActionSource;
        [SerializeField] private AudioClip closeBreathClip;
        [SerializeField] private AudioClip closeFootstepClip;
        [SerializeField] private AudioClip grabHitClip;
        [SerializeField, Range(0f, 1f)] private float breathVolume = 0.92f;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.95f;
        [SerializeField, Range(0f, 1f)] private float grabHitVolume = 1.0f;

        [Header("Timeline (Seconds)")]
        [SerializeField] private float totalDurationSeconds = 1.2f;
        [SerializeField] private float firstFootstepTime = 0.08f;
        [SerializeField] private float secondFootstepTime = 0.34f;
        [SerializeField] private float grabHitTime = 0.56f;
        [SerializeField] private float blackCutTime = 0.60f;

        [Header("Behind-Head Offsets (Meters)")]
        [SerializeField] private float breathBackDistance = 0.55f;
        [SerializeField] private float firstStepBackDistance = 0.72f;
        [SerializeField] private float secondStepBackDistance = 0.38f;
        [SerializeField] private float grabBackDistance = 0.24f;
        [SerializeField] private float footstepVerticalOffset = -1.20f;
        [SerializeField] private float stepLateralOffset = 0.14f;

        [Header("Haptics (via HapticsArbitrator)")]
        [SerializeField] private HapticPriority rumblePriority = HapticPriority.WeaponRecoil;
        [SerializeField, Range(0f, 1f)] private float rumbleFrequency = 0.85f;
        [SerializeField, Range(0f, 1f)] private float rumbleAmplitude = 1.0f;
        [SerializeField] private float rumbleDurationSeconds = 0.38f;

        [Header("Black Cut Overlay")]
        [SerializeField] private Material blackCutMaterial;
        [SerializeField] private float quadDistanceFromHead = 0.20f;
        [SerializeField] private float quadScale = 2.0f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private GameObject blackCutQuad;
        private MeshRenderer blackCutRenderer;
        private Material runtimeBlackMaterial;

        private bool isBound;
        private bool isPlayingSequence;
        private float elapsedSeconds;
        private bool breathPlayed;
        private int footstepsPlayed;
        private bool grabHitPlayed;
        private bool rumbleTriggered;
        private bool isBlackCutActive;
        private Vector3 lastBreathWorldPosition;
        private Vector3 lastActionWorldPosition;

        public bool IsSequencePlaying => isPlayingSequence;
        public float ElapsedSeconds => elapsedSeconds;
        public float TotalDurationSeconds => totalDurationSeconds;
        public bool BreathPlayed => breathPlayed;
        public int FootstepsPlayed => footstepsPlayed;
        public bool GrabHitPlayed => grabHitPlayed;
        public bool RumbleTriggered => rumbleTriggered;
        public bool IsBlackCutActive => isBlackCutActive;
        public Vector3 LastBreathWorldPosition => lastBreathWorldPosition;
        public Vector3 LastActionWorldPosition => lastActionWorldPosition;
        public AudioSource BehindHeadBreathSource => behindHeadBreathSource;
        public AudioSource BehindHeadActionSource => behindHeadActionSource;
        public AudioMixerGroup EnemiesMixerGroup => enemiesMixerGroup;
        public Renderer BlackCutRenderer => blackCutRenderer;
        public AudioClip CloseBreathClip => closeBreathClip;
        public AudioClip CloseFootstepClip => closeFootstepClip;
        public AudioClip GrabHitClip => grabHitClip;

        private void Awake()
        {
            ResolveDependencies();
            EnsureAudioSources();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            BindSignals();
        }

        private void OnDisable()
        {
            UnbindSignals();
            CancelAndReset(clearPanelSuppression: true);
        }

        private void OnDestroy()
        {
            CancelAndReset(clearPanelSuppression: false);

            if (blackCutQuad != null)
            {
                Destroy(blackCutQuad);
                blackCutQuad = null;
            }

            if (runtimeBlackMaterial != null)
            {
                Destroy(runtimeBlackMaterial);
                runtimeBlackMaterial = null;
            }
        }

        private void Update()
        {
            if (!isPlayingSequence)
            {
                return;
            }

            StepSequence(Time.unscaledDeltaTime);
        }

        public void SetDependencies(RunScreensController screens, PlayerRigRefs rig)
        {
            runScreens = screens;
            playerRig = rig;
        }

        public void BindSignals()
        {
            if (isBound)
            {
                return;
            }

            isBound = true;
            GameSignals.RunStarted += HandleRunStarted;
        }

        public void UnbindSignals()
        {
            if (!isBound)
            {
                return;
            }

            isBound = false;
            GameSignals.RunStarted -= HandleRunStarted;
        }

        /// <summary>Begins the ~1.2 s grab-from-behind sequence and suppresses the game-over panel until it finishes.</summary>
        public void BeginCaughtSequence(IEnemyInfo enemy)
        {
            ResolveDependencies();
            EnsureAudioSources();
            EnsureBlackCutQuad();

            isPlayingSequence = true;
            elapsedSeconds = 0f;
            breathPlayed = false;
            footstepsPlayed = 0;
            grabHitPlayed = false;
            rumbleTriggered = false;
            SetBlackCutActive(false);

            if (runScreens != null)
            {
                runScreens.SetGameOverPanelSuppressed(true);
            }

            TriggerBreathBehindHead();
            EvaluateTimeline();
        }

        /// <summary>Advances the active sequence by deltaTime seconds (used by Update and deterministic tests).</summary>
        public void StepSequence(float deltaTime)
        {
            if (!isPlayingSequence)
            {
                return;
            }

            if (deltaTime > 0f)
            {
                elapsedSeconds += deltaTime;
            }

            if (behindHeadBreathSource != null && behindHeadBreathSource.isPlaying)
            {
                PositionBehindListener(behindHeadBreathSource.transform, breathBackDistance, 0f, -0.04f);
                lastBreathWorldPosition = behindHeadBreathSource.transform.position;
            }

            EvaluateTimeline();
        }

        /// <summary>Immediately stops audio, haptics, and black overlay so nothing leaks into a restarted run.</summary>
        public void CancelAndReset(bool clearPanelSuppression = true)
        {
            isPlayingSequence = false;
            elapsedSeconds = 0f;

            if (behindHeadBreathSource != null)
            {
                behindHeadBreathSource.Stop();
            }

            if (behindHeadActionSource != null)
            {
                behindHeadActionSource.Stop();
            }

            HapticsArbitrator.StopAllImmediate();
            SetBlackCutActive(false);

            if (clearPanelSuppression && runScreens != null)
            {
                runScreens.SetGameOverPanelSuppressed(false);
            }
        }

        private void HandleRunStarted()
        {
            breathPlayed = false;
            footstepsPlayed = 0;
            grabHitPlayed = false;
            rumbleTriggered = false;
            CancelAndReset(clearPanelSuppression: true);
        }

        private void EvaluateTimeline()
        {
            if (footstepsPlayed == 0 && elapsedSeconds >= firstFootstepTime)
            {
                PlayFootstepBehindHead(firstStepBackDistance, -stepLateralOffset, 0.94f);
                footstepsPlayed = 1;
            }

            if (footstepsPlayed == 1 && elapsedSeconds >= secondFootstepTime)
            {
                PlayFootstepBehindHead(secondStepBackDistance, stepLateralOffset, 1.03f);
                footstepsPlayed = 2;
            }

            if (!grabHitPlayed && elapsedSeconds >= grabHitTime)
            {
                TriggerGrabHitAndRumble();
            }

            if (!isBlackCutActive && elapsedSeconds >= blackCutTime && elapsedSeconds < totalDurationSeconds)
            {
                SetBlackCutActive(true);
            }

            if (elapsedSeconds >= totalDurationSeconds)
            {
                CompleteSequence();
            }
        }

        private void TriggerBreathBehindHead()
        {
            breathPlayed = true;
            if (behindHeadBreathSource == null)
            {
                return;
            }

            PositionBehindListener(behindHeadBreathSource.transform, breathBackDistance, 0f, -0.04f);
            lastBreathWorldPosition = behindHeadBreathSource.transform.position;

            if (closeBreathClip != null)
            {
                behindHeadBreathSource.Stop();
                behindHeadBreathSource.clip = closeBreathClip;
                behindHeadBreathSource.pitch = 1f;
                behindHeadBreathSource.volume = breathVolume;
                behindHeadBreathSource.Play();
            }
        }

        private void PlayFootstepBehindHead(float backDistance, float lateralOffset, float pitch)
        {
            if (behindHeadActionSource == null)
            {
                return;
            }

            PositionBehindListener(behindHeadActionSource.transform, backDistance, lateralOffset, footstepVerticalOffset);
            lastActionWorldPosition = behindHeadActionSource.transform.position;

            if (closeFootstepClip != null)
            {
                behindHeadActionSource.pitch = pitch;
                behindHeadActionSource.PlayOneShot(closeFootstepClip, footstepVolume);
            }
        }

        private void TriggerGrabHitAndRumble()
        {
            grabHitPlayed = true;

            if (behindHeadActionSource != null)
            {
                PositionBehindListener(behindHeadActionSource.transform, grabBackDistance, 0f, -0.10f);
                lastActionWorldPosition = behindHeadActionSource.transform.position;

                if (grabHitClip != null)
                {
                    behindHeadActionSource.pitch = 1f;
                    behindHeadActionSource.PlayOneShot(grabHitClip, grabHitVolume);
                }
            }

            rumbleTriggered = HapticsArbitrator.TryPlayPulse(
                HapticHand.Both,
                rumblePriority,
                rumbleFrequency,
                rumbleAmplitude,
                rumbleDurationSeconds);
        }

        private void CompleteSequence()
        {
            isPlayingSequence = false;
            SetBlackCutActive(false);

            if (runScreens != null)
            {
                runScreens.SetGameOverPanelSuppressed(false);
            }
        }

        private void SetBlackCutActive(bool active)
        {
            isBlackCutActive = active;

            if (active)
            {
                EnsureBlackCutQuad();
            }

            if (blackCutRenderer == null)
            {
                return;
            }

            if (runtimeBlackMaterial != null)
            {
                Color c = active ? Color.black : new Color(0f, 0f, 0f, 0f);
                if (runtimeBlackMaterial.HasProperty(ColorId))
                {
                    runtimeBlackMaterial.SetColor(ColorId, c);
                }

                if (runtimeBlackMaterial.HasProperty(BaseColorId))
                {
                    runtimeBlackMaterial.SetColor(BaseColorId, c);
                }
            }

            blackCutRenderer.enabled = active;
        }

        private void EnsureBlackCutQuad()
        {
            Transform head = ResolveHeadTransform();
            if (head == null)
            {
                return;
            }

            if (blackCutQuad == null)
            {
                blackCutQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                blackCutQuad.name = "CaughtBlackCutQuad";

                Collider col = blackCutQuad.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                blackCutRenderer = blackCutQuad.GetComponent<MeshRenderer>();
                blackCutRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                blackCutRenderer.receiveShadows = false;
                blackCutRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                blackCutRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                if (blackCutMaterial != null)
                {
                    runtimeBlackMaterial = new Material(blackCutMaterial);
                }
                else
                {
                    Shader shader = Shader.Find("BlindSpot/CaughtBlackCutOverlay");
                    if (shader == null)
                    {
                        shader = Shader.Find("Universal Render Pipeline/Unlit");
                    }

                    if (shader != null)
                    {
                        runtimeBlackMaterial = new Material(shader);
                    }
                }

                if (runtimeBlackMaterial != null)
                {
                    blackCutRenderer.sharedMaterial = runtimeBlackMaterial;
                }

                blackCutRenderer.enabled = false;
            }

            if (blackCutQuad.transform.parent != head)
            {
                blackCutQuad.transform.SetParent(head, false);
            }

            blackCutQuad.transform.localPosition = new Vector3(0f, 0f, quadDistanceFromHead);
            blackCutQuad.transform.localRotation = Quaternion.identity;
            blackCutQuad.transform.localScale = new Vector3(quadScale, quadScale, 1f);
        }

        private void EnsureAudioSources()
        {
            if (behindHeadBreathSource == null)
            {
                behindHeadBreathSource = CreateSpatialSource("BehindHeadBreathSource");
            }

            if (behindHeadActionSource == null)
            {
                behindHeadActionSource = CreateSpatialSource("BehindHeadActionSource");
            }

            ConfigureSpatialSource(behindHeadBreathSource);
            ConfigureSpatialSource(behindHeadActionSource);
        }

        private AudioSource CreateSpatialSource(string childName)
        {
            Transform existing = transform.Find(childName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
            go.transform.SetParent(transform, false);

            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null)
            {
                src = go.AddComponent<AudioSource>();
            }

            if (go.GetComponent<MetaXRAudioSource>() == null)
            {
                go.AddComponent<MetaXRAudioSource>();
            }

            return src;
        }

        private void ConfigureSpatialSource(AudioSource src)
        {
            if (src == null)
            {
                return;
            }

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.spatialize = true;
            src.spatializePostEffects = true;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 0.35f;
            src.maxDistance = 8f;
            src.dopplerLevel = 0f;
            src.priority = 32;

            if (enemiesMixerGroup != null)
            {
                src.outputAudioMixerGroup = enemiesMixerGroup;
            }

            MetaXRAudioSource meta = src.GetComponent<MetaXRAudioSource>();
            if (meta != null)
            {
                meta.EnableSpatialization = true;
            }
        }

        private void PositionBehindListener(Transform sourceTransform, float backDistance, float lateralOffset, float verticalOffset)
        {
            Transform listener = ResolveActiveListenerTransform();
            Vector3 flatForward = Vector3.ProjectOnPlane(listener.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            else
            {
                flatForward.Normalize();
            }

            Vector3 right = Vector3.Cross(Vector3.up, flatForward).normalized;
            sourceTransform.position = listener.position
                - flatForward * backDistance
                + right * lateralOffset
                + Vector3.up * verticalOffset;
        }

        private Transform ResolveActiveListenerTransform()
        {
            AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                AudioListener listener = listeners[i];
                if (listener != null && listener.isActiveAndEnabled && listener.gameObject.activeInHierarchy)
                {
                    return listener.transform;
                }
            }

            Transform head = ResolveHeadTransform();
            return head != null ? head : transform;
        }

        private Transform ResolveHeadTransform()
        {
            if (playerRig == null)
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }

            if (playerRig != null && playerRig.Head != null)
            {
                return playerRig.Head;
            }

            Camera mainCam = Camera.main;
            return mainCam != null ? mainCam.transform : null;
        }

        private void ResolveDependencies()
        {
            if (runScreens == null)
            {
                RunFlowController flow = GetComponentInParent<RunFlowController>();
                if (flow != null)
                {
                    runScreens = flow.GetComponentInChildren<RunScreensController>(true);
                }
                else
                {
                    runScreens = FindFirstObjectByType<RunScreensController>();
                }
            }

            if (playerRig == null)
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }
        }
    }
}
