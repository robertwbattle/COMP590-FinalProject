using System.Collections.Generic;
using BlindSpot.Shared;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BlindSpot.World.Editor
{
    public static class BuildTownPrefab
    {
        private const string WorldRoot = "Assets/Amit/World";
        private const string MaterialsDir = WorldRoot + "/Materials";
        private const string PrefabsDir = WorldRoot + "/Prefabs";
        private const string NavMeshDir = WorldRoot + "/NavMesh";
        private const string ScenesDir = WorldRoot + "/Scenes";
        private const string TexturesDir = WorldRoot + "/ThirdParty/AmbientCG_Textures";
        private const string KenneyDir = WorldRoot + "/ThirdParty/Kenney_FantasyTownKit";

        private const string TownPrefabPath = PrefabsDir + "/Town.prefab";
        private const string NavMeshAssetPath = NavMeshDir + "/Town_NavMesh.asset";
        private const string SandboxScenePath = ScenesDir + "/TownSandbox.unity";

        private static readonly StaticEditorFlags StaticFlags =
            StaticEditorFlags.BatchingStatic |
            StaticEditorFlags.OccludeeStatic |
            StaticEditorFlags.OccluderStatic;

        public static void Build()
        {
            EnsureFolder(MaterialsDir);
            EnsureFolder(PrefabsDir);
            EnsureFolder(NavMeshDir);
            EnsureFolder(ScenesDir);

            ConfigureNormalMap(TexturesDir + "/Bricks097_1K-JPG_NormalGL.jpg");
            ConfigureNormalMap(TexturesDir + "/WoodFloor040_1K-JPG_NormalGL.jpg");
            ConfigureNormalMap(TexturesDir + "/PavingStones141_1K-JPG_NormalGL.jpg");
            AssetDatabase.Refresh();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material matStone = CreateOrUpdateMaterial(
                MaterialsDir + "/Mat_Stone.mat", urpLit,
                new Color(0.56f, 0.57f, 0.60f, 1f),
                TexturesDir + "/Bricks097_1K-JPG_Color.jpg",
                TexturesDir + "/Bricks097_1K-JPG_NormalGL.jpg",
                new Vector2(2f, 2f), 0.25f);

            Material matWood = CreateOrUpdateMaterial(
                MaterialsDir + "/Mat_Wood.mat", urpLit,
                new Color(0.82f, 0.60f, 0.36f, 1f),
                TexturesDir + "/WoodFloor040_1K-JPG_Color.jpg",
                TexturesDir + "/WoodFloor040_1K-JPG_NormalGL.jpg",
                new Vector2(2f, 2f), 0.35f);

            Material matRoad = CreateOrUpdateMaterial(
                MaterialsDir + "/Mat_Road.mat", urpLit,
                new Color(0.45f, 0.44f, 0.42f, 1f),
                TexturesDir + "/PavingStones141_1K-JPG_Color.jpg",
                TexturesDir + "/PavingStones141_1K-JPG_NormalGL.jpg",
                new Vector2(36f, 33f), 0.2f);

            Material matRoof = CreateOrUpdateMaterial(
                MaterialsDir + "/Mat_Roof.mat", urpLit,
                new Color(0.24f, 0.23f, 0.26f, 1f),
                null, null, Vector2.one, 0.15f);

            Material matKenney = CreateOrUpdateMaterial(
                MaterialsDir + "/Mat_KenneyProps.mat", urpLit,
                Color.white,
                KenneyDir + "/Textures/colormap.png",
                null, Vector2.one, 0.2f);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject townRoot = new GameObject("Town");
            townRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Ground slab: X in [-72, 72] (144 m), Z in [-48, 84] (132 m), top surface at Y = 0
            Transform envGroup = CreateGroup("Environment", townRoot.transform);
            CreateBox("Ground", envGroup, new Vector3(0f, -0.5f, 18f), new Vector3(144f, 1f, 132f), matRoad);

            // Outer stone perimeter walls
            CreateBox("Perimeter_North", envGroup, new Vector3(0f, 3f, 84.75f), new Vector3(147f, 6f, 1.5f), matStone);
            CreateBox("Perimeter_South", envGroup, new Vector3(0f, 3f, -48.75f), new Vector3(147f, 6f, 1.5f), matStone);
            CreateBox("Perimeter_West", envGroup, new Vector3(-72.75f, 3f, 18f), new Vector3(1.5f, 6f, 132f), matStone);
            CreateBox("Perimeter_East", envGroup, new Vector3(72.75f, 3f, 18f), new Vector3(1.5f, 6f, 132f), matStone);

            // Build Clock Tower & Rear Stairwell
            TowerAnchors anchors = townRoot.AddComponent<TowerAnchors>();
            BuildClockTower(townRoot.transform, anchors, matStone, matWood, matRoof, matKenney);

            // Build Stone City Blocks framing the 3 Open Routes (low enough to keep Nest sightlines open to West/East Boulevards)
            Transform blocksGroup = CreateGroup("StoneBuildings", townRoot.transform);
            CreateBuildingBlock("StoneBlock_IW1", blocksGroup, new Vector3(-13.5f, 0f, 22f), new Vector3(9f, 4.6f, 14f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_IW2", blocksGroup, new Vector3(-13.5f, 0f, 43f), new Vector3(9f, 5.0f, 14f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_IW3", blocksGroup, new Vector3(-13.5f, 0f, 59f), new Vector3(9f, 5.2f, 8f), matStone, matRoof);

            CreateBuildingBlock("StoneBlock_IE1", blocksGroup, new Vector3(13.5f, 0f, 22f), new Vector3(9f, 4.6f, 14f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_IE2", blocksGroup, new Vector3(13.5f, 0f, 43f), new Vector3(9f, 5.0f, 14f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_IE3", blocksGroup, new Vector3(13.5f, 0f, 59f), new Vector3(9f, 5.2f, 8f), matStone, matRoof);

            // Rear stone screening buildings shielding the blind spot and framing Back Routes
            CreateBuildingBlock("StoneBlock_RearSW", blocksGroup, new Vector3(-26f, 0f, -15f), new Vector3(16f, 7.5f, 14f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_RearSE", blocksGroup, new Vector3(26f, 0f, -15f), new Vector3(16f, 7.5f, 14f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_SouthCenter", blocksGroup, new Vector3(0f, 0f, -42f), new Vector3(24f, 6.5f, 8f), matStone, matRoof);

            // Flank & Gatehouse stone cover walls occluding every SpawnArea_* from Nest
            CreateBox("GateWall_NorthCenter", blocksGroup, new Vector3(0f, 3.75f, 68f), new Vector3(14f, 7.5f, 2f), matStone);
            CreateBox("GateWall_NorthWest", blocksGroup, new Vector3(-39f, 3.75f, 68f), new Vector3(16f, 7.5f, 2f), matStone);
            CreateBox("GateWall_NorthEast", blocksGroup, new Vector3(39f, 3.75f, 68f), new Vector3(16f, 7.5f, 2f), matStone);
            CreateBuildingBlock("StoneBlock_WestEdgeCover", blocksGroup, new Vector3(-56f, 0f, 26f), new Vector3(6f, 7.5f, 20f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_EastEdgeCover", blocksGroup, new Vector3(56f, 0f, 26f), new Vector3(6f, 7.5f, 20f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_WestSouthFlank", blocksGroup, new Vector3(-50f, 0f, -15f), new Vector3(8f, 6.5f, 18f), matStone, matRoof);
            CreateBuildingBlock("StoneBlock_EastSouthFlank", blocksGroup, new Vector3(50f, 0f, -15f), new Vector3(8f, 6.5f, 18f), matStone, matRoof);

            // Build 2 Covered Routes (West at X=-39, East at X=+39) through walk-through WOOD buildings + roofed arcades
            Transform coveredGroup = CreateGroup("CoveredRoutes_Wood", townRoot.transform);
            BuildCoveredCorridor("CoveredWest", coveredGroup, -39f, matWood, matRoof);
            BuildCoveredCorridor("CoveredEast", coveredGroup, 39f, matWood, matRoof);

            // Wooden barricades & fences along streets (obvious wood material contrast)
            Transform woodPropsGroup = CreateGroup("WoodFencesAndCover", townRoot.transform);
            CreateBox("WoodFence_W1", woodPropsGroup, new Vector3(-25f, 0.75f, 30f), new Vector3(3.5f, 1.5f, 0.3f), matWood);
            CreateBox("WoodFence_E1", woodPropsGroup, new Vector3(25f, 0.75f, 30f), new Vector3(3.5f, 1.5f, 0.3f), matWood);
            CreateBox("WoodFence_CenterL", woodPropsGroup, new Vector3(-5.5f, 0.75f, 48f), new Vector3(2.8f, 1.5f, 0.3f), matWood);
            CreateBox("WoodFence_CenterR", woodPropsGroup, new Vector3(5.5f, 0.75f, 48f), new Vector3(2.8f, 1.5f, 0.3f), matWood);

            // Kenney Fantasy Town Kit props (all share Mat_KenneyProps for static batching)
            BuildKenneyDressing(townRoot.transform, matKenney);

            // Spawn Area Markers (5 edge areas, all occluded from Nest)
            Transform spawnsGroup = CreateGroup("SpawnAreas", townRoot.transform);
            CreateMarker("SpawnArea_NorthCenter", spawnsGroup, new Vector3(0f, 0f, 75f), Quaternion.Euler(0f, 180f, 0f));
            CreateMarker("SpawnArea_NorthWest", spawnsGroup, new Vector3(-39f, 0f, 75f), Quaternion.Euler(0f, 180f, 0f));
            CreateMarker("SpawnArea_NorthEast", spawnsGroup, new Vector3(39f, 0f, 75f), Quaternion.Euler(0f, 180f, 0f));
            CreateMarker("SpawnArea_WestEdge", spawnsGroup, new Vector3(-65f, 0f, 26f), Quaternion.Euler(0f, 90f, 0f));
            CreateMarker("SpawnArea_EastEdge", spawnsGroup, new Vector3(65f, 0f, 26f), Quaternion.Euler(0f, -90f, 0f));

            // MapBounds containing the entire town + drone airspace above the tower spire
            MapBounds mapBounds = townRoot.AddComponent<MapBounds>();
            mapBounds.Bounds = new Bounds(new Vector3(0f, 22f, 18f), new Vector3(156f, 52f, 146f));

            // NavMeshSurface on Town root collecting all child PhysicsColliders
            NavMeshSurface navSurface = townRoot.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.agentTypeID = 0; // Humanoid
            navSurface.overrideVoxelSize = true;
            navSurface.voxelSize = 0.14f;

            Physics.SyncTransforms();
            navSurface.BuildNavMesh();

            if (navSurface.navMeshData == null)
            {
                throw new System.InvalidOperationException("NavMeshSurface.BuildNavMesh() produced null navMeshData.");
            }

            // Persist NavMeshData as an asset so Town.prefab carries the baked NavMesh into any scene
            NavMeshData existingData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshAssetPath);
            if (existingData != null)
            {
                AssetDatabase.DeleteAsset(NavMeshAssetPath);
            }

            NavMeshData dataClone = Object.Instantiate(navSurface.navMeshData);
            dataClone.name = "Town_NavMesh";
            AssetDatabase.CreateAsset(dataClone, NavMeshAssetPath);
            AssetDatabase.SaveAssets();

            navSurface.RemoveData();
            navSurface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshAssetPath);

            // Save Town.prefab
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(townRoot, TownPrefabPath);
            Object.DestroyImmediate(townRoot);

            // Create TownSandbox.unity with Town prefab instance + Dusk directional light + Nest camera
            Scene sandbox = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject townInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sandbox);
            townInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1f, 0.78f, 0.58f, 1f);
            dirLight.intensity = 1.4f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(28f, -35f, 0f);

            TowerAnchors instAnchors = townInstance.GetComponent<TowerAnchors>();
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<NestLookCamera>();
            camGo.transform.position = instAnchors.Nest.position + new Vector3(0f, 1.6f, 0f);
            camGo.transform.rotation = Quaternion.Euler(10f, 0f, 0f);

            EditorSceneManager.SaveScene(sandbox, SandboxScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[BuildTownPrefab] Built {TownPrefabPath}, baked {NavMeshAssetPath}, and saved {SandboxScenePath}.");
        }

        private static void BuildClockTower(
            Transform parent,
            TowerAnchors anchors,
            Material matStone,
            Material matWood,
            Material matRoof,
            Material matKenney)
        {
            Transform tower = CreateGroup("ClockTower", parent);

            // Solid square stone tower shaft: X in [-5, 5], Z in [-5, 5], Y in [0, 14.5]
            CreateBox("TowerShaft", tower, new Vector3(0f, 7.25f, 0f), new Vector3(10f, 14.5f, 10f), matStone);

            // Nest floor slab: top at Y = 15.0
            CreateBox("NestFloor", tower, new Vector3(0f, 14.75f, 0f), new Vector3(10.6f, 0.5f, 10.6f), matStone);

            // Open front & side parapet ledges (0.90 m tall -> top at Y = 15.90, unobstructed view down to -30 deg from Nest)
            CreateBox("Parapet_Front", tower, new Vector3(0f, 15.45f, 4.7f), new Vector3(10.2f, 0.90f, 0.4f), matStone);
            CreateBox("Parapet_Left", tower, new Vector3(-4.7f, 15.45f, 0f), new Vector3(0.4f, 0.90f, 9.4f), matStone);
            CreateBox("Parapet_Right", tower, new Vector3(4.7f, 15.45f, 0f), new Vector3(0.4f, 0.90f, 9.4f), matStone);

            // Solid back wall at Z = -4.7 with centered stairwell opening (X in [-1.6, 1.6], Y in [15.0, 18.2])
            CreateBox("BackWall_Left", tower, new Vector3(-3.3f, 17.75f, -4.7f), new Vector3(3.4f, 5.5f, 0.6f), matStone);
            CreateBox("BackWall_Right", tower, new Vector3(3.3f, 17.75f, -4.7f), new Vector3(3.4f, 5.5f, 0.6f), matStone);
            CreateBox("BackWall_Header", tower, new Vector3(0f, 19.35f, -4.7f), new Vector3(3.2f, 2.3f, 0.6f), matStone);

            // 4 corner pillars supporting roof (out of the ±60 deg forward sightlines)
            CreateBox("Pillar_FL", tower, new Vector3(-4.6f, 17.75f, 4.6f), new Vector3(0.8f, 5.5f, 0.8f), matStone);
            CreateBox("Pillar_FR", tower, new Vector3(4.6f, 17.75f, 4.6f), new Vector3(0.8f, 5.5f, 0.8f), matStone);
            CreateBox("Pillar_BL", tower, new Vector3(-4.6f, 17.75f, -4.6f), new Vector3(0.8f, 5.5f, 0.8f), matStone);
            CreateBox("Pillar_BR", tower, new Vector3(4.6f, 17.75f, -4.6f), new Vector3(0.8f, 5.5f, 0.8f), matStone);

            // Roof deck & pitched clock spire
            CreateBox("TowerRoofDeck", tower, new Vector3(0f, 20.75f, 0f), new Vector3(11.2f, 0.5f, 11.2f), matRoof);
            PlaceKenneyProp("ClockTowerSpire", KenneyDir + "/roof-high-point.fbx", tower, new Vector3(0f, 21f, 0f), Quaternion.identity, new Vector3(9.5f, 5.5f, 9.5f), matKenney, false);

            // Decorative clock face on front facade
            PlaceKenneyProp("ClockFace_Front", KenneyDir + "/wall-window-round.fbx", tower, new Vector3(0f, 11f, 5.15f), Quaternion.identity, new Vector3(2.8f, 2.8f, 1f), matKenney, false);

            // Rear Stairwell Annex: X in [-4.5, 4.5], Z in [-16.2, -5.0]
            Transform stairwell = CreateGroup("StairwellAnnex", tower);
            CreateBox("StairWall_West", stairwell, new Vector3(-4.5f, 9.75f, -10.6f), new Vector3(0.6f, 19.5f, 11.6f), matStone);
            CreateBox("StairWall_East", stairwell, new Vector3(4.5f, 9.75f, -10.6f), new Vector3(0.6f, 19.5f, 11.6f), matStone);
            // Rear wall at Z = -16.2 with wide ground-floor back door opening at X in [-3.4, -0.6], Y in [0, 3.4]
            CreateBox("StairWall_BackRight", stairwell, new Vector3(2.0f, 9.75f, -16.2f), new Vector3(5.2f, 19.5f, 0.6f), matStone);
            CreateBox("StairWall_BackLeft", stairwell, new Vector3(-3.95f, 9.75f, -16.2f), new Vector3(1.1f, 19.5f, 0.6f), matStone);
            CreateBox("StairWall_BackHeader", stairwell, new Vector3(-2.0f, 11.45f, -16.2f), new Vector3(2.8f, 16.1f, 0.6f), matStone);
            CreateBox("StairAnnexRoof", stairwell, new Vector3(0f, 19.65f, -10.6f), new Vector3(9.8f, 0.5f, 12.0f), matRoof);

            // 3-Flight wide NavMesh-walkable switchback ramps (slope ~35-38 deg, width 3.2 m, generous 2.4 m landings)
            CreateRamp("StairFlight_1", stairwell, -2.0f, -13.5f, 0.0f, -7.0f, 5.0f, 3.2f, matWood);
            CreateBox("StairLanding_1", stairwell, new Vector3(0f, 4.8f, -6.1f), new Vector3(8.4f, 0.4f, 2.2f), matWood);
            CreateRamp("StairFlight_2", stairwell, 2.0f, -7.0f, 5.0f, -13.5f, 10.0f, 3.2f, matWood);
            CreateBox("StairLanding_2", stairwell, new Vector3(0f, 9.8f, -14.6f), new Vector3(8.4f, 0.4f, 2.6f), matWood);
            CreateRamp("StairFlight_3", stairwell, 0.0f, -13.5f, 10.0f, -6.5f, 15.0f, 3.2f, matWood);
            CreateBox("StairTopBridge", stairwell, new Vector3(0f, 14.8f, -5.6f), new Vector3(3.2f, 0.4f, 2.2f), matWood);

            // TowerAnchors transforms
            Transform anchorsGroup = CreateGroup("Anchors", tower);
            anchors.Nest = CreateMarker("Nest", anchorsGroup, new Vector3(0f, 15.0f, 3.8f), Quaternion.identity);
            anchors.RifleMount = CreateMarker("RifleMount", anchorsGroup, new Vector3(0f, 15.90f, 4.7f), Quaternion.identity);
            anchors.StairBottom = CreateMarker("StairBottom", anchorsGroup, new Vector3(-2.0f, 0.0f, -17.5f), Quaternion.identity);
            anchors.StairTop = CreateMarker("StairTop", anchorsGroup, new Vector3(0f, 15.0f, -3.0f), Quaternion.identity);
            anchors.BackApproach = CreateMarker("BackApproach", anchorsGroup, new Vector3(0f, 0.0f, -30.0f), Quaternion.identity);
            anchors.DroneLaunch = CreateMarker("DroneLaunch", anchorsGroup, new Vector3(2.4f, 16.6f, 3.8f), Quaternion.identity);
        }

        private static void BuildCoveredCorridor(string namePrefix, Transform parent, float centerX, Material matWood, Material matRoof)
        {
            Transform group = CreateGroup(namePrefix, parent);
            BuildWalkthroughWoodBuilding($"{namePrefix}_HallNorth", group, centerX, 49f, 10f, 5.5f, 22f, matWood, matRoof);
            BuildRoofedWoodArcade($"{namePrefix}_Arcade", group, centerX, 34.5f, 9f, 5.0f, 7f, matWood, matRoof);
            BuildWalkthroughWoodBuilding($"{namePrefix}_HallSouth", group, centerX, 20f, 10f, 5.5f, 22f, matWood, matRoof);
        }

        private static void BuildWalkthroughWoodBuilding(
            string name,
            Transform parent,
            float centerX,
            float centerZ,
            float width,
            float height,
            float length,
            Material matWood,
            Material matRoof)
        {
            Transform b = CreateGroup(name, parent);
            float t = 0.35f;
            float halfW = width * 0.5f;
            float halfL = length * 0.5f;

            CreateBox($"{name}_Roof", b, new Vector3(centerX, height + 0.25f, centerZ), new Vector3(width + 0.8f, 0.5f, length + 0.8f), matRoof);

            BuildWallWithOpening($"{name}_WoodWall_North", b, new Vector3(centerX, 0f, centerZ + halfL), width, height, t, 3.2f, 3.2f, 0f, true, matWood);
            BuildWallWithOpening($"{name}_WoodWall_South", b, new Vector3(centerX, 0f, centerZ - halfL), width, height, t, 3.2f, 3.2f, 0f, true, matWood);

            BuildWallWithOpening($"{name}_WoodWall_East", b, new Vector3(centerX + halfW, 0f, centerZ), length, height, t, 2.4f, 2.0f, 1.5f, false, matWood);
            BuildWallWithOpening($"{name}_WoodWall_West", b, new Vector3(centerX - halfW, 0f, centerZ), length, height, t, 2.4f, 2.0f, 1.5f, false, matWood);
        }

        private static void BuildRoofedWoodArcade(
            string name,
            Transform parent,
            float centerX,
            float centerZ,
            float width,
            float height,
            float length,
            Material matWood,
            Material matRoof)
        {
            Transform a = CreateGroup(name, parent);
            float halfW = width * 0.5f;
            CreateBox($"{name}_Roof", a, new Vector3(centerX, height + 0.2f, centerZ), new Vector3(width + 0.6f, 0.4f, length + 0.4f), matRoof);
            float towerSideX = centerX < 0f ? centerX + halfW : centerX - halfW;
            CreateBox($"{name}_WoodWall_Inner", a, new Vector3(towerSideX, height * 0.5f, centerZ), new Vector3(0.35f, height, length), matWood);
            float outerSideX = centerX < 0f ? centerX - halfW : centerX + halfW;
            CreateBox($"{name}_Post1", a, new Vector3(outerSideX, height * 0.5f, centerZ - length * 0.4f), new Vector3(0.45f, height, 0.45f), matWood);
            CreateBox($"{name}_Post2", a, new Vector3(outerSideX, height * 0.5f, centerZ + length * 0.4f), new Vector3(0.45f, height, 0.45f), matWood);
        }

        private static void BuildWallWithOpening(
            string name,
            Transform parent,
            Vector3 bottomCenter,
            float totalWidth,
            float totalHeight,
            float thickness,
            float openingWidth,
            float openingHeight,
            float sillHeight,
            bool alongX,
            Material mat)
        {
            float sideWidth = (totalWidth - openingWidth) * 0.5f;
            float sideOffset = openingWidth * 0.5f + sideWidth * 0.5f;
            float headerHeight = totalHeight - (sillHeight + openingHeight);

            if (alongX)
            {
                if (sideWidth > 0.05f)
                {
                    CreateBox($"{name}_L", parent, bottomCenter + new Vector3(-sideOffset, totalHeight * 0.5f, 0f), new Vector3(sideWidth, totalHeight, thickness), mat);
                    CreateBox($"{name}_R", parent, bottomCenter + new Vector3(sideOffset, totalHeight * 0.5f, 0f), new Vector3(sideWidth, totalHeight, thickness), mat);
                }

                if (sillHeight > 0.05f)
                {
                    CreateBox($"{name}_Sill", parent, bottomCenter + new Vector3(0f, sillHeight * 0.5f, 0f), new Vector3(openingWidth, sillHeight, thickness), mat);
                }

                if (headerHeight > 0.05f)
                {
                    CreateBox($"{name}_Header", parent, bottomCenter + new Vector3(0f, sillHeight + openingHeight + headerHeight * 0.5f, 0f), new Vector3(openingWidth, headerHeight, thickness), mat);
                }
            }
            else
            {
                if (sideWidth > 0.05f)
                {
                    CreateBox($"{name}_L", parent, bottomCenter + new Vector3(0f, totalHeight * 0.5f, -sideOffset), new Vector3(thickness, totalHeight, sideWidth), mat);
                    CreateBox($"{name}_R", parent, bottomCenter + new Vector3(0f, totalHeight * 0.5f, sideOffset), new Vector3(thickness, totalHeight, sideWidth), mat);
                }

                if (sillHeight > 0.05f)
                {
                    CreateBox($"{name}_Sill", parent, bottomCenter + new Vector3(0f, sillHeight * 0.5f, 0f), new Vector3(thickness, sillHeight, openingWidth), mat);
                }

                if (headerHeight > 0.05f)
                {
                    CreateBox($"{name}_Header", parent, bottomCenter + new Vector3(0f, sillHeight + openingHeight + headerHeight * 0.5f, 0f), new Vector3(thickness, headerHeight, openingWidth), mat);
                }
            }
        }

        private static void BuildKenneyDressing(Transform parent, Material matKenney)
        {
            Transform props = CreateGroup("TownProps_Kenney", parent);

            PlaceKenneyProp("PlazaFountain", KenneyDir + "/fountain-round.fbx", props, new Vector3(0f, 0f, 34f), Quaternion.identity, new Vector3(2.5f, 2.5f, 2.5f), matKenney, true);

            Vector3[] lanternPositions =
            {
                new Vector3(-7.5f, 0f, 18f), new Vector3(7.5f, 0f, 18f),
                new Vector3(-7.5f, 0f, 38f), new Vector3(7.5f, 0f, 38f),
                new Vector3(-7.5f, 0f, 56f), new Vector3(7.5f, 0f, 56f),
                new Vector3(-20f, 0f, 24f),  new Vector3(20f, 0f, 24f),
                new Vector3(-20f, 0f, 48f),  new Vector3(20f, 0f, 48f),
                new Vector3(-8f, 0f, -24f),  new Vector3(8f, 0f, -24f)
            };

            for (int i = 0; i < lanternPositions.Length; i++)
            {
                PlaceKenneyProp($"Lantern_{i}", KenneyDir + "/lantern.fbx", props, lanternPositions[i], Quaternion.identity, new Vector3(2.2f, 2.2f, 2.2f), matKenney, false);
            }

            PlaceKenneyProp("Cart_West1", KenneyDir + "/cart.fbx", props, new Vector3(-21f, 0f, 36f), Quaternion.Euler(0f, 25f, 0f), new Vector3(2.2f, 2.2f, 2.2f), matKenney, true);
            PlaceKenneyProp("Cart_East1", KenneyDir + "/cart.fbx", props, new Vector3(21f, 0f, 36f), Quaternion.Euler(0f, -35f, 0f), new Vector3(2.2f, 2.2f, 2.2f), matKenney, true);
            PlaceKenneyProp("Stall_CenterW", KenneyDir + "/stall.fbx", props, new Vector3(-6.8f, 0f, 27f), Quaternion.Euler(0f, 90f, 0f), new Vector3(2.2f, 2.2f, 2.2f), matKenney, true);
            PlaceKenneyProp("Stall_CenterE", KenneyDir + "/stall.fbx", props, new Vector3(6.8f, 0f, 27f), Quaternion.Euler(0f, -90f, 0f), new Vector3(2.2f, 2.2f, 2.2f), matKenney, true);

            Vector3[] treePositions =
            {
                new Vector3(-68f, 0f, 76f), new Vector3(68f, 0f, 76f),
                new Vector3(-68f, 0f, -42f), new Vector3(68f, 0f, -42f),
                new Vector3(-28f, 0f, -42f), new Vector3(28f, 0f, -42f),
                new Vector3(-68f, 0f, 52f), new Vector3(68f, 0f, 52f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                string model = i % 2 == 0 ? "/tree.fbx" : "/tree-high.fbx";
                PlaceKenneyProp($"Tree_{i}", KenneyDir + model, props, treePositions[i], Quaternion.Euler(0f, i * 47f, 0f), new Vector3(3.2f, 3.2f, 3.2f), matKenney, false);
            }
        }

        private static void PlaceKenneyProp(
            string name,
            string fbxPath,
            Transform parent,
            Vector3 localPosition,
            Quaternion localRotation,
            Vector3 localScale,
            Material overrideMat,
            bool addBoxCollider)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[BuildTownPrefab] Missing Kenney asset: {fbxPath}");
                return;
            }

            GameObject inst = Object.Instantiate(modelAsset, parent);
            inst.name = name;
            inst.transform.localPosition = localPosition;
            inst.transform.localRotation = localRotation;
            inst.transform.localScale = localScale;

            MeshRenderer[] renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = overrideMat;
                GameObjectUtility.SetStaticEditorFlags(renderers[i].gameObject, StaticFlags);
            }

            GameObjectUtility.SetStaticEditorFlags(inst, StaticFlags);

            if (addBoxCollider && renderers.Length > 0)
            {
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    combined.Encapsulate(renderers[i].bounds);
                }

                BoxCollider bc = inst.AddComponent<BoxCollider>();
                bc.center = inst.transform.InverseTransformPoint(combined.center);
                Vector3 lossy = inst.transform.lossyScale;
                bc.size = new Vector3(
                    combined.size.x / Mathf.Max(0.01f, Mathf.Abs(lossy.x)),
                    combined.size.y / Mathf.Max(0.01f, Mathf.Abs(lossy.y)),
                    combined.size.z / Mathf.Max(0.01f, Mathf.Abs(lossy.z)));
            }
        }

        private static void CreateBuildingBlock(
            string name,
            Transform parent,
            Vector3 bottomCenter,
            Vector3 size,
            Material matWall,
            Material matRoof)
        {
            CreateBox(name, parent, bottomCenter + new Vector3(0f, size.y * 0.5f, 0f), size, matWall);
            CreateBox($"{name}_Roof", parent, bottomCenter + new Vector3(0f, size.y + 0.25f, 0f), new Vector3(size.x + 0.6f, 0.5f, size.z + 0.6f), matRoof);
        }

        private static void CreateRamp(
            string name,
            Transform parent,
            float centerX,
            float startZ,
            float startY,
            float endZ,
            float endY,
            float width,
            Material mat)
        {
            float dz = endZ - startZ;
            float dy = endY - startY;
            float horiz = Mathf.Abs(dz);
            float length = Mathf.Sqrt(horiz * horiz + dy * dy) + 0.4f;
            float angleDeg = Mathf.Atan2(dy, horiz) * Mathf.Rad2Deg;
            float rotX = dz >= 0f ? -angleDeg : angleDeg;
            float thickness = 0.4f;

            Quaternion rot = Quaternion.Euler(rotX, 0f, 0f);
            Vector3 midpoint = new Vector3(centerX, (startY + endY) * 0.5f, (startZ + endZ) * 0.5f);
            Vector3 downOffset = rot * (Vector3.down * (thickness * 0.5f));

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = midpoint + downOffset;
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(width, thickness, length);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticFlags);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localCenter, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticFlags);
            return go;
        }

        private static Transform CreateGroup(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform CreateMarker(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            return go.transform;
        }

        private static void ConfigureNormalMap(string texturePath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdateMaterial(
            string path,
            Shader shader,
            Color baseColor,
            string albedoPath,
            string normalPath,
            Vector2 tiling,
            float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(albedoPath))
            {
                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (albedo != null)
                {
                    if (mat.HasProperty("_BaseMap"))
                    {
                        mat.SetTexture("_BaseMap", albedo);
                        mat.SetTextureScale("_BaseMap", tiling);
                    }

                    mat.mainTexture = albedo;
                    mat.mainTextureScale = tiling;
                }
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
