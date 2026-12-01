using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Enemies.Editor
{
    /// <summary>
    /// Attaches FlankerSpawner to EnemyDirector.prefab and builds FlankerSandbox.unity with
    /// Town.prefab, EnemyDirector.prefab, PlayerRig.prefab, Rifle.prefab, and SignalsDebugger.
    /// </summary>
    public static class BuildFlankerSandbox
    {
        private const string DirectorPrefabPath = "Assets/Amit/Enemies/Prefabs/EnemyDirector.prefab";
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string FlankerSandboxPath = "Assets/Amit/Enemies/Scenes/FlankerSandbox.unity";

        [MenuItem("BlindSpot/Enemies/Build Flanker Sandbox")]
        public static void BuildAll()
        {
            EnsureFlankerSpawnerOnDirectorPrefab();
            BuildSandboxScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildFlankerSandbox] Updated EnemyDirector.prefab with FlankerSpawner and built FlankerSandbox.unity.");
        }

        private static void EnsureFlankerSpawnerOnDirectorPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DirectorPrefabPath) == null)
            {
                BuildEnemyDirector.BuildAll();
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(DirectorPrefabPath);
            try
            {
                EnemyDirector director = contents.GetComponent<EnemyDirector>();
                FlankerSpawner spawner = contents.GetComponent<FlankerSpawner>();
                if (spawner == null)
                {
                    spawner = contents.AddComponent<FlankerSpawner>();
                }

                SerializedObject so = new SerializedObject(spawner);
                so.FindProperty("enemyDirector").objectReferenceValue = director;
                so.FindProperty("targetApproachSeconds").floatValue = FlankerSpawner.DefaultTargetApproachSeconds;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, DirectorPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void BuildSandboxScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.1f;
            dirLight.color = new Color(1.0f, 0.78f, 0.56f);
            lightGo.transform.rotation = Quaternion.Euler(28f, -35f, 0f);

            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            TowerAnchors anchors = null;
            if (townPrefab != null)
            {
                GameObject townInstance = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                townInstance.name = "Town";
                townInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = townInstance.GetComponent<TowerAnchors>();
            }

            GameObject directorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DirectorPrefabPath);
            if (directorPrefab != null)
            {
                GameObject directorInstance = (GameObject)PrefabUtility.InstantiatePrefab(directorPrefab, scene);
                directorInstance.name = "EnemyDirector";
                directorInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                if (anchors != null)
                {
                    EnemyDirector dirComp = directorInstance.GetComponent<EnemyDirector>();
                    SerializedObject dirSo = new SerializedObject(dirComp);
                    dirSo.FindProperty("towerAnchors").objectReferenceValue = anchors;
                    dirSo.ApplyModifiedPropertiesWithoutUndo();

                    FlankerSpawner spawnerComp = directorInstance.GetComponent<FlankerSpawner>();
                    if (spawnerComp != null)
                    {
                        SerializedObject spawnerSo = new SerializedObject(spawnerComp);
                        spawnerSo.FindProperty("towerAnchors").objectReferenceValue = anchors;
                        spawnerSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null && anchors != null && anchors.Nest != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            }

            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            if (riflePrefab != null && anchors != null && anchors.RifleMount != null)
            {
                GameObject rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, scene);
                rifle.name = "Rifle";
                rifle.transform.SetPositionAndRotation(anchors.RifleMount.position, anchors.RifleMount.rotation);
            }

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            SignalsDebugger debugger = debuggerGo.AddComponent<SignalsDebugger>();
            SerializedObject dbgSo = new SerializedObject(debugger);
            dbgSo.FindProperty("targetRunState").enumValueIndex = (int)RunState.Playing;
            dbgSo.FindProperty("autoRampMaxSeconds").floatValue = 25f;
            dbgSo.FindProperty("autoRampSpeed").floatValue = 1f;
            dbgSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, FlankerSandboxPath);
        }
    }
}
