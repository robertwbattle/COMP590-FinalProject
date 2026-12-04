using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio
{
    /// <summary>
    /// 2D drone-time heartbeat (AUD-03), nested inside Presence.prefab and routed to the
    /// Heartbeat mixer group. Silent below 5 s of DroneDangerSeconds, ramps to full volume
    /// and 70 -> 140 bpm by 20 s in Drone mode, fades out over ~2 s when returning to Tower
    /// mode, and stops immediately on RunEnded.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class DroneHeartbeat : MonoBehaviour
    {
        [Header("Audio")]
        [SerializeField] private AudioSource heartbeatSource;
        [SerializeField] private AudioClip heartbeatClip;
        [SerializeField, Range(0f, 1f)] private float maxVolume = 0.55f;

        [Header("Danger Mapping (Drone Mode)")]
        [SerializeField, Min(0f)] private float silentBelowSeconds = 5f;
        [SerializeField, Min(0.1f)] private float fullVolumeSeconds = 20f;
        [SerializeField, Min(20f)] private float minBpm = 70f;
        [SerializeField, Min(20f)] private float maxBpm = 140f;

        [Header("Tower Return Fade")]
        [SerializeField, Min(0.05f)] private float towerFadeOutSeconds = 2f;

        private float currentNormalizedVolume;
        private float currentBpm;
        private float towerFadeRate;
        private float beatCooldown;
        private bool wasAudible;
        private bool stoppedByRunEnd;
        private PlayerMode lastMode = PlayerMode.Tower;
        private int beatCount;

        public AudioSource HeartbeatSource => heartbeatSource;
        public AudioClip HeartbeatClip => heartbeatClip;
        public float MaxVolume => maxVolume;
        public float SilentBelowSeconds => silentBelowSeconds;
        public float FullVolumeSeconds => fullVolumeSeconds;
        public float MinBpm => minBpm;
        public float MaxBpm => maxBpm;
        public float TowerFadeOutSeconds => towerFadeOutSeconds;

        public float CurrentNormalizedVolume => currentNormalizedVolume;
        public float CurrentVolume => heartbeatSource != null ? heartbeatSource.volume : 0f;
        public float CurrentBpm => currentBpm;
        public int BeatCount => beatCount;
        public bool IsAudible => currentNormalizedVolume > 0.0001f;
        public bool IsStoppedByRunEnd => stoppedByRunEnd;

        public static float EvaluateNormalizedIntensity(float dangerSeconds, float silentBelow, float fullAt)
        {
            if (dangerSeconds <= silentBelow)
            {
                return 0f;
            }

            if (fullAt <= silentBelow)
            {
                return 1f;
            }

            return Mathf.Clamp01((dangerSeconds - silentBelow) / (fullAt - silentBelow));
        }

        public static float EvaluateBpm(float normalizedIntensity, float minTempoBpm, float maxTempoBpm)
        {
            return Mathf.Lerp(minTempoBpm, maxTempoBpm, Mathf.Clamp01(normalizedIntensity));
        }

        private void Awake()
        {
            EnsureAudioSourceConfigured();
            currentBpm = minBpm;
        }

        private void OnEnable()
        {
            EnsureAudioSourceConfigured();
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
            GameSignals.ModeChanged += HandleModeChanged;

            lastMode = GameSignals.CurrentMode;
            currentBpm = minBpm;
            stoppedByRunEnd = GameSignals.RunState == RunState.GameOver;
            if (stoppedByRunEnd)
            {
                StopImmediately(markRunEnded: true);
            }
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
            GameSignals.ModeChanged -= HandleModeChanged;
            StopImmediately(markRunEnded: false);
        }

        private void Update()
        {
            StepHeartbeat(Time.deltaTime);
        }

        public void StepHeartbeat(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);

            if (GameSignals.RunState == RunState.GameOver)
            {
                StopImmediately(markRunEnded: true);
                return;
            }

            if (stoppedByRunEnd)
            {
                if (GameSignals.RunState == RunState.Playing)
                {
                    stoppedByRunEnd = false;
                }
                else
                {
                    StopImmediately(markRunEnded: true);
                    return;
                }
            }

            PlayerMode mode = GameSignals.CurrentMode;
            if (mode == PlayerMode.Drone)
            {
                float intensity = EvaluateNormalizedIntensity(
                    GameSignals.DroneDangerSeconds,
                    silentBelowSeconds,
                    fullVolumeSeconds);

                currentNormalizedVolume = intensity;
                currentBpm = EvaluateBpm(intensity, minBpm, maxBpm);
                towerFadeRate = 0f;
            }
            else
            {
                if (lastMode == PlayerMode.Drone && currentNormalizedVolume > 0f)
                {
                    BeginTowerFade();
                }

                if (currentNormalizedVolume > 0f)
                {
                    float rate = towerFadeRate > 0f
                        ? towerFadeRate
                        : (towerFadeOutSeconds > 0.001f ? 1f / towerFadeOutSeconds : 1000f);
                    currentNormalizedVolume = Mathf.MoveTowards(currentNormalizedVolume, 0f, rate * dt);
                }
            }

            lastMode = mode;

            if (currentNormalizedVolume <= 0.0001f)
            {
                currentNormalizedVolume = 0f;
                wasAudible = false;
                beatCooldown = 0f;
                if (heartbeatSource != null)
                {
                    heartbeatSource.volume = 0f;
                    if (heartbeatSource.isPlaying)
                    {
                        heartbeatSource.Stop();
                    }
                }

                return;
            }

            if (heartbeatSource != null)
            {
                heartbeatSource.volume = currentNormalizedVolume * maxVolume;
            }

            float interval = 60f / Mathf.Max(1f, currentBpm);
            if (!wasAudible)
            {
                wasAudible = true;
                TriggerBeat();
                beatCooldown = interval;
                return;
            }

            beatCooldown -= dt;
            if (beatCooldown <= 0f)
            {
                TriggerBeat();
                beatCooldown = Mathf.Clamp(beatCooldown + interval, 0.05f, interval);
            }
        }

        public void ResetTelemetry()
        {
            beatCount = 0;
        }

        private void HandleRunStarted()
        {
            stoppedByRunEnd = false;
            wasAudible = false;
            beatCooldown = 0f;
            towerFadeRate = 0f;
            lastMode = GameSignals.CurrentMode;
        }

        private void HandleRunEnded(RunResult _)
        {
            StopImmediately(markRunEnded: true);
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            if (mode == PlayerMode.Tower && currentNormalizedVolume > 0f)
            {
                BeginTowerFade();
            }

            lastMode = mode;
        }

        private void BeginTowerFade()
        {
            towerFadeRate = towerFadeOutSeconds > 0.001f
                ? currentNormalizedVolume / towerFadeOutSeconds
                : 1000f;
        }

        private void StopImmediately(bool markRunEnded)
        {
            if (markRunEnded)
            {
                stoppedByRunEnd = true;
            }

            currentNormalizedVolume = 0f;
            towerFadeRate = 0f;
            beatCooldown = 0f;
            wasAudible = false;

            if (heartbeatSource != null)
            {
                heartbeatSource.volume = 0f;
                if (heartbeatSource.isPlaying)
                {
                    heartbeatSource.Stop();
                }
            }
        }

        private void TriggerBeat()
        {
            beatCount++;
            if (heartbeatSource != null && heartbeatClip != null)
            {
                heartbeatSource.PlayOneShot(heartbeatClip, 1f);
            }
        }

        private void EnsureAudioSourceConfigured()
        {
            if (heartbeatSource == null)
            {
                heartbeatSource = GetComponent<AudioSource>();
            }

            if (heartbeatSource == null)
            {
                return;
            }

            heartbeatSource.spatialBlend = 0f;
            heartbeatSource.spatialize = false;
            heartbeatSource.loop = false;
            heartbeatSource.playOnAwake = false;
            heartbeatSource.dopplerLevel = 0f;
            heartbeatSource.volume = 0f;

            if (heartbeatSource.outputAudioMixerGroup == null)
            {
                PresenceRoot presence = GetComponentInParent<PresenceRoot>();
                if (presence != null)
                {
                    AudioMixerGroup group = presence.HeartbeatGroup != null
                        ? presence.HeartbeatGroup
                        : presence.GetGroup("Heartbeat");
                    if (group != null)
                    {
                        heartbeatSource.outputAudioMixerGroup = group;
                    }
                }
            }
        }
    }
}
