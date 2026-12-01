using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.Audio.Tests
{
    public class EnemySpatialAudioEditModeTests
    {
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string EnemyAudioPrefabPath = "Assets/Amit/Audio/Prefabs/EnemyAudio.prefab";

        [Test]
        public void EnemyAudioPrefab_HasEightPooledMetaXREmittersRoutedToEnemiesAndMonoClips()
        {
            GameObject enemyAudioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyAudioPrefabPath);
            Assert.IsNotNull(enemyAudioPrefab, $"Expected EnemyAudio.prefab at {EnemyAudioPrefabPath}");

            EnemyAudioManager manager = enemyAudioPrefab.GetComponent<EnemyAudioManager>();
            Assert.IsNotNull(manager, "EnemyAudio.prefab must have an EnemyAudioManager.");
            Assert.AreEqual(EnemyAudioManager.HardMaxVoices, manager.MaxSimultaneousVoices,
                "Voice cap must be configured to 8.");
            Assert.IsNotNull(manager.EnemiesGroup, "EnemyAudioManager must route to the Enemies mixer group.");
            Assert.AreEqual("Enemies", manager.EnemiesGroup.name);
            Assert.GreaterOrEqual(manager.EmitterMaxDistance, 40f,
                "Enemy footsteps must remain audible out to at least 40 m.");
            Assert.AreEqual(30f, manager.BarkMaxDistanceMeters, 0.5f,
                "Voice barks must be limited to within 30 m of the nest.");
            Assert.AreEqual(5f, manager.MinBarkIntervalSeconds, 0.1f);
            Assert.AreEqual(12f, manager.MaxBarkIntervalSeconds, 0.1f);

            Assert.AreEqual(EnemyAudioManager.HardMaxVoices, manager.VoicePool.Count,
                "EnemyAudio.prefab should pre-allocate all 8 pooled voice slots.");

            for (int i = 0; i < manager.VoicePool.Count; i++)
            {
                EnemyAudioEmitter emitter = manager.VoicePool[i];
                Assert.IsNotNull(emitter, $"Voice pool slot {i} must not be null.");
                Assert.IsNotNull(emitter.AudioSource);
                Assert.IsNotNull(emitter.MetaAudioSource);
                Assert.IsNotNull(emitter.StairEchoFilter);
                Assert.AreEqual(1f, emitter.AudioSource.spatialBlend, 0.001f);
                Assert.IsTrue(emitter.AudioSource.spatialize, "Each emitter must enable AudioSource.spatialize.");
                Assert.IsTrue(emitter.MetaAudioSource.EnableSpatialization,
                    "Each emitter must enable Meta XR Audio HRTF spatialization.");
                Assert.AreEqual(manager.EnemiesGroup, emitter.AudioSource.outputAudioMixerGroup,
                    "Each emitter must route to the Enemies mixer group.");
            }

            AssertClipsAssignedAndMono(manager.GroundFootstepClips, "groundFootstepClips");
            AssertClipsAssignedAndMono(manager.StairFootstepClips, "stairFootstepClips");
            AssertClipsAssignedAndMono(manager.StairCreakClips, "stairCreakClips");
            AssertClipsAssignedAndMono(manager.VoiceBarkClips, "voiceBarkClips");
        }

        [Test]
        public void PresencePrefab_IncludesEnemyAudioChildPrefab_AtOriginIdentity()
        {
            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            Assert.IsNotNull(presencePrefab, $"Expected Presence.prefab at {PresencePrefabPath}");

            PresenceRoot root = presencePrefab.GetComponent<PresenceRoot>();
            Assert.IsNotNull(root);

            EnemyAudioManager enemyAudio = presencePrefab.GetComponentInChildren<EnemyAudioManager>(true);
            Assert.IsNotNull(enemyAudio, "Presence.prefab must contain the EnemyAudio child prefab.");
            Assert.AreEqual(root.EnemiesGroup, enemyAudio.EnemiesGroup,
                "Presence's EnemyAudio child must route to PresenceRoot.EnemiesGroup.");
            Assert.AreEqual(Vector3.zero, enemyAudio.transform.localPosition);
            Assert.AreEqual(Quaternion.identity, enemyAudio.transform.localRotation);
        }

        private static void AssertClipsAssignedAndMono(AudioClip[] clips, string label)
        {
            Assert.IsNotNull(clips, $"{label} must be assigned.");
            Assert.GreaterOrEqual(clips.Length, 2, $"{label} should contain multiple variation clips.");

            for (int i = 0; i < clips.Length; i++)
            {
                Assert.IsNotNull(clips[i], $"{label}[{i}] must not be null.");
                string path = AssetDatabase.GetAssetPath(clips[i]);
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                Assert.IsNotNull(importer, $"Expected AudioImporter for {path}");
                Assert.IsTrue(importer.forceToMono, $"3D spatialized clip {path} must be imported as mono.");
            }
        }
    }
}
