using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Hidden drone-time danger meter (DRN-07).
    /// Fills at 1/s in Drone mode, drains at 2/s in Tower mode, clamps to [0, 30],
    /// and writes DroneDangerSeconds, DangerStage, and DangerStageChanged to GameSignals
    /// while RunState is Playing. Never renders any UI in the headset.
    /// </summary>
    public class DroneDangerMeter : MonoBehaviour
    {
        private const float DefaultFillRate = 1f;
        private const float DefaultDrainRate = 2f;
        private const float DefaultMaxSeconds = 30f;
        private const float DefaultFootstepsThreshold = 10f;
        private const float DefaultStairsThreshold = 20f;

        [Header("Configuration")]
        [SerializeField] private DroneDangerConfig config;

        [Header("Editor Debug Readout (Not Shown in Headset)")]
        [SerializeField] private float liveDangerSeconds;
        [SerializeField] private DangerStage liveDangerStage;
        [SerializeField] private bool yieldedToSignalsDebugger;

        private SignalsDebugger cachedDebugger;
        private bool hasSearchedDebugger;
        private bool signalsBound;

        public DroneDangerConfig Config => config;
        public float LiveDangerSeconds => liveDangerSeconds;
        public DangerStage LiveDangerStage => liveDangerStage;
        public bool YieldedToSignalsDebugger => yieldedToSignalsDebugger;

        private void OnEnable()
        {
            BindSignals();
            hasSearchedDebugger = false;
            SyncReadout();
        }

        private void OnDisable()
        {
            UnbindSignals();
        }

        private void Update()
        {
            if (IsSignalsDebuggerAutoRamping())
            {
                yieldedToSignalsDebugger = true;
                SyncReadout();
                return;
            }

            yieldedToSignalsDebugger = false;
            Tick(Time.deltaTime);
        }

        /// <summary>Subscribes to GameSignals lifecycle events (idempotent; also used by EditMode tests).</summary>
        public void BindSignals()
        {
            if (signalsBound)
            {
                return;
            }

            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
            signalsBound = true;
        }

        /// <summary>Unsubscribes from GameSignals lifecycle events.</summary>
        public void UnbindSignals()
        {
            if (!signalsBound)
            {
                return;
            }

            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
            signalsBound = false;
        }

        /// <summary>Injects a config asset (useful for deterministic EditMode/PlayMode tests).</summary>
        public void SetConfig(DroneDangerConfig dangerConfig)
        {
            config = dangerConfig;
        }

        /// <summary>
        /// Advances or drains the danger meter by deltaTime seconds while RunState is Playing.
        /// Writes GameSignals.DroneDangerSeconds and raises DangerStageChanged only on stage transitions.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || GameSignals.RunState != RunState.Playing)
            {
                SyncReadout();
                return;
            }

            float fillRate = config != null ? Mathf.Max(0f, config.fillRatePerSecond) : DefaultFillRate;
            float drainRate = config != null ? Mathf.Max(0f, config.drainRatePerSecond) : DefaultDrainRate;
            float maxSeconds = config != null ? Mathf.Max(0f, config.maxDangerSeconds) : DefaultMaxSeconds;

            float delta = GameSignals.CurrentMode == PlayerMode.Drone
                ? fillRate * deltaTime
                : -drainRate * deltaTime;

            float nextSeconds = Mathf.Clamp(GameSignals.DroneDangerSeconds + delta, 0f, maxSeconds);
            ApplyDangerSeconds(nextSeconds);
        }

        /// <summary>Resets DroneDangerSeconds to 0 and DangerStage to Safe.</summary>
        public void ResetMeter()
        {
            ApplyDangerSeconds(0f);
        }

        /// <summary>Evaluates DangerStage from seconds using the active config or default thresholds.</summary>
        public DangerStage EvaluateStage(float seconds)
        {
            if (config != null)
            {
                return config.EvaluateStage(seconds);
            }

            if (seconds >= DefaultStairsThreshold)
            {
                return DangerStage.Stairs;
            }

            if (seconds >= DefaultFootstepsThreshold)
            {
                return DangerStage.Footsteps;
            }

            return DangerStage.Safe;
        }

        private void ApplyDangerSeconds(float seconds)
        {
            float maxSeconds = config != null ? Mathf.Max(0f, config.maxDangerSeconds) : DefaultMaxSeconds;
            float clamped = Mathf.Clamp(seconds, 0f, maxSeconds);
            GameSignals.DroneDangerSeconds = clamped;

            DangerStage nextStage = EvaluateStage(clamped);
            if (nextStage != GameSignals.DangerStage)
            {
                GameSignals.RaiseDangerStageChanged(nextStage);
            }

            SyncReadout();
        }

        private void HandleRunStarted()
        {
            ResetMeter();
        }

        private void HandleRunEnded(RunResult _)
        {
            ResetMeter();
        }

        private bool IsSignalsDebuggerAutoRamping()
        {
            if (!hasSearchedDebugger || cachedDebugger == null)
            {
                cachedDebugger = FindFirstObjectByType<SignalsDebugger>();
                hasSearchedDebugger = true;
            }

            return cachedDebugger != null && cachedDebugger.isActiveAndEnabled && cachedDebugger.AutoRampDanger;
        }

        private void SyncReadout()
        {
            liveDangerSeconds = GameSignals.DroneDangerSeconds;
            liveDangerStage = GameSignals.DangerStage;
        }
    }
}
