using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio.Tests
{
    public class PresenceAmbienceEditModeTests
    {
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string TownAmbiencePrefabPath = "Assets/Amit/Audio/Prefabs/TownAmbience.prefab";

        [Test]
        public void AudioMixer_HasAllSixRequiredGroups_AndAmbienceIsQuieterThanEnemies()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            Assert.IsNotNull(mixer, $"Expected AudioMixer at {MixerPath}");

            foreach (string groupName in PresenceRoot.RequiredMixerGroupNames)
            {
                AudioMixerGroup[] matches = mixer.FindMatchingGroups(groupName);
                Assert.GreaterOrEqual(matches.Length, 1, $"Mixer must contain group '{groupName}'.");
                bool exact = false;
                for (int i = 0; i < matches.Length; i++)
                {
                    if (matches[i] != null && matches[i].name == groupName)
                    {
                        exact = true;
                        break;
                    }
                }
                Assert.IsTrue(exact, $"Expected exact mixer group named '{groupName}'.");

                string paramName = $"{groupName}Volume";
                Assert.IsTrue(
                    mixer.GetFloat(paramName, out float groupDb),
                    $"Expected exposed volume parameter '{paramName}' on {MixerPath}.");
                Assert.IsFalse(float.IsNaN(groupDb), $"Exposed parameter '{paramName}' must have a valid dB value.");
            }

            Assert.IsTrue(mixer.GetFloat("AmbienceVolume", out float ambienceDb), "AmbienceVolume must be exposed.");
            Assert.IsTrue(mixer.GetFloat("EnemiesVolume", out float enemiesDb), "EnemiesVolume must be exposed.");
            Assert.IsTrue(mixer.GetFloat("WeaponsVolume", out float weaponsDb), "WeaponsVolume must be exposed.");
            Assert.IsTrue(mixer.GetFloat("DroneVolume", out float droneDb), "DroneVolume must be exposed.");
            Assert.IsTrue(mixer.GetFloat("UIVolume", out float uiDb), "UIVolume must be exposed.");
            Assert.IsTrue(mixer.GetFloat("HeartbeatVolume", out float heartbeatDb), "HeartbeatVolume must be exposed.");

            Assert.AreEqual(-12f, ambienceDb, 0.1f, $"AmbienceVolume should start at -12 dB (got {ambienceDb:F1} dB).");
            Assert.AreEqual(0f, enemiesDb, 0.1f, $"EnemiesVolume should start at 0 dB (got {enemiesDb:F1} dB).");
            Assert.AreEqual(0f, weaponsDb, 0.1f, $"WeaponsVolume should start at 0 dB (got {weaponsDb:F1} dB).");
            Assert.AreEqual(-2f, droneDb, 0.1f, $"DroneVolume should start at -2 dB (got {droneDb:F1} dB).");
            Assert.AreEqual(-2f, uiDb, 0.1f, $"UIVolume should start at -2 dB (got {uiDb:F1} dB).");
            Assert.AreEqual(-1f, heartbeatDb, 0.1f, $"HeartbeatVolume should start at -1 dB (got {heartbeatDb:F1} dB).");

            Assert.LessOrEqual(ambienceDb, -8f,
                $"Ambience mixer group should be attenuated (<= -8 dB) so footsteps cut through (got {ambienceDb:F1} dB).");
            Assert.Greater(enemiesDb, ambienceDb + 6f,
                $"Enemies group ({enemiesDb:F1} dB) must sit clearly above Ambience ({ambienceDb:F1} dB).");
        }

        [Test]
        public void PresencePrefab_AtWorldOriginIdentity_WithWiredMixerGroupsAndTownAmbience()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            Assert.IsNotNull(prefab, $"Expected Presence.prefab at {PresencePrefabPath}");

            Assert.AreEqual(Vector3.zero, prefab.transform.position, "Presence root must be at world origin.");
            Assert.AreEqual(Quaternion.identity, prefab.transform.rotation, "Presence root must have no rotation.");
            Assert.AreEqual(Vector3.one, prefab.transform.localScale, "Presence root must have unit scale.");

            PresenceRoot root = prefab.GetComponent<PresenceRoot>();
            Assert.IsNotNull(root, "Presence.prefab must have a PresenceRoot component.");
            Assert.IsNotNull(root.AudioMixer);
            Assert.IsNotNull(root.AmbienceGroup);
            Assert.IsNotNull(root.EnemiesGroup);
            Assert.IsNotNull(root.WeaponsGroup);
            Assert.IsNotNull(root.DroneGroup);
            Assert.IsNotNull(root.UIGroup);
            Assert.IsNotNull(root.HeartbeatGroup);

            TownAmbience ambience = prefab.GetComponentInChildren<TownAmbience>(true);
            Assert.IsNotNull(ambience, "Presence.prefab must include TownAmbience child prefab.");
            Assert.IsNotNull(ambience.WindBedSource, "TownAmbience must have a 2D wind bed AudioSource.");
            Assert.AreEqual(0f, ambience.WindBedSource.spatialBlend, 0.001f, "Wind bed must be 2D.");
            Assert.IsTrue(ambience.WindBedSource.loop, "Wind bed must loop.");
            Assert.IsNotNull(ambience.WindBedSource.clip, "Wind bed must have a valid AudioClip.");
            Assert.AreEqual(root.AmbienceGroup, ambience.WindBedSource.outputAudioMixerGroup,
                "Wind bed must route to the Ambience mixer group.");
            Assert.LessOrEqual(ambience.WindBedSource.volume, 0.35f,
                "Wind bed volume must remain quiet so footsteps cut through.");

            Assert.GreaterOrEqual(ambience.Emitters.Count, 3, "TownAmbience must include at least 3 spatialized 3D emitters.");
            for (int i = 0; i < ambience.Emitters.Count; i++)
            {
                AmbientEmitter emitter = ambience.Emitters[i];
                Assert.IsNotNull(emitter);
                Assert.IsNotNull(emitter.AudioSource, $"Emitter {emitter.name} needs AudioSource.");
                Assert.IsNotNull(emitter.MetaAudioSource, $"Emitter {emitter.name} needs MetaXRAudioSource.");
                Assert.IsTrue(emitter.MetaAudioSource.EnableSpatialization,
                    $"Emitter {emitter.name} must enable Meta XR Audio HRTF spatialization.");
                Assert.AreEqual(1f, emitter.AudioSource.spatialBlend, 0.001f,
                    $"Emitter {emitter.name} must be fully 3D (spatialBlend = 1).");
                Assert.IsTrue(emitter.AudioSource.spatialize,
                    $"Emitter {emitter.name} must have AudioSource.spatialize enabled.");
                Assert.AreEqual(root.AmbienceGroup, emitter.AudioSource.outputAudioMixerGroup,
                    $"Emitter {emitter.name} must route to the Ambience mixer group.");
                Assert.GreaterOrEqual(emitter.Clips.Length, 1,
                    $"Emitter {emitter.name} must have at least one clip assigned.");
                Assert.IsNotNull(emitter.Clips[0], $"Emitter {emitter.name} clip must not be null.");
                Assert.Greater(emitter.transform.localPosition.sqrMagnitude, 1f,
                    $"Emitter {emitter.name} should be positioned out in the town layout.");
            }
        }

        [Test]
        public void TownAmbiencePrefab_ExistsAsStandaloneChildPrefab()
        {
            GameObject ambiencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownAmbiencePrefabPath);
            Assert.IsNotNull(ambiencePrefab, $"Expected TownAmbience.prefab at {TownAmbiencePrefabPath}");
            Assert.IsNotNull(ambiencePrefab.GetComponent<TownAmbience>());
        }
    }
}
