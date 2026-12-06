using System;
using System.IO;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BlindSpot.NestClutter.Editor
{
    /// <summary>
    /// Generates Assets/Amit/NestClutter/Prefabs/NestClutter.prefab, procedural impact WAVs,
    /// low-poly materials, and NestClutterSandbox.unity for POL-07.
    /// Reuses existing credited Kenney Fantasy Town Kit lantern.fbx and ambientCG WoodFloor040.
    /// </summary>
    public static class BuildNestClutter
    {
        private const string RootDir = "Assets/Amit/NestClutter";
        private const string AudioDir = RootDir + "/Audio";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string PrefabsDir = RootDir + "/Prefabs";
        private const string ScenesDir = RootDir + "/Scenes";

        private const string RadioClipPath = AudioDir + "/ClutterRadioThud.wav";
        private const string TinClipPath = AudioDir + "/ClutterTinClank.wav";
        private const string LanternClipPath = AudioDir + "/ClutterLanternClink.wav";

        private const string CrateMatPath = MaterialsDir + "/Mat_AmmoCrateWood.mat";
        private const string SandbagMatPath = MaterialsDir + "/Mat_SandbagBurlap.mat";
        private const string MetalMatPath = MaterialsDir + "/Mat_ClutterMetal.mat";
        private const string TinLabelMatPath = MaterialsDir + "/Mat_TinLabel.mat";
        private const string LanternGlowMatPath = MaterialsDir + "/Mat_LanternGlow.mat";

        private const string PrefabPath = PrefabsDir + "/NestClutter.prefab";
        private const string SandboxScenePath = ScenesDir + "/NestClutterSandbox.unity";

        private const string KenneyLanternPath = "Assets/Amit/World/ThirdParty/Kenney_FantasyTownKit/lantern.fbx";
        private const string KenneyPropsMatPath = "Assets/Amit/World/Materials/Mat_KenneyProps.mat";
        private const string ExistingWoodTexPath = "Assets/Amit/World/ThirdParty/AmbientCG_Textures/WoodFloor040_1K-JPG_Color.jpg";
        private const string MixerPath = "Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer";

        [MenuItem("Blind Spot/Build POL-07 Nest Clutter")]
        public static void BuildAll()
        {
            EnsureFolder(AudioDir);
            EnsureFolder(MaterialsDir);
            EnsureFolder(PrefabsDir);
            EnsureFolder(ScenesDir);

            AudioClip radioClip = GenerateImpactWav(RadioClipPath, 195f, 340f, 0.20f, 16f, 0.55f, 101);
            AudioClip tinClip = GenerateImpactWav(TinClipPath, 1180f, 1890f, 0.18f, 22f, 0.40f, 202);
            AudioClip lanternClip = GenerateImpactWav(LanternClipPath, 1640f, 2480f, 0.22f, 19f, 0.30f, 303);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

            Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ExistingWoodTexPath);
            Material crateMat = CreateOrUpdateMaterial(CrateMatPath, urpLit, new Color(0.36f, 0.39f, 0.28f, 1f), 0.12f, 0.0f, woodTex);
            Material sandbagMat = CreateOrUpdateMaterial(SandbagMatPath, urpLit, new Color(0.54f, 0.48f, 0.37f, 1f), 0.06f, 0.0f, null);
            Material metalMat = CreateOrUpdateMaterial(MetalMatPath, urpLit, new Color(0.24f, 0.27f, 0.25f, 1f), 0.32f, 0.45f, null);
            Material tinLabelMat = CreateOrUpdateMaterial(TinLabelMatPath, urpLit, new Color(0.58f, 0.24f, 0.17f, 1f), 0.15f, 0.0f, null);
            Material lanternGlowMat = CreateOrUpdateMaterial(LanternGlowMatPath, urpUnlit, new Color(1.0f, 0.72f, 0.30f, 1f), 0f, 0f, null);
            Material kenneyMat = AssetDatabase.LoadAssetAtPath<Material>(KenneyPropsMatPath) ?? metalMat;

            AudioMixerGroup sfxGroup = FindMixerGroup("Weapons");

            GameObject prefab = BuildPrefab(
                crateMat, sandbagMat, metalMat, tinLabelMat, lanternGlowMat, kenneyMat,
                sfxGroup, radioClip, tinClip, lanternClip);
            BuildSandboxScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildNestClutter] Built NestClutter.prefab and NestClutterSandbox.unity cleanly.");
        }

        private static GameObject BuildPrefab(
            Material crateMat,
            Material sandbagMat,
            Material metalMat,
            Material tinLabelMat,
            Material lanternGlowMat,
            Material kenneyMat,
            AudioMixerGroup sfxGroup,
            AudioClip radioClip,
            AudioClip tinClip,
            AudioClip lanternClip)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 6;
            int droneLayer = LayerMask.NameToLayer("Drone");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int excludeMask = (1 << playerLayer)
                | (droneLayer >= 0 ? (1 << droneLayer) : 0)
                | (enemyLayer >= 0 ? (1 << enemyLayer) : 0);

            GameObject root = new GameObject("NestClutter");
            try
            {
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                NestClutterController controller = root.AddComponent<NestClutterController>();

                GameObject staticGroup = new GameObject("StaticClutter");
                staticGroup.transform.SetParent(root.transform, false);

                // 1. Static Ammo Crate (back-left on NestFloor Y=15.0, completely clear of pouch, rifle arc, and stairwell cone)
                GameObject ammoCrate = BuildAmmoCrate(
                    "Static_AmmoCrate",
                    staticGroup.transform,
                    new Vector3(-1.22f, 15.0f, 2.55f),
                    Quaternion.Euler(0f, 16f, 0f),
                    new Vector3(0.78f, 0.46f, 0.48f),
                    crateMat,
                    metalMat);

                // Small static side crate on the right for the storm lantern (clear of holster, rifle arc, map table, and stairwell)
                GameObject sideCrate = BuildAmmoCrate(
                    "Static_SideCrate",
                    staticGroup.transform,
                    new Vector3(1.62f, 15.0f, 2.70f),
                    Quaternion.Euler(0f, -14f, 0f),
                    new Vector3(0.46f, 0.42f, 0.42f),
                    crateMat,
                    metalMat);

                // 2. Static Sandbag stacks tucked inside parapet corners (below Y=15.90 parapet top, outside +-60 deg rifle arc)
                GameObject sandbagsRoot = BuildSandbagsGroup(staticGroup.transform, sandbagMat);

                // 3. Small grabbable & droppable items
                GameObject grabbableGroup = new GameObject("GrabbableClutter");
                grabbableGroup.transform.SetParent(root.transform, false);

                GrabbableClutterItem radio = BuildOldRadio(
                    grabbableGroup.transform,
                    new Vector3(-1.32f, 15.46f + 0.085f, 2.48f),
                    Quaternion.Euler(0f, 28f, 0f),
                    metalMat,
                    tinLabelMat,
                    sfxGroup,
                    radioClip,
                    playerLayer,
                    excludeMask);

                GrabbableClutterItem tin = BuildRationTin(
                    grabbableGroup.transform,
                    new Vector3(-1.02f, 15.46f + 0.062f, 2.66f),
                    Quaternion.Euler(0f, -12f, 0f),
                    metalMat,
                    tinLabelMat,
                    sfxGroup,
                    tinClip,
                    playerLayer,
                    excludeMask);

                GrabbableClutterItem lantern = BuildStormLantern(
                    grabbableGroup.transform,
                    new Vector3(1.62f, 15.42f + 0.132f, 2.70f),
                    Quaternion.Euler(0f, -22f, 0f),
                    kenneyMat,
                    metalMat,
                    lanternGlowMat,
                    sfxGroup,
                    lanternClip,
                    playerLayer,
                    excludeMask);

                SerializedObject so = new SerializedObject(controller);
                SerializedProperty grabProp = so.FindProperty("grabbableItems");
                grabProp.arraySize = 3;
                grabProp.GetArrayElementAtIndex(0).objectReferenceValue = radio;
                grabProp.GetArrayElementAtIndex(1).objectReferenceValue = tin;
                grabProp.GetArrayElementAtIndex(2).objectReferenceValue = lantern;

                SerializedProperty staticProp = so.FindProperty("staticItems");
                staticProp.arraySize = 3;
                staticProp.GetArrayElementAtIndex(0).objectReferenceValue = ammoCrate;
                staticProp.GetArrayElementAtIndex(1).objectReferenceValue = sideCrate;
                staticProp.GetArrayElementAtIndex(2).objectReferenceValue = sandbagsRoot;
                so.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildAmmoCrate(
            string name,
            Transform parent,
            Vector3 worldPos,
            Quaternion rot,
            Vector3 size,
            Material crateMat,
            Material metalMat)
        {
            GameObject crate = new GameObject(name);
            crate.layer = 2; // Ignore Raycast so bullets never snag on it
            crate.isStatic = true;
            crate.transform.SetParent(parent, false);
            crate.transform.SetPositionAndRotation(worldPos, rot);

            // Solid box collider so dropped clutter props rest naturally on top of the crate
            BoxCollider col = crate.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size.y * 0.5f, 0f);
            col.size = size;

            CreateVisualPrimitive(PrimitiveType.Cube, "CrateBody", crate.transform, new Vector3(0f, size.y * 0.48f, 0f), Quaternion.identity, new Vector3(size.x, size.y * 0.90f, size.z), crateMat, 2);
            CreateVisualPrimitive(PrimitiveType.Cube, "CrateLid", crate.transform, new Vector3(0f, size.y - 0.028f, 0f), Quaternion.identity, new Vector3(size.x + 0.03f, 0.056f, size.z + 0.03f), crateMat, 2);
            CreateVisualPrimitive(PrimitiveType.Cube, "StrapLeft", crate.transform, new Vector3(-size.x * 0.34f, size.y * 0.5f, 0f), Quaternion.identity, new Vector3(0.035f, size.y + 0.008f, size.z + 0.036f), metalMat, 2);
            CreateVisualPrimitive(PrimitiveType.Cube, "StrapRight", crate.transform, new Vector3(size.x * 0.34f, size.y * 0.5f, 0f), Quaternion.identity, new Vector3(0.035f, size.y + 0.008f, size.z + 0.036f), metalMat, 2);

            return crate;
        }

        private static GameObject BuildSandbagsGroup(Transform parent, Material sandbagMat)
        {
            GameObject group = new GameObject("Static_Sandbags");
            group.layer = 2;
            group.isStatic = true;
            group.transform.SetParent(parent, false);

            // Front-left parapet corner stack (X in [-3.8, -2.2], Z = 4.22, well below parapet Y=15.90)
            BuildSandbagStack(group.transform, "SandbagRow_FrontLeft", new Vector3(-3.0f, 15.0f, 4.22f), Quaternion.identity, 3, sandbagMat);
            // Front-right parapet corner stack (X in [+2.2, +3.8], Z = 4.22)
            BuildSandbagStack(group.transform, "SandbagRow_FrontRight", new Vector3(3.0f, 15.0f, 4.22f), Quaternion.identity, 3, sandbagMat);
            // West side parapet stack (X = -4.22, Z in [1.7, 3.3])
            BuildSandbagStack(group.transform, "SandbagRow_West", new Vector3(-4.22f, 15.0f, 2.5f), Quaternion.Euler(0f, 90f, 0f), 3, sandbagMat);
            // East side parapet stack (X = +4.22, Z in [1.7, 3.3])
            BuildSandbagStack(group.transform, "SandbagRow_East", new Vector3(4.22f, 15.0f, 2.5f), Quaternion.Euler(0f, 90f, 0f), 3, sandbagMat);

            return group;
        }

        private static void BuildSandbagStack(Transform parent, string name, Vector3 centerBase, Quaternion rot, int bottomCount, Material mat)
        {
            GameObject stack = new GameObject(name);
            stack.layer = 2;
            stack.isStatic = true;
            stack.transform.SetParent(parent, false);
            stack.transform.SetPositionAndRotation(centerBase, rot);

            const float bagLen = 0.56f;
            const float bagH = 0.19f;
            const float bagDepth = 0.28f;

            // Bottom row
            float startX = -((bottomCount - 1) * bagLen * 0.94f) * 0.5f;
            for (int i = 0; i < bottomCount; i++)
            {
                Vector3 pos = new Vector3(startX + i * bagLen * 0.94f, bagH * 0.48f, (i % 2 == 0 ? 0.015f : -0.015f));
                CreateVisualPrimitive(PrimitiveType.Capsule, $"Bag_B{i}", stack.transform, pos, Quaternion.Euler(0f, 0f, 90f), new Vector3(bagH, bagLen * 0.5f, bagDepth), mat, 2);
            }

            // Second staggered row (top at ~0.37 m above floor -> Y=15.37, well below 15.90 parapet)
            int topCount = Mathf.Max(1, bottomCount - 1);
            float topStartX = -((topCount - 1) * bagLen * 0.94f) * 0.5f;
            for (int i = 0; i < topCount; i++)
            {
                Vector3 pos = new Vector3(topStartX + i * bagLen * 0.94f, bagH * 1.32f, 0f);
                CreateVisualPrimitive(PrimitiveType.Capsule, $"Bag_T{i}", stack.transform, pos, Quaternion.Euler(0f, 0f, 90f), new Vector3(bagH, bagLen * 0.5f, bagDepth * 0.96f), mat, 2);
            }
        }

        private static GrabbableClutterItem BuildOldRadio(
            Transform parent,
            Vector3 worldPos,
            Quaternion rot,
            Material metalMat,
            Material accentMat,
            AudioMixerGroup sfxGroup,
            AudioClip clip,
            int playerLayer,
            int excludeMask)
        {
            GameObject go = new GameObject("Clutter_OldRadio");
            go.layer = playerLayer;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);

            CreateVisualPrimitive(PrimitiveType.Cube, "Chassis", go.transform, Vector3.zero, Quaternion.identity, new Vector3(0.22f, 0.16f, 0.12f), metalMat, playerLayer);
            CreateVisualPrimitive(PrimitiveType.Cube, "DialFace", go.transform, new Vector3(0.03f, 0.015f, 0.062f), Quaternion.identity, new Vector3(0.11f, 0.045f, 0.008f), accentMat, playerLayer);
            CreateVisualPrimitive(PrimitiveType.Cylinder, "Knob", go.transform, new Vector3(-0.065f, -0.025f, 0.064f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.026f, 0.01f, 0.026f), accentMat, playerLayer);
            CreateVisualPrimitive(PrimitiveType.Cylinder, "Antenna", go.transform, new Vector3(-0.08f, 0.17f, -0.02f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.007f, 0.11f, 0.007f), metalMat, playerLayer);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(0.22f, 0.16f, 0.12f);
            col.excludeLayers = excludeMask;

            return AttachGrabbableComponents(go, 1.4f, sfxGroup, clip, playerLayer, excludeMask);
        }

        private static GrabbableClutterItem BuildRationTin(
            Transform parent,
            Vector3 worldPos,
            Quaternion rot,
            Material metalMat,
            Material labelMat,
            AudioMixerGroup sfxGroup,
            AudioClip clip,
            int playerLayer,
            int excludeMask)
        {
            GameObject go = new GameObject("Clutter_TinCan");
            go.layer = playerLayer;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);

            CreateVisualPrimitive(PrimitiveType.Cylinder, "TinBody", go.transform, Vector3.zero, Quaternion.identity, new Vector3(0.09f, 0.06f, 0.09f), metalMat, playerLayer);
            CreateVisualPrimitive(PrimitiveType.Cylinder, "TinLabel", go.transform, Vector3.zero, Quaternion.identity, new Vector3(0.092f, 0.042f, 0.092f), labelMat, playerLayer);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(0.095f, 0.122f, 0.095f);
            col.excludeLayers = excludeMask;

            return AttachGrabbableComponents(go, 0.35f, sfxGroup, clip, playerLayer, excludeMask);
        }

        private static GrabbableClutterItem BuildStormLantern(
            Transform parent,
            Vector3 worldPos,
            Quaternion rot,
            Material kenneyMat,
            Material metalMat,
            Material glowMat,
            AudioMixerGroup sfxGroup,
            AudioClip clip,
            int playerLayer,
            int excludeMask)
        {
            GameObject go = new GameObject("Clutter_Lantern");
            go.layer = playerLayer;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);

            // Reuse existing credited Kenney Fantasy Town Kit lantern.fbx scaled to ~0.26 m tall
            GameObject lanternAsset = AssetDatabase.LoadAssetAtPath<GameObject>(KenneyLanternPath);
            if (lanternAsset != null)
            {
                GameObject meshObj = (GameObject)PrefabUtility.InstantiatePrefab(lanternAsset);
                meshObj.name = "KenneyLanternMesh";
                meshObj.transform.SetParent(go.transform, false);
                meshObj.transform.localPosition = Vector3.zero;
                meshObj.transform.localRotation = Quaternion.identity;
                meshObj.transform.localScale = Vector3.one;

                // Measure native bounds and normalize height to 0.26 m centered at local origin
                MeshRenderer[] renderers = meshObj.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        b.Encapsulate(renderers[i].bounds);
                        renderers[i].sharedMaterial = kenneyMat;
                        renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                        renderers[i].receiveShadows = false;
                        renderers[i].gameObject.layer = playerLayer;
                    }

                    float height = Mathf.Max(0.05f, b.size.y);
                    float uniformScale = 0.26f / height;
                    meshObj.transform.localScale = Vector3.one * uniformScale;

                    // Re-center vertically so bottom sits at local Y = -0.13
                    Vector3 localCenter = go.transform.InverseTransformPoint(b.center);
                    meshObj.transform.localPosition = -localCenter * uniformScale;
                }

                // Strip any colliders or lights if present
                foreach (Collider c in meshObj.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }
                foreach (Light l in meshObj.GetComponentsInChildren<Light>(true))
                {
                    UnityEngine.Object.DestroyImmediate(l);
                }
            }
            else
            {
                // Fallback low-poly lantern cage
                CreateVisualPrimitive(PrimitiveType.Cylinder, "LanternBase", go.transform, new Vector3(0f, -0.10f, 0f), Quaternion.identity, new Vector3(0.14f, 0.03f, 0.14f), metalMat, playerLayer);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "LanternCap", go.transform, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(0.15f, 0.025f, 0.15f), metalMat, playerLayer);
            }

            // Cheap warm emissive core (unlit material, ZERO realtime light)
            CreateVisualPrimitive(PrimitiveType.Cylinder, "LanternEmissiveCore", go.transform, new Vector3(0f, -0.01f, 0f), Quaternion.identity, new Vector3(0.058f, 0.055f, 0.058f), glowMat, playerLayer);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(0.15f, 0.26f, 0.15f);
            col.excludeLayers = excludeMask;

            return AttachGrabbableComponents(go, 0.85f, sfxGroup, clip, playerLayer, excludeMask);
        }

        private static GrabbableClutterItem AttachGrabbableComponents(
            GameObject go,
            float mass,
            AudioMixerGroup sfxGroup,
            AudioClip impactClip,
            int playerLayer,
            int excludeMask)
        {
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 0.6f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.excludeLayers = excludeMask;

            AudioSource audioSource = go.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 1.0f;
            audioSource.minDistance = 0.6f;
            audioSource.maxDistance = 12.0f;
            audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            audioSource.outputAudioMixerGroup = sfxGroup;

            GameObject isdkGrab = new GameObject("ISDK_Grab");
            isdkGrab.layer = playerLayer;
            isdkGrab.transform.SetParent(go.transform, false);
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

            GrabbableClutterItem item = go.AddComponent<GrabbableClutterItem>();
            SerializedObject itemSo = new SerializedObject(item);
            SerializedProperty interProp = itemSo.FindProperty("interactables");
            interProp.arraySize = 2;
            interProp.GetArrayElementAtIndex(0).objectReferenceValue = grabInteractable;
            interProp.GetArrayElementAtIndex(1).objectReferenceValue = handGrabInteractable;
            itemSo.FindProperty("impactAudioSource").objectReferenceValue = audioSource;
            itemSo.FindProperty("impactClip").objectReferenceValue = impactClip;
            itemSo.ApplyModifiedPropertiesWithoutUndo();

            return item;
        }

        private static void BuildSandboxScene(GameObject clutterPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.95f, 0.80f, 0.68f, 1f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(38f, -35f, 0f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "NestFloorReference";
            floor.transform.position = new Vector3(0f, 14.75f, 0f);
            floor.transform.localScale = new Vector3(10.6f, 0.5f, 10.6f);

            PrefabUtility.InstantiatePrefab(clutterPrefab, scene);

            GameObject camGo = new GameObject("ClutterPreviewCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.24f, 1f);
            camGo.transform.position = new Vector3(0f, 16.7f, 4.4f);
            camGo.transform.LookAt(new Vector3(-0.6f, 15.4f, 2.6f));

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static GameObject CreateVisualPrimitive(
            PrimitiveType primitive,
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material,
            int layer)
        {
            GameObject obj = GameObject.CreatePrimitive(primitive);
            obj.name = name;
            obj.layer = layer;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = localRot;
            obj.transform.localScale = localScale;

            Collider col = obj.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);

            MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj;
        }

        private static AudioClip GenerateImpactWav(
            string assetPath,
            float freqA,
            float freqB,
            float durationSec,
            float decayRate,
            float noiseAmount,
            int seed)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(256, Mathf.RoundToInt(sampleRate * durationSec));
            short[] pcm = new short[sampleCount];
            System.Random rng = new System.Random(seed);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * decayRate);
                float clickEnv = Mathf.Exp(-t * 140f);

                float tone = 0.58f * Mathf.Sin(2f * Mathf.PI * freqA * t)
                           + 0.32f * Mathf.Sin(2f * Mathf.PI * freqB * t)
                           + 0.14f * Mathf.Sin(2f * Mathf.PI * (freqB * 1.47f) * t);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * (noiseAmount * clickEnv + noiseAmount * 0.15f * env);
                float sample = Mathf.Clamp((tone * env + noise) * 0.80f, -1f, 1f);
                pcm[i] = (short)Mathf.RoundToInt(sample * short.MaxValue);
            }

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            WriteMonoPcm16Wav(fullPath, sampleRate, pcm);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        private static void WriteMonoPcm16Wav(string fullPath, int sampleRate, short[] samples)
        {
            int dataBytes = samples.Length * 2;
            using (FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    bw.Write(samples[i]);
                }
            }
        }

        private static AudioMixerGroup FindMixerGroup(string groupName)
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return null;
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(groupName);
            return groups != null && groups.Length > 0 ? groups[0] : null;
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
