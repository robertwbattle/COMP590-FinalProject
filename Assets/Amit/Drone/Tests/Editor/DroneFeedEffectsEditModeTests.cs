using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Drone.Tests
{
    public class DroneFeedEffectsEditModeTests
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string OverlayMatPath = "Assets/Amit/Drone/Materials/Mat_DroneFeedOverlay.mat";
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";

        [Test]
        public void DronePrefab_HasWiredFeedEffects_OverlayMaterial_And2DDroneMixerAudio()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(prefab, $"Expected Drone.prefab at {DronePrefabPath}");

            DroneFeedEffects feed = prefab.GetComponent<DroneFeedEffects>();
            Assert.IsNotNull(feed, "Drone.prefab must have a DroneFeedEffects component.");
            Assert.IsNotNull(feed.FeedOverlayMaterial, "DroneFeedEffects must reference Mat_DroneFeedOverlay.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(OverlayMatPath);
            Assert.IsNotNull(mat, $"Expected Material at {OverlayMatPath}");
            Assert.AreEqual(mat, feed.FeedOverlayMaterial);
            Assert.AreEqual("BlindSpot/DroneFeedOverlay", mat.shader.name);
            Assert.AreEqual(0.25f, feed.DistanceFromHead, 0.02f, "Overlay quad should sit ~0.25 m from head.");
            Assert.GreaterOrEqual(feed.QuadScale, 0.70f, "Overlay quad scale should cover the eye FOV without excessive UV stretch.");
            Assert.LessOrEqual(feed.QuadScale, 0.85f, "Overlay quad scale should stay FOV-sized (~0.75-0.8 at 0.25 m).");
            Assert.LessOrEqual(feed.BaseStaticIntensity, 0.03f, "Steady-state static should stay subtle so dusk lighting is preserved.");

            Assert.IsNotNull(feed.MotorWindSource, "DroneFeedEffects must have a motor/wind AudioSource.");
            Assert.IsNotNull(feed.MotorWindLoopClip, "DroneFeedEffects must have a motor/wind AudioClip.");
            Assert.IsNotNull(feed.StaticBurstSource, "DroneFeedEffects must have a static burst AudioSource.");
            Assert.IsNotNull(feed.StaticBurstClip, "DroneFeedEffects must have a static burst AudioClip.");

            Assert.AreEqual(0f, feed.MotorWindSource.spatialBlend, 0.001f, "Drone motor/wind sound must be 2D.");
            Assert.IsFalse(feed.MotorWindSource.spatialize);
            Assert.IsFalse(feed.MotorWindSource.playOnAwake);
            Assert.IsTrue(feed.MotorWindSource.loop);

            Assert.AreEqual(0f, feed.StaticBurstSource.spatialBlend, 0.001f, "Drone static sound must be 2D.");
            Assert.IsFalse(feed.StaticBurstSource.spatialize);
            Assert.IsFalse(feed.StaticBurstSource.playOnAwake);

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            Assert.IsNotNull(mixer);
            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Drone");
            Assert.GreaterOrEqual(groups.Length, 1);
            Assert.AreEqual(groups[0], feed.MotorWindSource.outputAudioMixerGroup,
                "Drone motor/wind audio must route to the Drone mixer group.");
            Assert.AreEqual(groups[0], feed.StaticBurstSource.outputAudioMixerGroup,
                "Drone static audio must route to the Drone mixer group.");
        }

        [Test]
        public void EvaluateEdgeProximity_DetectsHorizontalAndCeilingEdges_IgnoresGroundFloor()
        {
            Bounds bounds = new Bounds(new Vector3(0f, 25f, 0f), new Vector3(160f, 50f, 160f)); // X/Z [-80..80], Y [0..50]

            // Center interior -> 0
            Assert.AreEqual(0f, DroneFeedEffects.EvaluateEdgeProximity(new Vector3(0f, 12f, 0f), bounds, 10f), 0.0001f);

            // Low street flight near ground floor (y = 1 m) -> still 0 (not perimeter static)
            Assert.AreEqual(0f, DroneFeedEffects.EvaluateEdgeProximity(new Vector3(0f, 1f, 0f), bounds, 10f), 0.0001f);

            // 5 m from +X wall (x = 75) -> 0.5
            Assert.AreEqual(0.5f, DroneFeedEffects.EvaluateEdgeProximity(new Vector3(75f, 12f, 0f), bounds, 10f), 0.001f);

            // At -Z boundary (z = -80) -> 1.0
            Assert.AreEqual(1f, DroneFeedEffects.EvaluateEdgeProximity(new Vector3(0f, 12f, -80f), bounds, 10f), 0.001f);

            // 2 m below ceiling (y = 48) -> 0.8
            Assert.AreEqual(0.8f, DroneFeedEffects.EvaluateEdgeProximity(new Vector3(0f, 48f, 0f), bounds, 10f), 0.001f);
        }
    }
}
