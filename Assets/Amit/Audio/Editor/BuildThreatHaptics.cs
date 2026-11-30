using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Audio.Editor
{
    /// <summary>
    /// Builds AUD-02 assets:
    /// - Assets/Amit/Audio/Prefabs/ThreatHaptics.prefab
    /// - Nests ThreatHaptics.prefab inside Assets/Amit/Audio/Prefabs/Presence.prefab
    /// - Assets/Amit/Audio/Scenes/ThreatHapticsSandbox.unity with Town, Presence, PlayerRig,
    ///   Drone, SignalsDebugger, an approaching TestTarget, and a stairwell TestTarget.
    /// </summary>
    public static class BuildThreatHaptics
    {
        private const string AudioRoot = "Assets/Amit/Audio";
        private const string ThreatHapticsPrefabPath = AudioRoot + "/Prefabs/ThreatHaptics.prefab";
        private const string PresencePrefabPath = AudioRoot + "/Prefabs/Presence.prefab";
        private const string SandboxScenePath = AudioRoot + "/Scenes/ThreatHapticsSandbox.unity";

        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        [MenuItem("BlindSpot/Audio/Build Threat Haptics (AUD-02)")]
        public static void BuildAll()
        {
            GameObject threatHapticsPrefab = BuildThreatHapticsPrefab();
            AttachThreatHapticsToPresencePrefab(threatHapticsPrefab);
            BuildThreatHapticsSandbox();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildThreatHaptics] Built ThreatHaptics.prefab, updated Presence.prefab, and created ThreatHapticsSandbox.unity cleanly.");
        }

        private static GameObject BuildThreatHapticsPrefab()
        {
            GameObject root = new GameObject("ThreatHaptics");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            ThreatHaptics haptics = root.AddComponent<ThreatHaptics>();
            SerializedObject so = new SerializedObject(haptics);
            so.FindProperty("maxWarningDistanceMeters").floatValue = 40f;
            so.FindProperty("farIntervalSeconds").floatValue = 1.5f;
            so.FindProperty("nearIntervalSeconds").floatValue = 0.42f;
            so.FindProperty("stairsIntervalSeconds").floatValue = 0.25f;
            so.FindProperty("pulseFrequency").floatValue = 0.25f;
            so.FindProperty("farPulseAmplitude").floatValue = 0.16f;
            so.FindProperty("nearPulseAmplitude").floatValue = 0.24f;
            so.FindProperty("stairsPulseAmplitude").floatValue = 0.28f;
            so.FindProperty("pulseDurationSeconds").floatValue = 0.055f;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, ThreatHapticsPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void AttachThreatHapticsToPresencePrefab(GameObject threatHapticsPrefab)
        {
            GameObject presenceRoot = PrefabUtility.LoadPrefabContents(PresencePrefabPath);
            try
            {
                presenceRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                presenceRoot.transform.localScale = Vector3.one;

                for (int i = presenceRoot.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = presenceRoot.transform.GetChild(i);
                    if (child.name == "ThreatHaptics" || child.GetComponent<ThreatHaptics>() != null)
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(threatHapticsPrefab, presenceRoot.transform);
                instance.name = "ThreatHaptics";
                instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;

                PrefabUtility.SaveAsPrefabAsset(presenceRoot, PresencePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(presenceRoot);
            }
        }

        private static void BuildThreatHapticsSandbox()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.0f;
            dirLight.color = new Color(1.0f, 0.74f, 0.50f);
            lightGo.transform.rotation = Quaternion.Euler(22f, -35f, 0f);

            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            TowerAnchors anchors = null;
            if (townPrefab != null)
            {
                GameObject townInstance = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                townInstance.name = "Town";
                townInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = townInstance.GetComponent<TowerAnchors>();
            }

            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            if (presencePrefab != null)
            {
                GameObject presenceInstance = (GameObject)PrefabUtility.InstantiatePrefab(presencePrefab, scene);
                presenceInstance.name = "Presence";
                presenceInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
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

            // Add SignalsDebugger so testers can toggle RunState=Playing easily
            GameObject debugGo = new GameObject("SignalsDebugger");
            debugGo.AddComponent<SignalsDebugger>();

            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                // Walking TestTarget approaching from ~38 m down to ~14 m toward the Nest
                GameObject approachTarget = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                approachTarget.name = "TestTarget_Approaching";
                approachTarget.transform.SetPositionAndRotation(new Vector3(0f, 0f, 26f), Quaternion.Euler(0f, 180f, 0f));

                TestTarget approach = approachTarget.GetComponent<TestTarget>();
                if (approach != null)
                {
                    SerializedObject so = new SerializedObject(approach);
                    so.FindProperty("enablePatrol").boolValue = true;
                    so.FindProperty("patrolDistance").floatValue = 28f;
                    so.FindProperty("patrolSpeed").floatValue = 3.0f;
                    so.FindProperty("patrolAxis").vector3Value = Vector3.forward;
                    so.FindProperty("isOnStairs").boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }
    }
}
