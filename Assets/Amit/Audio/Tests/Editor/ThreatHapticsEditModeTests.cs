using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.Audio.Tests
{
    public class ThreatHapticsEditModeTests
    {
        private const string ThreatHapticsPrefabPath = "Assets/Amit/Audio/Prefabs/ThreatHaptics.prefab";
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";

        [Test]
        public void ThreatHapticsPrefab_ExistsWithExpectedRangeIntervalsAndSoftProfile()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ThreatHapticsPrefabPath);
            Assert.IsNotNull(prefab, $"Expected ThreatHaptics.prefab at {ThreatHapticsPrefabPath}");

            ThreatHaptics haptics = prefab.GetComponent<ThreatHaptics>();
            Assert.IsNotNull(haptics, "ThreatHaptics.prefab must have a ThreatHaptics component.");
            Assert.AreEqual(40f, haptics.MaxWarningDistanceMeters, 0.1f);
            Assert.AreEqual(1.5f, haptics.FarIntervalSeconds, 0.1f);
            Assert.AreEqual(0.25f, haptics.StairsIntervalSeconds, 0.05f);
            Assert.Less(haptics.NearIntervalSeconds, haptics.FarIntervalSeconds);
            Assert.Less(haptics.StairsIntervalSeconds, haptics.NearIntervalSeconds);
            Assert.LessOrEqual(haptics.StairsPulseAmplitude, 0.4f,
                "Threat warning pulse must remain soft and clearly weaker than weapon recoil.");
            Assert.LessOrEqual(haptics.PulseDurationSeconds, 0.1f,
                "Threat warning pulse must be short.");
        }

        [Test]
        public void PresencePrefab_IncludesThreatHapticsChildPrefab()
        {
            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            Assert.IsNotNull(presencePrefab, $"Expected Presence.prefab at {PresencePrefabPath}");

            ThreatHaptics child = presencePrefab.GetComponentInChildren<ThreatHaptics>(true);
            Assert.IsNotNull(child, "Presence.prefab must contain the ThreatHaptics child prefab.");
            Assert.AreEqual(Vector3.zero, child.transform.localPosition);
            Assert.AreEqual(Quaternion.identity, child.transform.localRotation);
        }
    }
}
