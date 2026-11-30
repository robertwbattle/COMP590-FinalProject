using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio
{
    /// <summary>
    /// Pooled 3D HRTF-spatialized emitter that follows a single enemy while bound.
    /// Uses Meta XR Audio spatialization and toggles a lightweight echo filter when
    /// the enemy is on the wooden stairwell so stair creaks carry stairwell echo.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [RequireComponent(typeof(MetaXRAudioSource))]
    [RequireComponent(typeof(AudioEchoFilter))]
    public class EnemyAudioEmitter : MonoBehaviour
    {
        private const float EmitterHeightOffset = 0.9f;

        [SerializeField] private AudioSource audioSource;
        [SerializeField] private MetaXRAudioSource metaAudioSource;
        [SerializeField] private AudioEchoFilter stairEchoFilter;

        public AudioSource AudioSource => audioSource != null ? audioSource : (audioSource = GetComponent<AudioSource>());
        public MetaXRAudioSource MetaAudioSource => metaAudioSource != null ? metaAudioSource : (metaAudioSource = GetComponent<MetaXRAudioSource>());
        public AudioEchoFilter StairEchoFilter => stairEchoFilter != null ? stairEchoFilter : (stairEchoFilter = GetComponent<AudioEchoFilter>());

        public IEnemyInfo AssignedEnemy { get; private set; }
        public bool IsBound => AssignedEnemy != null;

        public int FootstepCount { get; private set; }
        public int StairStepCount { get; private set; }
        public int BarkCount { get; private set; }
        public bool LastFootstepWasOnStairs { get; private set; }
        public AudioClip LastClipPlayed { get; private set; }

        public void Configure(AudioMixerGroup enemiesGroup, float minDistance, float maxDistance)
        {
            AudioSource src = AudioSource;
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.spatialize = true;
            src.spatializePostEffects = true;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = Mathf.Max(0.5f, minDistance);
            src.maxDistance = Mathf.Max(src.minDistance + 1f, maxDistance);
            src.dopplerLevel = 0f;
            src.volume = 1f;
            src.priority = 96;
            if (enemiesGroup != null)
            {
                src.outputAudioMixerGroup = enemiesGroup;
            }

            MetaXRAudioSource meta = MetaAudioSource;
            meta.EnableSpatialization = true;

            AudioEchoFilter echo = StairEchoFilter;
            echo.delay = 95f;
            echo.decayRatio = 0.28f;
            echo.dryMix = 1.0f;
            echo.wetMix = 0.34f;
            echo.enabled = false;
        }

        public void Bind(IEnemyInfo enemy)
        {
            AssignedEnemy = enemy;
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            SyncToEnemy();
        }

        public void Unbind()
        {
            AssignedEnemy = null;
            if (audioSource != null)
            {
                audioSource.Stop();
            }

            if (stairEchoFilter != null)
            {
                stairEchoFilter.enabled = false;
            }

            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        public void SyncToEnemy()
        {
            if (AssignedEnemy == null || AssignedEnemy.Transform == null)
            {
                return;
            }

            transform.position = AssignedEnemy.Transform.position + Vector3.up * EmitterHeightOffset;

            AudioEchoFilter echo = StairEchoFilter;
            if (echo != null && echo.enabled != AssignedEnemy.IsOnStairs)
            {
                echo.enabled = AssignedEnemy.IsOnStairs;
            }
        }

        public bool PlayFootstep(
            AudioClip primaryClip,
            float volume,
            float pitch,
            bool isOnStairs,
            AudioClip optionalCreakClip = null,
            float creakVolume = 0f)
        {
            if (primaryClip == null || !IsBound)
            {
                return false;
            }

            AudioEchoFilter echo = StairEchoFilter;
            if (echo != null)
            {
                echo.enabled = isOnStairs;
            }

            AudioSource src = AudioSource;
            src.pitch = Mathf.Clamp(pitch, 0.7f, 1.3f);
            src.PlayOneShot(primaryClip, Mathf.Clamp01(volume));

            if (isOnStairs && optionalCreakClip != null && creakVolume > 0.01f)
            {
                src.PlayOneShot(optionalCreakClip, Mathf.Clamp01(creakVolume));
            }

            FootstepCount++;
            if (isOnStairs)
            {
                StairStepCount++;
            }

            LastFootstepWasOnStairs = isOnStairs;
            LastClipPlayed = primaryClip;
            return true;
        }

        public bool PlayBark(AudioClip barkClip, float volume, float pitch)
        {
            if (barkClip == null || !IsBound)
            {
                return false;
            }

            AudioSource src = AudioSource;
            src.pitch = Mathf.Clamp(pitch, 0.75f, 1.25f);
            src.PlayOneShot(barkClip, Mathf.Clamp01(volume));

            BarkCount++;
            LastClipPlayed = barkClip;
            return true;
        }
    }
}
