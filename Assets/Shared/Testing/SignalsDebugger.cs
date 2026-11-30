using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Scene debug helper that mirrors GameSignals state in the Inspector and raises any event or danger ramp during testing.</summary>
    public class SignalsDebugger : MonoBehaviour
    {
        private const float FootstepsThresholdSeconds = 10f;
        private const float StairsThresholdSeconds = 20f;

        [Header("Live GameSignals State (Read-Only)")]
        [SerializeField] private RunState liveRunState;
        [SerializeField] private PlayerMode liveCurrentMode;
        [SerializeField] private float liveDroneDangerSeconds;
        [SerializeField] private DangerStage liveDangerStage;
        [SerializeField] private int liveCurrentWave;
        [SerializeField] private int liveScore;
        [SerializeField] private int liveActiveEnemiesCount;

        [Header("State & Event Payloads")]
        [SerializeField] private RunState targetRunState = RunState.Playing;
        [SerializeField] private PlayerMode targetMode = PlayerMode.Drone;
        [SerializeField] private float targetDangerSeconds = 12f;
        [SerializeField] private DangerStage targetDangerStage = DangerStage.Footsteps;
        [SerializeField] private int targetWave = 1;
        [SerializeField] private int targetScore = 100;
        [SerializeField] private KillInfo debugKillInfo = new KillInfo
        {
            Weapon = WeaponType.Rifle,
            Headshot = false,
            ThroughWall = false,
            WasTagged = false,
            IsFlanker = false
        };
        [SerializeField] private TestTarget debugTarget;

        [Header("Auto Ramp Danger (0 -> Max -> 0 Loop)")]
        [SerializeField] private bool autoRampDanger;
        [SerializeField] private float autoRampMaxSeconds = 25f;
        [SerializeField] private float autoRampSpeed = 1f;

        [Header("Console Logging")]
        [SerializeField] private bool logAllEvents = true;

        private float autoRampDirection = 1f;
        private DummyEnemyInfo fallbackEnemy;

        public bool AutoRampDanger
        {
            get => autoRampDanger;
            set => autoRampDanger = value;
        }

        private void Awake()
        {
            fallbackEnemy = new DummyEnemyInfo(transform);
        }

        private void OnEnable()
        {
            GameSignals.RunStarted += OnRunStarted;
            GameSignals.RunEnded += OnRunEnded;
            GameSignals.PlayerCaught += OnPlayerCaught;
            GameSignals.WaveStarted += OnWaveStarted;
            GameSignals.WaveCleared += OnWaveCleared;
            GameSignals.EnemySpawned += OnEnemySpawned;
            GameSignals.EnemyKilled += OnEnemyKilled;
            GameSignals.EnemyTagged += OnEnemyTagged;
            GameSignals.ModeChanged += OnModeChanged;
            GameSignals.DangerStageChanged += OnDangerStageChanged;
            GameSignals.ScoreChanged += OnScoreChanged;
            RefreshLiveState();
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= OnRunStarted;
            GameSignals.RunEnded -= OnRunEnded;
            GameSignals.PlayerCaught -= OnPlayerCaught;
            GameSignals.WaveStarted -= OnWaveStarted;
            GameSignals.WaveCleared -= OnWaveCleared;
            GameSignals.EnemySpawned -= OnEnemySpawned;
            GameSignals.EnemyKilled -= OnEnemyKilled;
            GameSignals.EnemyTagged -= OnEnemyTagged;
            GameSignals.ModeChanged -= OnModeChanged;
            GameSignals.DangerStageChanged -= OnDangerStageChanged;
            GameSignals.ScoreChanged -= OnScoreChanged;
        }

        private void Update()
        {
            if (autoRampDanger)
            {
                StepAutoRampDanger(Time.deltaTime);
            }

            RefreshLiveState();
        }

        public void StepAutoRampDanger(float deltaTime)
        {
            if (autoRampMaxSeconds <= 0f || autoRampSpeed <= 0f || deltaTime <= 0f)
            {
                return;
            }

            float next = GameSignals.DroneDangerSeconds + autoRampDirection * autoRampSpeed * deltaTime;
            if (next >= autoRampMaxSeconds)
            {
                next = autoRampMaxSeconds;
                autoRampDirection = -1f;
            }
            else if (next <= 0f)
            {
                next = 0f;
                autoRampDirection = 1f;
            }

            SetDangerSeconds(next);
        }

        public void RefreshLiveState()
        {
            liveRunState = GameSignals.RunState;
            liveCurrentMode = GameSignals.CurrentMode;
            liveDroneDangerSeconds = GameSignals.DroneDangerSeconds;
            liveDangerStage = GameSignals.DangerStage;
            liveCurrentWave = GameSignals.CurrentWave;
            liveScore = GameSignals.Score;
            liveActiveEnemiesCount = GameSignals.ActiveEnemies.Count;
        }

        [ContextMenu("State/Set RunState")]
        public void ApplyRunState() => SetRunState(targetRunState);

        public void SetRunState(RunState state)
        {
            GameSignals.RunState = state;
            RefreshLiveState();
        }

        [ContextMenu("State/Set CurrentMode")]
        public void ApplyCurrentMode() => SetCurrentMode(targetMode);

        public void SetCurrentMode(PlayerMode mode)
        {
            GameSignals.RaiseModeChanged(mode);
            RefreshLiveState();
        }

        [ContextMenu("State/Set Danger Seconds")]
        public void ApplyDangerSeconds() => SetDangerSeconds(targetDangerSeconds);

        public void SetDangerSeconds(float seconds)
        {
            float clamped = Mathf.Max(0f, seconds);
            GameSignals.DroneDangerSeconds = clamped;

            DangerStage computedStage = ComputeDangerStage(clamped);
            if (computedStage != GameSignals.DangerStage)
            {
                GameSignals.RaiseDangerStageChanged(computedStage);
            }

            RefreshLiveState();
        }

        [ContextMenu("State/Set CurrentWave")]
        public void ApplyCurrentWave() => SetCurrentWave(targetWave);

        public void SetCurrentWave(int wave)
        {
            GameSignals.CurrentWave = wave;
            RefreshLiveState();
        }

        [ContextMenu("State/Set Score")]
        public void ApplyScore() => SetScore(targetScore);

        public void SetScore(int score)
        {
            GameSignals.RaiseScoreChanged(score);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise RunStarted")]
        public void TriggerRunStarted()
        {
            GameSignals.RaiseRunStarted();
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise RunEnded")]
        public void TriggerRunEnded()
        {
            RunResult result = new RunResult
            {
                Score = GameSignals.Score != 0 ? GameSignals.Score : targetScore,
                WaveReached = GameSignals.CurrentWave != 0 ? GameSignals.CurrentWave : targetWave
            };
            GameSignals.RaiseRunEnded(result);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise PlayerCaught")]
        public void TriggerPlayerCaught()
        {
            IEnemyInfo enemy = GetDebugEnemyInfo();
            GameSignals.RaisePlayerCaught(enemy);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise WaveStarted")]
        public void TriggerWaveStarted()
        {
            GameSignals.RaiseWaveStarted(targetWave);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise WaveCleared")]
        public void TriggerWaveCleared()
        {
            GameSignals.RaiseWaveCleared(targetWave);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise EnemySpawned")]
        public void TriggerEnemySpawned()
        {
            IEnemyInfo enemy = GetDebugEnemyInfo();
            GameSignals.RaiseEnemySpawned(enemy);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise EnemyKilled")]
        public void TriggerEnemyKilled()
        {
            KillInfo info = debugKillInfo;
            if (info.Position == Vector3.zero)
            {
                info.Position = debugTarget != null ? debugTarget.transform.position : transform.position;
            }

            GameSignals.RaiseEnemyKilled(info);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise EnemyTagged")]
        public void TriggerEnemyTagged()
        {
            ITaggable taggable = debugTarget != null ? (ITaggable)debugTarget : EnsureFallbackEnemy();
            GameSignals.RaiseEnemyTagged(taggable);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise ModeChanged")]
        public void TriggerModeChanged()
        {
            GameSignals.RaiseModeChanged(targetMode);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise DangerStageChanged")]
        public void TriggerDangerStageChanged()
        {
            GameSignals.RaiseDangerStageChanged(targetDangerStage);
            RefreshLiveState();
        }

        [ContextMenu("Events/Raise ScoreChanged")]
        public void TriggerScoreChanged()
        {
            GameSignals.RaiseScoreChanged(targetScore);
            RefreshLiveState();
        }

        private static DangerStage ComputeDangerStage(float seconds)
        {
            if (seconds >= StairsThresholdSeconds)
            {
                return DangerStage.Stairs;
            }

            if (seconds >= FootstepsThresholdSeconds)
            {
                return DangerStage.Footsteps;
            }

            return DangerStage.Safe;
        }

        private IEnemyInfo GetDebugEnemyInfo()
        {
            if (debugTarget != null)
            {
                return debugTarget;
            }

            return EnsureFallbackEnemy();
        }

        private DummyEnemyInfo EnsureFallbackEnemy()
        {
            if (fallbackEnemy == null)
            {
                fallbackEnemy = new DummyEnemyInfo(transform);
            }

            return fallbackEnemy;
        }

        private void OnRunStarted()
        {
            if (logAllEvents) Debug.Log("[SignalsDebugger] RunStarted");
        }

        private void OnRunEnded(RunResult result)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] RunEnded (Score={result.Score}, Wave={result.WaveReached})");
        }

        private void OnPlayerCaught(IEnemyInfo enemy)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] PlayerCaught (Enemy={(enemy?.Transform != null ? enemy.Transform.name : "null")})");
        }

        private void OnWaveStarted(int wave)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] WaveStarted ({wave})");
        }

        private void OnWaveCleared(int wave)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] WaveCleared ({wave})");
        }

        private void OnEnemySpawned(IEnemyInfo enemy)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] EnemySpawned (Active={GameSignals.ActiveEnemies.Count})");
        }

        private void OnEnemyKilled(KillInfo kill)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] EnemyKilled (Weapon={kill.Weapon}, Headshot={kill.Headshot}, ThroughWall={kill.ThroughWall}, Tagged={kill.WasTagged}, Flanker={kill.IsFlanker})");
        }

        private void OnEnemyTagged(ITaggable target)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] EnemyTagged (Target={(target != null ? target.ToString() : "null")})");
        }

        private void OnModeChanged(PlayerMode mode)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] ModeChanged ({mode})");
        }

        private void OnDangerStageChanged(DangerStage stage)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] DangerStageChanged ({stage})");
        }

        private void OnScoreChanged(int score)
        {
            if (logAllEvents) Debug.Log($"[SignalsDebugger] ScoreChanged ({score})");
        }

        private sealed class DummyEnemyInfo : IEnemyInfo, ITaggable
        {
            private static readonly Renderer[] EmptyRenderers = System.Array.Empty<Renderer>();
            private readonly Transform sourceTransform;

            public DummyEnemyInfo(Transform sourceTransform)
            {
                this.sourceTransform = sourceTransform;
            }

            public Transform Transform => sourceTransform;
            public Vector3 Velocity => Vector3.zero;
            public bool IsAlive => true;
            public bool IsOnStairs => false;
            public bool IsFlanker => false;
            public bool IsTagged { get; private set; }
            public IReadOnlyList<Renderer> Renderers => EmptyRenderers;

            public void Tag()
            {
                IsTagged = true;
            }
        }
    }
}
