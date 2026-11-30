using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    [CustomEditor(typeof(DroneModeController))]
    public class DroneModeControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            DroneModeController controller = (DroneModeController)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Current Mode", controller.CurrentMode.ToString());
            EditorGUILayout.LabelField("Transitioning", controller.IsTransitioning.ToString());

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Toggle Mode (Tower <-> Drone)"))
                {
                    controller.ToggleMode();
                }

                if (GUILayout.Button("Place Drone At Debug Town Spot"))
                {
                    controller.PlaceAtDebugTownSpot();
                }

                if (GUILayout.Button("Reset Drone To Launch"))
                {
                    controller.ResetDroneToLaunch();
                }
            }
        }
    }

    public static class BuildDronePrefab
    {
        private const string RootDir = "Assets/Amit/Drone";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string PrefabsDir = RootDir + "/Prefabs";
        private const string ScenesDir = RootDir + "/Scenes";

        private const string PrefabPath = PrefabsDir + "/Drone.prefab";
        private const string SandboxScenePath = ScenesDir + "/DroneModeSandbox.unity";
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";

        private const string ChassisMatPath = MaterialsDir + "/DroneChassisMat.mat";
        private const string AccentMatPath = MaterialsDir + "/DroneAccentMat.mat";
        private const string BeaconMatPath = MaterialsDir + "/DroneBeaconMat.mat";
        private const string FadeMatPath = MaterialsDir + "/DroneFadeMat.mat";

        [MenuItem("BlindSpot/Drone/Build Drone Prefab and Sandbox")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit", "Drone");
            EnsureFolder(RootDir, "Materials");
            EnsureFolder(RootDir, "Prefabs");
            EnsureFolder(RootDir, "Scenes");

            Material chassisMat = CreateOrUpdateLitMaterial(ChassisMatPath, new Color(0.14f, 0.16f, 0.20f, 1f), 0.35f, 0.55f);
            Material accentMat = CreateOrUpdateLitMaterial(AccentMatPath, new Color(0.28f, 0.68f, 0.85f, 1f), 0.2f, 0.7f);
            Material beaconMat = CreateOrUpdateLitMaterial(BeaconMatPath, new Color(1f, 0.25f, 0.15f, 1f), 0.1f, 0.4f);
            beaconMat.EnableKeyword("_EMISSION");
            beaconMat.SetColor("_EmissionColor", new Color(1f, 0.25f, 0.15f, 1f) * 2f);
            EditorUtility.SetDirty(beaconMat);

            Material fadeMat = CreateOrUpdateFadeMaterial(FadeMatPath);

            GameObject dronePrefab = BuildPrefab(chassisMat, accentMat, beaconMat, fadeMat);
            BuildSandboxScene(dronePrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDronePrefab] Built Drone.prefab and DroneModeSandbox.unity cleanly.");
        }

        private static GameObject BuildPrefab(
            Material chassisMat,
            Material accentMat,
            Material beaconMat,
            Material fadeMat)
        {
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("Drone");
            SceneManager.MoveGameObjectToScene(root, tempScene);

            DroneScreenFader fader = root.AddComponent<DroneScreenFader>();
            SerializedObject faderSo = new SerializedObject(fader);
            faderSo.FindProperty("fadeMaterial").objectReferenceValue = fadeMat;
            faderSo.ApplyModifiedPropertiesWithoutUndo();

            DroneModeController controller = root.AddComponent<DroneModeController>();

            GameObject visuals = new GameObject("DroneVisuals");
            visuals.transform.SetParent(root.transform, false);

            CreatePart(visuals.transform, "Chassis", PrimitiveType.Cube,
                Vector3.zero, Vector3.zero, new Vector3(0.42f, 0.14f, 0.50f), chassisMat);
            CreatePart(visuals.transform, "CameraPod", PrimitiveType.Sphere,
                new Vector3(0f, -0.09f, 0.22f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.16f), accentMat);

            Vector3[] armOffsets =
            {
                new Vector3(0.30f, 0.02f, 0.30f),
                new Vector3(-0.30f, 0.02f, 0.30f),
                new Vector3(0.30f, 0.02f, -0.30f),
                new Vector3(-0.30f, 0.02f, -0.30f),
            };
            float[] armYaws = { 45f, -45f, -45f, 45f };

            for (int i = 0; i < 4; i++)
            {
                CreatePart(visuals.transform, $"Arm_{i + 1}", PrimitiveType.Cube,
                    armOffsets[i] * 0.55f, new Vector3(0f, armYaws[i], 0f),
                    new Vector3(0.06f, 0.04f, 0.48f), chassisMat);

                CreatePart(visuals.transform, $"Rotor_{i + 1}", PrimitiveType.Cylinder,
                    armOffsets[i] + new Vector3(0f, 0.05f, 0f), Vector3.zero,
                    new Vector3(0.28f, 0.015f, 0.28f), accentMat);
            }

            GameObject beaconSphere = CreatePart(visuals.transform, "Beacon", PrimitiveType.Sphere,
                new Vector3(0f, 0.14f, -0.08f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), beaconMat);

            GameObject beaconLightGo = new GameObject("BeaconLight");
            beaconLightGo.transform.SetParent(beaconSphere.transform, false);
            Light beaconLight = beaconLightGo.AddComponent<Light>();
            beaconLight.type = LightType.Point;
            beaconLight.color = new Color(1f, 0.28f, 0.16f, 1f);
            beaconLight.range = 6f;
            beaconLight.intensity = 2.5f;

            DroneBeaconBlink blink = beaconSphere.AddComponent<DroneBeaconBlink>();
            SerializedObject blinkSo = new SerializedObject(blink);
            blinkSo.FindProperty("beaconRenderer").objectReferenceValue = beaconSphere.GetComponent<Renderer>();
            blinkSo.FindProperty("beaconLight").objectReferenceValue = beaconLight;
            blinkSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject cameraPoint = new GameObject("CameraPoint");
            cameraPoint.transform.SetParent(root.transform, false);
            cameraPoint.transform.localPosition = new Vector3(0f, -0.14f, 0.24f);
            cameraPoint.transform.localRotation = Quaternion.identity;

            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("cameraPoint").objectReferenceValue = cameraPoint.transform;
            ctrlSo.FindProperty("droneVisualsRoot").objectReferenceValue = visuals;
            ctrlSo.FindProperty("screenFader").objectReferenceValue = fader;
            ctrlSo.FindProperty("fadeDurationSeconds").floatValue = 0.15f;
            ctrlSo.FindProperty("startAtDebugTownSpot").boolValue = false;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            int droneLayer = LayerMask.NameToLayer("Drone");
            if (droneLayer < 0)
            {
                droneLayer = 8;
            }

            SetLayerRecursively(root, droneLayer);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSandboxScene(GameObject dronePrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            TowerAnchors anchors = null;
            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            if (townPrefab != null)
            {
                GameObject town = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                town.name = "Town";
                town.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = town.GetComponentInChildren<TowerAnchors>(true);
            }

            Vector3 nestPos = anchors != null && anchors.Nest != null ? anchors.Nest.position : new Vector3(0f, 15f, 3.8f);
            Quaternion nestRot = anchors != null && anchors.Nest != null ? anchors.Nest.rotation : Quaternion.identity;

            PlayerRigRefs rigRefs = null;
            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(nestPos, nestRot);
                rigRefs = rig.GetComponent<PlayerRigRefs>();
            }

            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            if (riflePrefab != null && anchors != null && anchors.RifleMount != null)
            {
                GameObject rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, scene);
                rifle.name = "Rifle";
                rifle.transform.SetPositionAndRotation(anchors.RifleMount.position, anchors.RifleMount.rotation);
            }

            GameObject droneInstance = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab, scene);
            droneInstance.name = "Drone";
            if (anchors != null && anchors.DroneLaunch != null)
            {
                droneInstance.transform.SetPositionAndRotation(anchors.DroneLaunch.position, anchors.DroneLaunch.rotation);
            }

            DroneModeController droneCtrl = droneInstance.GetComponent<DroneModeController>();
            SerializedObject droneSo = new SerializedObject(droneCtrl);
            droneSo.FindProperty("playerRig").objectReferenceValue = rigRefs;
            droneSo.FindProperty("towerAnchors").objectReferenceValue = anchors;
            droneSo.FindProperty("startAtDebugTownSpot").boolValue = true;
            droneSo.ApplyModifiedPropertiesWithoutUndo();

            if (anchors != null && anchors.StairBottom != null)
            {
                GameObject testAudio = new GameObject("StairBottomTestAudio");
                testAudio.transform.position = anchors.StairBottom.position;
                AudioSource src = testAudio.AddComponent<AudioSource>();
                src.spatialBlend = 1f;
                src.loop = true;
                src.playOnAwake = false;
                src.minDistance = 2f;
                src.maxDistance = 40f;
            }

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static GameObject CreatePart(
            Transform parent,
            string name,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(localEuler);
            part.transform.localScale = localScale;

            Collider col = part.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return part;
        }

        private static Material CreateOrUpdateLitMaterial(string path, Color color, float metallic, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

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
            mat.SetColor("_Color", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateFadeMaterial(string path)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("BlindSpot/DroneFadeOverlay");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", new Color(0f, 0f, 0f, 0f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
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
