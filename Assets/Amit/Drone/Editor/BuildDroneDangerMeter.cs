using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    /// <summary>
    /// Creates DroneDangerConfig.asset, builds nested DroneDangerMeter.prefab (with zero visual
    /// components so nothing is shown in the headset), mounts it under Drone.prefab, and builds
    /// DangerMeterSandbox.unity for DRN-07 verification.
    /// </summary>
    public static class BuildDroneDangerMeter
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string MeterPrefabPath = "Assets/Amit/Drone/Prefabs/DroneDangerMeter.prefab";
        private const string ConfigAssetPath = "Assets/Amit/Drone/Config/DroneDangerConfig.asset";
        private const string SandboxScenePath = "Assets/Amit/Drone/Scenes/DangerMeterSandbox.unity";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";

        [MenuItem("BlindSpot/Drone/Build Drone Danger Meter Prefab & Sandbox")]
        public static void BuildAll()
        {
            DroneDangerConfig config = CreateOrUpdateConfig();
            GameObject meterPrefab = BuildMeterPrefab(config);
            MountMeterOnDronePrefab(meterPrefab);
            BuildDangerMeterSandboxScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDroneDangerMeter] Built DroneDangerConfig.asset, DroneDangerMeter.prefab, mounted on Drone.prefab, and built DangerMeterSandbox.unity.");
        }

        private static DroneDangerConfig CreateOrUpdateConfig()
        {
            DroneDangerConfig config = AssetDatabase.LoadAssetAtPath<DroneDangerConfig>(ConfigAssetPath);
            if (config == null)
            {
                EnsureDirectory(ConfigAssetPath);
                config = ScriptableObject.CreateInstance<DroneDangerConfig>();
                AssetDatabase.CreateAsset(config, ConfigAssetPath);
            }

            config.fillRatePerSecond = 1f;
            config.drainRatePerSecond = 2f;
            config.maxDangerSeconds = 30f;
            config.footstepsThresholdSeconds = 10f;
            config.stairsThresholdSeconds = 20f;
            EditorUtility.SetDirty(config);
            return config;
        }

        private static GameObject BuildMeterPrefab(DroneDangerConfig config)
        {
            int droneLayer = LayerMask.NameToLayer("Drone");
            if (droneLayer < 0) droneLayer = 8;

            GameObject root = new GameObject("DroneDangerMeter");
            root.layer = droneLayer;

            DroneDangerMeter meter = root.AddComponent<DroneDangerMeter>();
            SerializedObject so = new SerializedObject(meter);
            so.FindProperty("config").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDirectory(MeterPrefabPath);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, MeterPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void MountMeterOnDronePrefab(GameObject meterPrefab)
        {
            GameObject droneRoot = PrefabUtility.LoadPrefabContents(DronePrefabPath);
            try
            {
                int droneLayer = LayerMask.NameToLayer("Drone");
                if (droneLayer < 0) droneLayer = 8;

                Transform existing = droneRoot.transform.Find("DroneDangerMeter");
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                GameObject nested = (GameObject)PrefabUtility.InstantiatePrefab(meterPrefab, droneRoot.transform);
                nested.name = "DroneDangerMeter";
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

        private static void BuildDangerMeterSandboxScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(60f, 1f, 60f);

            GameObject boundsGo = new GameObject("MapBounds");
            MapBounds bounds = boundsGo.AddComponent<MapBounds>();
            bounds.Bounds = new Bounds(new Vector3(0f, 12f, 0f), new Vector3(50f, 24f, 50f));

            GameObject anchorsGo = new GameObject("TowerAnchors");
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 5f, -8f));
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(0f, 1.5f, 0f));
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

            // SignalsDebugger sits in the sandbox with autoRampDanger = false so Inspector shows live values
            GameObject debuggerGo = new GameObject("SignalsDebugger");
            SignalsDebugger debugger = debuggerGo.AddComponent<SignalsDebugger>();
            debugger.AutoRampDanger = false;

            Camera[] cams = Object.FindObjectsByType<Camera>();
            foreach (Camera c in cams)
            {
                if (c.gameObject.name == "Main Camera" && c.transform.parent == null)
                {
                    Object.DestroyImmediate(c.gameObject);
                }
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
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
