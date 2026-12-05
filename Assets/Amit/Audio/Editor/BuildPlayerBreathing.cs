using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio.Editor
{
    public static class BuildPlayerBreathing
    {
        private const string AudioRoot = "Assets/Amit/Audio";
        private const string GeneratedDir = AudioRoot + "/Generated";
        private const string MaterialsDir = AudioRoot + "/Materials";
        private const string PrefabsDir = AudioRoot + "/Prefabs";

        private const string InhaleClipPath = GeneratedDir + "/BreathInhale.wav";
        private const string ExhaleClipPath = GeneratedDir + "/BreathExhale.wav";
        private const string FogTexturePath = GeneratedDir + "/BreathFogPuff.png";
        private const string FogMaterialPath = MaterialsDir + "/Mat_BreathFog.mat";
        private const string BreathingPrefabPath = PrefabsDir + "/Breathing.prefab";
        private const string PresencePrefabPath = PrefabsDir + "/Presence.prefab";
        private const string MixerPath = AudioRoot + "/Mixers/BlindSpotMixer.mixer";

        private const int SampleRate = 44100;

        [MenuItem("BlindSpot/Audio/Build Player Breathing & Fog (POL-03)")]
        public static void BuildAll()
        {
            EnsureFolder(AudioRoot, "Generated");
            EnsureFolder(AudioRoot, "Materials");
            EnsureFolder(AudioRoot, "Prefabs");

            AudioClip inhaleClip = GenerateBreathClip(InhaleClipPath, durationSeconds: 0.72f, seed: 70701, isExhale: false);
            AudioClip exhaleClip = GenerateBreathClip(ExhaleClipPath, durationSeconds: 0.92f, seed: 70702, isExhale: true);
            Texture2D puffTex = GenerateSoftPuffTexture(FogTexturePath);
            Material fogMat = CreateOrUpdateFogMaterial(puffTex);
            AudioMixerGroup heartbeatGroup = LoadHeartbeatGroup();

            GameObject breathingPrefab = BuildBreathingPrefab(inhaleClip, exhaleClip, heartbeatGroup, fogMat);
            NestIntoPresencePrefab(breathingPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildPlayerBreathing] Built BreathInhale.wav, BreathExhale.wav, BreathFogPuff.png, Mat_BreathFog.mat, Breathing.prefab, and nested Breathing into Presence.prefab.");
        }

        private static AudioMixerGroup LoadHeartbeatGroup()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                Debug.LogWarning("[BuildPlayerBreathing] BlindSpotMixer not found at " + MixerPath);
                return null;
            }

            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Heartbeat");
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        private static AudioClip GenerateBreathClip(string assetPath, float durationSeconds, int seed, bool isExhale)
        {
            int count = Mathf.RoundToInt(durationSeconds * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(seed);

            float lp = 0f;
            float hp = 0f;
            float prev = 0f;
            float lpCoeff = isExhale ? 0.14f : 0.19f;
            float hpCoeff = isExhale ? 0.94f : 0.91f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / durationSeconds;

                // Soft asymmetric natural breath envelope (zero click at endpoints)
                float attackPow = isExhale ? 0.85f : 1.15f;
                float decayPow = isExhale ? 1.55f : 1.05f;
                float env = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI), 0.5f * (attackPow + decayPow));
                if (isExhale)
                {
                    env *= Mathf.Lerp(1.1f, 0.35f, u);
                }

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += lpCoeff * (white - lp);
                hp = hpCoeff * (hp + lp - prev);
                prev = lp;

                // Subtle soft chest/air resonance
                float formant = Mathf.Sin(2f * Mathf.PI * (isExhale ? 290f : 370f) * t) * 0.035f;

                float endTaper = 1f;
                if (t < 0.03f) endTaper = t / 0.03f;
                else if (t > durationSeconds - 0.04f) endTaper = Mathf.Clamp01((durationSeconds - t) / 0.04f);

                samples[i] = Mathf.Clamp((hp * 1.15f + formant) * env * endTaper, -0.90f, 0.90f);
            }

            WriteMono16BitWav(Path.Combine(Directory.GetCurrentDirectory(), assetPath), samples, SampleRate);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                importer.forceToMono = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null)
            {
                throw new InvalidOperationException("Failed to import generated breath clip at " + assetPath);
            }

            return clip;
        }

        private static Texture2D GenerateSoftPuffTexture(string assetPath)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Smooth Gaussian-like radial puff that cleanly reaches 0 well inside edges
                    float radial = Mathf.Clamp01(1f - r);
                    float alpha = radial * radial * Mathf.Exp(-r * r * 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdateFogMaterial(Texture2D puffTex)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Particles/Standard Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(FogMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, FogMaterialPath);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            // Configure transparent alpha-blended unlit particle rendering
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetColor("_BaseColor", new Color(0.86f, 0.91f, 0.97f, 0.14f));
            if (puffTex != null)
            {
                mat.SetTexture("_BaseMap", puffTex);
                mat.mainTexture = puffTex;
            }

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildBreathingPrefab(
            AudioClip inhaleClip,
            AudioClip exhaleClip,
            AudioMixerGroup heartbeatGroup,
            Material fogMat)
        {
            GameObject root = new GameObject("Breathing");
            try
            {
                AudioSource src = root.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.dopplerLevel = 0f;
                src.priority = 128;
                src.volume = 0.10f;
                src.outputAudioMixerGroup = heartbeatGroup;

                GameObject fogGo = new GameObject("BreathFogEmitter");
                fogGo.transform.SetParent(root.transform, false);
                fogGo.transform.localPosition = Vector3.zero;
                fogGo.transform.localRotation = Quaternion.identity;

                ParticleSystem ps = fogGo.AddComponent<ParticleSystem>();
                ConfigureBreathFogParticleSystem(ps, fogMat);

                PlayerBreathing breathing = root.AddComponent<PlayerBreathing>();
                SerializedObject so = new SerializedObject(breathing);
                so.FindProperty("breathSource").objectReferenceValue = src;
                so.FindProperty("inhaleClip").objectReferenceValue = inhaleClip;
                so.FindProperty("exhaleClip").objectReferenceValue = exhaleClip;
                so.FindProperty("breathFogParticles").objectReferenceValue = ps;
                so.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, BreathingPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureBreathFogParticleSystem(ParticleSystem ps, Material fogMat)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.085f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.86f, 0.91f, 0.97f, 0.13f);
            main.gravityModifier = -0.04f; // Warm breath drifts slightly upward in cool dusk air

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f; // Emit only on explicit exhale puffs

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.015f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.4f, 1.15f),
                new Keyframe(1f, 1.85f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystem.ColorOverLifetimeModule colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.18f),
                    new GradientAlphaKey(0.45f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = fogMat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        private static void NestIntoPresencePrefab(GameObject breathingPrefab)
        {
            GameObject presenceRoot = PrefabUtility.LoadPrefabContents(PresencePrefabPath);
            try
            {
                Transform existing = presenceRoot.transform.Find("Breathing");
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(breathingPrefab, presenceRoot.transform);
                instance.name = "Breathing";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                PrefabUtility.SaveAsPrefabAsset(presenceRoot, PresencePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(presenceRoot);
            }
        }

        private static void WriteMono16BitWav(string filePath, float[] samples, int sampleRate)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                int dataSize = samples.Length * 2;
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataSize);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataSize);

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
