using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Weapons.Editor
{
    public static class BuildShellCasings
    {
        private const string WeaponsRoot = "Assets/Amit/Weapons";
        private const string AudioDir = WeaponsRoot + "/Audio";
        private const string MaterialsDir = WeaponsRoot + "/Materials";
        private const string PrefabsDir = WeaponsRoot + "/Prefabs";

        private const string ClinkWavPath = AudioDir + "/CasingClink.wav";
        private const string BrassMatPath = MaterialsDir + "/ShellCasingBrass.mat";
        private const string PhysicsMatPath = MaterialsDir + "/BrassCasingPhysics.physicMaterial";
        private const string CasingPrefabPath = PrefabsDir + "/Casing.prefab";
        private const string RiflePrefabPath = PrefabsDir + "/Rifle.prefab";
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";

        private const int SampleRate = 44100;

        [MenuItem("BlindSpot/Weapons/Build Shell Casings (POL-02)")]
        public static void BuildAll()
        {
            EnsureFolder(WeaponsRoot, "Audio");
            EnsureFolder(WeaponsRoot, "Materials");

            WriteCasingClinkWav(ClinkWavPath);
            AssetDatabase.Refresh();
            ConfigureClinkImport(ClinkWavPath);

            AudioClip clinkClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClinkWavPath);
            Material brassMat = CreateOrUpdateInstancedBrassMaterial();
            PhysicsMaterial physicsMat = CreateOrUpdateCasingPhysicsMaterial();
            AudioMixerGroup weaponsGroup = LoadWeaponsMixerGroup();

            ShellCasing casingPrefab = UpdateCasingPrefab(brassMat, physicsMat);
            WireIntoRiflePrefab(casingPrefab, weaponsGroup, clinkClip);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildShellCasings] Built CasingClink.wav, ShellCasingBrass.mat, BrassCasingPhysics.physicMaterial, updated Casing.prefab, and wired ShellCasingPool onto Rifle.prefab.");
        }

        private static AudioMixerGroup LoadWeaponsMixerGroup()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                Debug.LogWarning("[BuildShellCasings] BlindSpotMixer not found at " + MixerPath);
                return null;
            }

            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Weapons");
            if (groups != null && groups.Length > 0)
            {
                return groups[0];
            }

            Debug.LogWarning("[BuildShellCasings] Weapons mixer group not found in BlindSpotMixer.");
            return null;
        }

        private static Material CreateOrUpdateInstancedBrassMaterial()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(BrassMatPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, BrassMatPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            mat.SetColor("_BaseColor", new Color(0.88f, 0.68f, 0.24f, 1f));
            mat.SetFloat("_Metallic", 0.88f);
            mat.SetFloat("_Smoothness", 0.72f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static PhysicsMaterial CreateOrUpdateCasingPhysicsMaterial()
        {
            PhysicsMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMatPath);
            if (mat == null)
            {
                mat = new PhysicsMaterial("BrassCasingPhysics");
                AssetDatabase.CreateAsset(mat, PhysicsMatPath);
            }

            mat.bounciness = 0.48f;
            mat.dynamicFriction = 0.35f;
            mat.staticFriction = 0.45f;
            mat.bounceCombine = PhysicsMaterialCombine.Maximum;
            mat.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static ShellCasing UpdateCasingPrefab(Material brassMat, PhysicsMaterial physicsMat)
        {
            int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRaycastLayer < 0) ignoreRaycastLayer = 2;

            LayerMask excludedLayers = LayerMask.GetMask("Player", "Drone", "Enemy");

            GameObject root = PrefabUtility.LoadPrefabContents(CasingPrefabPath);
            try
            {
                root.layer = ignoreRaycastLayer;
                root.transform.localScale = new Vector3(0.012f, 0.032f, 0.012f);

                MeshRenderer renderer = root.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = brassMat;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                CapsuleCollider col = root.GetComponent<CapsuleCollider>();
                if (col == null)
                {
                    col = root.AddComponent<CapsuleCollider>();
                }

                col.sharedMaterial = physicsMat;
                col.excludeLayers = excludedLayers;

                Rigidbody rb = root.GetComponent<Rigidbody>();
                if (rb == null)
                {
                    rb = root.AddComponent<Rigidbody>();
                }

                rb.mass = 0.012f;
                rb.linearDamping = 0.08f;
                rb.angularDamping = 0.12f;
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                if (root.GetComponent<ShellCasing>() == null)
                {
                    root.AddComponent<ShellCasing>();
                }

                PrefabUtility.SaveAsPrefabAsset(root, CasingPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            GameObject savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CasingPrefabPath);
            return savedPrefab != null ? savedPrefab.GetComponent<ShellCasing>() : null;
        }

        private static void WireIntoRiflePrefab(
            ShellCasing casingPrefab,
            AudioMixerGroup weaponsGroup,
            AudioClip clinkClip)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(RiflePrefabPath);
            try
            {
                ShellCasingPool pool = root.GetComponent<ShellCasingPool>();
                if (pool == null)
                {
                    pool = root.AddComponent<ShellCasingPool>();
                }

                SerializedObject poolSo = new SerializedObject(pool);
                poolSo.FindProperty("casingPrefab").objectReferenceValue = casingPrefab;
                poolSo.FindProperty("maxFloorCasings").intValue = 20;
                poolSo.FindProperty("weaponsMixerGroup").objectReferenceValue = weaponsGroup;
                poolSo.FindProperty("clinkClip").objectReferenceValue = clinkClip;
                poolSo.ApplyModifiedPropertiesWithoutUndo();

                RifleAction action = root.GetComponent<RifleAction>();
                if (action != null)
                {
                    SerializedObject actionSo = new SerializedObject(action);
                    actionSo.FindProperty("_casingPool").objectReferenceValue = pool;
                    actionSo.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, RiflePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureClinkImport(string assetPath)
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

        private static void WriteCasingClinkWav(string assetPath)
        {
            const float duration = 0.14f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(50505);

            // Metallic brass tube modal partials (Hz) + crisp contact transient
            float[] freqs = { 2860f, 4690f, 6820f, 9140f, 11850f };
            float[] decays = { 34f, 44f, 58f, 75f, 95f };
            float[] amps = { 0.42f, 0.34f, 0.24f, 0.16f, 0.10f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.0012f);

                float ring = 0f;
                for (int m = 0; m < freqs.Length; m++)
                {
                    ring += Mathf.Sin(2f * Mathf.PI * freqs[m] * t) * Mathf.Exp(-t * decays[m]) * amps[m];
                }

                float strike = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 280f) * 0.45f;
                samples[i] = Mathf.Clamp((ring + strike) * attack, -0.95f, 0.95f);
            }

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
                bw.Write(SampleRate);
                bw.Write(SampleRate * 2);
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
