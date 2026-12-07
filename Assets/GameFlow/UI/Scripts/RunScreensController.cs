using BlindSpot.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlindSpot.GameFlow
{
    /// <summary>Controls the world-space Start (Ready) and Game-Over (GameOver) panels on GameFlow. Both hide during Playing.</summary>
    public class RunScreensController : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private RunFlowController runFlow;
        [SerializeField] private ScoreKeeper scoreKeeper;

        [Header("Canvas Root")]
        [SerializeField] private GameObject canvasRoot;

        [Header("Start Panel")]
        [SerializeField] private GameObject startPanelRoot;
        [SerializeField] private Button startButton;

        [Header("Game-Over Panel")]
        [SerializeField] private GameObject gameOverPanelRoot;
        [SerializeField] private TMP_Text finalScoreText;
        [SerializeField] private TMP_Text waveReachedText;
        [SerializeField] private TMP_Text bestScoreText;
        [SerializeField] private GameObject newBestHighlight;
        [SerializeField] private Button restartButton;

        private bool isBound;
        private bool suppressGameOverPanel;
        private ScoreKeeper boundScoreKeeper;

        public GameObject CanvasRoot => canvasRoot;
        public GameObject StartPanelRoot => startPanelRoot;
        public GameObject GameOverPanelRoot => gameOverPanelRoot;
        public Button StartButton => startButton;
        public Button RestartButton => restartButton;
        public TMP_Text FinalScoreText => finalScoreText;
        public TMP_Text WaveReachedText => waveReachedText;
        public TMP_Text BestScoreText => bestScoreText;
        public GameObject NewBestHighlight => newBestHighlight;
        public bool IsGameOverPanelSuppressed => suppressGameOverPanel;

        private void Awake()
        {
            ResolveDependencies();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            BindSignals();
            RefreshVisibility(runFlow != null ? runFlow.CurrentState : GameSignals.RunState);
        }

        private void OnDisable()
        {
            UnbindSignals();
        }

        public void BindSignals()
        {
            ResolveDependencies();
            if (isBound)
            {
                return;
            }

            isBound = true;
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;

            if (scoreKeeper != null)
            {
                boundScoreKeeper = scoreKeeper;
                boundScoreKeeper.RunResultEvaluated += HandleRunResultEvaluated;
            }

            if (startButton != null)
            {
                startButton.onClick.AddListener(HandleStartOrRestartClicked);
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(HandleStartOrRestartClicked);
            }

            RefreshVisibility(runFlow != null ? runFlow.CurrentState : GameSignals.RunState);
        }

        public void UnbindSignals()
        {
            if (!isBound)
            {
                return;
            }

            isBound = false;
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;

            if (boundScoreKeeper != null)
            {
                boundScoreKeeper.RunResultEvaluated -= HandleRunResultEvaluated;
                boundScoreKeeper = null;
            }

            if (startButton != null)
            {
                startButton.onClick.RemoveListener(HandleStartOrRestartClicked);
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(HandleStartOrRestartClicked);
            }
        }

        /// <summary>Temporarily suppresses the game-over panel (used while the caught sequence plays before revealing Game Over).</summary>
        public void SetGameOverPanelSuppressed(bool suppressed)
        {
            if (suppressGameOverPanel == suppressed)
            {
                return;
            }

            suppressGameOverPanel = suppressed;
            RefreshVisibility(runFlow != null ? runFlow.CurrentState : GameSignals.RunState);
        }

        public void RefreshVisibility(RunState state)
        {
            bool showGameOver = state == RunState.GameOver && !suppressGameOverPanel;
            bool showAny = state == RunState.Ready || showGameOver;

            if (canvasRoot != null)
            {
                canvasRoot.SetActive(showAny);
            }

            if (startPanelRoot != null)
            {
                startPanelRoot.SetActive(state == RunState.Ready);
            }

            if (gameOverPanelRoot != null)
            {
                gameOverPanelRoot.SetActive(showGameOver);
            }
        }

        private void HandleStartOrRestartClicked()
        {
            ResolveDependencies();
            if (runFlow != null)
            {
                runFlow.StartRun();
            }
        }

        private void HandleRunStarted()
        {
            suppressGameOverPanel = false;
            RefreshVisibility(RunState.Playing);
        }

        private void HandleRunEnded(RunResult result)
        {
            ResolveDependencies();

            int bestScore = scoreKeeper != null
                ? Mathf.Max(scoreKeeper.BestScore, result.Score)
                : result.Score;

            bool isNewBest = scoreKeeper != null && scoreKeeper.IsNewBest;
            ApplyGameOverStats(result, bestScore, isNewBest);
            RefreshVisibility(RunState.GameOver);
        }

        private void HandleRunResultEvaluated(RunResult result, int bestScore, bool isNewBest)
        {
            ApplyGameOverStats(result, bestScore, isNewBest);
            RefreshVisibility(RunState.GameOver);
        }

        private void ApplyGameOverStats(RunResult result, int bestScore, bool isNewBest)
        {
            if (finalScoreText != null)
            {
                finalScoreText.text = $"SCORE: {result.Score}";
            }

            if (waveReachedText != null)
            {
                waveReachedText.text = $"WAVE REACHED: {result.WaveReached}";
            }

            if (bestScoreText != null)
            {
                bestScoreText.text = $"BEST SCORE: {bestScore}";
            }

            if (newBestHighlight != null)
            {
                newBestHighlight.SetActive(isNewBest);
            }
        }

        private void ResolveDependencies()
        {
            if (runFlow == null)
            {
                runFlow = GetComponentInParent<RunFlowController>();
            }

            if (scoreKeeper == null && runFlow != null)
            {
                scoreKeeper = runFlow.GetComponentInChildren<ScoreKeeper>(true);
            }
        }
    }
}
