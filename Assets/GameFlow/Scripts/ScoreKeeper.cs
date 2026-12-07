using System;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.GameFlow
{
    /// <summary>Converts EnemyKilled signals into GameSignals.Score while Playing and persists best score via PlayerPrefs.</summary>
    public class ScoreKeeper : MonoBehaviour
    {
        public const string DefaultBestScoreKey = "BlindSpot.BestScore";

        [SerializeField] private ScoreTable scoreTable;
        [SerializeField] private string bestScorePrefsKey = DefaultBestScoreKey;

        private bool isBound;
        private int currentScore;
        private int bestScore;
        private bool isNewBest;

        /// <summary>Raised after RunEnded has updated BestScore and IsNewBest, regardless of listener registration order.</summary>
        public event Action<RunResult, int, bool> RunResultEvaluated;

        public ScoreTable ScoreTable
        {
            get => scoreTable;
            set => scoreTable = value;
        }

        public int CurrentScore => currentScore;
        public int BestScore => bestScore;
        public bool IsNewBest => isNewBest;

        public string BestScorePrefsKey =>
            string.IsNullOrEmpty(bestScorePrefsKey) ? DefaultBestScoreKey : bestScorePrefsKey;

        private void Awake()
        {
            LoadBestScore();
        }

        private void OnEnable()
        {
            LoadBestScore();
            BindSignals();
        }

        private void OnDisable()
        {
            UnbindSignals();
        }

        /// <summary>Overrides the PlayerPrefs key (useful for isolated tests).</summary>
        public void SetBestScorePrefsKey(string key)
        {
            bestScorePrefsKey = string.IsNullOrEmpty(key) ? DefaultBestScoreKey : key;
            LoadBestScore();
        }

        /// <summary>Loads the stored best score from PlayerPrefs.</summary>
        public void LoadBestScore()
        {
            bestScore = PlayerPrefs.GetInt(BestScorePrefsKey, 0);
        }

        /// <summary>Subscribes to GameSignals (idempotent; called in OnEnable or directly in EditMode tests).</summary>
        public void BindSignals()
        {
            if (isBound)
            {
                return;
            }

            isBound = true;
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.EnemyKilled += HandleEnemyKilled;
            GameSignals.RunEnded += HandleRunEnded;
        }

        /// <summary>Unsubscribes from GameSignals (idempotent; called in OnDisable or directly in EditMode tests).</summary>
        public void UnbindSignals()
        {
            if (!isBound)
            {
                return;
            }

            isBound = false;
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.EnemyKilled -= HandleEnemyKilled;
            GameSignals.RunEnded -= HandleRunEnded;
        }

        private void HandleRunStarted()
        {
            currentScore = 0;
            isNewBest = false;
            GameSignals.RaiseScoreChanged(0);
        }

        private void HandleEnemyKilled(KillInfo kill)
        {
            if (GameSignals.RunState != RunState.Playing)
            {
                return;
            }

            int points = scoreTable != null
                ? scoreTable.Evaluate(kill)
                : ScoreTable.EvaluateDefault(kill);

            if (points <= 0)
            {
                return;
            }

            currentScore += points;
            GameSignals.RaiseScoreChanged(currentScore);
        }

        private void HandleRunEnded(RunResult result)
        {
            LoadBestScore();

            int finalScore = result.Score;
            if (finalScore > bestScore)
            {
                bestScore = finalScore;
                isNewBest = true;
                PlayerPrefs.SetInt(BestScorePrefsKey, bestScore);
                PlayerPrefs.Save();
            }
            else
            {
                isNewBest = false;
            }

            RunResultEvaluated?.Invoke(result, bestScore, isNewBest);
        }
    }
}
