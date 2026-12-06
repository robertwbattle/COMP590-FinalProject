using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BlindSpot.TallyBoard.Editor
{
    /// <summary>
    /// Generates Assets/Amit/TallyBoard/Prefabs/KillTallyBoard.prefab, materials, and
    /// TallyBoardSandbox.unity for POL-05.
    /// </summary>
    public static class BuildKillTallyBoard
    {
        private const string RootDir = "Assets/Amit/TallyBoard";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string PrefabsDir = RootDir + "/Prefabs";
        private const string ScenesDir = RootDir + "/Scenes";

        private const string FaceMatPath = MaterialsDir + "/Mat_TallyBoardFace.mat";
        private const string FrameMatPath = MaterialsDir + "/Mat_TallyBoardFrame.mat";
        private const string PrefabPath = PrefabsDir + "/KillTallyBoard.prefab";
        private const string SandboxScenePath = ScenesDir + "/TallyBoardSandbox.unity";
        private const string ExistingWoodTexPath = "Assets/Amit/World/ThirdParty/AmbientCG_Textures/WoodFloor040_1K-JPG_Color.jpg";

        // Default Main.unity world pose: standing on NestFloor (Y=15.0) to the player's left
        // (~95 deg left of forward +Z), completely outside the +-60 deg rifle arc, holster, pouch, and stairwell.
        public static readonly Vector3 DefaultNestWorldPosition = new Vector3(-1.82f, 15.0f, 3.65f);
        public static readonly Vector3 DefaultLookTarget = new Vector3(0.0f, 15.0f, 3.80f);

        [MenuItem("Blind Spot/Build POL-05 Kill Tally Board")]
        public static void BuildAll()
        {
            EnsureFolder(MaterialsDir);
            EnsureFolder(PrefabsDir);
            EnsureFolder(ScenesDir);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material faceMat = CreateOrUpdateMaterial(FaceMatPath, urpLit, Color.white, 0.08f, 0.0f, null);
            Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ExistingWoodTexPath);
            Material frameMat = CreateOrUpdateMaterial(
                FrameMatPath,
                urpLit,
                woodTex != null ? new Color(0.55f, 0.44f, 0.34f, 1f) : new Color(0.28f, 0.20f, 0.14f, 1f),
                0.15f,
                0.0f,
                woodTex);

            GameObject prefab = BuildPrefab(faceMat, frameMat);
            BuildSandboxScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildKillTallyBoard] Built KillTallyBoard.prefab and TallyBoardSandbox.unity cleanly.");
        }

        private static GameObject BuildPrefab(Material faceMat, Material frameMat)
        {
            GameObject root = new GameObject("KillTallyBoard");
            try
            {
                root.layer = 2; // Ignore Raycast so it never blocks shots or grab raycasts
                root.transform.position = DefaultNestWorldPosition;
                Vector3 toPlayer = DefaultLookTarget - DefaultNestWorldPosition;
                toPlayer.y = 0f;
                root.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);

                KillTallyBoard board = root.AddComponent<KillTallyBoard>();

                // Board assembly sits at eye level (local Y = 1.46 -> world Y = 16.46) with a gentle 6 deg upward tilt
                GameObject panelGroup = new GameObject("BoardAssembly");
                panelGroup.layer = 2;
                panelGroup.transform.SetParent(root.transform, false);
                panelGroup.transform.localPosition = new Vector3(0f, 1.46f, 0f);
                panelGroup.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);

                const float boardW = 0.94f;
                const float boardH = 0.70f;
                const float frameThickness = 0.045f;
                const float frameDepth = 0.042f;

                // Backing plank behind the chalk face
                CreateNoColliderBox("Backing", panelGroup.transform, new Vector3(0f, 0f, -0.018f), new Vector3(boardW + 0.04f, boardH + 0.04f, 0.024f), frameMat);

                // Wooden perimeter frame (4 bars sharing one instanced material)
                CreateNoColliderBox("FrameTop", panelGroup.transform, new Vector3(0f, boardH * 0.5f + frameThickness * 0.5f, 0f), new Vector3(boardW + frameThickness * 2f, frameThickness, frameDepth), frameMat);
                CreateNoColliderBox("FrameBottom", panelGroup.transform, new Vector3(0f, -(boardH * 0.5f + frameThickness * 0.5f), 0f), new Vector3(boardW + frameThickness * 2f, frameThickness, frameDepth + 0.025f), frameMat);
                CreateNoColliderBox("FrameLeft", panelGroup.transform, new Vector3(-(boardW * 0.5f + frameThickness * 0.5f), 0f, 0f), new Vector3(frameThickness, boardH, frameDepth), frameMat);
                CreateNoColliderBox("FrameRight", panelGroup.transform, new Vector3(boardW * 0.5f + frameThickness * 0.5f, 0f, 0f), new Vector3(frameThickness, boardH, frameDepth), frameMat);

                // Chalkboard face quad: rotated 180 deg Y so front normal faces +Z (toward the player)
                GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                face.name = "ChalkBoardFace";
                face.layer = 2;
                face.transform.SetParent(panelGroup.transform, false);
                face.transform.localPosition = new Vector3(0f, 0f, 0.004f);
                face.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                face.transform.localScale = new Vector3(boardW, boardH, 1f);
                DestroyColliderImmediate(face);

                MeshRenderer faceRenderer = face.GetComponent<MeshRenderer>();
                faceRenderer.sharedMaterial = faceMat;
                faceRenderer.shadowCastingMode = ShadowCastingMode.Off;
                faceRenderer.receiveShadows = false;

                // Sturdy floor-anchored wooden easel posts resting cleanly at local Y = 0 (NestFloor)
                GameObject standGroup = new GameObject("TimberStand");
                standGroup.layer = 2;
                standGroup.transform.SetParent(root.transform, false);

                CreateNoColliderBox("PostLeft", standGroup.transform, new Vector3(-0.36f, 0.78f, -0.05f), new Vector3(0.055f, 1.56f, 0.055f), frameMat);
                CreateNoColliderBox("PostRight", standGroup.transform, new Vector3(0.36f, 0.78f, -0.05f), new Vector3(0.055f, 1.56f, 0.055f), frameMat);
                CreateNoColliderBox("CrossBrace", standGroup.transform, new Vector3(0f, 0.42f, -0.05f), new Vector3(0.76f, 0.055f, 0.045f), frameMat);
                CreateNoColliderBox("FootLeft", standGroup.transform, new Vector3(-0.36f, 0.025f, -0.02f), new Vector3(0.07f, 0.05f, 0.42f), frameMat);
                CreateNoColliderBox("FootRight", standGroup.transform, new Vector3(0.36f, 0.025f, -0.02f), new Vector3(0.07f, 0.05f, 0.42f), frameMat);

                SerializedObject so = new SerializedObject(board);
                so.FindProperty("boardFaceRenderer").objectReferenceValue = faceRenderer;
                so.FindProperty("maxDrawnMarks").intValue = KillTallyBoard.DefaultMaxDrawnMarks;
                so.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildSandboxScene(GameObject boardPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.95f, 0.80f, 0.68f, 1f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(28f, 35f, 0f);

            // Reference nest floor slab at Y = 15.0 top
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "NestFloorReference";
            floor.transform.position = new Vector3(0f, 14.75f, 0f);
            floor.transform.localScale = new Vector3(10.6f, 0.5f, 10.6f);

            GameObject boardInstance = (GameObject)PrefabUtility.InstantiatePrefab(boardPrefab, scene);
            boardInstance.transform.position = DefaultNestWorldPosition;

            // Camera placed at player nest head position turned left to view the tally board
            GameObject camGo = new GameObject("PlayerPreviewCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.24f, 1f);
            camGo.transform.position = new Vector3(0f, 16.55f, 3.80f);
            camGo.transform.LookAt(DefaultNestWorldPosition + new Vector3(0f, 1.46f, 0f));

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static GameObject CreateNoColliderBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = 2;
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
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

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
