using BlindSpot.Shared;
using TMPro;
using UnityEngine;

namespace BlindSpot.GameFlow
{
    /// <summary>
    /// World-space in-game HUD (score + wave near the rifle) and 2 s "WAVE N" cue with audio.
    /// Visible only during Playing in Tower mode; wave cue audio plays in Drone mode too.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        [Header("HUD Panel (near rifle)")]
        [SerializeField] private GameObject hudVisualRoot;
        [SerializeField] private TMP_Text scoreValueText;
        [SerializeField] private TMP_Text waveValueText;

        [Header("Wave Cue")]
        [SerializeField] private GameObject waveCueVisualRoot;
        [SerializeField] private CanvasGroup waveCueCanvasGroup;
        [SerializeField] private TMP_Text waveCueText;
        [SerializeField] private AudioSource waveCueAudioSource;
        [SerializeField] private AudioClip waveCueClip;
        [SerializeField] private float waveCueHoldSeconds = 1.2f;
        [SerializeField] private float waveCueFadeSeconds = 0.8f;

        private bool isBound;
        private float waveCueElapsed = -1f;
        private int waveCueAudioPlayCount;

        public GameObject HudVisualRoot => hudVisualRoot;
        public TMP_Text ScoreValueText => scoreValueText;
        public TMP_Text WaveValueText => waveValueText;
        public GameObject WaveCueVisualRoot => waveCueVisualRoot;
        public CanvasGroup WaveCueCanvasGroup => waveCueCanvasGroup;
        public TMP_Text WaveCueText => waveCueText;
        public AudioSource WaveCueAudioSource => waveCueAudioSource;
        public AudioClip WaveCueClip => waveCueClip;
        public bool IsWaveCueActive => waveCueElapsed >= 0f;
        public int WaveCueAudioPlayCount => waveCueAudioPlayCount;
        public float TotalWaveCueDuration => Mathf.Max(0.01f, waveCueHoldSeconds + waveCueFadeSeconds);

        private void OnEnable()
        {
            BindSignals();
        }

        private void OnDisable()
        {
            UnbindSignals();
        }

        private void Update()
        {
            if (waveCueElapsed >= 0f)
            {
                TickWaveCue(Time.unscaledDeltaTime);
            }
        }

        public void BindSignals()
        {
            if (isBound)
            {
                return;
            }

            isBound = true;
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
            GameSignals.ScoreChanged += HandleScoreChanged;
            GameSignals.WaveStarted += HandleWaveStarted;
            GameSignals.ModeChanged += HandleModeChanged;

            SyncFromSignals();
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
            GameSignals.ScoreChanged -= HandleScoreChanged;
            GameSignals.WaveStarted -= HandleWaveStarted;
            GameSignals.ModeChanged -= HandleModeChanged;
        }

        public void SyncFromSignals()
        {
            UpdateScoreDisplay(GameSignals.Score);
            UpdateWaveDisplay(GameSignals.CurrentWave);
            RefreshVisibility();
        }

        public void TickWaveCue(float deltaTime)
        {
            if (waveCueElapsed < 0f)
            {
                return;
            }

            waveCueElapsed += Mathf.Max(0f, deltaTime);
            float totalDuration = TotalWaveCueDuration;
            if (waveCueElapsed >= totalDuration)
            {
                HideWaveCueImmediate();
                return;
            }

            float alpha = 1f;
            if (waveCueElapsed > waveCueHoldSeconds && waveCueFadeSeconds > 0f)
            {
                float fadeT = (waveCueElapsed - waveCueHoldSeconds) / waveCueFadeSeconds;
                alpha = Mathf.Clamp01(1f - fadeT);
            }

            if (waveCueCanvasGroup != null)
            {
                waveCueCanvasGroup.alpha = alpha;
            }

            RefreshWaveCueVisibility();
        }

        private void HandleRunStarted()
        {
            UpdateScoreDisplay(GameSignals.Score);
            UpdateWaveDisplay(GameSignals.CurrentWave > 0 ? GameSignals.CurrentWave : 1);
            HideWaveCueImmediate();
            RefreshVisibility();
        }

        private void HandleRunEnded(RunResult _)
        {
            HideWaveCueImmediate();
            RefreshVisibility();
        }

        private void HandleScoreChanged(int score)
        {
            UpdateScoreDisplay(score);
        }

        private void HandleWaveStarted(int wave)
        {
            UpdateWaveDisplay(wave);

            if (GameSignals.RunState != RunState.Playing)
            {
                return;
            }

            if (waveCueText != null)
            {
                waveCueText.text = $"WAVE {wave}";
            }

            waveCueElapsed = 0f;
            if (waveCueCanvasGroup != null)
            {
                waveCueCanvasGroup.alpha = 1f;
            }

            RefreshWaveCueVisibility();
            PlayWaveCueSound();
        }

        private void HandleModeChanged(PlayerMode _)
        {
            RefreshVisibility();
        }

        private void UpdateScoreDisplay(int score)
        {
            if (scoreValueText != null)
            {
                scoreValueText.text = score.ToString();
            }
        }

        private void UpdateWaveDisplay(int wave)
        {
            if (waveValueText != null)
            {
                waveValueText.text = wave > 0 ? $"WAVE {wave}" : "WAVE 1";
            }
        }

        private void RefreshVisibility()
        {
            bool shouldShow = ShouldShowVisuals();
            if (hudVisualRoot != null)
            {
                hudVisualRoot.SetActive(shouldShow);
            }

            RefreshWaveCueVisibility();
        }

        private void RefreshWaveCueVisibility()
        {
            if (waveCueVisualRoot != null)
            {
                waveCueVisualRoot.SetActive(ShouldShowVisuals() && waveCueElapsed >= 0f);
            }
        }

        private void HideWaveCueImmediate()
        {
            waveCueElapsed = -1f;
            if (waveCueCanvasGroup != null)
            {
                waveCueCanvasGroup.alpha = 0f;
            }

            if (waveCueVisualRoot != null)
            {
                waveCueVisualRoot.SetActive(false);
            }
        }

        private void PlayWaveCueSound()
        {
            waveCueAudioPlayCount++;
            if (waveCueAudioSource != null && waveCueClip != null)
            {
                waveCueAudioSource.PlayOneShot(waveCueClip);
            }
        }

        private static bool ShouldShowVisuals()
        {
            return GameSignals.RunState == RunState.Playing && GameSignals.CurrentMode == PlayerMode.Tower;
        }
    }
}
