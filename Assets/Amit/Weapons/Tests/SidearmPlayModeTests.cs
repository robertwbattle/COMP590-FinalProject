using System;
using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.Input;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BlindSpot.Weapons.Tests
{
    public class SidearmPlayModeTests
    {
        private const string SidearmPrefabPath = "Assets/Amit/Weapons/Prefabs/Sidearm.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";
        private const string SandboxScenePath = "Assets/Amit/Weapons/Scenes/WPN05_SidearmSandbox.unity";

        private GameObject _root;
        private PlayerRigRefs _rig;
        private SidearmController _sidearm;
        private SidearmHolster _holster;
        private FakeInteractable _gripInteractable;
        private FakeHand _rightHand;
        private FakeHand _leftHand;
        private GameObject _targetPrefab;
        private Scene? _loadedSandboxScene;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            Time.timeScale = 1f;
            _loadedSandboxScene = null;

            _root = new GameObject("SidearmTestRoot");

            // Synthetic PlayerRigRefs so simulator head tracking never interferes
            GameObject rigGo = new GameObject("SyntheticRig");
            rigGo.transform.SetParent(_root.transform, false);
            _rig = rigGo.AddComponent<PlayerRigRefs>();
            _rig.Root = rigGo.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            _rig.Head = headGo.transform;

#if UNITY_EDITOR
            GameObject sidearmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SidearmPrefabPath);
            _targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
#else
            GameObject sidearmPrefab = null;
            _targetPrefab = null;
#endif
            Assert.IsNotNull(sidearmPrefab, $"Expected Sidearm prefab at {SidearmPrefabPath}");
            Assert.IsNotNull(_targetPrefab, $"Expected TestTarget prefab at {TestTargetPrefabPath}");

            GameObject sidearmInstance = Object.Instantiate(sidearmPrefab, Vector3.zero, Quaternion.identity, _root.transform);
            _sidearm = sidearmInstance.GetComponent<SidearmController>();
            _holster = sidearmInstance.GetComponentInChildren<SidearmHolster>(true);
            Assert.IsNotNull(_sidearm, "SidearmController missing on Sidearm.prefab");
            Assert.IsNotNull(_holster, "SidearmHolster missing on Sidearm.prefab");

            _holster.SetPlayerRig(_rig);

            _gripInteractable = _sidearm.GripHandle.gameObject.AddComponent<FakeInteractable>();
            _sidearm.GripHandle.SetInteractables(new MonoBehaviour[] { _gripInteractable });

            _rightHand = CreateFakeHand("RightHand", Handedness.Right);
            _leftHand = CreateFakeHand("LeftHand", Handedness.Left);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }

            if (_loadedSandboxScene.HasValue && _loadedSandboxScene.Value.IsValid() && _loadedSandboxScene.Value.isLoaded)
            {
                Scene fallback = SceneManager.CreateScene("SidearmTestCleanupScene");
                SceneManager.SetActiveScene(fallback);
                SceneManager.UnloadSceneAsync(_loadedSandboxScene.Value);
            }

            _loadedSandboxScene = null;
            GameSignals.Reset();
        }

        private FakeHand CreateFakeHand(string name, Handedness handedness)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            FakeHand hand = go.AddComponent<FakeHand>();
            hand.Handedness = handedness;
            return hand;
        }

        [UnityTest]
        public IEnumerator Holster_FollowsWaistBelowHead_TurnsWithYaw_IgnoresPitch_AndSupportsLeftSide()
        {
            yield return null;

            // Default Right side at origin facing +Z
            Vector3 expectedRight = _rig.Head.position + new Vector3(_holster.SideOffset, _holster.VerticalOffsetFromHead, _holster.ForwardOffset);
            Assert.LessOrEqual(Vector3.Distance(_holster.transform.position, expectedRight), 0.01f,
                "Holster must sit at right hip below Head.");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _holster.transform.eulerAngles.y), 0.5f);

            // Pitch head down 45 deg and turn 180 deg (looking back at stairwell) + move rig
            _rig.Root.position = new Vector3(4f, 15f, -2f);
            _rig.Head.localRotation = Quaternion.Euler(45f, 180f, 15f);
            yield return null;

            Quaternion yaw180 = Quaternion.Euler(0f, 180f, 0f);
            Vector3 expectedTurned = _rig.Head.position + yaw180 * new Vector3(_holster.SideOffset, _holster.VerticalOffsetFromHead, _holster.ForwardOffset);
            Assert.LessOrEqual(Vector3.Distance(_holster.transform.position, expectedTurned), 0.01f,
                "Holster must stay at waist when rig moves and head turns 180 deg.");
            Assert.AreEqual(0f, Mathf.DeltaAngle(180f, _holster.transform.eulerAngles.y), 0.5f,
                "Holster yaw must match Head horizontal yaw.");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _holster.transform.eulerAngles.x), 0.5f,
                "Holster must ignore head pitch.");

            // Switch to Left side
            _holster.HolsterSide = HolsterSide.Left;
            yield return null;

            Vector3 expectedLeft = _rig.Head.position + yaw180 * new Vector3(-_holster.SideOffset, _holster.VerticalOffsetFromHead, _holster.ForwardOffset);
            Assert.LessOrEqual(Vector3.Distance(_holster.transform.position, expectedLeft), 0.01f,
                "Setting HolsterSide = Left must move holster to left hip.");
        }

        [UnityTest]
        public IEnumerator DrawAndRelease_WorksWithRightAndLeftHand_AndDroneModeForcesHolster()
        {
            yield return null;
            Assert.IsTrue(_sidearm.IsHolstered);
            Assert.LessOrEqual(Vector3.Distance(_sidearm.PistolRoot.position, _holster.HolsterSocket.position), 0.01f);

            // Draw with Right hand
            _rightHand.transform.position = new Vector3(0.3f, 1.4f, 0.5f);
            _rightHand.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            _gripInteractable.SetSelector(_rightHand);
            yield return null;

            Assert.IsTrue(_sidearm.IsHeld, "Right hand grip must draw sidearm.");
            Assert.Greater(Vector3.Distance(_sidearm.PistolRoot.position, _holster.HolsterSocket.position), 0.25f,
                "Drawn pistol must move from holster to hand.");

            // Release -> immediately returns to holster
            _gripInteractable.SetSelector(null);
            yield return null;

            Assert.IsTrue(_sidearm.IsHolstered, "Releasing grip must return pistol to holster.");
            Assert.LessOrEqual(Vector3.Distance(_sidearm.PistolRoot.position, _holster.HolsterSocket.position), 0.01f);

            // Draw with Left hand
            _leftHand.transform.position = new Vector3(-0.3f, 1.4f, 0.5f);
            _leftHand.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            _gripInteractable.SetSelector(_leftHand);
            yield return null;

            Assert.IsTrue(_sidearm.IsHeld, "Left hand grip must draw sidearm.");

            // Drone mode switch forces holster even if selector has not yet cleared
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            yield return null;

            Assert.IsTrue(_sidearm.IsHolstered, "Switching to Drone mode must return sidearm to holster.");
            Assert.LessOrEqual(Vector3.Distance(_sidearm.PistolRoot.position, _holster.HolsterSocket.position), 0.01f);

            // Return to Tower mode and release selector cleanly
            _gripInteractable.SetSelector(null);
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            yield return null;
            Assert.IsTrue(_sidearm.IsHolstered);
        }

        [UnityTest]
        public IEnumerator Firing_TwoBodyHitsOrOneHeadshotKillsTestTarget_ReportsSidearm_Respects30mAndIgnoresPlayerDrone()
        {
            yield return null;

            // Draw with right hand aimed straight +Z
            _rightHand.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 0f), Quaternion.identity);
            _gripInteractable.SetSelector(_rightHand);
            yield return null;

            List<KillInfo> kills = new List<KillInfo>();
            GameSignals.EnemyKilled += k => kills.Add(k);

            // Place Player-layer and Drone-layer blockers directly in front of muzzle to prove hitscan ignores both
            int playerLayer = LayerMask.NameToLayer("Player");
            int droneLayer = LayerMask.NameToLayer("Drone");

            GameObject playerBlocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            playerBlocker.transform.SetParent(_root.transform, false);
            playerBlocker.transform.position = _sidearm.Muzzle.position + Vector3.forward * 2f;
            playerBlocker.layer = playerLayer;

            GameObject droneBlocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            droneBlocker.transform.SetParent(_root.transform, false);
            droneBlocker.transform.position = _sidearm.Muzzle.position + Vector3.forward * 4f;
            droneBlocker.layer = droneLayer;

            // Target 1: body shot target at 12 m (2 hits kill: 50 + 50 = 100)
            GameObject bodyTargetGo = Object.Instantiate(_targetPrefab, new Vector3(0f, 0.5f, 12f), Quaternion.identity, _root.transform);
            TestTarget bodyTarget = bodyTargetGo.GetComponent<TestTarget>();
            Assert.IsNotNull(bodyTarget);

            // Align muzzle squarely at Body HitZone center
            HitZone bodyZone = FindZone(bodyTargetGo, HitZoneType.Body);
            Assert.IsNotNull(bodyZone);
            AimHandAt(bodyZone.GetComponent<Collider>().bounds.center);
            yield return null;

            Assert.IsTrue(_sidearm.TryFire(), "First body shot should fire.");
            Assert.IsTrue(bodyTarget.IsAlive, "One 50-damage body shot must not kill a 100-HP target.");
            Assert.AreEqual(50f, bodyTarget.CurrentHealth, 0.01f);

            Assert.IsTrue(_sidearm.TryFire(), "Second body shot should fire.");
            Assert.IsFalse(bodyTarget.IsAlive, "Two 50-damage body shots must kill the target.");
            Assert.AreEqual(1, kills.Count);
            Assert.AreEqual(WeaponType.Sidearm, kills[0].Weapon, "Kill must report Weapon = Sidearm.");
            Assert.IsFalse(kills[0].Headshot);

            Object.DestroyImmediate(bodyTargetGo);

            // Target 2: headshot target at 15 m (1 headshot = 50 * 2 = 100 kills immediately)
            GameObject headTargetGo = Object.Instantiate(_targetPrefab, new Vector3(0f, 0.5f, 15f), Quaternion.identity, _root.transform);
            TestTarget headTarget = headTargetGo.GetComponent<TestTarget>();
            HitZone headZone = FindZone(headTargetGo, HitZoneType.Head);
            Assert.IsNotNull(headZone);
            AimHandAt(headZone.GetComponent<Collider>().bounds.center);
            yield return null;

            kills.Clear();
            Assert.IsTrue(_sidearm.TryFire(), "Headshot should fire.");
            Assert.IsFalse(headTarget.IsAlive, "One headshot must kill the target.");
            Assert.AreEqual(1, kills.Count);
            Assert.AreEqual(WeaponType.Sidearm, kills[0].Weapon);
            Assert.IsTrue(kills[0].Headshot);

            Object.DestroyImmediate(headTargetGo);

            // Target 3: out of 30 m range (at 35 m) must NOT be hit
            GameObject farTargetGo = Object.Instantiate(_targetPrefab, new Vector3(0f, 0.5f, 35f), Quaternion.identity, _root.transform);
            TestTarget farTarget = farTargetGo.GetComponent<TestTarget>();
            HitZone farBody = FindZone(farTargetGo, HitZoneType.Body);
            AimHandAt(farBody.GetComponent<Collider>().bounds.center);
            yield return null;

            ShotResult farShot = _sidearm.Fire();
            Assert.IsFalse(farShot.Hit, "Sidearm hitscan must stop at 30 m range.");
            Assert.IsTrue(farTarget.IsAlive);
        }

        [UnityTest]
        public IEnumerator Magazine8Rounds_DryClickWhenEmpty_Reload1Point5sViaPrimaryButton_UnlimitedMags()
        {
            yield return null;

            _leftHand.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 0f), Quaternion.identity);
            _gripInteractable.SetSelector(_leftHand);
            yield return null;

            Assert.AreEqual(8, _sidearm.MagazineCapacity);
            Assert.AreEqual(8, _sidearm.CurrentAmmo);

            // Fire all 8 rounds via index trigger rising edges
            for (int i = 0; i < 8; i++)
            {
                _leftHand.SetButton(ControllerButtonUsage.TriggerButton, true);
                yield return null;
                _leftHand.SetButton(ControllerButtonUsage.TriggerButton, false);
                yield return null;
            }

            Assert.AreEqual(0, _sidearm.CurrentAmmo, "All 8 rounds should be spent.");
            Assert.IsFalse(_sidearm.TryFire(), "9th shot must fail (dry click) when magazine is empty.");

            // Press PrimaryButton (X on left hand) to start 1.5 s reload
            bool reloadDone = false;
            _sidearm.ReloadCompleted += () => reloadDone = true;

            _leftHand.SetButton(ControllerButtonUsage.PrimaryButton, true);
            yield return null;
            _leftHand.SetButton(ControllerButtonUsage.PrimaryButton, false);

            Assert.IsTrue(_sidearm.IsReloading, "PrimaryButton on holding hand must start reload.");
            Assert.IsFalse(_sidearm.TryFire(), "Cannot fire while reloading.");

            // Wait 0.6 s -> still reloading
            Time.timeScale = 2f;
            float start = Time.time;
            while (Time.time - start < 0.6f)
            {
                yield return null;
            }
            Assert.IsTrue(_sidearm.IsReloading, "Reload must not complete before 1.5 s.");

            // Wait past 1.5 s -> completes with 8 rounds
            while (Time.time - start < 1.65f)
            {
                yield return null;
            }
            Time.timeScale = 1f;

            Assert.IsFalse(_sidearm.IsReloading, "Reload should complete after 1.5 s.");
            Assert.IsTrue(reloadDone);
            Assert.AreEqual(8, _sidearm.CurrentAmmo, "Reload must refill full 8-round magazine.");

            // Prove unlimited spare magazines: spend 1 and reload again
            Assert.IsTrue(_sidearm.TryFire());
            Assert.AreEqual(7, _sidearm.CurrentAmmo);
            Assert.IsTrue(_sidearm.StartReload(), "Second reload must start cleanly (unlimited spare magazines).");
        }

        [UnityTest]
        public IEnumerator SidearmSandbox_LoadsWithRifleClearanceAndMockStairsTargetsBehindNest()
        {
            // Destroy synthetic rig first before loading sandbox
            Object.DestroyImmediate(_root);
            _root = null;

#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#endif
            Scene active = SceneManager.GetActiveScene();
            _loadedSandboxScene = active;
            Assert.AreEqual("WPN05_SidearmSandbox", active.name);

            yield return null;

            SidearmController sidearm = Object.FindFirstObjectByType<SidearmController>();
            MountedRifle rifle = Object.FindFirstObjectByType<MountedRifle>();
            TowerAnchors anchors = Object.FindFirstObjectByType<TowerAnchors>();
            MockStairTargetWalker[] walkers = Object.FindObjectsByType<MockStairTargetWalker>(FindObjectsSortMode.None);

            Assert.IsNotNull(sidearm, "Sandbox must contain Sidearm.");
            Assert.IsNotNull(rifle, "Sandbox must contain Rifle.");
            Assert.IsNotNull(anchors, "Sandbox must contain TowerAnchors.");
            Assert.GreaterOrEqual(walkers.Length, 2, "Sandbox must have TestTargets walking up the mock stairs.");

            // Holster must be well clear of the mounted rifle (> 0.5 m separation)
            float clearance = Vector3.Distance(sidearm.Holster.transform.position, rifle.transform.position);
            Assert.Greater(clearance, 0.5f,
                $"Holster must stay clear of the mounted rifle while standing at Nest (clearance = {clearance:F2} m).");
        }

        private void AimHandAt(Vector3 worldPoint)
        {
            Vector3 dir = (worldPoint - _rightHand.transform.position).normalized;
            _rightHand.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            // Let LateUpdate place PistolRoot, then refine aim from exact muzzle position
            _sidearm.PistolRoot.SetPositionAndRotation(_rightHand.transform.position, _rightHand.transform.rotation);
            Vector3 muzzleDir = (worldPoint - _sidearm.Muzzle.position).normalized;
            _rightHand.transform.rotation = Quaternion.LookRotation(muzzleDir, Vector3.up);
        }

        private static HitZone FindZone(GameObject targetGo, HitZoneType zoneType)
        {
            foreach (HitZone z in targetGo.GetComponentsInChildren<HitZone>(true))
            {
                if (z.Zone == zoneType) return z;
            }
            return null;
        }

        private class FakeInteractable : MonoBehaviour, IInteractableView
        {
            private readonly List<IInteractorView> _selecting = new List<IInteractorView>();

            public void SetSelector(IInteractorView interactor)
            {
                _selecting.Clear();
                if (interactor != null) _selecting.Add(interactor);
            }

            public object Data => null;
            public InteractableState State => _selecting.Count > 0 ? InteractableState.Select : InteractableState.Normal;
            public int MaxInteractors => 1;
            public int MaxSelectingInteractors => 1;
            public IEnumerable<IInteractorView> InteractorViews => _selecting;
            public IEnumerable<IInteractorView> SelectingInteractorViews => _selecting;
            public event Action<InteractableStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewRemoved { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewRemoved { add { } remove { } }
        }

        private class FakeHand : MonoBehaviour, IInteractorView, IController
        {
            private ControllerButtonUsage _activeButtons;

            public Handedness Handedness { get; set; } = Handedness.Right;
            public float Scale => 1f;
            public bool IsConnected => true;
            public bool IsPoseValid => true;
            public ControllerInput ControllerInput => default;

            public int Identifier => GetHashCode();
            public object Data => null;
            public bool HasCandidate => false;
            public object CandidateProperties => null;
            public bool HasInteractable => true;
            public bool HasSelectedInteractable => true;
            public InteractorState State => InteractorState.Select;

            public event Action WhenUpdated { add { } remove { } }
            public event Action<InteractorStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action WhenPreprocessed { add { } remove { } }
            public event Action WhenProcessed { add { } remove { } }
            public event Action WhenPostprocessed { add { } remove { } }

            public void SetButton(ControllerButtonUsage usage, bool pressed)
            {
                if (pressed) _activeButtons |= usage;
                else _activeButtons &= ~usage;
            }

            public bool TryGetPose(out Pose pose)
            {
                pose = new Pose(transform.position, transform.rotation);
                return true;
            }

            public bool TryGetPointerPose(out Pose pose) => TryGetPose(out pose);
            public bool IsButtonUsageAnyActive(ControllerButtonUsage buttonUsage) => (_activeButtons & buttonUsage) != 0;
            public bool IsButtonUsageAllActive(ControllerButtonUsage buttonUsage) => (_activeButtons & buttonUsage) == buttonUsage;
        }
    }
}
