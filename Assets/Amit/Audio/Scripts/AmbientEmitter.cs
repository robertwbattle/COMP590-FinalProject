using UnityEngine;

namespace BlindSpot.Audio
{
    public enum AmbientPlaybackMode
    {
        Loop = 0,
        IntermittentOneShot = 1
    }

    /// <summary>
    /// 3D ambient sound emitter configured for Meta XR Audio spatialization.
    /// Plays either a continuous loop or randomized dusk one-shots (flag flaps, crows, loose shutters).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [RequireComponent(typeof(MetaXRAudioSource))]
    public class AmbientEmitter : MonoBehaviour
    {
        [Header("Playback")]
        [SerializeField] private AmbientPlaybackMode playbackMode = AmbientPlaybackMode.IntermittentOneShot;
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private float minIntervalSeconds = 4f;
        [SerializeField] private float maxIntervalSeconds = 10f;
        [SerializeField] private float initialDelayMaxSeconds = 3f;

        [Header("Variation")]
        [SerializeField] [Range(0f, 1f)] private float baseVolume = 0.28f;
        [SerializeField] [Range(0f, 0.3f)] private float volumeJitter = 0.06f;
        [SerializeField] [Range(0.5f, 1.5f)] private float basePitch = 1f;
        [SerializeField] [Range(0f, 0.25f)] private float pitchJitter = 0.08f;

        private AudioSource audioSource;
        private MetaXRAudioSource metaAudioSource;
        private float nextTriggerTimer;
        private int lastClipIndex = -1;

        public AudioSource AudioSource => audioSource != null ? audioSource : (audioSource = GetComponent<AudioSource>());
        public MetaXRAudioSource MetaAudioSource => metaAudioSource != null ? metaAudioSource : (metaAudioSource = GetComponent<MetaXRAudioSource>());
        public AmbientPlaybackMode PlaybackMode => playbackMode;
        public AudioClip[] Clips => clips;
        public float BaseVolume => baseVolume;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            metaAudioSource = GetComponent<MetaXRAudioSource>();
            EnsureSpatialSettings();
        }

        private void OnEnable()
        {
            EnsureSpatialSettings();

            if (playbackMode == AmbientPlaybackMode.Loop)
            {
                StartLoopIfNeeded();
            }
            else
            {
                float maxDelay = Mathf.Max(0.25f, initialDelayMaxSeconds);
                nextTriggerTimer = Random.Range(0.2f, maxDelay);
            }
        }

        private void Update()
        {
            if (playbackMode != AmbientPlaybackMode.IntermittentOneShot || clips == null || clips.Length == 0)
            {
                return;
            }

            nextTriggerTimer -= Time.deltaTime;
            if (nextTriggerTimer <= 0f)
            {
                PlayNextOneShot();
                ScheduleNextTrigger();
            }
        }

        /// <summary>Triggers one randomized clip immediately (useful for testing and editor previews).</summary>
        public bool PlayNextOneShot()
        {
            if (clips == null || clips.Length == 0)
            {
                return false;
            }

            AudioSource src = AudioSource;
            if (src == null)
            {
                return false;
            }

            int idx = PickClipIndex();
            AudioClip clip = clips[idx];
            if (clip == null)
            {
                return false;
            }

            src.pitch = Mathf.Clamp(basePitch + Random.Range(-pitchJitter, pitchJitter), 0.5f, 2f);
            float volume = Mathf.Clamp01(baseVolume + Random.Range(-volumeJitter, volumeJitter));
            src.PlayOneShot(clip, volume);
            return true;
        }

        private void StartLoopIfNeeded()
        {
            AudioSource src = AudioSource;
            if (src == null)
            {
                return;
            }

            if (src.clip == null && clips != null && clips.Length > 0)
            {
                src.clip = clips[0];
            }

            src.loop = true;
            src.volume = baseVolume;
            src.pitch = basePitch;

            if (src.clip != null && !src.isPlaying)
            {
                src.Play();
            }
        }

        private void ScheduleNextTrigger()
        {
            float lo = Mathf.Max(0.2f, minIntervalSeconds);
            float hi = Mathf.Max(lo, maxIntervalSeconds);
            nextTriggerTimer = Random.Range(lo, hi);
        }

        private int PickClipIndex()
        {
            if (clips.Length == 1)
            {
                return 0;
            }

            int idx = Random.Range(0, clips.Length);
            if (idx == lastClipIndex)
            {
                idx = (idx + 1) % clips.Length;
            }

            lastClipIndex = idx;
            return idx;
        }

        private void EnsureSpatialSettings()
        {
            AudioSource src = AudioSource;
            if (src != null)
            {
                src.spatialBlend = 1f;
                src.spatialize = true;
                src.spatializePostEffects = false;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
            }

            MetaXRAudioSource meta = MetaAudioSource;
            if (meta != null)
            {
                meta.EnableSpatialization = true;
            }
        }
    }
}
