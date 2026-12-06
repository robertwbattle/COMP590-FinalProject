using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace BlindSpot.Tutorial.Editor
{
    public static class BuildPracticeRange
    {
        private const string RootDir = "Assets/Amit/Tutorial";
        private const string AudioDir = RootDir + "/Audio";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string PrefabsDir = RootDir + "/Prefabs";
        private const string ScenesDir = RootDir + "/Scenes";

        private const string ClangWavPath = AudioDir + "/PracticeTargetClang.wav";
        private const string BodyMatPath = MaterialsDir + "/Mat_PracticeTargetBody.mat";
        private const string HeadMatPath = MaterialsDir + "/Mat_PracticeTargetHead.mat";
        private const string PostMatPath = MaterialsDir + "/Mat_PracticeTargetPost.mat";
        private const string HintBackMatPath = MaterialsDir + "/Mat_PracticeHintBacking.mat";
        private const string PrefabPath = PrefabsDir + "/PracticeRange.prefab";
        private const string SandboxScenePath = ScenesDir + "/PracticeRangeSandbox.unity";
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";

        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string GameFlowPrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";

        private const int SampleRate = 44100;

        [MenuItem("BlindSpot/Tutorial/Build Practice Range Prefab & Sandbox (POL-04)")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit", "Tutorial");
            EnsureFolder(RootDir, "Audio");
            EnsureFolder(RootDir, "Materials");
            EnsureFolder(RootDir, "Prefabs");
            EnsureFolder(RootDir, "Scenes");

            AudioClip clangClip = GenerateClangClip(ClangWavPath);
            AudioMixerGroup weaponsGroup = LoadWeaponsGroup();

            Material bodyMat = CreateOrUpdateLitMat(BodyMatPath, new Color(0.84f, 0.78f, 0.64f, 1f), 0.15f, 0.28f);
            Material headMat = CreateOrUpdateLitMat(HeadMatPath, new Color(0.92f, 0.44f, 0.14f, 1f), 0.10f, 0.35f);
            Material postMat = CreateOrUpdateLitMat(PostMatPath, new Color(0.26f, 0.22f, 0.18f, 1f), 0.05f, 0.20f);
            Material hintBackMat = CreateOrUpdateHintBackingMat(HintBackMatPath);

            GameObject prefab = BuildPracticeRangePrefab(bodyMat, headMat, postMat, hintBackMat, weaponsGroup, clangClip);
            BuildSandboxScene(prefab, postMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildPracticeRange] Built PracticeRange.prefab and PracticeRangeSandbox.unity cleanly.");
        }

        private static GameObject BuildPracticeRangePrefab(
            Material bodyMat,
            Material headMat,
            Material postMat,
            Material hintBackMat,
            AudioMixerGroup weaponsGroup,
            AudioClip clangClip)
        {
            GameObject root = new GameObject("PracticeRange");
            try
            {
                PracticeRangeController controller = root.AddComponent<PracticeRangeController>();

                GameObject targetsRoot = new GameObject("Targets");
                targetsRoot.transform.SetParent(root.transform, false);

                // 3 open-street targets inside Rifle's yaw/pitch arc from (0, 15.9, 4.7)
                // + 1 hidden target inside CoveredEast_HallNorth (x in [34, 44], z in [38, 60])
                PracticeTarget t1 = CreatePracticeTarget(
                    targetsRoot.transform,
                    "PracticeTarget_NearStreet",
                    new Vector3(-5.5f, 0f, 34.0f),
                    isHiddenBuilding: false,
                    bodyMat, headMat, postMat, weaponsGroup, clangClip);

                PracticeTarget t2 = CreatePracticeTarget(
                    targetsRoot.transform,
                    "PracticeTarget_MidStreet",
                    new Vector3(4.0f, 0f, 44.0f),
                    isHiddenBuilding: false,
                    bodyMat, headMat, postMat, weaponsGroup, clangClip);

                PracticeTarget t3 = CreatePracticeTarget(
                    targetsRoot.transform,
                    "PracticeTarget_FarStreet",
                    new Vector3(-3.0f, 0f, 56.0f),
                    isHiddenBuilding: false,
                    bodyMat, headMat, postMat, weaponsGroup, clangClip);

                PracticeTarget t4 = CreatePracticeTarget(
                    targetsRoot.transform,
                    "PracticeTarget_HiddenBuilding",
                    new Vector3(38.5f, 0f, 48.0f),
                    isHiddenBuilding: true,
                    bodyMat, headMat, postMat, weaponsGroup, clangClip);

                GameObject hintsRoot = new GameObject("Hints");
                hintsRoot.transform.SetParent(root.transform, false);

                Vector3 nestEye = new Vector3(0f, 16.5f, 3.8f);
                GameObject gripHint = CreateWorldHint(
                    hintsRoot.transform,
                    "Hint_GripRifle",
                    "Grip both hands on the rifle",
                    new Vector3(0.0f, 16.38f, 4.52f),
                    nestEye,
                    scale: 1.0f,
                    hintBackMat);

                GameObject boltHint = CreateWorldHint(
                    hintsRoot.transform,
                    "Hint_WorkBolt",
                    "Pull the bolt back and forward",
                    new Vector3(0.38f, 16.18f, 4.46f),
                    nestEye,
                    scale: 0.92f,
                    hintBackMat);

                GameObject droneHint = CreateWorldHint(
                    hintsRoot.transform,
                    "Hint_FlyDrone",
                    "Press Y to fly the drone",
                    new Vector3(1.12f, 16.30f, 4.25f),
                    nestEye,
                    scale: 1.0f,
                    hintBackMat);

                GameObject tagHint = CreateWorldHint(
                    hintsRoot.transform,
                    "Hint_TagTarget",
                    "Pull the trigger to tag",
                    new Vector3(36.2f, 6.8f, 46.2f),
                    nestEye,
                    scale: 5.5f,
                    hintBackMat);

                SerializedObject so = new SerializedObject(controller);
                so.FindProperty("targetsRoot").objectReferenceValue = targetsRoot;
                so.FindProperty("hintsRoot").objectReferenceValue = hintsRoot;
                SerializedProperty targetsProp = so.FindProperty("practiceTargets");
                targetsProp.arraySize = 4;
                targetsProp.GetArrayElementAtIndex(0).objectReferenceValue = t1;
                targetsProp.GetArrayElementAtIndex(1).objectReferenceValue = t2;
                targetsProp.GetArrayElementAtIndex(2).objectReferenceValue = t3;
                targetsProp.GetArrayElementAtIndex(3).objectReferenceValue = t4;
                so.FindProperty("gripRifleHint").objectReferenceValue = gripHint;
                so.FindProperty("workBoltHint").objectReferenceValue = boltHint;
                so.FindProperty("flyDroneHint").objectReferenceValue = droneHint;
                so.FindProperty("tagTargetHint").objectReferenceValue = tagHint;
                so.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static PracticeTarget CreatePracticeTarget(
            Transform parent,
            string name,
            Vector3 worldPos,
            bool isHiddenBuilding,
            Material bodyMat,
            Material headMat,
            Material postMat,
            AudioMixerGroup weaponsGroup,
            AudioClip clangClip)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer < 0) enemyLayer = 0;

            GameObject go = new GameObject(name);
            go.layer = enemyLayer;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            // Face toward tower nest at (0, 0, 3.8)
            Vector3 toTower = new Vector3(0f, worldPos.y, 3.8f) - worldPos;
            if (toTower.sqrMagnitude > 0.01f)
            {
                go.transform.rotation = Quaternion.LookRotation(toTower.normalized, Vector3.up);
            }

            PracticeTarget target = go.AddComponent<PracticeTarget>();

            // Wooden support post
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.layer = enemyLayer;
            post.transform.SetParent(go.transform, false);
            post.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            post.transform.localScale = new Vector3(0.10f, 1.10f, 0.10f);
            Object.DestroyImmediate(post.GetComponent<Collider>());
            ConfigureRenderer(post.GetComponent<MeshRenderer>(), postMat);

            // Body target board with HitZone(Body)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "BodyPlate";
            body.layer = enemyLayer;
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            body.transform.localScale = new Vector3(0.58f, 0.82f, 0.12f);
            ConfigureRenderer(body.GetComponent<MeshRenderer>(), bodyMat);
            HitZone bodyZone = body.AddComponent<HitZone>();
            bodyZone.Zone = HitZoneType.Body;
            bodyZone.Owner = target;

            // Head bullseye plate with HitZone(Head)
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "HeadPlate";
            head.layer = enemyLayer;
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.84f, 0f);
            head.transform.localScale = new Vector3(0.32f, 0.34f, 0.16f);
            ConfigureRenderer(head.GetComponent<MeshRenderer>(), headMat);
            HitZone headZone = head.AddComponent<HitZone>();
            headZone.Zone = HitZoneType.Head;
            headZone.Owner = target;

            AudioSource audioSrc = go.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.loop = false;
            audioSrc.spatialBlend = 1f;
            audioSrc.rolloffMode = AudioRolloffMode.Logarithmic;
            audioSrc.minDistance = 8f;
            audioSrc.maxDistance = 85f;
            audioSrc.dopplerLevel = 0f;
            audioSrc.outputAudioMixerGroup = weaponsGroup;

            SerializedObject so = new SerializedObject(target);
            so.FindProperty("isHiddenBuildingTarget").boolValue = isHiddenBuilding;
            SerializedProperty rends = so.FindProperty("targetRenderers");
            rends.arraySize = 2;
            rends.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<MeshRenderer>();
            rends.GetArrayElementAtIndex(1).objectReferenceValue = head.GetComponent<MeshRenderer>();
            so.FindProperty("hitAudioSource").objectReferenceValue = audioSrc;
            so.FindProperty("hitClangClip").objectReferenceValue = clangClip;
            so.ApplyModifiedPropertiesWithoutUndo();

            return target;
        }

        private static GameObject CreateWorldHint(
            Transform parent,
            string name,
            string text,
            Vector3 worldPos,
            Vector3 lookAtPoint,
            float scale,
            Material backingMat)
        {
            int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRaycast < 0) ignoreRaycast = 2;

            GameObject go = new GameObject(name);
            go.layer = ignoreRaycast;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            // TextMesh front face points along -forward, so point +forward away from viewer
            Vector3 awayFromViewer = worldPos - lookAtPoint;
            if (awayFromViewer.sqrMagnitude > 0.001f)
            {
                go.transform.rotation = Quaternion.LookRotation(awayFromViewer.normalized, Vector3.up);
            }

            go.transform.localScale = Vector3.one * scale;

            // Dark translucent backing quad
            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Backing";
            back.layer = ignoreRaycast;
            back.transform.SetParent(go.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            back.transform.localRotation = Quaternion.identity;
            back.transform.localScale = new Vector3(0.42f, 0.085f, 1f);
            Object.DestroyImmediate(back.GetComponent<Collider>());
            ConfigureRenderer(back.GetComponent<MeshRenderer>(), backingMat);

            // Crisp world-space TextMesh (zero TMP dependency)
            GameObject labelGo = new GameObject("Label");
            labelGo.layer = ignoreRaycast;
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = Vector3.zero;
            labelGo.transform.localRotation = Quaternion.identity;

            TextMesh tm = labelGo.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 36;
            tm.characterSize = 0.0068f;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.98f, 0.88f, 0.54f, 1f);

            MeshRenderer textRenderer = labelGo.GetComponent<MeshRenderer>();
            if (textRenderer != null)
            {
                textRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                textRenderer.receiveShadows = false;
            }

            return go;
        }

        private static void BuildSandboxScene(GameObject practiceRangePrefab, Material postMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.9f;
            lightGo.transform.rotation = Quaternion.Euler(24f, -35f, 0f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "SandboxGround";
            ground.transform.position = new Vector3(0f, -0.5f, 40f);
            ground.transform.localScale = new Vector3(120f, 1f, 120f);

            GameObject towerFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            towerFloor.name = "SandboxTowerFloor";
            towerFloor.transform.position = new Vector3(0f, 14.8f, 3.8f);
            towerFloor.transform.localScale = new Vector3(6f, 0.4f, 6f);

            // Penetrable wooden shack wall concealing PracticeTarget_HiddenBuilding at (38.5, 0, 48.0)
            GameObject shackWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shackWall.name = "HiddenTargetWoodWall";
            shackWall.transform.position = new Vector3(34.0f, 2.8f, 48.0f);
            shackWall.transform.localScale = new Vector3(0.3f, 5.5f, 10.0f);
            ConfigureRenderer(shackWall.GetComponent<MeshRenderer>(), postMat);
            shackWall.AddComponent<PenetrableSurface>();

            InstantiateIfFound(PlayerRigPrefabPath, "PlayerRig", new Vector3(0f, 15.0f, 3.8f), scene);
            InstantiateIfFound(RiflePrefabPath, "Rifle", new Vector3(0f, 15.9f, 4.7f), scene);
            InstantiateIfFound(DronePrefabPath, "Drone", new Vector3(2.4f, 16.6f, 3.8f), scene);
            InstantiateIfFound(GameFlowPrefabPath, "GameFlow", new Vector3(0f, 15.0f, 3.8f), scene);

            GameObject rangeInstance = (GameObject)PrefabUtility.InstantiatePrefab(practiceRangePrefab, scene);
            rangeInstance.name = "PracticeRange";
            rangeInstance.transform.position = Vector3.zero;

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static void InstantiateIfFound(string prefabPath, string name, Vector3 pos, Scene scene)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.name = name;
            inst.transform.position = pos;
        }

        private static void ConfigureRenderer(MeshRenderer r, Material mat)
        {
            if (r == null) return;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static Material CreateOrUpdateLitMat(string path, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateHintBackingMat(string path)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetColor("_BaseColor", new Color(0.05f, 0.07f, 0.10f, 0.84f));
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AudioMixerGroup LoadWeaponsGroup()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return null;
            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Weapons");
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        private static AudioClip GenerateClangClip(string assetPath)
        {
            const float duration = 0.28f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(80808);

            float[] freqs = { 740f, 1380f, 2240f, 3410f };
            float[] decays = { 12f, 18f, 26f, 40f };
            float[] amps = { 0.45f, 0.34f, 0.22f, 0.14f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.002f);
                float val = 0f;
                for (int m = 0; m < freqs.Length; m++)
                {
                    val += Mathf.Sin(2f * Mathf.PI * freqs[m] * t) * Mathf.Exp(-t * decays[m]) * amps[m];
                }

                val += (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 160f) * 0.35f;
                samples[i] = Mathf.Clamp(val * attack, -0.95f, 0.95f);
            }

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            using (FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                int dataBytes = samples.Length * 2;
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(SampleRate);
                bw.Write(SampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
                }
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                importer.forceToMono = true;
                AudioImporterSampleSettings s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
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
