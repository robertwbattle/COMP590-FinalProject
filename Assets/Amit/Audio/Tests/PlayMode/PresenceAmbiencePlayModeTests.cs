using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlindSpot.Audio.Tests
{
    public class PresenceAmbiencePlayModeTests
    {
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string AmbienceSandboxPath = "Assets/Amit/Audio/Scenes/AmbienceSandbox.unity";

        private readonly List<GameObject> spawned = new List<GameObject>();
        private Scene? loadedSandboxScene;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            loadedSandboxScene = null;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }
            spawned.Clear();

            if (loadedSandboxScene.HasValue && loadedSandboxScene.Value.IsValid() && loadedSandboxScene.Value.isLoaded)
            {
                Scene fallback = SceneManager.CreateScene("AudioTestCleanupScene");
                SceneManager.SetActiveScene(fallback);
                SceneManager.UnloadSceneAsync(loadedSandboxScene.Value);
            }

            loadedSandboxScene = null;
            GameSignals.Reset();
        }

        [UnityTest]
        public IEnumerator PresencePrefab_Plays2DWindBed_And3DSpatialEmittersTriggerCleanly()
        {
#if UNITY_EDITOR
            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
#else
            GameObject presencePrefab = null;
#endif
            Assert.IsNotNull(presencePrefab);

            GameObject listenerGo = new GameObject("TestListener");
            listenerGo.AddComponent<AudioListener>();
            listenerGo.transform.position = new Vector3(0f, 16.6f, 3.8f);
            spawned.Add(listenerGo);

            GameObject presenceGo = Object.Instantiate(presencePrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(presenceGo);

            yield return null;

            TownAmbience ambience = presenceGo.GetComponentInChildren<TownAmbience>(true);
            Assert.IsNotNull(ambience);
            Assert.IsNotNull(ambience.WindBedSource);
            Assert.IsTrue(ambience.WindBedSource.isPlaying, "2D wind bed should play automatically when Presence is active.");

            for (int i = 0; i < ambience.Emitters.Count; i++)
            {
                AmbientEmitter emitter = ambience.Emitters[i];
                Assert.IsTrue(emitter.PlayNextOneShot(), $"Emitter {emitter.name} should trigger a one-shot clip cleanly.");
                Assert.IsTrue(emitter.AudioSource.spatialize);
                Assert.IsTrue(emitter.MetaAudioSource.EnableSpatialization);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator AmbienceSandbox_ContainsPresenceTownAnd30mFootstepTargetAudibleOverAmbience()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                AmbienceSandboxPath,
                new LoadSceneParameters(LoadSceneMode.Single));
#endif
            Scene active = SceneManager.GetActiveScene();
            loadedSandboxScene = active;
            Assert.AreEqual("AmbienceSandbox", active.name);

            yield return null;

            PresenceRoot presence = Object.FindFirstObjectByType<PresenceRoot>();
            Assert.IsNotNull(presence, "AmbienceSandbox must contain Presence.");
            Assert.AreEqual(Vector3.zero, presence.transform.position);
            Assert.AreEqual(Quaternion.identity, presence.transform.rotation);

            TowerAnchors anchors = Object.FindFirstObjectByType<TowerAnchors>();
            Assert.IsNotNull(anchors, "AmbienceSandbox must contain Town with TowerAnchors.");

            TestFootstepBeacon beacon = Object.FindFirstObjectByType<TestFootstepBeacon>();
            Assert.IsNotNull(beacon, "AmbienceSandbox must contain a TestTarget with TestFootstepBeacon at 30 m.");
            Assert.AreEqual(presence.EnemiesGroup, beacon.AudioSource.outputAudioMixerGroup,
                "TestTarget footsteps must route to Enemies mixer group.");
            Assert.IsTrue(beacon.AudioSource.spatialize);
            Assert.IsTrue(beacon.MetaAudioSource.EnableSpatialization);

            Vector3 nestEye = anchors.Nest.position + new Vector3(0f, 1.6f, 0f);
            float dist = Vector3.Distance(nestEye, beacon.transform.position);
            Assert.AreEqual(30f, dist, 1.0f, $"TestTarget footstep beacon should be ~30 m from the Nest eye (got {dist:F2} m).");

            // Verify all six exposed volume parameters work at runtime via GetFloat and SetFloat
            foreach (string groupName in PresenceRoot.RequiredMixerGroupNames)
            {
                string paramName = $"{groupName}Volume";
                Assert.IsTrue(presence.AudioMixer.GetFloat(paramName, out float originalDb),
                    $"Expected AudioMixer.GetFloat('{paramName}') to succeed at runtime.");
                Assert.IsTrue(presence.AudioMixer.SetFloat(paramName, originalDb - 1f),
                    $"Expected AudioMixer.SetFloat('{paramName}') to succeed at runtime.");
                Assert.IsTrue(presence.AudioMixer.GetFloat(paramName, out float updatedDb),
                    $"Expected AudioMixer.GetFloat('{paramName}') after SetFloat to succeed.");
                Assert.AreEqual(originalDb - 1f, updatedDb, 0.1f,
                    $"Expected SetFloat('{paramName}') to update runtime mixer value.");
                Assert.IsTrue(presence.AudioMixer.SetFloat(paramName, originalDb),
                    $"Expected AudioMixer.SetFloat('{paramName}') restore to succeed.");
            }

            // Verify footsteps at 30 m have stronger effective gain than the 2D wind bed
            TownAmbience ambience = presence.GetComponentInChildren<TownAmbience>(true);
            Assert.IsNotNull(ambience);
            Assert.IsTrue(presence.AudioMixer.GetFloat("AmbienceVolume", out float ambienceDb),
                "AmbienceVolume must be readable at runtime.");
            Assert.IsTrue(presence.AudioMixer.GetFloat("EnemiesVolume", out float enemiesDb),
                "EnemiesVolume must be readable at runtime.");
            Assert.LessOrEqual(ambienceDb, -8f, $"Expected AmbienceVolume <= -8 dB (got {ambienceDb:F1} dB).");
            Assert.Greater(enemiesDb, ambienceDb + 6f,
                $"Expected EnemiesVolume ({enemiesDb:F1} dB) > AmbienceVolume ({ambienceDb:F1} dB) + 6 dB.");

            float ambienceLinear = ambience.WindBedSource.volume * Mathf.Pow(10f, ambienceDb / 20f);
            float stepAttenuationAt30m = Mathf.Clamp01(beacon.AudioSource.minDistance / Mathf.Max(dist, beacon.AudioSource.minDistance));
            float stepLinearAt30m = beacon.StepVolume * stepAttenuationAt30m * Mathf.Pow(10f, enemiesDb / 20f);

            Assert.Greater(stepLinearAt30m, ambienceLinear,
                $"30 m footsteps (effective gain {stepLinearAt30m:F4}) must stay above 2D wind bed ({ambienceLinear:F4}).");
        }
    }
}
