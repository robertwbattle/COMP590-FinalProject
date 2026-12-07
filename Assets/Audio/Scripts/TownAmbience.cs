using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Audio
{
    /// <summary>
    /// Child prefab under Presence.prefab that manages the quiet 2D dusk wind bed and the
    /// spatialized 3D town emitters (tower flag, dusk birds, loose wooden shutters).
    /// </summary>
    [DisallowMultipleComponent]
    public class TownAmbience : MonoBehaviour
    {
        [Header("2D Dusk Bed")]
        [SerializeField] private AudioSource windBedSource;

        [Header("3D Town Emitters")]
        [SerializeField] private AmbientEmitter[] emitters;

        public AudioSource WindBedSource => windBedSource;
        public IReadOnlyList<AmbientEmitter> Emitters => emitters;

        private void Awake()
        {
            if (emitters == null || emitters.Length == 0)
            {
                emitters = GetComponentsInChildren<AmbientEmitter>(true);
            }
        }

        private void OnEnable()
        {
            if (windBedSource != null)
            {
                windBedSource.spatialBlend = 0f;
                windBedSource.loop = true;
                if (windBedSource.clip != null && !windBedSource.isPlaying)
                {
                    windBedSource.Play();
                }
            }
        }
    }
}
