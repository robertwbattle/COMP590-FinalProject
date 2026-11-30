using System.Collections.Generic;
using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Weapons.Editor
{
    /// <summary>
    /// Builds WPN-05 assets:
    /// - Materials for the sidearm and holster
    /// - Assets/Amit/Weapons/Prefabs/Sidearm.prefab (hip holster + grabbable 8-round hitscan pistol)
    /// - Assets/Amit/Weapons/Scenes/WPN05_SidearmSandbox.unity (mock nest, rifle, rear stairwell, climbing TestTargets)
    /// </summary>
    public static class BuildSidearm
    {
        private const string WeaponsRoot = "Assets/Amit/Weapons";
        private const string MaterialsDir = WeaponsRoot + "/Materials";
        private const string PrefabsDir = WeaponsRoot + "/Prefabs";
        private const string ScenesDir = WeaponsRoot + "/Scenes";

        private const string SidearmPrefabPath = PrefabsDir + "/Sidearm.prefab";
        private const string SandboxScenePath = ScenesDir + "/WPN05_SidearmSandbox.unity";

        private const string GunmetalMatPath = MaterialsDir + "/SidearmGunmetal.mat";
        private const string GripMatPath = MaterialsDir + "/SidearmGrip.mat";
        private const string SightMatPath = MaterialsDir + "/SidearmSight.mat";
        private const string HolsterMatPath = MaterialsDir + "/SidearmHolster.mat";

        private const string MuzzleFlashMatPath = MaterialsDir + "/MuzzleFlash.mat";
        private const string ImpactMarkerPrefabPath = PrefabsDir + "/ImpactMarker.prefab";
        private const string RiflePrefabPath = PrefabsDir + "/Rifle.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";
        private const string SandboxStoneMatPath = MaterialsDir + "/Sandbox_Stone.mat";
        private const string SandboxWallMatPath = MaterialsDir + "/Sandbox_Wall.mat";
        private const string SandboxGroundMatPath = MaterialsDir + "/Sandbox_Ground.mat";

        private const string ShotClipPath = WeaponsRoot + "/ThirdParty/FreeFirearmSoundLibrary/RifleShot_TikkaT3.wav";
        private const string DryClickClipPath = WeaponsRoot + "/ThirdParty/LFA_EquipmentClicks3/DryClick.wav";
        private const string ReloadClipPath = WeaponsRoot + "/ThirdParty/SpringySpringo_GunReloadSounds/RifleReload.wav";
        private const string HolsterClipPath = WeaponsRoot + "/ThirdParty/LFA_EquipmentClicks3/BoltForward.wav";

        [MenuItem("BlindSpot/Weapons/Build Sidearm Prefab and Sandbox")]
        public static void BuildAll()
        {
            Material matMetal = CreateOrUpdateLitMat(GunmetalMatPath, new Color(0.18f, 0.20f, 0.23f), 0.75f, 0.45f);
            Material matGrip = CreateOrUpdateLitMat(GripMatPath, new Color(0.11f, 0.11f, 0.12f), 0.05f, 0.25f);
            Material matSight = CreateOrUpdateUnlitMat(SightMatPath, new Color(0.25f, 1.0f, 0.45f));
            Material matHolster = CreateOrUpdateLitMat(HolsterMatPath, new Color(0.24f, 0.16f, 0.10f), 0.0f, 0.22f);

            GameObject sidearmPrefab = BuildSidearmPrefab(matMetal, matGrip, matSight, matHolster);
            BuildSandboxScene(sidearmPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildSidearm] Built Sidearm.prefab and WPN05_SidearmSandbox.unity cleanly.");
        }

        private static GameObject BuildSidearmPrefab(Material matMetal, Material matGrip, Material matSight, Material matHolster)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 6;

            GameObject root = new GameObject("Sidearm");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.layer = playerLayer;

            // Stationary pool parent for world-space impact markers
            GameObject impactPoolGo = new GameObject("ImpactMarkers");
            impactPoolGo.transform.SetParent(root.transform, false);
            ImpactMarkers impactMarkers = impactPoolGo.AddComponent<ImpactMarkers>();
            GameObject impactMarkerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ImpactMarkerPrefabPath);
            if (impactMarkerPrefab != null)
            {
                SerializedObject imSo = new SerializedObject(impactMarkers);
                imSo.FindProperty("_markerPrefab").objectReferenceValue = impactMarkerPrefab;
                imSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Holster tracks waist via PlayerRigRefs
            GameObject holsterGo = new GameObject("Holster");
            holsterGo.transform.SetParent(root.transform, false);
            holsterGo.layer = playerLayer;
            SidearmHolster holster = holsterGo.AddComponent<SidearmHolster>();

            GameObject holsterSocket = new GameObject("HolsterSocket");
            holsterSocket.transform.SetParent(holsterGo.transform, false);
            holsterSocket.transform.localRotation = Quaternion.Euler(58f, 0f, -8f);
            holsterSocket.layer = playerLayer;

            // Subtle hip holster cuff mesh
            GameObject cuff = CreateVisualBox("HolsterCuff", holsterSocket.transform, new Vector3(0f, 0.01f, 0.04f), new Vector3(0.055f, 0.075f, 0.12f), matHolster, playerLayer);
            GameObject beltClip = CreateVisualBox("HolsterBeltLoop", holsterSocket.transform, new Vector3(-0.032f, 0.025f, 0.02f), new Vector3(0.014f, 0.06f, 0.045f), matGrip, playerLayer);
            Renderer[] holsterRenderers =
            {
                cuff.GetComponent<Renderer>(),
                beltClip.GetComponent<Renderer>()
            };

            SerializedObject holsterSo = new SerializedObject(holster);
            holsterSo.FindProperty("_holsterSide").enumValueIndex = (int)HolsterSide.Right;
            holsterSo.FindProperty("_verticalOffsetFromHead").floatValue = -0.62f;
            holsterSo.FindProperty("_sideOffset").floatValue = 0.24f;
            holsterSo.FindProperty("_forwardOffset").floatValue = 0.04f;
            holsterSo.FindProperty("_holsterSocketLocalEuler").vector3Value = new Vector3(58f, 0f, -8f);
            holsterSo.FindProperty("_holsterSocket").objectReferenceValue = holsterSocket.transform;
            SerializedProperty hRendProp = holsterSo.FindProperty("_holsterVisualRenderers");
            hRendProp.arraySize = holsterRenderers.Length;
            for (int i = 0; i < holsterRenderers.Length; i++)
            {
                hRendProp.GetArrayElementAtIndex(i).objectReferenceValue = holsterRenderers[i];
            }
            holsterSo.ApplyModifiedPropertiesWithoutUndo();

            // Grabbable pistol root
            GameObject pistolRoot = new GameObject("PistolRoot");
            pistolRoot.transform.SetParent(root.transform, false);
            pistolRoot.transform.SetPositionAndRotation(holsterSocket.transform.position, holsterSocket.transform.rotation);
            pistolRoot.layer = playerLayer;

            Rigidbody rb = pistolRoot.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            SphereCollider grabCol = pistolRoot.AddComponent<SphereCollider>();
            grabCol.isTrigger = true;
            grabCol.center = new Vector3(0f, -0.02f, 0.01f);
            grabCol.radius = 0.13f;

            RifleHandle gripHandle = pistolRoot.AddComponent<RifleHandle>();

            GameObject isdkGrab = new GameObject("ISDK_Grab");
            isdkGrab.transform.SetParent(pistolRoot.transform, false);
            isdkGrab.layer = playerLayer;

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

            SerializedObject handleSo = new SerializedObject(gripHandle);
            SerializedProperty interProp = handleSo.FindProperty("_interactables");
            interProp.arraySize = 2;
            interProp.GetArrayElementAtIndex(0).objectReferenceValue = grabInteractable;
            interProp.GetArrayElementAtIndex(1).objectReferenceValue = handGrabInteractable;
            handleSo.ApplyModifiedPropertiesWithoutUndo();

            // RecoilPivot holds visuals, muzzle, flash, and audio so WPN-06 kicks cleanly
            GameObject recoilPivot = new GameObject("RecoilPivot");
            recoilPivot.transform.SetParent(pistolRoot.transform, false);
            recoilPivot.layer = playerLayer;

            List<Renderer> pistolRenderers = new List<Renderer>();
            // Grip (angled slightly ergonomically)
            GameObject gripMesh = CreateVisualBox("GripMesh", recoilPivot.transform, new Vector3(0f, -0.055f, -0.015f), new Vector3(0.032f, 0.105f, 0.044f), matGrip, playerLayer);
            gripMesh.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            pistolRenderers.Add(gripMesh.GetComponent<Renderer>());

            // Lower frame
            pistolRenderers.Add(CreateVisualBox("FrameMesh", recoilPivot.transform, new Vector3(0f, 0.008f, 0.055f), new Vector3(0.032f, 0.022f, 0.165f), matGrip, playerLayer).GetComponent<Renderer>());
            // Upper slide
            pistolRenderers.Add(CreateVisualBox("SlideMesh", recoilPivot.transform, new Vector3(0f, 0.032f, 0.052f), new Vector3(0.030f, 0.030f, 0.175f), matMetal, playerLayer).GetComponent<Renderer>());
            // Barrel tip
            pistolRenderers.Add(CreateVisualBox("BarrelTip", recoilPivot.transform, new Vector3(0f, 0.032f, 0.145f), new Vector3(0.016f, 0.016f, 0.022f), matMetal, playerLayer).GetComponent<Renderer>());
            // Trigger guard
            pistolRenderers.Add(CreateVisualBox("TriggerGuard", recoilPivot.transform, new Vector3(0f, -0.015f, 0.035f), new Vector3(0.014f, 0.026f, 0.048f), matGrip, playerLayer).GetComponent<Renderer>());
            // Rear sights + glowing green front sight blade
            pistolRenderers.Add(CreateVisualBox("RearSightL", recoilPivot.transform, new Vector3(-0.009f, 0.051f, -0.024f), new Vector3(0.005f, 0.008f, 0.010f), matMetal, playerLayer).GetComponent<Renderer>());
            pistolRenderers.Add(CreateVisualBox("RearSightR", recoilPivot.transform, new Vector3(0.009f, 0.051f, -0.024f), new Vector3(0.005f, 0.008f, 0.010f), matMetal, playerLayer).GetComponent<Renderer>());
            pistolRenderers.Add(CreateVisualBox("FrontSightDot", recoilPivot.transform, new Vector3(0f, 0.051f, 0.130f), new Vector3(0.005f, 0.008f, 0.008f), matSight, playerLayer).GetComponent<Renderer>());

            // Muzzle + Flash
            GameObject muzzleGo = new GameObject("Muzzle");
            muzzleGo.transform.SetParent(recoilPivot.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.032f, 0.160f);
            muzzleGo.transform.localRotation = Quaternion.identity;
            muzzleGo.layer = playerLayer;

            GameObject flashRoot = new GameObject("MuzzleFlash");
            flashRoot.transform.SetParent(muzzleGo.transform, false);
            flashRoot.layer = playerLayer;
            MuzzleFlash muzzleFlash = flashRoot.AddComponent<MuzzleFlash>();

            GameObject flashQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flashQuad.name = "FlashQuad";
            flashQuad.transform.SetParent(flashRoot.transform, false);
            flashQuad.transform.localPosition = new Vector3(0f, 0f, 0.035f);
            flashQuad.transform.localScale = Vector3.one * 0.12f;
            flashQuad.layer = playerLayer;
            Object.DestroyImmediate(flashQuad.GetComponent<Collider>());
            Material flashMat = AssetDatabase.LoadAssetAtPath<Material>(MuzzleFlashMatPath);
            if (flashMat != null)
            {
                flashQuad.GetComponent<Renderer>().sharedMaterial = flashMat;
            }
            flashQuad.SetActive(false);

            Light flashLight = flashRoot.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.78f, 0.35f);
            flashLight.intensity = 2.2f;
            flashLight.range = 4.5f;
            flashLight.enabled = false;

            SerializedObject flashSo = new SerializedObject(muzzleFlash);
            flashSo.FindProperty("_visual").objectReferenceValue = flashQuad;
            flashSo.FindProperty("_light").objectReferenceValue = flashLight;
            flashSo.FindProperty("_duration").floatValue = 0.05f;
            flashSo.ApplyModifiedPropertiesWithoutUndo();

            // Audio sources
            AudioSource shotAudio = recoilPivot.AddComponent<AudioSource>();
            shotAudio.playOnAwake = false;
            shotAudio.spatialBlend = 1f;
            shotAudio.minDistance = 1f;
            shotAudio.maxDistance = 35f;
            shotAudio.volume = 0.85f;

            AudioSource actionAudio = recoilPivot.AddComponent<AudioSource>();
            actionAudio.playOnAwake = false;
            actionAudio.spatialBlend = 1f;
            actionAudio.minDistance = 0.5f;
            actionAudio.maxDistance = 12f;
            actionAudio.volume = 0.75f;

            // Wire SidearmController on root
            SidearmController controller = root.AddComponent<SidearmController>();
            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("_holster").objectReferenceValue = holster;
            ctrlSo.FindProperty("_pistolRoot").objectReferenceValue = pistolRoot.transform;
            ctrlSo.FindProperty("_recoilPivot").objectReferenceValue = recoilPivot.transform;
            ctrlSo.FindProperty("_muzzle").objectReferenceValue = muzzleGo.transform;
            ctrlSo.FindProperty("_gripHandle").objectReferenceValue = gripHandle;
            ctrlSo.FindProperty("_damage").floatValue = SidearmController.DefaultDamage;
            ctrlSo.FindProperty("_range").floatValue = SidearmController.DefaultRange;
            ctrlSo.FindProperty("_hitMask").intValue = SidearmController.BuildSafeHitMask(~0).value;
            ctrlSo.FindProperty("_magazineCapacity").intValue = SidearmController.DefaultMagazineCapacity;
            ctrlSo.FindProperty("_reloadSeconds").floatValue = SidearmController.DefaultReloadSeconds;
            ctrlSo.FindProperty("_muzzleFlash").objectReferenceValue = muzzleFlash;
            ctrlSo.FindProperty("_impactMarkers").objectReferenceValue = impactMarkers;
            ctrlSo.FindProperty("_shotAudio").objectReferenceValue = shotAudio;
            ctrlSo.FindProperty("_actionAudio").objectReferenceValue = actionAudio;
            ctrlSo.FindProperty("_shotClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ShotClipPath);
            ctrlSo.FindProperty("_dryClickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(DryClickClipPath);
            ctrlSo.FindProperty("_reloadClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ReloadClipPath);
            ctrlSo.FindProperty("_holsterClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(HolsterClipPath);

            SerializedProperty pRendProp = ctrlSo.FindProperty("_pistolRenderers");
            pRendProp.arraySize = pistolRenderers.Count;
            for (int i = 0; i < pistolRenderers.Count; i++)
            {
                pRendProp.GetArrayElementAtIndex(i).objectReferenceValue = pistolRenderers[i];
            }
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, SidearmPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSandboxScene(GameObject sidearmPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.color = new Color(1.0f, 0.85f, 0.68f);
            lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);

            Material matStone = AssetDatabase.LoadAssetAtPath<Material>(SandboxStoneMatPath);
            Material matWall = AssetDatabase.LoadAssetAtPath<Material>(SandboxWallMatPath);
            Material matGround = AssetDatabase.LoadAssetAtPath<Material>(SandboxGroundMatPath);

            // Mock clock-tower nest matching Town.prefab dimensions (Nest at (0, 15, 3.8), RifleMount at (0, 15.9, 4.7))
            GameObject env = new GameObject("MockNestAndStairwell");
            CreateSolidBox("Ground", env.transform, new Vector3(0f, -0.25f, -5f), new Vector3(40f, 0.5f, 40f), matGround);
            CreateSolidBox("TowerShaft", env.transform, new Vector3(0f, 7.25f, 0f), new Vector3(10f, 14.5f, 10f), matStone);
            CreateSolidBox("NestFloor", env.transform, new Vector3(0f, 14.75f, 0f), new Vector3(10.6f, 0.5f, 10.6f), matStone);
            CreateSolidBox("Parapet_Front", env.transform, new Vector3(0f, 15.45f, 4.7f), new Vector3(10.2f, 0.90f, 0.4f), matStone);
            CreateSolidBox("Parapet_Left", env.transform, new Vector3(-4.7f, 15.45f, 0f), new Vector3(0.4f, 0.90f, 9.4f), matStone);
            CreateSolidBox("Parapet_Right", env.transform, new Vector3(4.7f, 15.45f, 0f), new Vector3(0.4f, 0.90f, 9.4f), matStone);

            // Back wall with centered stairwell doorway (X in [-1.6, 1.6])
            CreateSolidBox("BackWall_Left", env.transform, new Vector3(-3.3f, 16.8f, -4.7f), new Vector3(3.4f, 3.6f, 0.4f), matWall);
            CreateSolidBox("BackWall_Right", env.transform, new Vector3(3.3f, 16.8f, -4.7f), new Vector3(3.4f, 3.6f, 0.4f), matWall);
            CreateSolidBox("BackWall_Header", env.transform, new Vector3(0f, 18.4f, -4.7f), new Vector3(3.2f, 0.6f, 0.4f), matWall);

            // Straight mock stairwell behind the doorway descending from (0, 15, -5) to (0, 8, -17)
            GameObject ramp = CreateSolidBox("MockStairRamp", env.transform, new Vector3(0f, 11.4f, -11.0f), new Vector3(3.2f, 0.4f, 13.8f), matWall);
            ramp.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            CreateSolidBox("StairWall_Left", env.transform, new Vector3(-1.8f, 13.5f, -11.0f), new Vector3(0.4f, 9.0f, 13.0f), matStone);
            CreateSolidBox("StairWall_Right", env.transform, new Vector3(1.8f, 13.5f, -11.0f), new Vector3(0.4f, 9.0f, 13.0f), matStone);
            CreateSolidBox("StairLanding_Top", env.transform, new Vector3(0f, 14.8f, -5.6f), new Vector3(3.2f, 0.4f, 2.2f), matWall);

            // TowerAnchors
            GameObject anchorsGo = new GameObject("TowerAnchors");
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 15.0f, 3.8f));
            anchors.RifleMount = CreateAnchor(anchorsGo.transform, "RifleMount", new Vector3(0f, 15.90f, 4.7f));
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 8.0f, -16.5f));
            anchors.StairTop = CreateAnchor(anchorsGo.transform, "StairTop", new Vector3(0f, 15.0f, -3.5f));
            anchors.BackApproach = CreateAnchor(anchorsGo.transform, "BackApproach", new Vector3(0f, 8.0f, -19.0f));
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(2.4f, 16.6f, 3.8f));

            // PlayerRig at Nest facing Rifle (+Z)
            PlayerRigRefs rigRefs = null;
            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
                rigRefs = rig.GetComponent<PlayerRigRefs>();
            }

            // Mounted Rifle at front parapet so player can verify hip clearance and turnaround draw
            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            if (riflePrefab != null)
            {
                GameObject rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, scene);
                rifle.name = "Rifle";
                rifle.transform.SetPositionAndRotation(anchors.RifleMount.position, anchors.RifleMount.rotation);
            }

            // Sidearm prefab in scene
            if (sidearmPrefab != null)
            {
                GameObject sidearm = (GameObject)PrefabUtility.InstantiatePrefab(sidearmPrefab, scene);
                sidearm.name = "Sidearm";
                sidearm.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                SidearmHolster h = sidearm.GetComponentInChildren<SidearmHolster>(true);
                if (h != null && rigRefs != null)
                {
                    SerializedObject hSo = new SerializedObject(h);
                    hSo.FindProperty("_playerRig").objectReferenceValue = rigRefs;
                    hSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Stairwell waypoints and climbing TestTargets behind the nest
            Transform wpGroup = new GameObject("StairWaypoints").transform;
            Transform[] waypoints =
            {
                CreateAnchor(wpGroup, "WP_Bottom", new Vector3(0f, 8.2f, -16.0f)),
                CreateAnchor(wpGroup, "WP_MidLower", new Vector3(0f, 10.8f, -11.5f)),
                CreateAnchor(wpGroup, "WP_MidUpper", new Vector3(0f, 13.4f, -7.2f)),
                CreateAnchor(wpGroup, "WP_Top", new Vector3(0f, 15.0f, -4.0f))
            };

            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                SpawnStairTarget(targetPrefab, scene, "TestTarget_StairWalker_A", waypoints, 0, new Vector3(0f, 8.2f, -16.0f), 1.3f);
                SpawnStairTarget(targetPrefab, scene, "TestTarget_StairWalker_B", waypoints, 2, new Vector3(0f, 12.1f, -9.2f), 1.3f);

                // Stationary target near top of stairwell for immediate turn-and-shoot check
                GameObject topTarget = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                topTarget.name = "TestTarget_StairTop_Static";
                topTarget.transform.SetPositionAndRotation(new Vector3(0.6f, 15.0f, -4.8f), Quaternion.identity);
            }

            GameObject dbgGo = new GameObject("SignalsDebugger");
            dbgGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static void SpawnStairTarget(
            GameObject targetPrefab,
            Scene scene,
            string name,
            Transform[] waypoints,
            int startIndex,
            Vector3 startPos,
            float speed)
        {
            GameObject target = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
            target.name = name;
            target.transform.SetPositionAndRotation(startPos, Quaternion.identity);

            MockStairTargetWalker walker = target.AddComponent<MockStairTargetWalker>();
            SerializedObject so = new SerializedObject(walker);
            SerializedProperty wpProp = so.FindProperty("_waypoints");
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                wpProp.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];
            }
            so.FindProperty("_speed").floatValue = speed;
            so.FindProperty("_startWaypointIndex").intValue = startIndex;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateVisualBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, int layer)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.layer = layer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return go;
        }

        private static GameObject CreateSolidBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return go;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static Material CreateOrUpdateLitMat(string path, Color color, float metallic, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateUnlitMat(string path, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
