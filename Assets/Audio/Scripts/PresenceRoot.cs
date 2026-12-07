using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio
{
    /// <summary>
    /// Root component on Presence.prefab (placed at world origin, identity rotation).
    /// Exposes the shared BlindSpot AudioMixer and all six project mixer groups so child
    /// audio/presence prefabs (TownAmbience, EnemyAudio, ThreatHaptics, Heartbeat) can
    /// route audio consistently.
    /// </summary>
    [DisallowMultipleComponent]
    public class PresenceRoot : MonoBehaviour
    {
        public static readonly string[] RequiredMixerGroupNames =
        {
            "Ambience",
            "Enemies",
            "Weapons",
            "Drone",
            "UI",
            "Heartbeat"
        };

        [Header("Shared Audio Mixer")]
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private AudioMixerGroup enemiesGroup;
        [SerializeField] private AudioMixerGroup weaponsGroup;
        [SerializeField] private AudioMixerGroup droneGroup;
        [SerializeField] private AudioMixerGroup uiGroup;
        [SerializeField] private AudioMixerGroup heartbeatGroup;

        public AudioMixer AudioMixer => audioMixer;
        public AudioMixerGroup AmbienceGroup => ambienceGroup;
        public AudioMixerGroup EnemiesGroup => enemiesGroup;
        public AudioMixerGroup WeaponsGroup => weaponsGroup;
        public AudioMixerGroup DroneGroup => droneGroup;
        public AudioMixerGroup UIGroup => uiGroup;
        public AudioMixerGroup HeartbeatGroup => heartbeatGroup;

        public AudioMixerGroup GetGroup(string groupName)
        {
            if (string.IsNullOrEmpty(groupName))
            {
                return null;
            }

            switch (groupName)
            {
                case "Ambience": return ambienceGroup != null ? ambienceGroup : FindGroup(groupName);
                case "Enemies": return enemiesGroup != null ? enemiesGroup : FindGroup(groupName);
                case "Weapons": return weaponsGroup != null ? weaponsGroup : FindGroup(groupName);
                case "Drone": return droneGroup != null ? droneGroup : FindGroup(groupName);
                case "UI": return uiGroup != null ? uiGroup : FindGroup(groupName);
                case "Heartbeat": return heartbeatGroup != null ? heartbeatGroup : FindGroup(groupName);
                default: return FindGroup(groupName);
            }
        }

        private AudioMixerGroup FindGroup(string groupName)
        {
            if (audioMixer == null)
            {
                return null;
            }

            AudioMixerGroup[] matches = audioMixer.FindMatchingGroups(groupName);
            for (int i = 0; i < matches.Length; i++)
            {
                if (matches[i] != null && matches[i].name == groupName)
                {
                    return matches[i];
                }
            }

            return matches.Length > 0 ? matches[0] : null;
        }
    }
}
