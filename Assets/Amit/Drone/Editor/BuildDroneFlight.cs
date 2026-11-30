using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    /// <summary>
    /// Creates DroneFlightConfig.asset, wires DroneFlightController onto Drone.prefab,
    /// and builds DroneFlightSandbox.unity with walls, a 1.2 m doorway, a 1.2 m window,
    /// and a MapBounds box for testing DRN-02.
    /// </summary>
    public static class BuildDroneFlight
    {
        private const string ConfigAssetPath = "Assets/Amit/Drone/Config/DroneFlightConfig.asset";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string FlightSandboxPath = "Assets/Amit/Drone/Scenes/DroneFlightSandbox.unity";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";

        [MenuItem("BlindSpot/Drone/Build Drone Flight Config, Prefab & Sandbox")]
        public static void BuildAll()
        {
            DroneFlightConfig config = CreateOrUpdateConfig();
            WireDronePrefab(config);
            BuildFlightSandboxScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDroneFlight] Built DroneFlightConfig, updated Drone.prefab, and built DroneFlightSandbox.unity.");
        }

        private static DroneFlightConfig CreateOrUpdateConfig()
        {
            string dir = Path.GetDirectoryName(ConfigAssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            DroneFlightConfig cfg = AssetDatabase.LoadAssetAtPath<DroneFlightConfig>(ConfigAssetPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<DroneFlightConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
            }

            cfg.maxHorizontalSpeed = 8f;
            cfg.maxVerticalSpeed = 4f;
            cfg.accelerationTime = 0.3f;
            cfg.decelerationTime = 0.3f;
            cfg.stickDeadzone = 0.12f;
            cfg.snapTurnDegrees = 30f;
            cfg.snapTurnThreshold = 0.65f;
            cfg.snapTurnResetThreshold = 0.30f;
            cfg.collisionRadius = 0.3f;
            cfg.collisionSkin = 0.02f;
            cfg.maxSlideIterations = 4;
            cfg.minGroundClearance = 0.5f;
            cfg.groundCheckDistance = 50f;
            cfg.boundsSoftMargin = 2f;
            cfg.bodyTurnSpeed = 10f;
            cfg.minSpeedToTurnBody = 0.2f;

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static void WireDronePrefab(DroneFlightConfig config)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(DronePrefabPath);
            try
            {
                int droneLayer = LayerMask.NameToLayer("Drone");
                if (droneLayer < 0) droneLayer = 8;

                DroneModeController modeController = root.GetComponent<DroneModeController>();
                DroneFlightController flight = root.GetComponent<DroneFlightController>();
                if (flight == null)
                {
                    flight = root.AddComponent<DroneFlightController>();
                }

                Transform visuals = root.transform.Find("DroneVisuals");
                Transform camPoint = root.transform.Find("CameraPoint");
                if (camPoint != null)
                {
                    // Center camera inside the 0.3 m collision sphere so snap-turns near walls never clip
                    camPoint.localPosition = Vector3.zero;
                }

                SerializedObject so = new SerializedObject(flight);
                so.FindProperty("config").objectReferenceValue = config;
                so.FindProperty("modeController").objectReferenceValue = modeController;
                so.FindProperty("bodyVisuals").objectReferenceValue = visuals;
                so.ApplyModifiedPropertiesWithoutUndo();

                SetLayerRecursive(root, droneLayer);
                PrefabUtility.SaveAsPrefabAsset(root, DronePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void BuildFlightSandboxScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Ground plane
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 10f);
            ground.transform.localScale = new Vector3(60f, 1f, 60f);

            // MapBounds container (40x20x40 m arena)
            GameObject boundsGo = new GameObject("MapBounds");
            MapBounds bounds = boundsGo.AddComponent<MapBounds>();
            bounds.Bounds = new Bounds(new Vector3(0f, 10f, 10f), new Vector3(40f, 20f, 40f));

            // Obstacle course with a 1.2 m doorway (front wall), 1.2 m x 1.2 m window (back wall), and angled slide wall
            GameObject course = new GameObject("ObstacleCourse");
            // Front wall with 1.2 m doorway (gap x in [-0.6, +0.6], height 0..2.4)
            CreateBox(course.transform, "DoorWall_Left", new Vector3(-2.6f, 2f, 10f), new Vector3(4f, 4f, 0.4f));
            CreateBox(course.transform, "DoorWall_Right", new Vector3(2.6f, 2f, 10f), new Vector3(4f, 4f, 0.4f));
            CreateBox(course.transform, "DoorWall_Lintel", new Vector3(0f, 3.2f, 10f), new Vector3(1.2f, 1.6f, 0.4f));

            // Side walls forming a room
            CreateBox(course.transform, "RoomWall_Left", new Vector3(-4.4f, 2f, 14f), new Vector3(0.4f, 4f, 8f));
            CreateBox(course.transform, "RoomWall_Right", new Vector3(4.4f, 2f, 14f), new Vector3(0.4f, 4f, 8f));
            CreateBox(course.transform, "RoomRoof", new Vector3(0f, 4.2f, 14f), new Vector3(9.2f, 0.4f, 8.4f));

            // Back wall with 1.2 m x 1.2 m window (x in [-0.6, +0.6], y in [1.2, 2.4])
            CreateBox(course.transform, "WindowWall_Left", new Vector3(-2.6f, 2f, 18f), new Vector3(4f, 4f, 0.4f));
            CreateBox(course.transform, "WindowWall_Right", new Vector3(2.6f, 2f, 18f), new Vector3(4f, 4f, 0.4f));
            CreateBox(course.transform, "WindowWall_Sill", new Vector3(0f, 0.6f, 18f), new Vector3(1.2f, 1.2f, 0.4f));
            CreateBox(course.transform, "WindowWall_Header", new Vector3(0f, 3.2f, 18f), new Vector3(1.2f, 1.6f, 0.4f));

            // Angled wall to test smooth wall-sliding
            GameObject angled = CreateBox(course.transform, "AngledSlideWall", new Vector3(-8f, 2f, 8f), new Vector3(6f, 4f, 0.4f));
            angled.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

            // Tower anchors
            GameObject anchorsGo = new GameObject("TowerAnchors");
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 3f, -4f), Quaternion.identity);
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(0f, 1.8f, 4f), Quaternion.identity);
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 0f, -6f), Quaternion.identity);

            // PlayerRig & Drone prefab instances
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

            // Remove default Main Camera if PlayerRig provides one
            Camera[] cams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera c in cams)
            {
                if (c.gameObject.name == "Main Camera" && c.transform.parent == null)
                {
                    Object.DestroyImmediate(c.gameObject);
                }
            }

            EditorSceneManager.SaveScene(scene, FlightSandboxPath);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = pos;
            box.transform.localScale = scale;
            return box;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go.transform;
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
