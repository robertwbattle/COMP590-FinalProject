using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.GameFlow
{
    /// <summary>Owns GameSignals.RunState transitions: Ready -> Playing -> GameOver -> Playing.</summary>
    public class RunFlowController : MonoBehaviour
    {
        [SerializeField] private CaughtSequenceController caughtSequence;

        private RunState currentState = RunState.Ready;
        private RunResult lastRunResult;
        private bool isBound;

        public RunState CurrentState => currentState;
        public RunResult LastRunResult => lastRunResult;
        public CaughtSequenceController CaughtSequence => caughtSequence;

        private void Awake()
        {
            ResetToReady();
        }

        private void OnEnable()
        {
            BindSignals();
        }

        private void OnDisable()
        {
            UnbindSignals();
        }

        /// <summary>Resets local and shared run state to Ready.</summary>
        public void ResetToReady()
        {
            currentState = RunState.Ready;
            GameSignals.RunState = RunState.Ready;
        }

        /// <summary>Subscribes to GameSignals (idempotent; called automatically in OnEnable, or manually in EditMode tests).</summary>
        public void BindSignals()
        {
            if (!isBound)
            {
                isBound = true;
                GameSignals.PlayerCaught += HandlePlayerCaught;
            }

            GameSignals.RunState = currentState;
        }

        /// <summary>Unsubscribes from GameSignals (idempotent; called automatically in OnDisable, or manually in EditMode tests).</summary>
        public void UnbindSignals()
        {
            if (isBound)
            {
                isBound = false;
                GameSignals.PlayerCaught -= HandlePlayerCaught;
            }
        }

        /// <summary>Starts or restarts a run when in Ready or GameOver. Ignored while already Playing.</summary>
        public bool StartRun()
        {
            if (currentState != RunState.Ready && currentState != RunState.GameOver)
            {
                return false;
            }

            currentState = RunState.Playing;
            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            return true;
        }

        [ContextMenu("Start Run")]
        private void StartRunFromContextMenu()
        {
            StartRun();
        }

        private void HandlePlayerCaught(IEnemyInfo enemy)
        {
            if (currentState != RunState.Playing)
            {
                return;
            }

            currentState = RunState.GameOver;
            GameSignals.RunState = RunState.GameOver;

            RunResult result = new RunResult
            {
                Score = GameSignals.Score,
                WaveReached = GameSignals.CurrentWave
            };

            lastRunResult = result;

            if (Application.isPlaying)
            {
                CaughtSequenceController sequence = caughtSequence != null
                    ? caughtSequence
                    : GetComponentInChildren<CaughtSequenceController>(true);
                if (sequence != null && sequence.isActiveAndEnabled)
                {
                    sequence.BeginCaughtSequence(enemy);
                }
            }

            GameSignals.RaiseRunEnded(result);
        }
    }
}
