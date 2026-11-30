using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    /// <summary>
    /// Builds DRN-03 assets:
    /// - Assets/Amit/Drone/Config/DroneComfortConfig.asset (defaults: Low vignette, Snap turn)
    /// - Assets/Amit/Drone/Materials/Mat_DroneComfortVignette.mat (BlindSpot/DroneComfortVignette)
    /// - Wires DroneComfortVignette and DroneComfortConfig onto Assets/Amit/Drone/Prefabs/Drone.prefab
    /// - Builds Assets/Amit/Drone/Scenes/DroneComfortSandbox.unity
    /// </summary>
    public static class BuildDroneComfort
    {
        private const string DroneRoot = "Assets/Amit/Drone";
        private const string ConfigPath = DroneRoot + "/Config/DroneComfortConfig.asset";
        private const string MaterialPath = DroneRoot + "/Materials/Mat_DroneComfortVignette.mat";
        private const string DronePrefabPath = DroneRoot + "/Prefabs/Drone.prefab";
        private const string SandboxScenePath = DroneRoot + "/Scenes/DroneComfortSandbox.unity";

        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";

        [MenuItem("BlindSpot/Drone/Build Drone Comfort Vignette & Turn Options (DRN-03)")]
        public static void BuildAll()
        {
            EnsureFolder(DroneRoot, "Config");
            EnsureFolder(DroneRoot, "Materials");
            EnsureFolder(DroneRoot, "Scenes");

            DroneComfortConfig config = CreateOrUpdateConfig();
            Material vignetteMat = CreateOrUpdateVignetteMaterial();
            WireDronePrefab(config, vignetteMat);
            BuildComfortSandbox();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildDroneComfort] Built DroneComfortConfig.asset, Mat_DroneComfortVignette.mat, updated Drone.prefab, and created DroneComfortSandbox.unity cleanly.");
        }

        private static DroneComfortConfig CreateOrUpdateConfig()
        {
            DroneComfortConfig cfg = AssetDatabase.LoadAssetAtPath<DroneComfortConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<DroneComfortConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }

            cfg.vignetteStrength = DroneVignetteStrength.Low;
            cfg.turnMode = DroneTurnMode.Snap;
            cfg.smoothTurnDegreesPerSecond = 90f;
            cfg.lowMaxIntensity = 0.65f;
            cfg.highMaxIntensity = 0.92f;
            cfg.lowMinApertureRadius = 0.44f;
            cfg.highMinApertureRadius = 0.28f;
            cfg.openApertureRadius = 1.0f;
            cfg.featherWidth = 0.22f;
            cfg.closeSpeed = 8f;
            cfg.openSpeed = 4.5f;
            cfg.turnWeight = 0.85f;
            cfg.snapTurnImpulseDuration = 0.22f;

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static Material CreateOrUpdateVignetteMaterial()
        {
            Shader shader = Shader.Find("BlindSpot/DroneComfortVignette");
            if (shader == null)
            {
                throw new System.InvalidOperationException("[BuildDroneComfort] Could not find shader 'BlindSpot/DroneComfortVignette'.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", Color.black);
            mat.SetFloat("_Intensity", 0f);
            mat.SetFloat("_ApertureRadius", 1.0f);
            mat.SetFloat("_Feather", 0.22f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void WireDronePrefab(DroneComfortConfig cfg, Material vignetteMat)
        {
            GameObject droneRoot = PrefabUtility.LoadPrefabContents(DronePrefabPath);
            try
            {
                DroneFlightController flight = droneRoot.GetComponent<DroneFlightController>();
                DroneModeController mode = droneRoot.GetComponent<DroneModeController>();
                DroneComfortVignette vignette = droneRoot.GetComponent<DroneComfortVignette>();
                if (vignette == null)
                {
                    vignette = droneRoot.AddComponent<DroneComfortVignette>();
                }

                if (flight != null)
                {
                    SerializedObject flightSo = new SerializedObject(flight);
                    flightSo.FindProperty("comfortConfig").objectReferenceValue = cfg;
                    flightSo.ApplyModifiedPropertiesWithoutUndo();
                }

                SerializedObject vigSo = new SerializedObject(vignette);
                vigSo.FindProperty("config").objectReferenceValue = cfg;
                vigSo.FindProperty("flightController").objectReferenceValue = flight;
                vigSo.FindProperty("modeController").objectReferenceValue = mode;
                vigSo.FindProperty("vignetteMaterial").objectReferenceValue = vignetteMat;
                vigSo.FindProperty("distanceFromHead").floatValue = 0.24f;
                vigSo.FindProperty("quadScale").floatValue = 2.0f;
                vigSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(droneRoot, DronePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(droneRoot);
            }
        }

        private static void BuildComfortSandbox()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.0f;
            lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);

            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            TowerAnchors anchors = null;
            if (townPrefab != null)
            {
                GameObject town = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                town.name = "Town";
                town.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = town.GetComponent<TowerAnchors>();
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
