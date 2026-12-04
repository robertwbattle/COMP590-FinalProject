using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio.Tests
{
    public class DroneHeartbeatEditModeTests
    {
        private const string HeartbeatPrefabPath = "Assets/Amit/Audio/Prefabs/Heartbeat.prefab";
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";

        [Test]
        public void HeartbeatPrefab_Exists2D_RoutedToHeartbeatGroup_WithExpectedThresholds()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeartbeatPrefabPath);
            Assert.IsNotNull(prefab, $"Expected Heartbeat.prefab at {HeartbeatPrefabPath}");

            DroneHeartbeat heartbeat = prefab.GetComponent<DroneHeartbeat>();
            Assert.IsNotNull(heartbeat, "Heartbeat.prefab must have a DroneHeartbeat component.");
            Assert.IsNotNull(heartbeat.HeartbeatSource, "Heartbeat must reference its AudioSource.");
            Assert.IsNotNull(heartbeat.HeartbeatClip, "Heartbeat must have a valid AudioClip assigned.");

            Assert.AreEqual(0f, heartbeat.HeartbeatSource.spatialBlend, 0.001f, "Heartbeat must be 2D.");
            Assert.IsFalse(heartbeat.HeartbeatSource.spatialize, "Heartbeat must not enable 3D spatialization.");
            Assert.IsFalse(heartbeat.HeartbeatSource.playOnAwake, "Heartbeat must not play on awake.");

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            Assert.IsNotNull(mixer);
            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Heartbeat");
            Assert.GreaterOrEqual(groups.Length, 1);
            Assert.AreEqual(groups[0], heartbeat.HeartbeatSource.outputAudioMixerGroup,
                "Heartbeat AudioSource must route to the Heartbeat mixer group.");

            Assert.AreEqual(5f, heartbeat.SilentBelowSeconds, 0.01f);
            Assert.AreEqual(20f, heartbeat.FullVolumeSeconds, 0.01f);
            Assert.AreEqual(70f, heartbeat.MinBpm, 0.1f);
            Assert.AreEqual(140f, heartbeat.MaxBpm, 0.1f);
            Assert.AreEqual(2f, heartbeat.TowerFadeOutSeconds, 0.05f);
            Assert.LessOrEqual(heartbeat.MaxVolume, 0.7f,
                "Heartbeat max volume should leave headroom so enemy footsteps remain clearly audible.");
        }

        [Test]
        public void PresencePrefab_IncludesHeartbeatChildPrefab()
        {
            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            Assert.IsNotNull(presencePrefab, $"Expected Presence.prefab at {PresencePrefabPath}");

            PresenceRoot root = presencePrefab.GetComponent<PresenceRoot>();
            Assert.IsNotNull(root);

            DroneHeartbeat child = presencePrefab.GetComponentInChildren<DroneHeartbeat>(true);
            Assert.IsNotNull(child, "Presence.prefab must include the Heartbeat child prefab.");
            Assert.AreEqual(Vector3.zero, child.transform.localPosition);
            Assert.AreEqual(Quaternion.identity, child.transform.localRotation);
            Assert.AreEqual(root.HeartbeatGroup, child.HeartbeatSource.outputAudioMixerGroup);
        }

        [Test]
        public void IntensityAndBpmCurves_MatchThresholds()
        {
            Assert.AreEqual(0f, DroneHeartbeat.EvaluateNormalizedIntensity(0f, 5f, 20f), 0.0001f);
            Assert.AreEqual(0f, DroneHeartbeat.EvaluateNormalizedIntensity(4.99f, 5f, 20f), 0.0001f);
            Assert.AreEqual(0f, DroneHeartbeat.EvaluateNormalizedIntensity(5f, 5f, 20f), 0.0001f);
            Assert.AreEqual(0.5f, DroneHeartbeat.EvaluateNormalizedIntensity(12.5f, 5f, 20f), 0.001f);
            Assert.AreEqual(1f, DroneHeartbeat.EvaluateNormalizedIntensity(20f, 5f, 20f), 0.0001f);
            Assert.AreEqual(1f, DroneHeartbeat.EvaluateNormalizedIntensity(30f, 5f, 20f), 0.0001f);

            Assert.AreEqual(70f, DroneHeartbeat.EvaluateBpm(0f, 70f, 140f), 0.01f);
            Assert.AreEqual(105f, DroneHeartbeat.EvaluateBpm(0.5f, 70f, 140f), 0.01f);
            Assert.AreEqual(140f, DroneHeartbeat.EvaluateBpm(1f, 70f, 140f), 0.01f);
        }
    }
}
