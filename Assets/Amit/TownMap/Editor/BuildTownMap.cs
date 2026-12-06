using System.Collections.Generic;
using System.IO;
using BlindSpot.Enemies;
using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BlindSpot.TownMap.Editor
{
    /// <summary>
    /// Generates Assets/Amit/TownMap/Textures/TownMapSketch.png directly from Town.prefab
    /// and EnemyDirector.prefab, builds TownMapTable.prefab, and creates TownMapSandbox.unity (POL-06).
    /// </summary>
    public static class BuildTownMap
    {
        private const string RootDir = "Assets/Amit/TownMap";
        private const string TexturesDir = RootDir + "/Textures";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string PrefabsDir = RootDir + "/Prefabs";
        private const string ScenesDir = RootDir + "/Scenes";

        private const string MapTexturePath = TexturesDir + "/TownMapSketch.png";
        private const string PaperMatPath = MaterialsDir + "/Mat_TownMapPaper.mat";
        private const string TableMatPath = MaterialsDir + "/Mat_MapTableWood.mat";
        private const string PrefabPath = PrefabsDir + "/TownMapTable.prefab";
        private const string SandboxScenePath = ScenesDir + "/TownMapSandbox.unity";

        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string EnemyDirectorPrefabPath = "Assets/Amit/Enemies/Prefabs/EnemyDirector.prefab";
        private const string ExistingWoodTexPath = "Assets/Amit/World/ThirdParty/AmbientCG_Textures/WoodFloor040_1K-JPG_Color.jpg";

        // Default Main.unity world pose: small wooden crate/table on NestFloor (Y=15.0) to the player's right
        // (~105 deg right of +Z), ~0.51 m clear of the right-hip holster, completely clear of the +-60 deg rifle arc,
        // left-hip pouch, and rear stairwell/flanker corridor.
        public static readonly Vector3 DefaultNestWorldPosition = new Vector3(1.12f, 15.0f, 3.50f);
        public static readonly Vector3 DefaultTableEuler = new Vector3(0f, -18f, 0f);

        private const int TexSize = 1024;
        // World XZ mapping bounds covering Town (-72..72, -48..84) with comfortable margin
        private const float WorldMinX = -78f;
        private const float WorldMaxX = 78f;
        private const float WorldMinZ = -52f;
        private const float WorldMaxZ = 92f;

        private const int MapPixelLeft = 64;
        private const int MapPixelRight = TexSize - 64;
        private const int MapPixelBottom = 112;
        private const int MapPixelTop = TexSize - 88;

        [MenuItem("Blind Spot/Build POL-06 Town Map Table")]
        public static void BuildAll()
        {
            EnsureFolder(TexturesDir);
            EnsureFolder(MaterialsDir);
            EnsureFolder(PrefabsDir);
            EnsureFolder(ScenesDir);

            Texture2D mapTex = GenerateHandSketchedTownMapTexture();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material paperMat = CreateOrUpdateMaterial(PaperMatPath, urpLit, Color.white, 0.06f, 0.0f, mapTex);
            Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ExistingWoodTexPath);
            Material tableMat = CreateOrUpdateMaterial(
                TableMatPath,
                urpLit,
                woodTex != null ? new Color(0.62f, 0.50f, 0.38f, 1f) : new Color(0.32f, 0.23f, 0.16f, 1f),
                0.14f,
                0.0f,
                woodTex);

            GameObject prefab = BuildPrefab(paperMat, tableMat);
            BuildSandboxScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildTownMap] Built TownMapSketch.png, TownMapTable.prefab, and TownMapSandbox.unity cleanly.");
        }

        private static Texture2D GenerateHandSketchedTownMapTexture()
        {
            Color32[] pixels = new Color32[TexSize * TexSize];

            // 1. Aged warm parchment background with subtle paper fibers, fold lines, and edge burn
            for (int y = 0; y < TexSize; y++)
            {
                float ny = y / (float)(TexSize - 1);
                for (int x = 0; x < TexSize; x++)
                {
                    float nx = x / (float)(TexSize - 1);
                    float grain = (Hash01(x * 7 + y * 131) - 0.5f) * 0.045f;
                    float mottling = Mathf.Sin(nx * 19f + ny * 7f) * Mathf.Cos(ny * 15f - nx * 5f) * 0.025f;
                    float edge = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    float vignette = Mathf.Lerp(0.78f, 1.0f, Mathf.SmoothStep(0f, 0.11f, edge));

                    // Faint horizontal & vertical map fold creases
                    float foldX = Mathf.Exp(-Mathf.Pow((nx - 0.5f) * 90f, 2f)) * 0.055f;
                    float foldY = Mathf.Exp(-Mathf.Pow((ny - 0.5f) * 90f, 2f)) * 0.055f;
                    float shade = vignette - foldX - foldY;

                    Color c = new Color(
                        Mathf.Clamp01((0.88f + grain + mottling) * shade),
                        Mathf.Clamp01((0.81f + grain + mottling) * shade),
                        Mathf.Clamp01((0.67f + grain + mottling) * shade),
                        1f);
                    pixels[y * TexSize + x] = c;
                }
            }

            Color inkDark = new Color(0.16f, 0.13f, 0.11f, 0.94f);
            Color inkMid = new Color(0.28f, 0.23f, 0.19f, 0.78f);
            Color stoneFill = new Color(0.71f, 0.65f, 0.54f, 0.85f);
            Color woodFill = new Color(0.76f, 0.63f, 0.45f, 0.88f);
            Color openRouteInk = new Color(0.17f, 0.38f, 0.22f, 0.92f);
            Color coveredRouteInk = new Color(0.14f, 0.34f, 0.52f, 0.92f);
            Color backRouteInk = new Color(0.64f, 0.18f, 0.15f, 0.94f);
            Color spawnInk = new Color(0.72f, 0.16f, 0.14f, 0.96f);
            Color roadWash = new Color(0.82f, 0.75f, 0.61f, 0.55f);

            // 2. Decorative double-line hand-drawn map border
            DrawSketchRectOutline(pixels, 28, 28, TexSize - 28, TexSize - 28, 2.4f, inkDark, 11);
            DrawSketchRectOutline(pixels, 40, 40, TexSize - 40, TexSize - 40, 1.5f, inkMid, 29);

            // Title at top
            DrawInkText(pixels, "TOWN WATCH MAP", 56, TexSize - 76, 4, inkDark);

            // Subtle sketched street washes (center ave, west & east boulevards, south rear alley)
            FillRectTint(pixels, WorldToPixel(new Vector3(-8f, 0f, -26f)), WorldToPixel(new Vector3(8f, 0f, 76f)), roadWash);
            FillRectTint(pixels, WorldToPixel(new Vector3(-30f, 0f, -26f)), WorldToPixel(new Vector3(-20f, 0f, 76f)), roadWash);
            FillRectTint(pixels, WorldToPixel(new Vector3(20f, 0f, -26f)), WorldToPixel(new Vector3(30f, 0f, 76f)), roadWash);
            FillRectTint(pixels, WorldToPixel(new Vector3(-66f, 0f, -38f)), WorldToPixel(new Vector3(66f, 0f, -26f)), roadWash);

            // 3. Load actual Town.prefab geometry & spawn points
            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            List<Vector3> spawnPositions = new List<Vector3>();
            Vector3 towerPos = Vector3.zero;
            Vector3 stairBottomPos = new Vector3(-2f, 0f, -17.5f);
            Vector3 backApproachPos = new Vector3(0f, 0f, -30f);

            if (townPrefab != null)
            {
                GameObject townInst = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab);
                try
                {
                    townInst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    Physics.SyncTransforms();

                    TowerAnchors anchors = townInst.GetComponentInChildren<TowerAnchors>(true);
                    if (anchors != null)
                    {
                        if (anchors.Nest != null) towerPos = new Vector3(anchors.Nest.position.x, 0f, 0f);
                        if (anchors.StairBottom != null) stairBottomPos = anchors.StairBottom.position;
                        if (anchors.BackApproach != null) backApproachPos = anchors.BackApproach.position;
                    }

                    // Draw StoneBuildings & GateWalls
                    Transform stoneGroup = FindChildRecursive(townInst.transform, "StoneBuildings");
                    if (stoneGroup != null)
                    {
                        MeshRenderer[] renderers = stoneGroup.GetComponentsInChildren<MeshRenderer>(true);
                        for (int i = 0; i < renderers.Length; i++)
                        {
                            if (renderers[i].name.Contains("Roof")) continue;
                            Bounds b = renderers[i].bounds;
                            DrawBuildingFootprint(pixels, b, stoneFill, inkDark, false, 100 + i * 17);
                        }
                    }

                    // Draw CoveredRoutes_Wood halls with warm wood fill & cross-hatching
                    Transform coveredGroup = FindChildRecursive(townInst.transform, "CoveredRoutes_Wood");
                    if (coveredGroup != null)
                    {
                        MeshRenderer[] renderers = coveredGroup.GetComponentsInChildren<MeshRenderer>(true);
                        for (int i = 0; i < renderers.Length; i++)
                        {
                            Bounds b = renderers[i].bounds;
                            if (b.size.x < 1.5f || b.size.z < 1.5f) continue;
                            DrawBuildingFootprint(pixels, b, woodFill, inkMid, true, 500 + i * 23);
                        }
                    }

                    // Collect real SpawnArea_* positions
                    Transform spawnsGroup = FindChildRecursive(townInst.transform, "SpawnAreas");
                    if (spawnsGroup != null)
                    {
                        for (int i = 0; i < spawnsGroup.childCount; i++)
                        {
                            spawnPositions.Add(spawnsGroup.GetChild(i).position);
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(townInst);
                }
            }

            // Perimeter town wall outline
            Vector2 pMin = WorldToPixel(new Vector3(-72f, 0f, -48f));
            Vector2 pMax = WorldToPixel(new Vector3(72f, 0f, 84f));
            DrawSketchRectOutline(pixels, pMin.x, pMin.y, pMax.x, pMax.y, 2.2f, inkMid, 88);

            // 4. Load real EnemyRoute paths from EnemyDirector.prefab
            GameObject directorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyDirectorPrefabPath);
            if (directorPrefab != null)
            {
                GameObject dirInst = (GameObject)PrefabUtility.InstantiatePrefab(directorPrefab);
                try
                {
                    EnemyRoute[] routes = dirInst.GetComponentsInChildren<EnemyRoute>(true);
                    for (int r = 0; r < routes.Length; r++)
                    {
                        List<Vector3> pts = routes[r].GetWaypointPositions();
                        if (pts.Count < 2) continue;

                        Color routeColor = routes[r].Kind switch
                        {
                            RouteKind.Open => openRouteInk,
                            RouteKind.Covered => coveredRouteInk,
                            RouteKind.Back => backRouteInk,
                            _ => inkDark
                        };

                        float dashLen = routes[r].Kind == RouteKind.Open ? 16f : (routes[r].Kind == RouteKind.Covered ? 10f : 13f);
                        float gapLen = routes[r].Kind == RouteKind.Open ? 10f : 8f;

                        for (int i = 0; i < pts.Count - 1; i++)
                        {
                            Vector2 a = WorldToPixel(pts[i]);
                            Vector2 b = WorldToPixel(pts[i + 1]);
                            DrawDashedSketchLine(pixels, a.x, a.y, b.x, b.y, 2.6f, dashLen, gapLen, routeColor, 900 + r * 71 + i * 13);

                            // Sketch a directional arrowhead on longer segments
                            if (Vector2.Distance(a, b) > 36f && (i == 1 || i == pts.Count - 2))
                            {
                                Vector2 mid = Vector2.Lerp(a, b, 0.55f);
                                DrawArrowHead(pixels, mid, (b - a).normalized, 9f, routeColor, 1200 + r * 31 + i);
                            }
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(dirInst);
                }
            }

            // 5. Clock Tower & Rear Stairwell Annex highlighted cleanly
            Bounds towerBounds = new Bounds(new Vector3(towerPos.x, 0f, 0f), new Vector3(11f, 1f, 11f));
            DrawBuildingFootprint(pixels, towerBounds, new Color(0.56f, 0.51f, 0.45f, 0.95f), inkDark, false, 1501);
            Vector2 tMin = WorldToPixel(new Vector3(-5.5f, 0f, -5.5f));
            Vector2 tMax = WorldToPixel(new Vector3(5.5f, 0f, 5.5f));
            DrawSketchRectOutline(pixels, tMin.x - 3f, tMin.y - 3f, tMax.x + 3f, tMax.y + 3f, 2.4f, inkDark, 1511);

            Bounds stairBounds = new Bounds(new Vector3(0f, 0f, -10.6f), new Vector3(9f, 1f, 11.2f));
            DrawBuildingFootprint(pixels, stairBounds, new Color(0.66f, 0.56f, 0.46f, 0.9f), backRouteInk, true, 1521);

            Vector2 towerCenter = WorldToPixel(new Vector3(0f, 0f, 0f));
            DrawInkText(pixels, "TOWER", Mathf.RoundToInt(towerCenter.x) - 32, Mathf.RoundToInt(towerCenter.y) + 28, 2, inkDark);

            // Back approach -> stairwell arrow
            Vector2 backPx = WorldToPixel(backApproachPos);
            Vector2 stairPx = WorldToPixel(stairBottomPos);
            DrawSketchLine(pixels, backPx.x, backPx.y, stairPx.x, stairPx.y, 2.8f, backRouteInk, 1601);
            DrawArrowHead(pixels, Vector2.Lerp(backPx, stairPx, 0.72f), (stairPx - backPx).normalized, 10f, backRouteInk, 1611);
            DrawInkText(pixels, "STAIRS", Mathf.RoundToInt(stairPx.x) + 14, Mathf.RoundToInt(stairPx.y) - 8, 2, backRouteInk);

            // Route zone labels
            Vector2 openLbl = WorldToPixel(new Vector3(0f, 0f, 34f));
            DrawInkText(pixels, "OPEN", Mathf.RoundToInt(openLbl.x) - 24, Mathf.RoundToInt(openLbl.y), 2, openRouteInk);
            Vector2 covWLbl = WorldToPixel(new Vector3(-39f, 0f, 34f));
            DrawInkText(pixels, "WOOD", Mathf.RoundToInt(covWLbl.x) - 24, Mathf.RoundToInt(covWLbl.y), 2, coveredRouteInk);
            Vector2 covELbl = WorldToPixel(new Vector3(39f, 0f, 34f));
            DrawInkText(pixels, "WOOD", Mathf.RoundToInt(covELbl.x) - 24, Mathf.RoundToInt(covELbl.y), 2, coveredRouteInk);

            // 6. Real SpawnArea_* red X-in-circle markers
            for (int i = 0; i < spawnPositions.Count; i++)
            {
                Vector2 sp = WorldToPixel(spawnPositions[i]);
                DrawSketchCircle(pixels, sp.x, sp.y, 13f, 2.2f, spawnInk, 2000 + i * 37);
                DrawSketchLine(pixels, sp.x - 8f, sp.y - 8f, sp.x + 8f, sp.y + 8f, 2.4f, spawnInk, 2100 + i * 19);
                DrawSketchLine(pixels, sp.x - 8f, sp.y + 8f, sp.x + 8f, sp.y - 8f, 2.4f, spawnInk, 2200 + i * 23);
            }

            // 7. Compass rose in top-right (North = +Z toward town)
            float cx = TexSize - 102f;
            float cy = TexSize - 102f;
            DrawSketchCircle(pixels, cx, cy, 26f, 1.8f, inkDark, 2501);
            DrawSketchLine(pixels, cx, cy - 22f, cx, cy + 24f, 2.2f, inkDark, 2511);
            DrawSketchLine(pixels, cx - 18f, cy, cx + 18f, cy, 1.6f, inkMid, 2521);
            DrawArrowHead(pixels, new Vector2(cx, cy + 24f), Vector2.up, 9f, inkDark, 2531);
            DrawInkText(pixels, "N", Mathf.RoundToInt(cx) - 6, Mathf.RoundToInt(cy) + 30, 2, inkDark);

            // 8. Bottom Legend Bar
            DrawSketchLine(pixels, 54f, 96f, TexSize - 54f, 96f, 1.6f, inkMid, 2601);

            DrawDashedSketchLine(pixels, 64f, 66f, 126f, 66f, 2.8f, 14f, 8f, openRouteInk, 2611);
            DrawInkText(pixels, "OPEN", 136, 56, 3, openRouteInk);

            DrawDashedSketchLine(pixels, 260f, 66f, 322f, 66f, 2.8f, 10f, 7f, coveredRouteInk, 2621);
            DrawInkText(pixels, "COVERED", 332, 56, 3, coveredRouteInk);

            DrawDashedSketchLine(pixels, 530f, 66f, 592f, 66f, 2.8f, 12f, 7f, backRouteInk, 2631);
            DrawInkText(pixels, "BACK", 602, 56, 3, backRouteInk);

            DrawSketchCircle(pixels, 738f, 66f, 10f, 2.0f, spawnInk, 2641);
            DrawSketchLine(pixels, 732f, 60f, 744f, 72f, 2.0f, spawnInk, 2642);
            DrawSketchLine(pixels, 732f, 72f, 744f, 60f, 2.0f, spawnInk, 2643);
            DrawInkText(pixels, "SPAWN", 758, 56, 3, spawnInk);

            Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, false);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), MapTexturePath);
            File.WriteAllBytes(fullPath, pngBytes);
            AssetDatabase.ImportAsset(MapTexturePath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(MapTexturePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 4;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(MapTexturePath);
        }

        private static GameObject BuildPrefab(Material paperMat, Material tableMat)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 6;

            GameObject root = new GameObject("TownMapTable");
            try
            {
                root.layer = 2; // Ignore Raycast
                root.transform.position = DefaultNestWorldPosition;
                root.transform.rotation = Quaternion.Euler(DefaultTableEuler);

                // Small wooden supply table/crate: 0.60 m W x 0.86 m H x 0.48 m D, resting on Y=0 (NestFloor Y=15.0)
                GameObject tableGroup = new GameObject("WoodenTable");
                tableGroup.layer = 2;
                tableGroup.transform.SetParent(root.transform, false);

                const float tableW = 0.60f;
                const float tableD = 0.48f;
                const float tableH = 0.86f;
                const float topThick = 0.045f;
                const float legW = 0.055f;

                CreateNoColliderBox("TableTop", tableGroup.transform, new Vector3(0f, tableH - topThick * 0.5f, 0f), new Vector3(tableW, topThick, tableD), tableMat, 2);
                CreateNoColliderBox("LowerShelf", tableGroup.transform, new Vector3(0f, 0.24f, 0f), new Vector3(tableW - 0.08f, 0.03f, tableD - 0.08f), tableMat, 2);

                float legX = tableW * 0.5f - legW * 0.65f;
                float legZ = tableD * 0.5f - legW * 0.65f;
                float legH = tableH - topThick;
                CreateNoColliderBox("Leg_FL", tableGroup.transform, new Vector3(-legX, legH * 0.5f, legZ), new Vector3(legW, legH, legW), tableMat, 2);
                CreateNoColliderBox("Leg_FR", tableGroup.transform, new Vector3(legX, legH * 0.5f, legZ), new Vector3(legW, legH, legW), tableMat, 2);
                CreateNoColliderBox("Leg_BL", tableGroup.transform, new Vector3(-legX, legH * 0.5f, -legZ), new Vector3(legW, legH, legW), tableMat, 2);
                CreateNoColliderBox("Leg_BR", tableGroup.transform, new Vector3(legX, legH * 0.5f, -legZ), new Vector3(legW, legH, legW), tableMat, 2);

                // Rest anchor lying flat on top of the table (Y = tableH + 0.004)
                GameObject restAnchor = new GameObject("MapRestAnchor");
                restAnchor.layer = 2;
                restAnchor.transform.SetParent(root.transform, false);
                restAnchor.transform.localPosition = new Vector3(0f, tableH + 0.005f, 0f);
                restAnchor.transform.localRotation = Quaternion.identity;

                // Grabbable paper map root (starts exactly at restAnchor)
                GameObject mapRoot = new GameObject("GrabbableTownMap");
                mapRoot.layer = playerLayer;
                mapRoot.transform.SetParent(root.transform, false);
                mapRoot.transform.localPosition = restAnchor.transform.localPosition;
                mapRoot.transform.localRotation = restAnchor.transform.localRotation;

                // Paper sheet visual: 0.44 m x 0.40 m lying flat in XZ with North (+V) pointing +Z
                GameObject mapSheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mapSheet.name = "MapSheetTop";
                mapSheet.layer = playerLayer;
                mapSheet.transform.SetParent(mapRoot.transform, false);
                mapSheet.transform.localPosition = new Vector3(0f, 0.002f, 0f);
                mapSheet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                mapSheet.transform.localScale = new Vector3(0.44f, 0.40f, 1f);
                DestroyColliderImmediate(mapSheet);

                MeshRenderer sheetRenderer = mapSheet.GetComponent<MeshRenderer>();
                sheetRenderer.sharedMaterial = paperMat;
                sheetRenderer.shadowCastingMode = ShadowCastingMode.Off;
                sheetRenderer.receiveShadows = false;

                // Thin parchment back face so holding the map from any angle never shows an invisible back
                GameObject mapBack = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mapBack.name = "MapSheetBack";
                mapBack.layer = playerLayer;
                mapBack.transform.SetParent(mapRoot.transform, false);
                mapBack.transform.localPosition = new Vector3(0f, 0f, 0f);
                mapBack.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                mapBack.transform.localScale = new Vector3(0.44f, 0.40f, 1f);
                DestroyColliderImmediate(mapBack);

                MeshRenderer backRenderer = mapBack.GetComponent<MeshRenderer>();
                backRenderer.sharedMaterial = paperMat;
                backRenderer.shadowCastingMode = ShadowCastingMode.Off;
                backRenderer.receiveShadows = false;

                // Interaction SDK one-hand grab setup matching SidearmController / RifleHandle
                Rigidbody rb = mapRoot.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                BoxCollider grabCol = mapRoot.AddComponent<BoxCollider>();
                grabCol.isTrigger = true;
                grabCol.center = new Vector3(0f, 0.02f, 0f);
                grabCol.size = new Vector3(0.44f, 0.08f, 0.40f);

                GameObject isdkGrab = new GameObject("ISDK_Grab");
                isdkGrab.layer = playerLayer;
                isdkGrab.transform.SetParent(mapRoot.transform, false);
                isdkGrab.transform.localPosition = Vector3.zero;
                isdkGrab.transform.localRotation = Quaternion.identity;

                GrabInteractable grabInteractable = isdkGrab.AddComponent<GrabInteractable>();
                SerializedObject grabSo = new SerializedObject(grabInteractable);
                grabSo.FindProperty("_rigidbody").objectReferenceValue = rb;
                grabSo.FindProperty("_maxSelectingInteractors").intValue = 1;
                grabSo.ApplyModifiedPropertiesWithoutUndo();

                HandGrabInteractable handGrabInteractable = isdkGrab.AddComponent<HandGrabInteractable>();
                SerializedObject handGrabSo = new SerializedObject(handGrabInteractable);
                handGrabSo.FindProperty("_rigidbody").objectReferenceValue = rb;
                handGrabSo.FindProperty("_maxSelectingInteractors").intValue = 1;
                handGrabSo.ApplyModifiedPropertiesWithoutUndo();

                TownMapProp prop = root.AddComponent<TownMapProp>();
                SerializedObject propSo = new SerializedObject(prop);
                propSo.FindProperty("mapRoot").objectReferenceValue = mapRoot.transform;
                propSo.FindProperty("restAnchor").objectReferenceValue = restAnchor.transform;
                propSo.FindProperty("grabCollider").objectReferenceValue = grabCol;
                SerializedProperty interProp = propSo.FindProperty("interactables");
                interProp.arraySize = 2;
                interProp.GetArrayElementAtIndex(0).objectReferenceValue = grabInteractable;
                interProp.GetArrayElementAtIndex(1).objectReferenceValue = handGrabInteractable;
                propSo.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildSandboxScene(GameObject tablePrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.95f, 0.84f, 0.72f, 1f);
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "NestFloorReference";
            floor.transform.position = new Vector3(0f, 14.75f, 0f);
            floor.transform.localScale = new Vector3(10.6f, 0.5f, 10.6f);

            GameObject tableInstance = (GameObject)PrefabUtility.InstantiatePrefab(tablePrefab, scene);
            tableInstance.transform.position = DefaultNestWorldPosition;

            GameObject camGo = new GameObject("MapPreviewCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.24f, 1f);
            camGo.transform.position = DefaultNestWorldPosition + new Vector3(-0.35f, 1.55f, -0.35f);
            camGo.transform.LookAt(DefaultNestWorldPosition + new Vector3(0f, 0.86f, 0f));

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static Vector2 WorldToPixel(Vector3 worldPos)
        {
            float tx = Mathf.InverseLerp(WorldMinX, WorldMaxX, worldPos.x);
            float tz = Mathf.InverseLerp(WorldMinZ, WorldMaxZ, worldPos.z);
            return new Vector2(
                Mathf.Lerp(MapPixelLeft, MapPixelRight, tx),
                Mathf.Lerp(MapPixelBottom, MapPixelTop, tz));
        }

        private static void DrawBuildingFootprint(Color32[] pixels, Bounds b, Color fill, Color outline, bool crossHatch, int seed)
        {
            Vector2 pMin = WorldToPixel(new Vector3(b.min.x, 0f, b.min.z));
            Vector2 pMax = WorldToPixel(new Vector3(b.max.x, 0f, b.max.z));

            FillRectTint(pixels, pMin, pMax, fill);

            // Hand-sketched diagonal hatching inside buildings
            float step = crossHatch ? 9f : 11f;
            float w = pMax.x - pMin.x;
            float h = pMax.y - pMin.y;
            for (float d = -h; d < w + h; d += step)
            {
                Vector2 a = new Vector2(pMin.x + d, pMin.y);
                Vector2 c = new Vector2(pMin.x + d - h, pMax.y);
                ClipAndDrawLine(pixels, a, c, pMin, pMax, 1.0f, new Color(outline.r, outline.g, outline.b, 0.35f), seed + Mathf.RoundToInt(d));
            }

            if (crossHatch)
            {
                for (float d = -h; d < w + h; d += step * 1.4f)
                {
                    Vector2 a = new Vector2(pMin.x + d, pMax.y);
                    Vector2 c = new Vector2(pMin.x + d - h, pMin.y);
                    ClipAndDrawLine(pixels, a, c, pMin, pMax, 0.9f, new Color(outline.r, outline.g, outline.b, 0.28f), seed + 77 + Mathf.RoundToInt(d));
                }
            }

            DrawSketchRectOutline(pixels, pMin.x, pMin.y, pMax.x, pMax.y, 1.8f, outline, seed + 503);
        }

        private static void ClipAndDrawLine(Color32[] pixels, Vector2 a, Vector2 b, Vector2 min, Vector2 max, float radius, Color color, int seed)
        {
            int steps = Mathf.Max(4, Mathf.CeilToInt(Vector2.Distance(a, b) * 1.2f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = Mathf.Lerp(a.x, b.x, t);
                float y = Mathf.Lerp(a.y, b.y, t);
                if (x >= min.x && x <= max.x && y >= min.y && y <= max.y)
                {
                    StampInk(pixels, x, y, radius, color, seed + i * 7);
                }
            }
        }

        private static void FillRectTint(Color32[] pixels, Vector2 min, Vector2 max, Color tint)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(min.x), 0, TexSize - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(max.x), 0, TexSize - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(min.y), 0, TexSize - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(max.y), 0, TexSize - 1);

            for (int y = y0; y <= y1; y++)
            {
                int row = y * TexSize;
                for (int x = x0; x <= x1; x++)
                {
                    Color32 dst = pixels[row + x];
                    pixels[row + x] = new Color(
                        Mathf.Lerp(dst.r / 255f, tint.r, tint.a),
                        Mathf.Lerp(dst.g / 255f, tint.g, tint.a),
                        Mathf.Lerp(dst.b / 255f, tint.b, tint.a),
                        1f);
                }
            }
        }

        private static void DrawSketchRectOutline(Color32[] pixels, float x0, float y0, float x1, float y1, float radius, Color color, int seed)
        {
            DrawSketchLine(pixels, x0, y0, x1, y0, radius, color, seed + 1);
            DrawSketchLine(pixels, x1, y0, x1, y1, radius, color, seed + 17);
            DrawSketchLine(pixels, x1, y1, x0, y1, radius, color, seed + 37);
            DrawSketchLine(pixels, x0, y1, x0, y0, radius, color, seed + 59);
        }

        private static void DrawDashedSketchLine(Color32[] pixels, float x0, float y0, float x1, float y1, float radius, float dashLen, float gapLen, Color color, int seed)
        {
            float dist = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            if (dist < 1f) return;

            float stride = Mathf.Max(2f, dashLen + gapLen);
            float cursor = 0f;
            int idx = 0;
            while (cursor < dist)
            {
                float end = Mathf.Min(dist, cursor + dashLen);
                float t0 = cursor / dist;
                float t1 = end / dist;
                DrawSketchLine(
                    pixels,
                    Mathf.Lerp(x0, x1, t0),
                    Mathf.Lerp(y0, y1, t0),
                    Mathf.Lerp(x0, x1, t1),
                    Mathf.Lerp(y0, y1, t1),
                    radius,
                    color,
                    seed + idx * 19);
                cursor += stride;
                idx++;
            }
        }

        private static void DrawSketchLine(Color32[] pixels, float x0, float y0, float x1, float y1, float radius, Color color, int seed)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            int steps = Mathf.Max(3, Mathf.CeilToInt(dist * 1.35f));

            float perpX = dist > 0.001f ? -dy / dist : 0f;
            float perpY = dist > 0.001f ? dx / dist : 0f;
            float bow = (Hash01(seed + 3) - 0.5f) * Mathf.Min(2.2f, dist * 0.04f);

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float curve = Mathf.Sin(t * Mathf.PI) * bow;
                float wobble = (Hash01(seed + i * 11) - 0.5f) * 0.75f;
                float px = Mathf.Lerp(x0, x1, t) + perpX * (curve + wobble);
                float py = Mathf.Lerp(y0, y1, t) + perpY * (curve + wobble);
                StampInk(pixels, px, py, radius, color, seed + i * 29);
            }
        }

        private static void DrawSketchCircle(Color32[] pixels, float cx, float cy, float r, float thickness, Color color, int seed)
        {
            const int segs = 28;
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float r0 = r + (Hash01(seed + i * 5) - 0.5f) * 1.2f;
                float r1 = r + (Hash01(seed + (i + 1) * 5) - 0.5f) * 1.2f;
                DrawSketchLine(
                    pixels,
                    cx + Mathf.Cos(a0) * r0,
                    cy + Mathf.Sin(a0) * r0,
                    cx + Mathf.Cos(a1) * r1,
                    cy + Mathf.Sin(a1) * r1,
                    thickness,
                    color,
                    seed + i * 13);
            }
        }

        private static void DrawArrowHead(Color32[] pixels, Vector2 tip, Vector2 dir, float size, Color color, int seed)
        {
            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector2 left = tip - dir * size + perp * (size * 0.55f);
            Vector2 right = tip - dir * size - perp * (size * 0.55f);
            DrawSketchLine(pixels, tip.x, tip.y, left.x, left.y, 2.2f, color, seed + 1);
            DrawSketchLine(pixels, tip.x, tip.y, right.x, right.y, 2.2f, color, seed + 7);
        }

        private static void StampInk(Color32[] pixels, float cx, float cy, float radius, Color color, int seed)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1f));
            int maxX = Mathf.Min(TexSize - 1, Mathf.CeilToInt(cx + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1f));
            int maxY = Mathf.Min(TexSize - 1, Mathf.CeilToInt(cy + radius + 1f));
            float invR = 1f / Mathf.Max(0.35f, radius);

            for (int y = minY; y <= maxY; y++)
            {
                float dy = y - cy;
                int row = y * TexSize;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * invR;
                    if (d >= 1.15f) continue;

                    float grain = Mathf.Lerp(0.75f, 1.0f, Hash01(x * 19 + y * 61 + seed));
                    float alpha = Mathf.Clamp01((1.12f - d) * 1.25f) * grain * color.a;
                    if (alpha <= 0.01f) continue;

                    Color32 dst = pixels[row + x];
                    pixels[row + x] = new Color(
                        Mathf.Lerp(dst.r / 255f, color.r, alpha),
                        Mathf.Lerp(dst.g / 255f, color.g, alpha),
                        Mathf.Lerp(dst.b / 255f, color.b, alpha),
                        1f);
                }
            }
        }

        private static void DrawInkText(Color32[] pixels, string text, int startX, int startY, int scale, Color color)
        {
            int cursorX = startX;
            int stepX = 6 * scale;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] glyph = GetGlyph5x7(char.ToUpperInvariant(text[i]));
                if (glyph != null)
                {
                    for (int row = 0; row < 7; row++)
                    {
                        byte bits = glyph[row];
                        int py = startY + (6 - row) * scale;
                        for (int col = 0; col < 5; col++)
                        {
                            if ((bits & (1 << (4 - col))) == 0) continue;
                            StampInk(pixels, cursorX + col * scale + scale * 0.5f, py + scale * 0.5f, scale * 0.65f, color, i * 43 + row * 17 + col);
                        }
                    }
                }
                cursorX += stepX;
            }
        }

        private static byte[] GetGlyph5x7(char c)
        {
            switch (c)
            {
                case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'B': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
                case 'C': return new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
                case 'D': return new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C };
                case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
                case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
                case 'M': return new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 };
                case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
                case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'P': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
                case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
                case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
                case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
                case 'V': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 };
                case 'W': return new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
                default: return null;
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static GameObject CreateNoColliderBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material, int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = Quaternion.identity;
            box.transform.localScale = localScale;
            DestroyColliderImmediate(box);

            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return box;
        }

        private static void DestroyColliderImmediate(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Shader shader, Color color, float smoothness, float metallic, Texture2D mainTex)
        {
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

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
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
