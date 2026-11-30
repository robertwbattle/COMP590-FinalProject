using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Central static event bus and shared state; each field has one owning writer track and may be read by any system.</summary>
    public static class GameSignals
    {
        private static readonly List<IEnemyInfo> activeEnemies = new List<IEnemyInfo>();

        // Events
        public static event Action RunStarted;
        public static event Action<RunResult> RunEnded;
        public static event Action<IEnemyInfo> PlayerCaught;
        public static event Action<int> WaveStarted;
        public static event Action<int> WaveCleared;
        public static event Action<IEnemyInfo> EnemySpawned;
        public static event Action<KillInfo> EnemyKilled;
        public static event Action<ITaggable> EnemyTagged;
        public static event Action<PlayerMode> ModeChanged;
        public static event Action<DangerStage> DangerStageChanged;
        public static event Action<int> ScoreChanged;

        // State
        public static RunState RunState { get; set; } = RunState.Ready;
        public static PlayerMode CurrentMode { get; set; } = PlayerMode.Tower;
        public static float DroneDangerSeconds { get; set; }
        public static DangerStage DangerStage { get; set; } = DangerStage.Safe;
        public static int CurrentWave { get; set; }
        public static int Score { get; set; }
        public static IReadOnlyList<IEnemyInfo> ActiveEnemies => activeEnemies;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            RunStarted = null;
            RunEnded = null;
            PlayerCaught = null;
            WaveStarted = null;
            WaveCleared = null;
            EnemySpawned = null;
            EnemyKilled = null;
            EnemyTagged = null;
            ModeChanged = null;
            DangerStageChanged = null;
            ScoreChanged = null;

            RunState = RunState.Ready;
            CurrentMode = PlayerMode.Tower;
            DroneDangerSeconds = 0f;
            DangerStage = DangerStage.Safe;
            CurrentWave = 0;
            Score = 0;
            activeEnemies.Clear();
        }

        public static void Register(IEnemyInfo enemy)
        {
            if (enemy != null && !activeEnemies.Contains(enemy))
            {
                activeEnemies.Add(enemy);
            }
        }

        public static void Unregister(IEnemyInfo enemy)
        {
            if (enemy != null)
            {
                activeEnemies.Remove(enemy);
            }
        }

        public static void RaiseRunStarted()
        {
            RunStarted?.Invoke();
        }

        public static void RaiseRunEnded(RunResult result)
        {
            RunEnded?.Invoke(result);
        }

        public static void RaisePlayerCaught(IEnemyInfo enemy)
        {
            PlayerCaught?.Invoke(enemy);
        }

        public static void RaiseWaveStarted(int wave)
        {
            CurrentWave = wave;
            WaveStarted?.Invoke(wave);
        }

        public static void RaiseWaveCleared(int wave)
        {
            WaveCleared?.Invoke(wave);
        }

        public static void RaiseEnemySpawned(IEnemyInfo enemy)
        {
            EnemySpawned?.Invoke(enemy);
        }

        public static void RaiseEnemyKilled(KillInfo kill)
        {
            EnemyKilled?.Invoke(kill);
        }

        public static void RaiseEnemyTagged(ITaggable target)
        {
            EnemyTagged?.Invoke(target);
        }

        public static void RaiseModeChanged(PlayerMode mode)
        {
            CurrentMode = mode;
            ModeChanged?.Invoke(mode);
        }

        public static void RaiseDangerStageChanged(DangerStage stage)
        {
            DangerStage = stage;
            DangerStageChanged?.Invoke(stage);
        }

        public static void RaiseScoreChanged(int score)
        {
            Score = score;
            ScoreChanged?.Invoke(score);
        }
    }
}
