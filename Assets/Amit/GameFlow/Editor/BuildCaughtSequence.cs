using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.GameFlow.Editor
{
    public static class BuildCaughtSequence
    {
        private const string GameFlowPrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";
        private const string AudioDir = "Assets/Amit/GameFlow/Audio";
        private const string MaterialsDir = "Assets/Amit/GameFlow/Materials";
        private const string BreathClipPath = AudioDir + "/CaughtCloseBreath.wav";
        private const string FootstepClipPath = AudioDir + "/CaughtCloseFootstep.wav";
        private const string GrabHitClipPath = AudioDir + "/CaughtGrabHit.wav";
        private const string BlackCutMaterialPath = MaterialsDir + "/Mat_CaughtBlackCut.mat";
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";

        private const int SampleRate = 44100;

        [MenuItem("BlindSpot/GameFlow/Build Caught Sequence (POL-01)")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit/GameFlow", "Audio");
            EnsureFolder("Assets/Amit/GameFlow", "Materials");

            WriteCloseBreathWav(BreathClipPath);
            WriteCloseFootstepWav(FootstepClipPath);
            WriteGrabHitWav(GrabHitClipPath);
            AssetDatabase.Refresh();

            ConfigureClipImport(BreathClipPath);
            ConfigureClipImport(FootstepClipPath);
            ConfigureClipImport(GrabHitClipPath);

            AudioClip breathClip = AssetDatabase.LoadAssetAtPath<AudioClip>(BreathClipPath);
            AudioClip footstepClip = AssetDatabase.LoadAssetAtPath<AudioClip>(FootstepClipPath);
            AudioClip grabHitClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GrabHitClipPath);
            Material blackCutMat = CreateOrUpdateBlackCutMaterial();
            AudioMixerGroup enemiesGroup = LoadEnemiesMixerGroup();

            WireIntoGameFlowPrefab(enemiesGroup, breathClip, footstepClip, grabHitClip, blackCutMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildCaughtSequence] Generated POL-01 audio clips, Mat_CaughtBlackCut.mat, and wired CaughtSequence onto GameFlow.prefab.");
        }

        private static AudioMixerGroup LoadEnemiesMixerGroup()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                Debug.LogWarning("[BuildCaughtSequence] Could not find BlindSpotMixer at " + MixerPath);
                return null;
            }

            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Enemies");
            if (groups != null && groups.Length > 0)
            {
                return groups[0];
            }

            Debug.LogWarning("[BuildCaughtSequence] Could not find Enemies group in BlindSpotMixer.");
            return null;
        }

        private static Material CreateOrUpdateBlackCutMaterial()
        {
            Shader shader = Shader.Find("BlindSpot/CaughtBlackCutOverlay");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader 'BlindSpot/CaughtBlackCutOverlay' not found.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(BlackCutMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, BlackCutMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void WireIntoGameFlowPrefab(
            AudioMixerGroup enemiesGroup,
            AudioClip breathClip,
            AudioClip footstepClip,
            AudioClip grabHitClip,
            Material blackCutMat)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(GameFlowPrefabPath);
            try
            {
                RunFlowController runFlow = root.GetComponent<RunFlowController>();
                RunScreensController runScreens = root.GetComponentInChildren<RunScreensController>(true);

                Transform seqTransform = root.transform.Find("CaughtSequence");
                GameObject seqGo = seqTransform != null ? seqTransform.gameObject : new GameObject("CaughtSequence");
                seqGo.transform.SetParent(root.transform, false);
                seqGo.transform.localPosition = Vector3.zero;
                seqGo.transform.localRotation = Quaternion.identity;
                seqGo.transform.localScale = Vector3.one;

                CaughtSequenceController controller = seqGo.GetComponent<CaughtSequenceController>();
                if (controller == null)
                {
                    controller = seqGo.AddComponent<CaughtSequenceController>();
                }

                AudioSource breathSource = EnsureSpatialChildSource(seqGo.transform, "BehindHeadBreathSource", enemiesGroup);
                AudioSource actionSource = EnsureSpatialChildSource(seqGo.transform, "BehindHeadActionSource", enemiesGroup);

                SerializedObject seqSo = new SerializedObject(controller);
                seqSo.FindProperty("runScreens").objectReferenceValue = runScreens;
                seqSo.FindProperty("enemiesMixerGroup").objectReferenceValue = enemiesGroup;
                seqSo.FindProperty("behindHeadBreathSource").objectReferenceValue = breathSource;
                seqSo.FindProperty("behindHeadActionSource").objectReferenceValue = actionSource;
                seqSo.FindProperty("closeBreathClip").objectReferenceValue = breathClip;
                seqSo.FindProperty("closeFootstepClip").objectReferenceValue = footstepClip;
                seqSo.FindProperty("grabHitClip").objectReferenceValue = grabHitClip;
                seqSo.FindProperty("blackCutMaterial").objectReferenceValue = blackCutMat;
                seqSo.ApplyModifiedPropertiesWithoutUndo();

                if (runFlow != null)
                {
                    SerializedObject flowSo = new SerializedObject(runFlow);
                    flowSo.FindProperty("caughtSequence").objectReferenceValue = controller;
                    flowSo.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, GameFlowPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static AudioSource EnsureSpatialChildSource(Transform parent, string childName, AudioMixerGroup enemiesGroup)
        {
            Transform child = parent.Find(childName);
            GameObject go = child != null ? child.gameObject : new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null)
            {
                src = go.AddComponent<AudioSource>();
            }

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.spatialize = true;
            src.spatializePostEffects = true;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 0.35f;
            src.maxDistance = 8f;
            src.dopplerLevel = 0f;
            src.priority = 32;
            src.outputAudioMixerGroup = enemiesGroup;

            MetaXRAudioSource meta = go.GetComponent<MetaXRAudioSource>();
            if (meta == null)
            {
                meta = go.AddComponent<MetaXRAudioSource>();
            }

            meta.EnableSpatialization = true;
            return src;
        }

        private static void ConfigureClipImport(string assetPath)
        {
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null)
            {
                return;
            }

            importer.forceToMono = true;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static void WriteCloseBreathWav(string assetPath)
        {
            const float duration = 0.56f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(10101);

            float lp = 0f;
            float hp = 0f;
            float prev = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;

                // Sharp tense inhale-exhale rasp right behind the neck
                float env = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI), 0.7f);
                float raspMod = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 22f * t);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Band-shaped airy breath noise (~400 Hz to 2.8 kHz)
                lp += 0.24f * (white - lp);
                hp = 0.92f * (hp + lp - prev);
                prev = lp;

                float throat = Mathf.Sin(2f * Mathf.PI * (155f - 28f * u) * t) * 0.14f
                    + Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.06f;

                samples[i] = Mathf.Clamp((hp * 1.45f + throat) * env * raspMod, -0.95f, 0.95f);
            }

            WriteMono16BitWav(assetPath, samples, SampleRate);
        }

        private static void WriteCloseFootstepWav(string assetPath)
        {
            const float duration = 0.22f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(20202);

            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;

                // Heavy boot thump on wooden planks
                float thumpEnv = Mathf.Exp(-t * 28f);
                float freq = 92f * Mathf.Exp(-t * 14f) + 46f;
                float thump = Mathf.Sin(2f * Mathf.PI * freq * t) * thumpEnv * 0.72f;

                // Wood plank resonance + boot scuff transient
                float scuffEnv = Mathf.Exp(-t * 48f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.18f * (white - lp);
                float woodRes = Mathf.Sin(2f * Mathf.PI * 195f * t) * Mathf.Exp(-t * 22f) * 0.24f;

                samples[i] = Mathf.Clamp(thump + lp * scuffEnv * 0.65f + woodRes, -0.95f, 0.95f);
            }

            WriteMono16BitWav(assetPath, samples, SampleRate);
        }

        private static void WriteGrabHitWav(string assetPath)
        {
            const float duration = 0.34f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(30303);

            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;

                // Crisp slap / cloth grab transient in the first 35 ms
                float slapEnv = Mathf.Exp(-t * 75f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.42f * (white - lp);
                float slap = lp * slapEnv * 0.95f;

                // Heavy sub-impact punch
                float punchEnv = Mathf.Exp(-t * 16f);
                float punchFreq = 128f * Mathf.Exp(-t * 18f) + 42f;
                float punch = Mathf.Sin(2f * Mathf.PI * punchFreq * t) * punchEnv * 0.85f;

                // Short low crunch tail
                float tailEnv = Mathf.Exp(-t * 12f);
                float crunch = Mathf.Sin(2f * Mathf.PI * 64f * t + white * 0.35f) * tailEnv * 0.22f;

                samples[i] = Mathf.Clamp(slap + punch + crunch, -0.98f, 0.98f);
            }

            WriteMono16BitWav(assetPath, samples, SampleRate);
        }

        private static void WriteMono16BitWav(string assetPath, float[] samples, int sampleRate)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                int dataBytes = samples.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);

                for (int i = 0; i < samples.Length; i++)
                {
                    short pcm = (short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f);
                    bw.Write(pcm);
                }
            }
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
