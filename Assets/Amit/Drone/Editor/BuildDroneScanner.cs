using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    /// <summary>
    /// Creates scanner materials, builds nested DroneScanner.prefab, mounts it under
    /// Drone.prefab, and builds DroneScannerSandbox.unity for DRN-04 verification.
    /// </summary>
    public static class BuildDroneScanner
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string ScannerPrefabPath = "Assets/Amit/Drone/Prefabs/DroneScanner.prefab";
        private const string SandboxScenePath = "Assets/Amit/Drone/Scenes/DroneScannerSandbox.unity";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";
        private const string PingClipPath = "Assets/Amit/Drone/Audio/DroneTagPing.wav";

        private const string HeatMatPath = "Assets/Amit/Drone/Materials/DroneHeatSilhouetteMat.mat";
        private const string FlashMatPath = "Assets/Amit/Drone/Materials/DroneTagFlashMat.mat";
        private const string ReticleMatPath = "Assets/Amit/Drone/Materials/DroneReticleMat.mat";

        private const string SilhouetteShaderName = "BlindSpot/ThroughWallSilhouette";
        private const string ReticleShaderName = "BlindSpot/DroneReticle";

        [MenuItem("BlindSpot/Drone/Build Drone Scanner Prefab & Sandbox")]
        public static void BuildAll()
        {
            Material heatMat = CreateOrUpdateSilhouetteMaterial(
                HeatMatPath,
                new Color(1.0f, 0.36f, 0.05f, 0.50f),
                new Color(1.0f, 0.92f, 0.25f, 0.98f),
                1.7f, 0.008f, 0f, 0.05f);

            Material flashMat = CreateOrUpdateSilhouetteMaterial(
                FlashMatPath,
                new Color(1.0f, 0.98f, 0.85f, 0.85f),
                new Color(1.0f, 1.0f, 1.0f, 1.0f),
                1.1f, 0.018f, 0f, 0.08f);

            Material reticleMat = CreateOrUpdateReticleMaterial(ReticleMatPath);
            AudioClip pingClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PingClipPath);

            GameObject scannerPrefab = BuildScannerPrefab(heatMat, flashMat, reticleMat, pingClip);
            MountScannerOnDronePrefab(scannerPrefab);
            BuildScannerSandboxScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDroneScanner] Built DroneScanner.prefab, mounted on Drone.prefab, and built DroneScannerSandbox.unity.");
        }

        private static GameObject BuildScannerPrefab(
            Material heatMat,
            Material flashMat,
            Material reticleMat,
            AudioClip pingClip)
        {
            int droneLayer = LayerMask.NameToLayer("Drone");
            if (droneLayer < 0) droneLayer = 8;

            GameObject root = new GameObject("DroneScanner");
            root.layer = droneLayer;

            // 2D feedback AudioSource so tag ping is always heard clearly regardless of distance from NestAudioListener
            AudioSource audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = false;
            audio.spatialBlend = 0f;
            audio.volume = 0.75f;
            audio.clip = pingClip;

            // Small center-view reticle quad (positioned in front of player head while in Drone mode)
            GameObject reticleGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            reticleGo.name = "Reticle";
            reticleGo.layer = droneLayer;
            Object.DestroyImmediate(reticleGo.GetComponent<Collider>());
            reticleGo.transform.SetParent(root.transform, false);
            reticleGo.transform.localPosition = new Vector3(0f, 0f, 1.5f);
            reticleGo.transform.localScale = Vector3.one * 0.045f;

            MeshRenderer reticleRenderer = reticleGo.GetComponent<MeshRenderer>();
            reticleRenderer.sharedMaterial = reticleMat;
            reticleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            reticleRenderer.receiveShadows = false;
            reticleRenderer.enabled = false;

            DroneScanner scanner = root.AddComponent<DroneScanner>();
            SerializedObject so = new SerializedObject(scanner);
            so.FindProperty("scannerRange").floatValue = 15f;
            so.FindProperty("tagConeDegrees").floatValue = 5f;
            so.FindProperty("tagFlashDuration").floatValue = 0.25f;
            so.FindProperty("reticleDistance").floatValue = 1.5f;
            so.FindProperty("reticleSize").floatValue = 0.045f;
            so.FindProperty("heatSilhouetteMaterial").objectReferenceValue = heatMat;
            so.FindProperty("tagFlashMaterial").objectReferenceValue = flashMat;
            so.FindProperty("reticleRenderer").objectReferenceValue = reticleRenderer;
            so.FindProperty("pingAudioSource").objectReferenceValue = audio;
            so.FindProperty("tagPingClip").objectReferenceValue = pingClip;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDirectory(ScannerPrefabPath);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, ScannerPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void MountScannerOnDronePrefab(GameObject scannerPrefab)
        {
            GameObject droneRoot = PrefabUtility.LoadPrefabContents(DronePrefabPath);
            try
            {
                int droneLayer = LayerMask.NameToLayer("Drone");
                if (droneLayer < 0) droneLayer = 8;

                Transform existing = droneRoot.transform.Find("DroneScanner");
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                GameObject nested = (GameObject)PrefabUtility.InstantiatePrefab(scannerPrefab, droneRoot.transform);
                nested.name = "DroneScanner";
                nested.transform.localPosition = Vector3.zero;
                nested.transform.localRotation = Quaternion.identity;
                nested.transform.localScale = Vector3.one;

                SetLayerRecursive(nested, droneLayer);
                PrefabUtility.SaveAsPrefabAsset(droneRoot, DronePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(droneRoot);
            }
        }

        private static void BuildScannerSandboxScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 10f);
            ground.transform.localScale = new Vector3(80f, 1f, 80f);

            GameObject boundsGo = new GameObject("MapBounds");
            MapBounds bounds = boundsGo.AddComponent<MapBounds>();
            bounds.Bounds = new Bounds(new Vector3(0f, 12f, 12f), new Vector3(60f, 24f, 60f));

            // Opaque wall at z = 6 blocking line of sight from drone launch at z = 0
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "ScannerWall_6m";
            wall.transform.position = new Vector3(0f, 2.5f, 6f);
            wall.transform.localScale = new Vector3(20f, 5f, 0.5f);

            // Second wall for far target at z = 18
            GameObject farWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            farWall.name = "ScannerWall_18m";
            farWall.transform.position = new Vector3(0f, 2.5f, 18f);
            farWall.transform.localScale = new Vector3(20f, 5f, 0.5f);

            // Spawn TestTargets behind walls: two close targets within 15 m, one target beyond 15 m
            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                SpawnTarget(targetPrefab, "TestTarget_BehindWall_10m_Center", new Vector3(0f, 0f, 10f));
                SpawnTarget(targetPrefab, "TestTarget_BehindWall_10m_Offset", new Vector3(0.7f, 0f, 10f));
                SpawnTarget(targetPrefab, "TestTarget_BehindWall_12m_Left", new Vector3(-4f, 0f, 12f));
                SpawnTarget(targetPrefab, "TestTarget_OutOfRange_22m", new Vector3(0f, 0f, 22f));
            }

            GameObject anchorsGo = new GameObject("TowerAnchors");
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 5f, -8f));
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(0f, 1.2f, 0f));
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 0f, -10f));

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            }

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            if (dronePrefab != null)
            {
                GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab);
                drone.transform.SetPositionAndRotation(anchors.DroneLaunch.position, anchors.DroneLaunch.rotation);
            }

            Camera[] cams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera c in cams)
            {
                if (c.gameObject.name == "Main Camera" && c.transform.parent == null)
                {
                    Object.DestroyImmediate(c.gameObject);
                }
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static void SpawnTarget(GameObject prefab, string name, Vector3 pos)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.position = pos;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static Material CreateOrUpdateSilhouetteMaterial(
            string path,
            Color coreColor,
            Color rimColor,
            float rimPower,
            float expandMeters,
            float distanceExpand,
            float maxExpandMeters)
        {
            Shader shader = Shader.Find(SilhouetteShaderName);
            if (shader == null)
            {
                Debug.LogError($"[BuildDroneScanner] Shader '{SilhouetteShaderName}' not found!");
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                EnsureDirectory(path);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_CoreColor", coreColor);
            mat.SetColor("_RimColor", rimColor);
            mat.SetFloat("_RimPower", rimPower);
            mat.SetFloat("_ExpandMeters", expandMeters);
            mat.SetFloat("_DistanceExpand", distanceExpand);
            mat.SetFloat("_MaxExpandMeters", maxExpandMeters);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateReticleMaterial(string path)
        {
            Shader shader = Shader.Find(ReticleShaderName);
            if (shader == null)
            {
                Debug.LogError($"[BuildDroneScanner] Shader '{ReticleShaderName}' not found!");
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                EnsureDirectory(path);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", new Color(0.85f, 0.96f, 1f, 0.85f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDirectory(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }
    }
}
