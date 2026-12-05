using System;
using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    /// <summary>
    /// Builds DRN-06 assets:
    /// - Generates Assets/Amit/Drone/Audio/DroneMotorWindLoop.wav (2D muffled radio motor hum + wind)
    /// - Generates Assets/Amit/Drone/Audio/DroneStaticBurst.wav (2D radio static burst loop)
    /// - Creates Assets/Amit/Drone/Materials/Mat_DroneFeedOverlay.mat (BlindSpot/DroneFeedOverlay)
    /// - Wires DroneFeedEffects + 2D AudioSources routed to BlindSpotMixer/Drone onto Drone.prefab
    /// - Builds Assets/Amit/Drone/Scenes/DroneFeedSandbox.unity
    /// </summary>
    public static class BuildDroneFeedEffects
    {
        private const string DroneRoot = "Assets/Amit/Drone";
        private const string AudioDir = DroneRoot + "/Audio";
        private const string MaterialsDir = DroneRoot + "/Materials";
        private const string ScenesDir = DroneRoot + "/Scenes";

        private const string MotorWindClipPath = AudioDir + "/DroneMotorWindLoop.wav";
        private const string StaticBurstClipPath = AudioDir + "/DroneStaticBurst.wav";
        private const string OverlayMatPath = MaterialsDir + "/Mat_DroneFeedOverlay.mat";
        private const string DronePrefabPath = DroneRoot + "/Prefabs/Drone.prefab";
        private const string SandboxScenePath = ScenesDir + "/DroneFeedSandbox.unity";

        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        [MenuItem("BlindSpot/Drone/Build Drone Feed Effects & Sound (DRN-06)")]
        public static void BuildAll()
        {
            EnsureFolder(DroneRoot, "Audio");
            EnsureFolder(DroneRoot, "Materials");
            EnsureFolder(DroneRoot, "Scenes");

            AudioClip motorWindClip = GenerateMotorWindLoopWav();
            AudioClip staticBurstClip = GenerateStaticBurstWav();
            Material overlayMat = CreateOrUpdateOverlayMaterial();
            AudioMixerGroup droneGroup = LoadDroneMixerGroup();

            WireDronePrefab(overlayMat, motorWindClip, staticBurstClip, droneGroup);
            BuildFeedSandbox();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDroneFeedEffects] Built drone audio loops, Mat_DroneFeedOverlay.mat, updated Drone.prefab, and created DroneFeedSandbox.unity cleanly.");
        }

        private static AudioClip GenerateMotorWindLoopWav()
        {
            const int sampleRate = 44100;
            const float duration = 3.0f;
            int n = Mathf.RoundToInt(sampleRate * duration);
            float[] raw = new float[n];

            // Deterministic pseudo-random generator for reproducible wind rush
            uint rng = 0x51C3A91Du;
            float pink0 = 0f, pink1 = 0f, pink2 = 0f;

            // Integer cycles over 3.0 s so sine oscillators wrap seamlessly at loop boundary
            const float f1 = 138f;
            const float f2 = 276f;
            const float f3 = 414f;
            const float f4 = 552f;
            const float rotorBeatA = 4f;
            const float rotorBeatB = 7f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sampleRate;
                float white = NextSignedNoise(ref rng);

                pink0 = 0.997f * pink0 + white * 0.029f;
                pink1 = 0.985f * pink1 + white * 0.032f;
                pink2 = 0.950f * pink2 + white * 0.048f;
                float wind = (pink0 + pink1 + pink2 + white * 0.04f) * 1.8f;

                float mod = 0.86f + 0.09f * Mathf.Sin(2f * Mathf.PI * rotorBeatA * t)
                                  + 0.05f * Mathf.Sin(2f * Mathf.PI * rotorBeatB * t);

                float motor =
                    0.46f * Mathf.Sin(2f * Mathf.PI * f1 * t) +
                    0.30f * Mathf.Sin(2f * Mathf.PI * f2 * t + 0.4f) +
                    0.16f * Mathf.Sin(2f * Mathf.PI * f3 * t + 1.1f) +
                    0.08f * Mathf.Sin(2f * Mathf.PI * f4 * t + 2.0f);

                raw[i] = motor * mod * 0.48f + wind * 0.42f;
            }

            // Radio-style muffled band-pass (~240 Hz high-pass, ~1850 Hz low-pass) + gentle saturation
            float[] filtered = ApplyRadioBandPass(raw, sampleRate, 240f, 1850f);
            MakeSeamlessLoop(filtered, sampleRate / 10);

            for (int i = 0; i < filtered.Length; i++)
            {
                float v = filtered[i] * 1.45f;
                filtered[i] = (float)Math.Tanh(v) * 0.72f;
            }

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), MotorWindClipPath);
            WriteMono16BitWav(fullPath, filtered, sampleRate);
            return ImportGeneratedClip(MotorWindClipPath, AudioClipLoadType.DecompressOnLoad);
        }

        private static AudioClip GenerateStaticBurstWav()
        {
            const int sampleRate = 44100;
            const float duration = 1.0f;
            int n = Mathf.RoundToInt(sampleRate * duration);
            float[] raw = new float[n];

            uint rng = 0x9E3779B9u;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sampleRate;
                float white = NextSignedNoise(ref rng);
                float crackle = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 19f * t);
                raw[i] = white * crackle * 0.65f;
            }

            float[] filtered = ApplyRadioBandPass(raw, sampleRate, 550f, 3400f);
            MakeSeamlessLoop(filtered, sampleRate / 20);

            for (int i = 0; i < filtered.Length; i++)
            {
                filtered[i] = Mathf.Clamp(filtered[i] * 0.85f, -1f, 1f);
            }

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), StaticBurstClipPath);
            WriteMono16BitWav(fullPath, filtered, sampleRate);
            return ImportGeneratedClip(StaticBurstClipPath, AudioClipLoadType.DecompressOnLoad);
        }

        private static float NextSignedNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return ((state & 0xFFFFu) / 32767.5f) - 1f;
        }

        private static float[] ApplyRadioBandPass(float[] input, int sampleRate, float hpHz, float lpHz)
        {
            float[] output = new float[input.Length];

            float rcHp = 1f / (2f * Mathf.PI * hpHz);
            float dt = 1f / sampleRate;
            float alphaHp = rcHp / (rcHp + dt);
            float prevIn = 0f;
            float prevHp = 0f;

            float rcLp = 1f / (2f * Mathf.PI * lpHz);
            float alphaLp = dt / (rcLp + dt);
            float lp1 = 0f;
            float lp2 = 0f;

            int warmup = Mathf.Min(input.Length, sampleRate / 5);
            for (int i = input.Length - warmup; i < input.Length; i++)
            {
                float x = input[i];
                prevHp = alphaHp * (prevHp + x - prevIn);
                prevIn = x;
                lp1 += alphaLp * (prevHp - lp1);
                lp2 += alphaLp * (lp1 - lp2);
            }

            for (int i = 0; i < input.Length; i++)
            {
                float x = input[i];
                prevHp = alphaHp * (prevHp + x - prevIn);
                prevIn = x;
                lp1 += alphaLp * (prevHp - lp1);
                lp2 += alphaLp * (lp1 - lp2);
                output[i] = lp2;
            }

            return output;
        }

        private static void MakeSeamlessLoop(float[] buffer, int fadeSamples)
        {
            int count = Mathf.Min(fadeSamples, buffer.Length / 4);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                int tailIdx = buffer.Length - count + i;
                buffer[i] = Mathf.Lerp(buffer[tailIdx], buffer[i], t);
            }
        }

        private static AudioClip ImportGeneratedClip(string assetPath, AudioClipLoadType loadType)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                importer.forceToMono = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = loadType;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null)
            {
                throw new InvalidOperationException($"Failed to import generated AudioClip at {assetPath}");
            }

            return clip;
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
                bw.Write((short)1);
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

        private static Material CreateOrUpdateOverlayMaterial()
        {
            Shader shader = Shader.Find("BlindSpot/DroneFeedOverlay");
            if (shader == null)
            {
                throw new InvalidOperationException("[BuildDroneFeedEffects] Shader 'BlindSpot/DroneFeedOverlay' not found.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(OverlayMatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, OverlayMatPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_TintColor", new Color(0.68f, 0.86f, 0.82f, 1f));
            mat.SetFloat("_FeedOpacity", 1f);
            mat.SetFloat("_ScanlineStrength", 0.055f);
            mat.SetFloat("_ScanlineCount", 240f);
            mat.SetFloat("_GrainStrength", 0.05f);
            mat.SetFloat("_StaticIntensity", 0.02f);
            mat.SetFloat("_EdgeVignette", 0.14f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AudioMixerGroup LoadDroneMixerGroup()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                return null;
            }

            AudioMixerGroup[] matches = mixer.FindMatchingGroups("Drone");
            for (int i = 0; i < matches.Length; i++)
            {
                if (matches[i] != null && matches[i].name == "Drone")
                {
                    return matches[i];
                }
            }

            return matches.Length > 0 ? matches[0] : null;
        }

        private static void WireDronePrefab(
            Material overlayMat,
            AudioClip motorWindClip,
            AudioClip staticBurstClip,
            AudioMixerGroup droneGroup)
        {
            GameObject droneRoot = PrefabUtility.LoadPrefabContents(DronePrefabPath);
            try
            {
                DroneModeController mode = droneRoot.GetComponent<DroneModeController>();
                DroneFlightController flight = droneRoot.GetComponent<DroneFlightController>();
                DroneFeedEffects feed = droneRoot.GetComponent<DroneFeedEffects>();
                if (feed == null)
                {
                    feed = droneRoot.AddComponent<DroneFeedEffects>();
                }

                AudioSource motorSource = EnsureAudioChild(droneRoot.transform, "DroneMotorWindAudio", motorWindClip, droneGroup);
                AudioSource staticSource = EnsureAudioChild(droneRoot.transform, "DroneStaticBurstAudio", staticBurstClip, droneGroup);

                SerializedObject so = new SerializedObject(feed);
                so.FindProperty("modeController").objectReferenceValue = mode;
                so.FindProperty("flightController").objectReferenceValue = flight;
                so.FindProperty("feedOverlayMaterial").objectReferenceValue = overlayMat;
                so.FindProperty("distanceFromHead").floatValue = 0.25f;
                so.FindProperty("quadScale").floatValue = 0.78f;
                so.FindProperty("feedTint").colorValue = new Color(0.68f, 0.86f, 0.82f, 1f);
                so.FindProperty("scanlineStrength").floatValue = 0.055f;
                so.FindProperty("scanlineCount").floatValue = 240f;
                so.FindProperty("grainStrength").floatValue = 0.05f;
                so.FindProperty("edgeVignette").floatValue = 0.14f;
                so.FindProperty("baseStaticIntensity").floatValue = 0.02f;
                so.FindProperty("switchBurstIntensity").floatValue = 0.85f;
                so.FindProperty("enterSwitchBurstDuration").floatValue = 0.35f;
                so.FindProperty("exitSwitchBurstDuration").floatValue = 0.22f;
                so.FindProperty("edgeWarningDistance").floatValue = 10f;
                so.FindProperty("maxEdgeStaticIntensity").floatValue = 0.78f;
                so.FindProperty("motorWindSource").objectReferenceValue = motorSource;
                so.FindProperty("motorWindLoopClip").objectReferenceValue = motorWindClip;
                so.FindProperty("staticBurstSource").objectReferenceValue = staticSource;
                so.FindProperty("staticBurstClip").objectReferenceValue = staticBurstClip;
                so.FindProperty("droneMixerGroup").objectReferenceValue = droneGroup;
                so.FindProperty("idleMotorVolume").floatValue = 0.26f;
                so.FindProperty("movingMotorVolume").floatValue = 0.40f;
                so.FindProperty("idleMotorPitch").floatValue = 0.94f;
                so.FindProperty("movingMotorPitch").floatValue = 1.16f;
                so.FindProperty("maxStaticAudioVolume").floatValue = 0.30f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(droneRoot, DronePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(droneRoot);
            }
        }

        private static AudioSource EnsureAudioChild(
            Transform parent,
            string childName,
            AudioClip clip,
            AudioMixerGroup mixerGroup)
        {
            Transform existing = parent.Find(childName);
            GameObject childGo = existing != null ? existing.gameObject : new GameObject(childName);
            childGo.layer = parent.gameObject.layer;
            childGo.transform.SetParent(parent, false);
            childGo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            childGo.transform.localScale = Vector3.one;

            AudioSource source = childGo.GetComponent<AudioSource>();
            if (source == null)
            {
                source = childGo.AddComponent<AudioSource>();
            }

            source.clip = clip;
            source.outputAudioMixerGroup = mixerGroup;
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.spatialize = false;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            return source;
        }

        private static void BuildFeedSandbox()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.0f;
            dirLight.color = new Color(1.0f, 0.78f, 0.56f);
            lightGo.transform.rotation = Quaternion.Euler(25f, -30f, 0f);

            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            TowerAnchors anchors = null;
            if (townPrefab != null)
            {
                GameObject town = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                town.name = "Town";
                town.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = town.GetComponent<TowerAnchors>();
            }

            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            if (presencePrefab != null)
            {
                GameObject presence = (GameObject)PrefabUtility.InstantiatePrefab(presencePrefab, scene);
                presence.name = "Presence";
                presence.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null && anchors != null && anchors.Nest != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            }

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            if (dronePrefab != null)
            {
                GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab, scene);
                drone.name = "Drone";
                if (anchors != null && anchors.DroneLaunch != null)
                {
                    drone.transform.SetPositionAndRotation(anchors.DroneLaunch.position, anchors.DroneLaunch.rotation);
                }
            }

            GameObject debugGo = new GameObject("SignalsDebugger");
            debugGo.AddComponent<SignalsDebugger>();

            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                GameObject t1 = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                t1.name = "TestTarget_Street";
                t1.transform.SetPositionAndRotation(new Vector3(0f, 0f, 24f), Quaternion.Euler(0f, 180f, 0f));

                GameObject t2 = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                t2.name = "TestTarget_Flank";
                t2.transform.SetPositionAndRotation(new Vector3(14f, 0f, 34f), Quaternion.Euler(0f, 210f, 0f));
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
