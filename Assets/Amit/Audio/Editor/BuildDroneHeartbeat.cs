using System;
using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace BlindSpot.Audio.Editor
{
    /// <summary>
    /// Builds AUD-03 assets:
    /// - Generates Assets/Amit/Audio/Generated/HeartbeatLubDub.wav (warm low-frequency double beat)
    /// - Builds Assets/Amit/Audio/Prefabs/Heartbeat.prefab routed to the Heartbeat mixer group
    /// - Nests Heartbeat.prefab inside Assets/Amit/Audio/Prefabs/Presence.prefab
    /// - Builds Assets/Amit/Audio/Scenes/HeartbeatSandbox.unity with SignalsDebugger auto-ramp
    ///   and a walking TestTarget to verify footsteps remain clearly audible.
    /// </summary>
    public static class BuildDroneHeartbeat
    {
        private const string AudioRoot = "Assets/Amit/Audio";
        private const string GeneratedDir = AudioRoot + "/Generated";
        private const string HeartbeatClipPath = GeneratedDir + "/HeartbeatLubDub.wav";
        private const string HeartbeatPrefabPath = AudioRoot + "/Prefabs/Heartbeat.prefab";
        private const string PresencePrefabPath = AudioRoot + "/Prefabs/Presence.prefab";
        private const string MixerPath = AudioRoot + "/Mixers/BlindSpotMixer.mixer";
        private const string SandboxScenePath = AudioRoot + "/Scenes/HeartbeatSandbox.unity";

        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        [MenuItem("BlindSpot/Audio/Build Drone Heartbeat (AUD-03)")]
        public static void BuildAll()
        {
            EnsureFolder(AudioRoot, "Generated");
            EnsureFolder(AudioRoot, "Prefabs");
            EnsureFolder(AudioRoot, "Scenes");

            AudioClip heartbeatClip = GenerateHeartbeatWavAsset();
            AudioMixerGroup heartbeatGroup = LoadHeartbeatMixerGroup();
            GameObject heartbeatPrefab = BuildHeartbeatPrefab(heartbeatClip, heartbeatGroup);
            AttachHeartbeatToPresencePrefab(heartbeatPrefab);
            BuildHeartbeatSandbox();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDroneHeartbeat] Built HeartbeatLubDub.wav, Heartbeat.prefab, updated Presence.prefab, and created HeartbeatSandbox.unity cleanly.");
        }

        private static AudioClip GenerateHeartbeatWavAsset()
        {
            const int sampleRate = 44100;
            const float durationSeconds = 0.36f;
            int sampleCount = Mathf.RoundToInt(sampleRate * durationSeconds);
            float[] samples = new float[sampleCount];

            // S1 ("lub"): warm low thump peaking early around 78 -> 50 Hz
            // S2 ("dub"): slightly tighter/higher thump starting at 0.145 s around 92 -> 58 Hz
            double phase1 = 0.0;
            double phase1Harm = 0.0;
            double phase2 = 0.0;
            double phase2Harm = 0.0;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float value = 0f;

                // S1 pulse
                if (t < 0.14f)
                {
                    float env = SmoothAttackDecay(t, 0.010f, 0.028f);
                    float freq = Mathf.Lerp(78f, 50f, Mathf.Clamp01(t / 0.09f));
                    phase1 += 2.0 * Math.PI * freq / sampleRate;
                    phase1Harm += 2.0 * Math.PI * (freq * 1.92f) / sampleRate;
                    value += env * (0.82f * (float)Math.Sin(phase1) + 0.18f * (float)Math.Sin(phase1Harm));
                }

                // S2 pulse
                float t2 = t - 0.145f;
                if (t2 >= 0f && t2 < 0.16f)
                {
                    float env2 = SmoothAttackDecay(t2, 0.008f, 0.022f);
                    float freq2 = Mathf.Lerp(92f, 58f, Mathf.Clamp01(t2 / 0.08f));
                    phase2 += 2.0 * Math.PI * freq2 / sampleRate;
                    phase2Harm += 2.0 * Math.PI * (freq2 * 1.95f) / sampleRate;
                    value += 0.72f * env2 * (0.80f * (float)Math.Sin(phase2) + 0.20f * (float)Math.Sin(phase2Harm));
                }

                // Gentle end taper to guarantee zero click
                float endTaper = 1f;
                if (t > durationSeconds - 0.02f)
                {
                    endTaper = Mathf.Clamp01((durationSeconds - t) / 0.02f);
                }

                samples[i] = Mathf.Clamp(value * endTaper * 0.90f, -1f, 1f);
            }

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), HeartbeatClipPath);
            WriteMono16BitWav(fullPath, samples, sampleRate);

            AssetDatabase.ImportAsset(HeartbeatClipPath, ImportAssetOptions.ForceUpdate);

            AudioImporter importer = AssetImporter.GetAtPath(HeartbeatClipPath) as AudioImporter;
            if (importer != null)
            {
                importer.forceToMono = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(HeartbeatClipPath);
            if (clip == null)
            {
                throw new InvalidOperationException($"Failed to import generated AudioClip at {HeartbeatClipPath}");
            }

            return clip;
        }

        private static float SmoothAttackDecay(float t, float attackSec, float decayTau)
        {
            if (t <= 0f)
            {
                return 0f;
            }

            float attack = t < attackSec ? Mathf.Sin((t / attackSec) * Mathf.PI * 0.5f) : 1f;
            float decay = Mathf.Exp(-Mathf.Max(0f, t - attackSec * 0.5f) / decayTau);
            return attack * decay;
        }

        private static void WriteMono16BitWav(string filePath, float[] samples, int sampleRate)
        {
            const short channels = 1;
            const short bitsPerSample = 16;
            int byteRate = sampleRate * channels * (bitsPerSample / 8);
            short blockAlign = (short)(channels * (bitsPerSample / 8));
            int dataSize = samples.Length * blockAlign;

            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataSize);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });

                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write(channels);
                bw.Write(sampleRate);
                bw.Write(byteRate);
                bw.Write(blockAlign);
                bw.Write(bitsPerSample);

                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataSize);

                for (int i = 0; i < samples.Length; i++)
                {
                    short pcm = (short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f);
                    bw.Write(pcm);
                }
            }
        }

        private static AudioMixerGroup LoadHeartbeatMixerGroup()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                throw new InvalidOperationException($"BlindSpotMixer not found at {MixerPath}");
            }

            AudioMixerGroup[] matches = mixer.FindMatchingGroups("Heartbeat");
            for (int i = 0; i < matches.Length; i++)
            {
                if (matches[i] != null && matches[i].name == "Heartbeat")
                {
                    return matches[i];
                }
            }

            throw new InvalidOperationException("Heartbeat mixer group not found on BlindSpotMixer.");
        }

        private static GameObject BuildHeartbeatPrefab(AudioClip clip, AudioMixerGroup heartbeatGroup)
        {
            GameObject root = new GameObject("Heartbeat");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            AudioSource source = root.AddComponent<AudioSource>();
            source.clip = clip;
            source.outputAudioMixerGroup = heartbeatGroup;
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.spatialize = false;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            source.priority = 64;

            DroneHeartbeat heartbeat = root.AddComponent<DroneHeartbeat>();
            SerializedObject so = new SerializedObject(heartbeat);
            so.FindProperty("heartbeatSource").objectReferenceValue = source;
            so.FindProperty("heartbeatClip").objectReferenceValue = clip;
            so.FindProperty("maxVolume").floatValue = 0.55f;
            so.FindProperty("silentBelowSeconds").floatValue = 5f;
            so.FindProperty("fullVolumeSeconds").floatValue = 20f;
            so.FindProperty("minBpm").floatValue = 70f;
            so.FindProperty("maxBpm").floatValue = 140f;
            so.FindProperty("towerFadeOutSeconds").floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, HeartbeatPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static void AttachHeartbeatToPresencePrefab(GameObject heartbeatPrefab)
        {
            GameObject presenceRoot = PrefabUtility.LoadPrefabContents(PresencePrefabPath);
            try
            {
                presenceRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                presenceRoot.transform.localScale = Vector3.one;

                for (int i = presenceRoot.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = presenceRoot.transform.GetChild(i);
                    if (child.name == "Heartbeat" || child.GetComponent<DroneHeartbeat>() != null)
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(heartbeatPrefab, presenceRoot.transform);
                instance.name = "Heartbeat";
                instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;

                PrefabUtility.SaveAsPrefabAsset(presenceRoot, PresencePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(presenceRoot);
            }
        }

        private static void BuildHeartbeatSandbox()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.0f;
            dirLight.color = new Color(1.0f, 0.74f, 0.50f);
            lightGo.transform.rotation = Quaternion.Euler(22f, -35f, 0f);

            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            TowerAnchors anchors = null;
            if (townPrefab != null)
            {
                GameObject townInstance = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                townInstance.name = "Town";
                townInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = townInstance.GetComponent<TowerAnchors>();
            }

            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            if (presencePrefab != null)
            {
                GameObject presenceInstance = (GameObject)PrefabUtility.InstantiatePrefab(presencePrefab, scene);
                presenceInstance.name = "Presence";
                presenceInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null && anchors != null && anchors.Nest != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            }

            // SignalsDebugger configured for AUD-03 auto ramp testing in Drone mode
            GameObject debugGo = new GameObject("SignalsDebugger");
            SignalsDebugger debugger = debugGo.AddComponent<SignalsDebugger>();
            SerializedObject debugSo = new SerializedObject(debugger);
            debugSo.FindProperty("targetMode").enumValueIndex = (int)PlayerMode.Drone;
            debugSo.FindProperty("autoRampDanger").boolValue = true;
            debugSo.FindProperty("autoRampMaxSeconds").floatValue = 25f;
            debugSo.FindProperty("autoRampSpeed").floatValue = 1f;
            debugSo.ApplyModifiedPropertiesWithoutUndo();

            // Walking TestTarget so testers can verify footsteps remain clearly audible over the heartbeat
            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                GameObject walker = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                walker.name = "TestTarget_FootstepCheck";
                walker.transform.SetPositionAndRotation(new Vector3(4f, 0f, 18f), Quaternion.Euler(0f, 180f, 0f));

                TestTarget tt = walker.GetComponent<TestTarget>();
                if (tt != null)
                {
                    SerializedObject ttSo = new SerializedObject(tt);
                    ttSo.FindProperty("enablePatrol").boolValue = true;
                    ttSo.FindProperty("patrolDistance").floatValue = 12f;
                    ttSo.FindProperty("patrolSpeed").floatValue = 2.5f;
                    ttSo.FindProperty("patrolAxis").vector3Value = Vector3.right;
                    ttSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static void EnsureFolder(string parent, string childName)
        {
            string full = $"{parent}/{childName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, childName);
            }
        }
    }
}
