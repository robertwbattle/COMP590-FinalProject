using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.Weapons.Editor
{
    /// <summary>
    /// Builds WPN-07 assets:
    /// - Materials for rifle magazines, ledge ammo pouch, and magazine-well insertion guide
    /// - Assets/Amit/Weapons/Prefabs/DroppedMagazine.prefab (falling physics magazine, despawns after 5 s)
    /// - Wires MagazineWell, SeatedMagazine, AmmoPouch, HeldMagazine, and RifleMagazineReload onto
    ///   Assets/Amit/Weapons/Prefabs/Rifle.prefab with Physical reload enabled by default (and Button
    ///   reload preserved behind RifleAction.ReloadMode).
    /// </summary>
    public static class BuildPhysicalReload
    {
        private const string WeaponsRoot = "Assets/Amit/Weapons";
        private const string MaterialsDir = WeaponsRoot + "/Materials";
        private const string PrefabsDir = WeaponsRoot + "/Prefabs";

        private const string MagMatPath = MaterialsDir + "/RifleMagazine.mat";
        private const string PouchMatPath = MaterialsDir + "/RifleAmmoPouch.mat";
        private const string GuideMatPath = MaterialsDir + "/MagWellGuide.mat";
        private const string BrassMatPath = MaterialsDir + "/Brass.mat";

        private const string DroppedMagPrefabPath = PrefabsDir + "/DroppedMagazine.prefab";
        private const string RiflePrefabPath = PrefabsDir + "/Rifle.prefab";

        [MenuItem("BlindSpot/Weapons/Build Physical Magazine Reload (WPN-07)")]
        public static void BuildAll()
        {
            Material matMag = CreateOrUpdateLitMat(MagMatPath, new Color(0.16f, 0.17f, 0.19f), 0.65f, 0.42f);
            Material matPouch = CreateOrUpdateLitMat(PouchMatPath, new Color(0.22f, 0.24f, 0.17f), 0.05f, 0.25f);
            Material matGuide = CreateOrUpdateGuideMat(GuideMatPath, new Color(0.22f, 0.92f, 1.0f, 0.45f));
            Material matBrass = AssetDatabase.LoadAssetAtPath<Material>(BrassMatPath);

            Rigidbody droppedMagPrefab = BuildDroppedMagazinePrefab(matMag, matBrass);
            WireRiflePrefab(matMag, matPouch, matGuide, matBrass, droppedMagPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildPhysicalReload] Built DroppedMagazine.prefab and wired physical magazine reload onto Rifle.prefab cleanly.");
        }

        private static Rigidbody BuildDroppedMagazinePrefab(Material matMag, Material matBrass)
        {
            int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRaycastLayer < 0) ignoreRaycastLayer = 2;

            GameObject root = new GameObject("DroppedMagazine");
            root.layer = ignoreRaycastLayer;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.032f, 0.115f, 0.068f);
            col.center = Vector3.zero;

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.28f;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            CreateMagazineVisualHierarchy(root.transform, matMag, matBrass, ignoreRaycastLayer);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, DroppedMagPrefabPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<Rigidbody>();
        }

        private static void WireRiflePrefab(
            Material matMag,
            Material matPouch,
            Material matGuide,
            Material matBrass,
            Rigidbody droppedMagPrefab)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 6;

            GameObject rifleRoot = PrefabUtility.LoadPrefabContents(RiflePrefabPath);
            try
            {
                Transform pivot = rifleRoot.transform.Find("Pivot");
                if (pivot == null)
                {
                    throw new System.InvalidOperationException("[BuildPhysicalReload] Pivot child not found on Rifle.prefab.");
                }

                // Remove any prior WPN-07 generated children cleanly so rebuilds are idempotent
                DestroyChildIfExists(pivot, "MagazineWell");
                DestroyChildIfExists(rifleRoot.transform, "AmmoPouch");
                DestroyChildIfExists(rifleRoot.transform, "HeldMagazine");

                // 1. MagazineWell under Pivot (under receiver, between ForeEndHandle and GripHandle)
                GameObject magWell = new GameObject("MagazineWell");
                magWell.layer = playerLayer;
                magWell.transform.SetParent(pivot, false);
                magWell.transform.localPosition = new Vector3(0f, -0.035f, -0.255f);
                magWell.transform.localRotation = Quaternion.identity;
                magWell.transform.localScale = Vector3.one;

                // SeatedMagazine inside MagazineWell (grabbable to remove/drop)
                GameObject seatedMag = new GameObject("SeatedMagazine");
                seatedMag.layer = playerLayer;
                seatedMag.transform.SetParent(magWell.transform, false);
                seatedMag.transform.localPosition = new Vector3(0f, -0.025f, 0f);
                seatedMag.transform.localRotation = Quaternion.identity;

                Rigidbody seatedRb = seatedMag.AddComponent<Rigidbody>();
                seatedRb.isKinematic = true;
                seatedRb.useGravity = false;

                SphereCollider seatedCol = seatedMag.AddComponent<SphereCollider>();
                seatedCol.isTrigger = true;
                seatedCol.center = new Vector3(0f, -0.02f, 0f);
                seatedCol.radius = 0.085f;

                RifleHandle seatedHandle = AttachHandleWithInteractables(seatedMag, seatedRb, playerLayer);
                CreateMagazineVisualHierarchy(seatedMag.transform, matMag, matBrass, playerLayer);

                // Subtle translucent insertion guide shown when well is empty & fresh mag is held
                GameObject magGuide = CreateVisualBox(
                    "MagazineWellGuide",
                    magWell.transform,
                    new Vector3(0f, -0.025f, 0f),
                    new Vector3(0.044f, 0.095f, 0.082f),
                    matGuide,
                    playerLayer);
                magGuide.SetActive(false);

                // 2. AmmoPouch on the ledge (child of Rifle root so it stays steady on the ledge)
                GameObject pouchRoot = new GameObject("AmmoPouch");
                pouchRoot.layer = playerLayer;
                pouchRoot.transform.SetParent(rifleRoot.transform, false);
                pouchRoot.transform.localPosition = new Vector3(-0.24f, 0.045f, -0.22f);
                pouchRoot.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
                pouchRoot.transform.localScale = Vector3.one;

                Rigidbody pouchRb = pouchRoot.AddComponent<Rigidbody>();
                pouchRb.isKinematic = true;
                pouchRb.useGravity = false;

                SphereCollider pouchCol = pouchRoot.AddComponent<SphereCollider>();
                pouchCol.isTrigger = true;
                pouchCol.center = new Vector3(0f, 0.03f, 0f);
                pouchCol.radius = 0.13f;

                RifleHandle pouchHandle = AttachHandleWithInteractables(pouchRoot, pouchRb, playerLayer);

                // Pouch box + 3 visible spare magazine tops
                CreateVisualBox("PouchBody", pouchRoot.transform, new Vector3(0f, 0f, 0f), new Vector3(0.145f, 0.090f, 0.095f), matPouch, playerLayer);
                CreateVisualBox("PouchRim", pouchRoot.transform, new Vector3(0f, 0.045f, 0f), new Vector3(0.152f, 0.012f, 0.102f), matMag, playerLayer);
                for (int i = -1; i <= 1; i++)
                {
                    GameObject spareSlot = new GameObject($"SpareMagTop_{i + 2}");
                    spareSlot.layer = playerLayer;
                    spareSlot.transform.SetParent(pouchRoot.transform, false);
                    spareSlot.transform.localPosition = new Vector3(i * 0.040f, 0.035f, 0f);
                    CreateVisualBox("MagBody", spareSlot.transform, Vector3.zero, new Vector3(0.028f, 0.068f, 0.062f), matMag, playerLayer);
                    if (matBrass != null)
                    {
                        CreateVisualBox("TopRound", spareSlot.transform, new Vector3(0f, 0.037f, 0f), new Vector3(0.012f, 0.010f, 0.048f), matBrass, playerLayer);
                    }
                }

                // 3. HeldMagazine visual (tracks hand after grabbing from AmmoPouch)
                GameObject heldMag = new GameObject("HeldMagazine");
                heldMag.layer = playerLayer;
                heldMag.transform.SetParent(rifleRoot.transform, false);
                heldMag.transform.localPosition = Vector3.zero;
                heldMag.transform.localRotation = Quaternion.identity;
                CreateMagazineVisualHierarchy(heldMag.transform, matMag, matBrass, playerLayer);
                heldMag.SetActive(false);

                // 4. Wire RifleAction default to Physical reload & wire RifleMagazineReload
                RifleAction action = rifleRoot.GetComponent<RifleAction>();
                if (action != null)
                {
                    SerializedObject actionSo = new SerializedObject(action);
                    actionSo.FindProperty("_reloadMode").enumValueIndex = (int)RifleReloadMode.Physical;
                    actionSo.ApplyModifiedPropertiesWithoutUndo();
                }

                RifleMagazineReload magReload = rifleRoot.GetComponent<RifleMagazineReload>();
                if (magReload == null)
                {
                    magReload = rifleRoot.AddComponent<RifleMagazineReload>();
                }

                SerializedObject relSo = new SerializedObject(magReload);
                relSo.FindProperty("_action").objectReferenceValue = action;
                relSo.FindProperty("_magazineWell").objectReferenceValue = magWell.transform;
                relSo.FindProperty("_seatedMagazineVisual").objectReferenceValue = seatedMag;
                relSo.FindProperty("_seatedMagazineHandle").objectReferenceValue = seatedHandle;
                relSo.FindProperty("_magazineWellGuide").objectReferenceValue = magGuide;
                relSo.FindProperty("_ammoPouchRoot").objectReferenceValue = pouchRoot;
                relSo.FindProperty("_pouchHandle").objectReferenceValue = pouchHandle;
                relSo.FindProperty("_heldMagazineVisual").objectReferenceValue = heldMag;
                relSo.FindProperty("_droppedMagazinePrefab").objectReferenceValue = droppedMagPrefab;
                relSo.FindProperty("_insertSnapRadius").floatValue = 0.14f;
                relSo.FindProperty("_droppedMagazineLifetimeSeconds").floatValue = 5f;
                relSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(rifleRoot, RiflePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rifleRoot);
            }
        }

        private static RifleHandle AttachHandleWithInteractables(GameObject target, Rigidbody rb, int layer)
        {
            RifleHandle handle = target.AddComponent<RifleHandle>();

            GameObject isdkGrab = new GameObject("ISDK_Grab");
            isdkGrab.layer = layer;
            isdkGrab.transform.SetParent(target.transform, false);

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

            SerializedObject handleSo = new SerializedObject(handle);
            SerializedProperty prop = handleSo.FindProperty("_interactables");
            prop.arraySize = 2;
            prop.GetArrayElementAtIndex(0).objectReferenceValue = grabInteractable;
            prop.GetArrayElementAtIndex(1).objectReferenceValue = handGrabInteractable;
            handleSo.ApplyModifiedPropertiesWithoutUndo();

            return handle;
        }

        private static void CreateMagazineVisualHierarchy(Transform parent, Material matMag, Material matBrass, int layer)
        {
            CreateVisualBox("MagHousing", parent, Vector3.zero, new Vector3(0.030f, 0.105f, 0.064f), matMag, layer);
            CreateVisualBox("MagBasePlate", parent, new Vector3(0f, -0.055f, 0f), new Vector3(0.036f, 0.012f, 0.072f), matMag, layer);
            if (matBrass != null)
            {
                CreateVisualBox("TopRound", parent, new Vector3(0f, 0.056f, 0f), new Vector3(0.012f, 0.010f, 0.050f), matBrass, layer);
            }
        }

        private static GameObject CreateVisualBox(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = Quaternion.identity;
            box.transform.localScale = localScale;

            Collider col = box.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Renderer renderer = box.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return box;
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }
        }

        private static Material CreateOrUpdateLitMat(string path, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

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

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateGuideMat(string path, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");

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

            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
