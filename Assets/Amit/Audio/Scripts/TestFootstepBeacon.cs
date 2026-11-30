using UnityEngine;

namespace BlindSpot.Audio
{
    /// <summary>
    /// Simple spatialized footstep loop attached to a 30 m TestTarget in AmbienceSandbox.unity
    /// to verify that footsteps at 30 m cut clearly over the dusk ambience.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [RequireComponent(typeof(MetaXRAudioSource))]
    public class TestFootstepBeacon : MonoBehaviour
    {
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField] private float stepIntervalSeconds = 0.55f;
        [SerializeField] [Range(0f, 1f)] private float stepVolume = 0.95f;

        private AudioSource audioSource;
        private MetaXRAudioSource metaAudioSource;
        private float timer;
        private int clipIndex;

        public AudioSource AudioSource => audioSource != null ? audioSource : (audioSource = GetComponent<AudioSource>());
        public MetaXRAudioSource MetaAudioSource => metaAudioSource != null ? metaAudioSource : (metaAudioSource = GetComponent<MetaXRAudioSource>());
        public float StepVolume => stepVolume;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            metaAudioSource = GetComponent<MetaXRAudioSource>();
            ConfigureSpatial();
        }

        private void OnEnable()
        {
            ConfigureSpatial();
            timer = 0.1f;
        }

        private void Update()
        {
            if (footstepClips == null || footstepClips.Length == 0)
            {
                return;
            }

            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                timer = Mathf.Max(0.15f, stepIntervalSeconds);
                AudioClip clip = footstepClips[clipIndex % footstepClips.Length];
                clipIndex++;
                if (clip != null)
                {
                    audioSource.pitch = Random.Range(0.95f, 1.05f);
                    audioSource.PlayOneShot(clip, stepVolume);
                }
            }
        }

        private void ConfigureSpatial()
        {
            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.spatialize = true;
                audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            }

            if (metaAudioSource != null)
            {
                metaAudioSource.EnableSpatialization = true;
            }
        }
    }
}
