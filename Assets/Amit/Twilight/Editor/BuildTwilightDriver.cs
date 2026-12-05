using System;
using System.Collections.Generic;
using System.IO;
using BlindSpot.Drone;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BlindSpot.Twilight.Editor
{
    public static class BuildTwilightDriver
    {
        public const string RootFolder = "Assets/Amit/Twilight";
        public const string PrefabsFolder = RootFolder + "/Prefabs";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string PrefabPath = PrefabsFolder + "/TwilightDriver.prefab";
        public const string SandboxScenePath = ScenesFolder + "/TwilightSandbox.unity";
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string DuskSkyboxPath = "Assets/Jay/World/Materials/DuskSkybox.mat";
        private const string EnemyPrefabPath = "Assets/Amit/Enemies/Prefabs/Enemy.prefab";
        private const string OutlineMatPath = "Assets/Amit/Drone/Materials/TaggedEnemyOutlineMat.mat";
        private const string DroneFeedMatPath = "Assets/Amit/Drone/Materials/Mat_DroneFeedOverlay.mat";

        [MenuItem("BlindSpot/Twilight/Build Twilight Driver + Sandbox")]
        public static void BuildAll()
        {
            EnsureFolders();
            GameObject prefab = BuildTwilightPrefab();
            BuildSandboxScene(prefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildTwilightDriver] Built TwilightDriver.prefab and TwilightSandbox.unity.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            {
                AssetDatabase.CreateFolder(RootFolder, "Prefabs");
            }
            if (!AssetDatabase.IsValidFolder(ScenesFolder))
            {
                AssetDatabase.CreateFolder(RootFolder, "Scenes");
            }
        }

        private static GameObject BuildTwilightPrefab()
        {
            GameObject root = new GameObject("TwilightDriver");
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            TwilightLightingDriver driver = root.AddComponent<TwilightLightingDriver>();

            GameObject keyLightGo = new GameObject("TwilightEnemyKeyLight");
            keyLightGo.transform.SetParent(root.transform, false);
            keyLightGo.transform.localPosition = Vector3.zero;
            // Angled gently across the main street from above so dynamic enemies catch cool twilight rim/key light.
            keyLightGo.transform.localRotation = Quaternion.Euler(36f, -148f, 0f);

            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.shadows = LightShadows.None;
            keyLight.renderMode = LightRenderMode.ForcePixel;
            keyLight.color = new Color(0.62f, 0.76f, 1.0f, 1f);
            keyLight.intensity = 0f;
            keyLight.enabled = false;

            int enemyPlayerMask = LayerMask.GetMask("Enemy", "Player");
            if (enemyPlayerMask == 0)
            {
                enemyPlayerMask = ~0;
            }
            keyLight.cullingMask = enemyPlayerMask;

            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("enemyKeyLight").objectReferenceValue = keyLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSandboxScene(GameObject twilightPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material duskSkybox = AssetDatabase.LoadAssetAtPath<Material>(DuskSkyboxPath);
            if (duskSkybox != null)
            {
                RenderSettings.skybox = duskSkybox;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.53f, 0.44f, 0.47f, 1f);
            RenderSettings.fogStartDistance = 100f;
            RenderSettings.fogEndDistance = 420f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.76f, 0.92f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.64f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.31f, 0.29f, 0.36f, 1f);
            RenderSettings.reflectionIntensity = 0.45f;

            if (twilightPrefab != null)
            {
                PrefabUtility.InstantiatePrefab(twilightPrefab);
            }

            // Camera overlooking sample street and enemy
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 16.5f, 4.5f);
            camGo.transform.LookAt(new Vector3(0f, 4.0f, 52.0f));
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60f;
            cam.farClipPlane = 600f;

            // Sample dusk directional light for sandbox preview
            GameObject sunGo = new GameObject("SandboxDuskSun");
            sunGo.transform.rotation = Quaternion.Euler(14f, 55f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.74f, 0.54f, 1f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.None;

            // Ground plane + sample enemy
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "SandboxStreet";
            ground.transform.position = new Vector3(0f, 0f, 45f);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);

            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            if (enemyPrefab != null)
            {
                GameObject sampleEnemy = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                sampleEnemy.name = "SampleEnemy";
                sampleEnemy.transform.position = new Vector3(0f, 0f, 48f);
                sampleEnemy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        /// <summary>
        /// Opens Main.unity read-only (never saves Main.unity), renders real GPU frames at Wave 1 (t=0)
        /// and Wave 5 (t=1) for Tower, Scope+Outline, and DroneFeed views, saves PNGs to /tmp/pol08_renders,
        /// and logs exact RGB/luminance/contrast metrics. Run Unity WITHOUT -nographics.
        /// </summary>
        [MenuItem("BlindSpot/Twilight/Render Wave 1 vs Wave 5 Comparison (Read-Only Main)")]
        public static void RenderWave1VsWave5Comparison()
        {
            string outDir = "/tmp/pol08_renders";
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            GameObject twilightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            Material outlineMat = AssetDatabase.LoadAssetAtPath<Material>(OutlineMatPath);
            Material droneFeedMat = AssetDatabase.LoadAssetAtPath<Material>(DroneFeedMatPath);
            Material originalSkybox = RenderSettings.skybox;

            List<UnityEngine.Object> tempObjects = new List<UnityEngine.Object>();
            TwilightLightingDriver driver = null;

            try
            {
                if (twilightPrefab == null)
                {
                    throw new InvalidOperationException("TwilightDriver.prefab missing. Run BuildAll first.");
                }

                GameObject driverGo = (GameObject)PrefabUtility.InstantiatePrefab(twilightPrefab);
                tempObjects.Add(driverGo);
                driver = driverGo.GetComponent<TwilightLightingDriver>();
                driver.CaptureBaseline();

                // Spawn two far-street enemies (~46-50 m down main street) facing the tower
                Vector3 untaggedEnemyPos = new Vector3(2.2f, 0f, 50f);
                Vector3 taggedEnemyPos = new Vector3(-2.6f, 0f, 47f);

                if (enemyPrefab != null)
                {
                    GameObject e1 = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                    e1.name = "Compare_Enemy_Untagged";
                    e1.transform.position = untaggedEnemyPos;
                    e1.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    tempObjects.Add(e1);

                    GameObject e2 = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                    e2.name = "Compare_Enemy_Tagged";
                    e2.transform.position = taggedEnemyPos;
                    e2.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    tempObjects.Add(e2);

                    // Apply DRN-05 TaggedEnemyOutlineMat overlay onto the tagged enemy's renderers
                    if (outlineMat != null)
                    {
                        Renderer[] rends = e2.GetComponentsInChildren<Renderer>(true);
                        for (int i = 0; i < rends.Length; i++)
                        {
                            Renderer r = rends[i];
                            if (r == null) continue;
                            Material[] mats = r.sharedMaterials;
                            Material[] expanded = new Material[mats.Length + 1];
                            Array.Copy(mats, expanded, mats.Length);
                            expanded[mats.Length] = outlineMat;
                            r.sharedMaterials = expanded;
                        }
                    }
                }

                // Render helper camera
                GameObject camGo = new GameObject("Compare_Camera");
                tempObjects.Add(camGo);
                Camera cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 600f;
                cam.allowHDR = false;
                cam.allowMSAA = false;

                // Drone feed overlay quad (matches DRN-06 scale 0.78 at 0.25 m)
                GameObject feedQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                feedQuad.name = "Compare_DroneFeedQuad";
                UnityEngine.Object.DestroyImmediate(feedQuad.GetComponent<Collider>());
                feedQuad.transform.SetParent(camGo.transform, false);
                feedQuad.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                feedQuad.transform.localRotation = Quaternion.identity;
                feedQuad.transform.localScale = new Vector3(0.78f, 0.78f, 1f);
                Renderer feedQuadRenderer = feedQuad.GetComponent<Renderer>();
                Material feedClone = null;
                if (droneFeedMat != null)
                {
                    feedClone = new Material(droneFeedMat);
                    feedClone.SetFloat("_StaticIntensity", 0.08f);
                    feedClone.SetFloat("_EdgeProximity", 0f);
                    feedClone.SetFloat("_SwitchBurst", 0f);
                    feedClone.SetFloat("_Opacity", 1f);
                    feedQuadRenderer.sharedMaterial = feedClone;
                    tempObjects.Add(feedClone);
                }
                feedQuadRenderer.enabled = false;
                tempObjects.Add(feedQuad);

                Debug.Log($"[POL08-COMPARE] TrackedTownMaterials={driver.TrackedTownMaterialCount} OriginalSkybox={(originalSkybox != null ? originalSkybox.name : "null")}");

                float[] levels = { 0f, 1f };
                string[] labels = { "wave1", "wave5" };

                for (int idx = 0; idx < levels.Length; idx++)
                {
                    driver.SetTwilightImmediate(levels[idx]);
                    string tag = labels[idx];

                    // 1. Tower view (sky + buildings + street)
                    feedQuadRenderer.enabled = false;
                    cam.fieldOfView = 60f;
                    camGo.transform.position = new Vector3(0f, 16.5f, 4.5f);
                    camGo.transform.LookAt(new Vector3(0f, 11.5f, 58f));
                    Texture2D towerTex = RenderCameraToTex(cam, 640, 360);
                    SavePng(towerTex, Path.Combine(outDir, $"tower_{tag}.png"));
                    RegionStats skyStats = MeasureRegion(towerTex, 0.0f, 0.72f, 1.0f, 1.0f);
                    RegionStats streetStats = MeasureRegion(towerTex, 0.0f, 0.0f, 1.0f, 0.55f);
                    Debug.Log($"[POL08-METRIC] tower_{tag} SKY={skyStats} | STREET={streetStats}");
                    UnityEngine.Object.DestroyImmediate(towerTex);

                    // 2. Scope 6x view centered on untagged + tagged enemies (~48 m away)
                    feedQuadRenderer.enabled = false;
                    cam.fieldOfView = 10f;
                    camGo.transform.position = new Vector3(0f, 16.2f, 4.7f);
                    camGo.transform.LookAt(new Vector3(-0.2f, 1.0f, 48.5f));
                    Texture2D scopeTex = RenderCameraToTex(cam, 640, 360);
                    SavePng(scopeTex, Path.Combine(outDir, $"scope_{tag}.png"));
                    RegionStats scopeBg = MeasureRegion(scopeTex, 0.0f, 0.0f, 0.25f, 0.45f);
                    RegionStats scopeCenter = MeasureRegion(scopeTex, 0.25f, 0.25f, 0.75f, 0.75f);
                    float maxRed = MeasureMaxChannel(scopeTex, 0.15f, 0.15f, 0.55f, 0.85f, 0);
                    float maxLuma = MeasureMaxLuma(scopeTex, 0.15f, 0.15f, 0.85f, 0.85f);
                    Debug.Log($"[POL08-METRIC] scope_{tag} BG={scopeBg} | CENTER={scopeCenter} | TAGGED_MAX_R={maxRed:F3} MAX_LUMA={maxLuma:F3}");
                    UnityEngine.Object.DestroyImmediate(scopeTex);

                    // 3. Drone feed view (DRN-06 overlay active)
                    feedQuadRenderer.enabled = feedClone != null;
                    cam.fieldOfView = 70f;
                    camGo.transform.position = new Vector3(4f, 18f, 30f);
                    camGo.transform.LookAt(new Vector3(0f, 1.0f, 49f));
                    Texture2D droneTex = RenderCameraToTex(cam, 640, 360);
                    SavePng(droneTex, Path.Combine(outDir, $"drone_{tag}.png"));
                    RegionStats droneFull = MeasureRegion(droneTex, 0.1f, 0.1f, 0.9f, 0.9f);
                    RegionStats droneCenter = MeasureRegion(droneTex, 0.35f, 0.35f, 0.65f, 0.65f);
                    Debug.Log($"[POL08-METRIC] drone_{tag} FULL={droneFull} | CENTER={droneCenter}");
                    UnityEngine.Object.DestroyImmediate(droneTex);
                }

                Debug.Log($"[POL08-COMPARE] Completed renders in {outDir}");
            }
            finally
            {
                if (driver != null)
                {
                    driver.RestoreBaseline();
                }

                for (int i = tempObjects.Count - 1; i >= 0; i--)
                {
                    if (tempObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(tempObjects[i]);
                    }
                }

                if (RenderSettings.skybox != originalSkybox)
                {
                    RenderSettings.skybox = originalSkybox;
                }
            }
        }

        private struct RegionStats
        {
            public float R, G, B, Luma, BlueOverRed;
            public override string ToString()
            {
                return $"RGB({R:F3},{G:F3},{B:F3}) Luma={Luma:F3} B/R={BlueOverRed:F2}";
            }
        }

        private static Texture2D RenderCameraToTex(Camera cam, int width, int height)
        {
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            RenderTexture prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = prev;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        private static void SavePng(Texture2D tex, string path)
        {
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(path, png);
        }

        private static RegionStats MeasureRegion(Texture2D tex, float xMin, float yMin, float xMax, float yMax)
        {
            int x0 = Mathf.Clamp(Mathf.RoundToInt(xMin * tex.width), 0, tex.width - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(xMax * tex.width), x0 + 1, tex.width);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(yMin * tex.height), 0, tex.height - 1);
            int y1 = Mathf.Clamp(Mathf.RoundToInt(yMax * tex.height), y0 + 1, tex.height);

            double sumR = 0, sumG = 0, sumB = 0;
            int count = 0;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    Color c = tex.GetPixel(x, y);
                    sumR += c.r;
                    sumG += c.g;
                    sumB += c.b;
                    count++;
                }
            }

            float r = count > 0 ? (float)(sumR / count) : 0f;
            float g = count > 0 ? (float)(sumG / count) : 0f;
            float b = count > 0 ? (float)(sumB / count) : 0f;
            float luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            float br = r > 0.001f ? b / r : 0f;
            return new RegionStats { R = r, G = g, B = b, Luma = luma, BlueOverRed = br };
        }

        private static float MeasureMaxChannel(Texture2D tex, float xMin, float yMin, float xMax, float yMax, int channel)
        {
            int x0 = Mathf.Clamp(Mathf.RoundToInt(xMin * tex.width), 0, tex.width - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(xMax * tex.width), x0 + 1, tex.width);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(yMin * tex.height), 0, tex.height - 1);
            int y1 = Mathf.Clamp(Mathf.RoundToInt(yMax * tex.height), y0 + 1, tex.height);

            float maxVal = 0f;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    Color c = tex.GetPixel(x, y);
                    float v = channel == 0 ? c.r : (channel == 1 ? c.g : c.b);
                    if (v > maxVal) maxVal = v;
                }
            }
            return maxVal;
        }

        private static float MeasureMaxLuma(Texture2D tex, float xMin, float yMin, float xMax, float yMax)
        {
            int x0 = Mathf.Clamp(Mathf.RoundToInt(xMin * tex.width), 0, tex.width - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(xMax * tex.width), x0 + 1, tex.width);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(yMin * tex.height), 0, tex.height - 1);
            int y1 = Mathf.Clamp(Mathf.RoundToInt(yMax * tex.height), y0 + 1, tex.height);

            float maxVal = 0f;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    Color c = tex.GetPixel(x, y);
                    float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                    if (l > maxVal) maxVal = l;
                }
            }
            return maxVal;
        }
    }
}
