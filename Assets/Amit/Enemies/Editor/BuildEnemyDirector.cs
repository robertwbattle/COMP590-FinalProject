using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Enemies.Editor
{
    public static class BuildEnemyDirector
    {
        private const string ConfigDir = "Assets/Amit/Enemies/Config";
        private const string PrefabsDir = "Assets/Amit/Enemies/Prefabs";
        private const string ScenesDir = "Assets/Amit/Enemies/Scenes";

        private const string WaveConfigPath = ConfigDir + "/WaveConfig.asset";
        private const string EnemyPrefabPath = PrefabsDir + "/Enemy.prefab";
        private const string DirectorPrefabPath = PrefabsDir + "/EnemyDirector.prefab";
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string WavesSandboxPath = ScenesDir + "/EnemyWavesSandbox.unity";

        [MenuItem("BlindSpot/Enemies/Build EnemyDirector Prefab and Waves Sandbox")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit/Enemies", "Config");
            EnsureFolder("Assets/Amit/Enemies", "Prefabs");
            EnsureFolder("Assets/Amit/Enemies", "Scenes");

            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            if (enemyPrefab == null)
            {
                BuildEnemyPrefab.BuildAll();
                enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            }

            WaveConfig waveConfig = CreateOrUpdateWaveConfig();
            GameObject directorPrefab = BuildDirectorPrefab(enemyPrefab, waveConfig);
            BuildWavesSandboxScene(directorPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildEnemyDirector] Built WaveConfig.asset, EnemyDirector.prefab, and EnemyWavesSandbox.unity cleanly.");
        }

        private static WaveConfig CreateOrUpdateWaveConfig()
        {
            WaveConfig config = AssetDatabase.LoadAssetAtPath<WaveConfig>(WaveConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<WaveConfig>();
                AssetDatabase.CreateAsset(config, WaveConfigPath);
            }

            SerializedObject so = new SerializedObject(config);
            so.FindProperty("wave1EnemyCount").intValue = WaveConfig.DefaultWave1Count;
            so.FindProperty("enemiesAddedPerWave").intValue = WaveConfig.DefaultAddedPerWave;
            so.FindProperty("baseWalkSpeed").floatValue = WaveConfig.DefaultBaseWalkSpeed;
            so.FindProperty("baseStairSpeed").floatValue = WaveConfig.DefaultBaseStairSpeed;
            so.FindProperty("speedIncreasePerWave").floatValue = WaveConfig.DefaultSpeedIncreasePerWave;
            so.FindProperty("minSpawnInterval").floatValue = WaveConfig.DefaultMinSpawnInterval;
            so.FindProperty("maxSpawnInterval").floatValue = WaveConfig.DefaultMaxSpawnInterval;
            so.FindProperty("breatherSeconds").floatValue = WaveConfig.DefaultBreatherSeconds;
            so.FindProperty("coveredAndBackUnlockWave").intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            return config;
        }

        private static GameObject BuildDirectorPrefab(GameObject enemyPrefab, WaveConfig waveConfig)
        {
            // Root sits strictly at world origin with no rotation, aligned 1:1 with Town.prefab
            GameObject root = new GameObject("EnemyDirector");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            EnemyDirector director = root.AddComponent<EnemyDirector>();
            FlankerSpawner flankerSpawner = root.AddComponent<FlankerSpawner>();

            // 5 Spawn Points aligned with WLD-01 SpawnArea_* markers (all occluded from Nest)
            Transform spawnsGroup = new GameObject("SpawnPoints").transform;
            spawnsGroup.SetParent(root.transform, false);

            Transform[] spawnPoints =
            {
                CreatePoint(spawnsGroup, "Spawn_NorthCenter", new Vector3(0f, 0f, 75f), Quaternion.Euler(0f, 180f, 0f)),
                CreatePoint(spawnsGroup, "Spawn_NorthWest", new Vector3(-39f, 0f, 75f), Quaternion.Euler(0f, 180f, 0f)),
                CreatePoint(spawnsGroup, "Spawn_NorthEast", new Vector3(39f, 0f, 75f), Quaternion.Euler(0f, 180f, 0f)),
                CreatePoint(spawnsGroup, "Spawn_WestEdge", new Vector3(-65f, 0f, 26f), Quaternion.Euler(0f, 90f, 0f)),
                CreatePoint(spawnsGroup, "Spawn_EastEdge", new Vector3(65f, 0f, 26f), Quaternion.Euler(0f, -90f, 0f))
            };

            // 7 Routes matching Town.prefab: 3 Open, 2 Covered (wood corridors), 2 Back (perimeter alleys)
            Transform routesGroup = new GameObject("Routes").transform;
            routesGroup.SetParent(root.transform, false);

            List<EnemyRoute> routes = new List<EnemyRoute>
            {
                // 3 Open routes
                CreateRoute(routesGroup, "Route_Open_CenterAve", RouteKind.Open, new[]
                {
                    new Vector3(0f, 0f, 75f),
                    new Vector3(-9f, 0f, 68f),
                    new Vector3(0f, 0f, 60f),
                    new Vector3(0f, 0f, 40f),
                    new Vector3(0f, 0f, 18f),
                    new Vector3(-8.5f, 0f, 4f),
                    new Vector3(-11f, 0f, -12f),
                    new Vector3(-9f, 0f, -24f),
                    new Vector3(-2f, 0f, -21f)
                }),
                CreateRoute(routesGroup, "Route_Open_WestBlvd", RouteKind.Open, new[]
                {
                    new Vector3(-39f, 0f, 75f),
                    new Vector3(-25f, 0f, 66f),
                    new Vector3(-25f, 0f, 50f),
                    new Vector3(-21.5f, 0f, 30f),
                    new Vector3(-25f, 0f, 14f),
                    new Vector3(-11f, 0f, 2f),
                    new Vector3(-11f, 0f, -14f),
                    new Vector3(-8f, 0f, -24f),
                    new Vector3(-2f, 0f, -21f)
                }),
                CreateRoute(routesGroup, "Route_Open_EastBlvd", RouteKind.Open, new[]
                {
                    new Vector3(39f, 0f, 75f),
                    new Vector3(25f, 0f, 66f),
                    new Vector3(25f, 0f, 50f),
                    new Vector3(21.5f, 0f, 30f),
                    new Vector3(25f, 0f, 14f),
                    new Vector3(11f, 0f, 2f),
                    new Vector3(11f, 0f, -14f),
                    new Vector3(8f, 0f, -25f),
                    new Vector3(-2f, 0f, -22f)
                }),

                // 2 Covered routes through walk-through wood corridors (X = -39 and X = +39, Z = 62..8)
                CreateRoute(routesGroup, "Route_Covered_WestWood", RouteKind.Covered, new[]
                {
                    new Vector3(-39f, 0f, 75f),
                    new Vector3(-49f, 0f, 68f),
                    new Vector3(-39f, 0f, 62f),
                    new Vector3(-39f, 0f, 48f),
                    new Vector3(-39f, 0f, 34f),
                    new Vector3(-39f, 0f, 20f),
                    new Vector3(-39f, 0f, 8f),
                    new Vector3(-39f, 0f, -12f),
                    new Vector3(-36f, 0f, -28f),
                    new Vector3(-12f, 0f, -28f),
                    new Vector3(-2f, 0f, -22f)
                }),
                CreateRoute(routesGroup, "Route_Covered_EastWood", RouteKind.Covered, new[]
                {
                    new Vector3(39f, 0f, 75f),
                    new Vector3(49f, 0f, 68f),
                    new Vector3(39f, 0f, 62f),
                    new Vector3(39f, 0f, 48f),
                    new Vector3(39f, 0f, 34f),
                    new Vector3(39f, 0f, 20f),
                    new Vector3(39f, 0f, 8f),
                    new Vector3(39f, 0f, -12f),
                    new Vector3(36f, 0f, -28f),
                    new Vector3(12f, 0f, -28f),
                    new Vector3(-2f, 0f, -22f)
                }),

                // 2 Back routes along outer stone-screened flanks into BackApproach
                CreateRoute(routesGroup, "Route_Back_WestAlley", RouteKind.Back, new[]
                {
                    new Vector3(-65f, 0f, 26f),
                    new Vector3(-63f, 0f, 6f),
                    new Vector3(-62f, 0f, -16f),
                    new Vector3(-54f, 0f, -34f),
                    new Vector3(-26f, 0f, -34f),
                    new Vector3(-10f, 0f, -30f),
                    new Vector3(-2f, 0f, -22f)
                }),
                CreateRoute(routesGroup, "Route_Back_EastAlley", RouteKind.Back, new[]
                {
                    new Vector3(65f, 0f, 26f),
                    new Vector3(63f, 0f, 6f),
                    new Vector3(62f, 0f, -16f),
                    new Vector3(54f, 0f, -34f),
                    new Vector3(26f, 0f, -34f),
                    new Vector3(10f, 0f, -30f),
                    new Vector3(-2f, 0f, -22f)
                })
            };

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            so.FindProperty("waveConfig").objectReferenceValue = waveConfig;

            SerializedProperty spawnsProp = so.FindProperty("spawnPoints");
            spawnsProp.arraySize = spawnPoints.Length;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                spawnsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnPoints[i];
            }

            SerializedProperty routesProp = so.FindProperty("routes");
            routesProp.arraySize = routes.Count;
            for (int i = 0; i < routes.Count; i++)
            {
                routesProp.GetArrayElementAtIndex(i).objectReferenceValue = routes[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject flankerSo = new SerializedObject(flankerSpawner);
            flankerSo.FindProperty("enemyDirector").objectReferenceValue = director;
            flankerSo.FindProperty("targetApproachSeconds").floatValue = FlankerSpawner.DefaultTargetApproachSeconds;
            flankerSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, DirectorPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildWavesSandboxScene(GameObject directorPrefab)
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

            GameObject directorInstance = (GameObject)PrefabUtility.InstantiatePrefab(directorPrefab, scene);
            directorInstance.name = "EnemyDirector";
            directorInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            if (anchors != null)
            {
                EnemyDirector dirComp = directorInstance.GetComponent<EnemyDirector>();
                SerializedObject dirSo = new SerializedObject(dirComp);
                dirSo.FindProperty("towerAnchors").objectReferenceValue = anchors;
                dirSo.ApplyModifiedPropertiesWithoutUndo();

                FlankerSpawner flankerComp = directorInstance.GetComponent<FlankerSpawner>();
                if (flankerComp != null)
                {
                    SerializedObject flankerSo = new SerializedObject(flankerComp);
                    flankerSo.FindProperty("towerAnchors").objectReferenceValue = anchors;
                    flankerSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Nest camera + debug mouse shooter so enemies can be shot from the clock tower in Game view
            GameObject camGo = new GameObject("NestCamera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.farClipPlane = 260f;
            camGo.AddComponent<AudioListener>();
            Vector3 nestPos = anchors != null && anchors.Nest != null
                ? anchors.Nest.position + new Vector3(0f, 1.6f, 0f)
                : new Vector3(0f, 16.6f, 3.8f);
            camGo.transform.position = nestPos;
            camGo.transform.LookAt(new Vector3(0f, 1.5f, 38f));

            DebugMouseShooter shooter = camGo.AddComponent<DebugMouseShooter>();
            SerializedObject shooterSo = new SerializedObject(shooter);
            shooterSo.FindProperty("targetCamera").objectReferenceValue = cam;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
            {
                shooterSo.FindProperty("hitMask").intValue = 1 << enemyLayer;
            }
            shooterSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, WavesSandboxPath);
        }

        private static Transform CreatePoint(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            return go.transform;
        }

        private static EnemyRoute CreateRoute(Transform parent, string routeName, RouteKind kind, Vector3[] points)
        {
            GameObject routeGo = new GameObject(routeName);
            routeGo.transform.SetParent(parent, false);
            EnemyRoute route = routeGo.AddComponent<EnemyRoute>();
            route.Kind = kind;

            List<Transform> transforms = new List<Transform>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                GameObject wp = new GameObject($"WP_{i:00}");
                wp.transform.SetParent(routeGo.transform, false);
                wp.transform.localPosition = points[i];
                transforms.Add(wp.transform);
            }

            route.SetWaypoints(transforms.ToArray());
            return route;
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
