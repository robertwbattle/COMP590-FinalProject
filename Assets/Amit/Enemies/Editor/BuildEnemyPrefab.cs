using System.Collections.Generic;
using BlindSpot.Shared;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BlindSpot.Enemies.Editor
{
    public static class BuildEnemyPrefab
    {
        private const string MaterialsDir = "Assets/Amit/Enemies/Materials";
        private const string PrefabsDir = "Assets/Amit/Enemies/Prefabs";
        private const string ScenesDir = "Assets/Amit/Enemies/Scenes";
        private const string NavMeshDir = "Assets/Amit/Enemies/NavMesh";

        private const string BodyMatPath = MaterialsDir + "/Mat_EnemyBody.mat";
        private const string HeadMatPath = MaterialsDir + "/Mat_EnemyHead.mat";
        private const string GroundMatPath = MaterialsDir + "/Mat_EnemySandboxGround.mat";
        private const string TowerMatPath = MaterialsDir + "/Mat_MockTower.mat";
        private const string StairMatPath = MaterialsDir + "/Mat_MockStairs.mat";

        private const string EnemyPrefabPath = PrefabsDir + "/Enemy.prefab";
        private const string MockTowerPrefabPath = PrefabsDir + "/MockTower.prefab";
        private const string MockNavMeshPath = NavMeshDir + "/MockTower_NavMesh.asset";
        private const string SandboxScenePath = ScenesDir + "/EnemySandbox.unity";
        private const string NavSandboxScenePath = ScenesDir + "/EnemyNavigationSandbox.unity";

        [MenuItem("BlindSpot/Enemies/Sync Enemy Prefab Speeds")]
        public static void SyncEnemyPrefabSpeeds()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);
            try
            {
                var agent = root.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null)
                {
                    agent.speed = WaveConfig.DefaultBaseWalkSpeed;
                }

                var nav = root.GetComponent<EnemyNavigator>();
                if (nav != null)
                {
                    var navSo = new SerializedObject(nav);
                    navSo.FindProperty("walkSpeed").floatValue = WaveConfig.DefaultBaseWalkSpeed;
                    navSo.FindProperty("stairSpeed").floatValue = WaveConfig.DefaultBaseStairSpeed;
                    navSo.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[BuildEnemyPrefab] Synced Enemy.prefab speeds to WaveConfig defaults.");
        }

        [MenuItem("BlindSpot/Enemies/Build Enemy Prefab and Sandboxes")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit", "Enemies");
            EnsureFolder("Assets/Amit/Enemies", "Materials");
            EnsureFolder("Assets/Amit/Enemies", "Prefabs");
            EnsureFolder("Assets/Amit/Enemies", "Scenes");
            EnsureFolder("Assets/Amit/Enemies", "NavMesh");

            Material bodyMat = CreateOrUpdateLitMaterial(BodyMatPath, new Color(0.68f, 0.21f, 0.19f, 1f), 0.22f);
            Material headMat = CreateOrUpdateLitMaterial(HeadMatPath, new Color(0.95f, 0.78f, 0.26f, 1f), 0.30f);
            Material groundMat = CreateOrUpdateLitMaterial(GroundMatPath, new Color(0.28f, 0.30f, 0.33f, 1f), 0.12f);
            Material towerMat = CreateOrUpdateLitMaterial(TowerMatPath, new Color(0.45f, 0.44f, 0.42f, 1f), 0.15f);
            Material stairMat = CreateOrUpdateLitMaterial(StairMatPath, new Color(0.55f, 0.43f, 0.29f, 1f), 0.18f);

            GameObject enemyPrefab = BuildPrefab(bodyMat, headMat);
            BuildSandboxScene(enemyPrefab, groundMat);
            GameObject mockTowerPrefab = BuildMockTowerPrefab(groundMat, towerMat, stairMat);
            BuildNavigationSandboxScene(enemyPrefab, mockTowerPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildEnemyPrefab] Built Enemy.prefab, MockTower.prefab, EnemySandbox.unity, and EnemyNavigationSandbox.unity cleanly.");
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

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.28f;
            agent.height = 1.8f;
            agent.speed = WaveConfig.DefaultBaseWalkSpeed;
            agent.acceleration = 12f;
            agent.angularSpeed = 360f;
            agent.stoppingDistance = 0f;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            EnemyNavigator navigator = root.AddComponent<EnemyNavigator>();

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

            // Wire default EnemyNavigator fields
            SerializedObject navSo = new SerializedObject(navigator);
            navSo.FindProperty("walkSpeed").floatValue = WaveConfig.DefaultBaseWalkSpeed;
            navSo.FindProperty("stairSpeed").floatValue = WaveConfig.DefaultBaseStairSpeed;
            navSo.FindProperty("waypointReachRadius").floatValue = 0.85f;
            navSo.FindProperty("stairBottomReachRadius").floatValue = 0.95f;
            navSo.FindProperty("stairTopReachRadius").floatValue = 0.5f;
            navSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildMockTowerPrefab(Material groundMat, Material towerMat, Material stairMat)
        {
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("MockTower");
            TowerAnchors anchors = root.AddComponent<TowerAnchors>();

            // Ground slab (top at Y = 0)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(44f, 1f, 44f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            // Mock tower block (top at Y = 6.0, X in [-3, 3], Z in [-3, 3])
            GameObject towerBlock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            towerBlock.name = "TowerPlatform";
            towerBlock.transform.SetParent(root.transform, false);
            towerBlock.transform.localPosition = new Vector3(0f, 3.0f, 0f);
            towerBlock.transform.localScale = new Vector3(6f, 6f, 6f);
            towerBlock.GetComponent<MeshRenderer>().sharedMaterial = towerMat;

            // Wide walkable stair ramp from (0, 0, -14.5) up to (0, 6.0, -3.0) (slope ~27.5 deg, width 3.6 m)
            Vector3 rampStart = new Vector3(0f, 0f, -14.5f);
            Vector3 rampEnd = new Vector3(0f, 6.0f, -3.0f);
            Vector3 rampDelta = rampEnd - rampStart;
            float rampLen = rampDelta.magnitude;
            float rampAngleDeg = Mathf.Atan2(rampDelta.y, rampDelta.z) * Mathf.Rad2Deg;
            float rampThickness = 0.4f;
            Vector3 rampUp = new Vector3(0f, Mathf.Cos(rampAngleDeg * Mathf.Deg2Rad), -Mathf.Sin(rampAngleDeg * Mathf.Deg2Rad));
            Vector3 rampTopMid = (rampStart + rampEnd) * 0.5f;

            GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "StairRamp";
            ramp.transform.SetParent(root.transform, false);
            ramp.transform.localPosition = rampTopMid - rampUp * (rampThickness * 0.5f);
            ramp.transform.localRotation = Quaternion.Euler(-rampAngleDeg, 0f, 0f);
            ramp.transform.localScale = new Vector3(3.6f, rampThickness, rampLen + 0.6f);
            ramp.GetComponent<MeshRenderer>().sharedMaterial = stairMat;

            // Anchors
            Transform anchorsRoot = new GameObject("Anchors").transform;
            anchorsRoot.SetParent(root.transform, false);

            anchors.Nest = CreateAnchor(anchorsRoot, "Nest", new Vector3(0f, 6.0f, 1.5f), Quaternion.identity);
            anchors.RifleMount = CreateAnchor(anchorsRoot, "RifleMount", new Vector3(0f, 7.0f, 2.5f), Quaternion.identity);
            anchors.StairBottom = CreateAnchor(anchorsRoot, "StairBottom", new Vector3(0f, 0f, -15.2f), Quaternion.identity);
            anchors.StairTop = CreateAnchor(anchorsRoot, "StairTop", new Vector3(0f, 6.0f, -2.0f), Quaternion.identity);
            anchors.BackApproach = CreateAnchor(anchorsRoot, "BackApproach", new Vector3(0f, 0f, -18.0f), Quaternion.identity);
            anchors.DroneLaunch = CreateAnchor(anchorsRoot, "DroneLaunch", new Vector3(0f, 7.2f, 2.2f), Quaternion.identity);

            // 3 Test Routes leading around the mock tower to StairBottom
            Transform routesRoot = new GameObject("Routes").transform;
            routesRoot.SetParent(root.transform, false);

            CreateRoute(routesRoot, "Route_West", RouteKind.Open, new[]
            {
                new Vector3(-14f, 0f, 12f),
                new Vector3(-12f, 0f, 0f),
                new Vector3(-9f, 0f, -14f)
            });

            CreateRoute(routesRoot, "Route_Center", RouteKind.Covered, new[]
            {
                new Vector3(0f, 0f, 15f),
                new Vector3(7f, 0f, 4f),
                new Vector3(7f, 0f, -13f)
            });

            CreateRoute(routesRoot, "Route_East", RouteKind.Back, new[]
            {
                new Vector3(14f, 0f, 12f),
                new Vector3(13f, 0f, -4f),
                new Vector3(9f, 0f, -15f)
            });

            // Bake NavMeshSurface on MockTower
            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.16f;
            surface.BuildNavMesh();

            if (surface.navMeshData != null)
            {
                if (AssetDatabase.LoadAssetAtPath<NavMeshData>(MockNavMeshPath) != null)
                {
                    AssetDatabase.DeleteAsset(MockNavMeshPath);
                }

                NavMeshData dataCopy = Object.Instantiate(surface.navMeshData);
                AssetDatabase.CreateAsset(dataCopy, MockNavMeshPath);
                AssetDatabase.SaveAssets();
                surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(MockNavMeshPath);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, MockTowerPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildNavigationSandboxScene(GameObject enemyPrefab, GameObject mockTowerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.color = new Color(1f, 0.96f, 0.89f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 58f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(-22f, 18f, -22f);
            camGo.transform.LookAt(new Vector3(0f, 3f, -6f));

            DebugMouseShooter shooter = camGo.AddComponent<DebugMouseShooter>();
            SerializedObject shooterSo = new SerializedObject(shooter);
            shooterSo.FindProperty("targetCamera").objectReferenceValue = cam;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
            {
                shooterSo.FindProperty("hitMask").intValue = 1 << enemyLayer;
            }
            shooterSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject towerInstance = (GameObject)PrefabUtility.InstantiatePrefab(mockTowerPrefab, scene);
            towerInstance.name = "MockTower";

            TowerAnchors anchors = towerInstance.GetComponent<TowerAnchors>();
            EnemyRoute[] routes = towerInstance.GetComponentsInChildren<EnemyRoute>();

            GameObject spawnerGo = new GameObject("NavSandboxSpawner");
            NavSandboxSpawner spawner = spawnerGo.AddComponent<NavSandboxSpawner>();
            SerializedObject spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            spawnerSo.FindProperty("towerAnchors").objectReferenceValue = anchors;
            SerializedProperty routesProp = spawnerSo.FindProperty("routes");
            routesProp.arraySize = routes.Length;
            for (int i = 0; i < routes.Length; i++)
            {
                routesProp.GetArrayElementAtIndex(i).objectReferenceValue = routes[i];
            }
            spawnerSo.FindProperty("walkSpeed").floatValue = WaveConfig.DefaultBaseWalkSpeed;
            spawnerSo.FindProperty("stairSpeed").floatValue = WaveConfig.DefaultBaseStairSpeed;
            spawnerSo.FindProperty("spawnOnePerRouteOnStart").boolValue = true;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, NavSandboxScenePath);
        }

        private static void BuildSandboxScene(GameObject enemyPrefab, Material groundMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.color = new Color(1f, 0.96f, 0.89f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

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

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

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

        private static Transform CreateAnchor(Transform parent, string anchorName, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(anchorName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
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
