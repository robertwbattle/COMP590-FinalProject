using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Enemies.Editor
{
    public static class BuildEnemyPrefab
    {
        private const string MaterialsDir = "Assets/Amit/Enemies/Materials";
        private const string PrefabsDir = "Assets/Amit/Enemies/Prefabs";
        private const string ScenesDir = "Assets/Amit/Enemies/Scenes";

        private const string BodyMatPath = MaterialsDir + "/Mat_EnemyBody.mat";
        private const string HeadMatPath = MaterialsDir + "/Mat_EnemyHead.mat";
        private const string GroundMatPath = MaterialsDir + "/Mat_EnemySandboxGround.mat";
        private const string EnemyPrefabPath = PrefabsDir + "/Enemy.prefab";
        private const string SandboxScenePath = ScenesDir + "/EnemySandbox.unity";

        [MenuItem("BlindSpot/Enemies/Build Enemy Prefab and Sandbox")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit", "Enemies");
            EnsureFolder("Assets/Amit/Enemies", "Materials");
            EnsureFolder("Assets/Amit/Enemies", "Prefabs");
            EnsureFolder("Assets/Amit/Enemies", "Scenes");

            Material bodyMat = CreateOrUpdateLitMaterial(BodyMatPath, new Color(0.68f, 0.21f, 0.19f, 1f), 0.22f);
            Material headMat = CreateOrUpdateLitMaterial(HeadMatPath, new Color(0.95f, 0.78f, 0.26f, 1f), 0.30f);
            Material groundMat = CreateOrUpdateLitMaterial(GroundMatPath, new Color(0.28f, 0.30f, 0.33f, 1f), 0.12f);

            GameObject enemyPrefab = BuildPrefab(bodyMat, headMat);
            BuildSandboxScene(enemyPrefab, groundMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildEnemyPrefab] Built Enemy.prefab and EnemySandbox.unity cleanly.");
        }

        private static GameObject BuildPrefab(Material bodyMat, Material headMat)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer < 0)
            {
                Debug.LogWarning("[BuildEnemyPrefab] 'Enemy' layer not found; falling back to layer 7.");
                enemyLayer = 7;
            }

            GameObject root = new GameObject("Enemy");
            root.layer = enemyLayer;
            EnemyController controller = root.AddComponent<EnemyController>();

            GameObject visuals = new GameObject("Visuals");
            visuals.transform.SetParent(root.transform, false);
            visuals.layer = enemyLayer;

            // Body: human torso+legs capsule (~1.35 m tall, diameter 0.56 m)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(visuals.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            body.transform.localScale = new Vector3(0.56f, 0.68f, 0.56f);
            body.layer = enemyLayer;

            MeshRenderer bodyRenderer = body.GetComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = bodyMat;

            HitZone bodyZone = body.AddComponent<HitZone>();
            bodyZone.Zone = HitZoneType.Body;
            bodyZone.Owner = controller;

            // Head: contrasting sphere (~0.38 m diameter) sitting cleanly atop body
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(visuals.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.60f, 0f);
            head.transform.localScale = new Vector3(0.38f, 0.38f, 0.38f);
            head.layer = enemyLayer;

            MeshRenderer headRenderer = head.GetComponent<MeshRenderer>();
            headRenderer.sharedMaterial = headMat;

            HitZone headZone = head.AddComponent<HitZone>();
            headZone.Zone = HitZoneType.Head;
            headZone.Owner = controller;

            // Wire serialized fields on EnemyController
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("maxHealth").floatValue = 100f;
            so.FindProperty("headshotMultiplier").floatValue = 2f;
            so.FindProperty("deathDuration").floatValue = 1.0f;
            so.FindProperty("deathSinkDepth").floatValue = 0.55f;
            so.FindProperty("visualRoot").objectReferenceValue = visuals.transform;

            SerializedProperty renderersProp = so.FindProperty("renderers");
            renderersProp.arraySize = 2;
            renderersProp.GetArrayElementAtIndex(0).objectReferenceValue = bodyRenderer;
            renderersProp.GetArrayElementAtIndex(1).objectReferenceValue = headRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSandboxScene(GameObject enemyPrefab, Material groundMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.color = new Color(1f, 0.96f, 0.89f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            // Camera + click-to-shoot debug shooter
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 55f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 2.2f, -6.5f);
            camGo.transform.LookAt(new Vector3(0f, 1.0f, 0f));

            DebugMouseShooter shooter = camGo.AddComponent<DebugMouseShooter>();
            SerializedObject shooterSo = new SerializedObject(shooter);
            shooterSo.FindProperty("targetCamera").objectReferenceValue = cam;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
            {
                shooterSo.FindProperty("hitMask").intValue = 1 << enemyLayer;
            }
            shooterSo.ApplyModifiedPropertiesWithoutUndo();

            // Ground plane
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            // SignalsDebugger for inspecting live GameSignals in Inspector
            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            // Spawn 4 Enemy prefab instances in front of the camera
            Vector3[] positions =
            {
                new Vector3(-3.0f, 0f, 1.0f),
                new Vector3(-1.0f, 0f, 0.5f),
                new Vector3(1.0f, 0f, 0.5f),
                new Vector3(3.0f, 0f, 1.0f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
                instance.name = i == 3 ? "Enemy_Flanker" : $"Enemy_{i + 1}";
                instance.transform.position = positions[i];
                instance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                if (i == 3)
                {
                    EnemyController ec = instance.GetComponent<EnemyController>();
                    SerializedObject ecSo = new SerializedObject(ec);
                    ecSo.FindProperty("isFlanker").boolValue = true;
                    ecSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static Material CreateOrUpdateLitMaterial(string assetPath, Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            EditorUtility.SetDirty(mat);
            return mat;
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
