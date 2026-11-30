using System.IO;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Drone.Editor
{
    /// <summary>
    /// Creates the cool-cyan tagged outline material (reusing BlindSpot/ThroughWallSilhouette),
    /// builds nested TaggedEnemyOutliner.prefab, mounts it under Drone.prefab, and builds
    /// TaggedOutlineSandbox.unity for DRN-05 verification (including a 150 m behind-wall target).
    /// </summary>
    public static class BuildTaggedEnemyOutliner
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string OutlinerPrefabPath = "Assets/Amit/Drone/Prefabs/TaggedEnemyOutliner.prefab";
        private const string SandboxScenePath = "Assets/Amit/Drone/Scenes/TaggedOutlineSandbox.unity";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        private const string OutlineMatPath = "Assets/Amit/Drone/Materials/TaggedEnemyOutlineMat.mat";
        private const string SilhouetteShaderName = "BlindSpot/ThroughWallSilhouette";

        [MenuItem("BlindSpot/Drone/Build Tagged Enemy Outliner Prefab & Sandbox")]
        public static void BuildAll()
        {
            // Cool electric cyan/blue outline clearly distinct from DRN-04 warm orange/yellow heat
            // silhouettes, with distance-scaled vertex expansion for 150 m naked-eye & scope clarity.
            Material outlineMat = CreateOrUpdateOutlineMaterial(
                OutlineMatPath,
                new Color(0.04f, 0.65f, 1.0f, 0.55f),
                new Color(0.35f, 0.98f, 1.0f, 1.0f),
                1.4f,
                0.015f,
                0.0012f,
                0.22f);

            GameObject outlinerPrefab = BuildOutlinerPrefab(outlineMat);
            MountOutlinerOnDronePrefab(outlinerPrefab);
            BuildOutlineSandboxScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildTaggedEnemyOutliner] Built TaggedEnemyOutliner.prefab, mounted on Drone.prefab, and built TaggedOutlineSandbox.unity.");
        }

        private static GameObject BuildOutlinerPrefab(Material outlineMat)
        {
            int droneLayer = LayerMask.NameToLayer("Drone");
            if (droneLayer < 0) droneLayer = 8;

            GameObject root = new GameObject("TaggedEnemyOutliner");
            root.layer = droneLayer;

            TaggedEnemyOutliner outliner = root.AddComponent<TaggedEnemyOutliner>();
            SerializedObject so = new SerializedObject(outliner);
            so.FindProperty("taggedOutlineMaterial").objectReferenceValue = outlineMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDirectory(OutlinerPrefabPath);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, OutlinerPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void MountOutlinerOnDronePrefab(GameObject outlinerPrefab)
        {
            GameObject droneRoot = PrefabUtility.LoadPrefabContents(DronePrefabPath);
            try
            {
                int droneLayer = LayerMask.NameToLayer("Drone");
                if (droneLayer < 0) droneLayer = 8;

                Transform existing = droneRoot.transform.Find("TaggedEnemyOutliner");
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                GameObject nested = (GameObject)PrefabUtility.InstantiatePrefab(outlinerPrefab, droneRoot.transform);
                nested.name = "TaggedEnemyOutliner";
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

        private static void BuildOutlineSandboxScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 80f);
            ground.transform.localScale = new Vector3(120f, 1f, 220f);

            // Elevated tower deck at z = 0, y = 5
            GameObject towerDeck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            towerDeck.name = "TowerDeck";
            towerDeck.transform.position = new Vector3(0f, 2.5f, 0f);
            towerDeck.transform.localScale = new Vector3(4f, 5f, 4f);

            GameObject boundsGo = new GameObject("MapBounds");
            MapBounds bounds = boundsGo.AddComponent<MapBounds>();
            bounds.Bounds = new Bounds(new Vector3(0f, 20f, 80f), new Vector3(100f, 40f, 200f));

            // Opaque wall at z = 16 blocking sightline from tower (z = 0) and drone launch (z = 12)
            GameObject nearWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nearWall.name = "Wall_16m";
            nearWall.transform.position = new Vector3(0f, 3f, 16f);
            nearWall.transform.localScale = new Vector3(20f, 6f, 0.5f);

            // Opaque far wall at z = 144 blocking sightline to the 150 m target
            GameObject farWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            farWall.name = "Wall_144m";
            farWall.transform.position = new Vector3(0f, 4f, 144f);
            farWall.transform.localScale = new Vector3(30f, 8f, 0.6f);

            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                SpawnTarget(targetPrefab, "TestTarget_BehindWall_20m_Tag", new Vector3(-2f, 0f, 20f));
                SpawnTarget(targetPrefab, "TestTarget_BehindWall_20m_Untagged", new Vector3(2f, 0f, 20f));
                SpawnTarget(targetPrefab, "TestTarget_BehindWall_150m", new Vector3(0f, 0f, 150f));
            }

            GameObject anchorsGo = new GameObject("TowerAnchors");
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 5f, 0f));
            anchors.RifleMount = CreateAnchor(anchorsGo.transform, "RifleMount", new Vector3(0f, 5.95f, 0.65f));
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(0f, 1.2f, 12f));
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 0f, -4f));

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            }

            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            if (riflePrefab != null)
            {
                GameObject rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab);
                rifle.transform.SetPositionAndRotation(anchors.RifleMount.position, anchors.RifleMount.rotation);
            }

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            if (dronePrefab != null)
            {
                GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab);
                drone.transform.SetPositionAndRotation(anchors.DroneLaunch.position, anchors.DroneLaunch.rotation);
            }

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

        private static Material CreateOrUpdateOutlineMaterial(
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
                Debug.LogError($"[BuildTaggedEnemyOutliner] Shader '{SilhouetteShaderName}' not found!");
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
