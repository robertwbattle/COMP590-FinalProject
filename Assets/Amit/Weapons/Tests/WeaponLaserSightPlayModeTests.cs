using System;
using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BlindSpot.Weapons.Tests
{
    public class WeaponLaserSightPlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string SidearmPrefabPath = "Assets/Amit/Weapons/Prefabs/Sidearm.prefab";
        private const string TestTargetPath = "Assets/Shared/Testing/TestTarget.prefab";

        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            Time.timeScale = 1f;
            _root = new GameObject("WeaponLaserTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }

            GameSignals.Reset();
        }

        [UnityTest]
        public IEnumerator RifleLaser_VisibleInTowerMode_ExactHitParityAcrossAnglesAndRecoil_HiddenInDroneMode()
        {
            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            Assert.IsNotNull(riflePrefab, "Rifle prefab missing.");

            GameObject rifleGo = Object.Instantiate(riflePrefab, new Vector3(0f, 1.1f, 0f), Quaternion.identity, _root.transform);
            MountedRifle rifle = rifleGo.GetComponent<MountedRifle>();
            WeaponLaserSight laser = rifleGo.GetComponentInChildren<WeaponLaserSight>(true);

            Assert.IsNotNull(rifle, "MountedRifle missing on Rifle.prefab.");
            Assert.IsNotNull(laser, "WeaponLaserSight missing on Rifle.prefab.");
            Assert.IsNotNull(laser.Beam, "Laser LineRenderer missing on Rifle.prefab.");
            Assert.IsNotNull(laser.Dot, "LaserDot missing on Rifle.prefab.");
            Assert.IsNotNull(laser.DotRenderer, "LaserDot Renderer missing on Rifle.prefab.");
            Assert.AreEqual(2, laser.Beam.gameObject.layer, "Laser beam must be on Ignore Raycast layer.");
            Assert.AreEqual(2, laser.Dot.gameObject.layer, "Laser dot must be on Ignore Raycast layer.");
            Assert.IsNull(laser.Dot.GetComponent<Collider>(), "Laser dot must have no collider.");

            // Place a wide backdrop wall and a TestTarget at distinct angles/distances
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(_root.transform, false);
            wall.transform.position = new Vector3(0f, 2f, 45f);
            wall.transform.localScale = new Vector3(60f, 20f, 0.5f);

            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPath);
            Assert.IsNotNull(targetPrefab);
            TestTarget target = Object.Instantiate(targetPrefab, new Vector3(6f, 0f, 22f), Quaternion.identity, _root.transform)
                .GetComponent<TestTarget>();

            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.IsTrue(laser.IsLaserVisible, "Sniper laser must be visible in Tower mode.");
            Assert.IsTrue(laser.Beam.enabled, "Sniper laser beam must be enabled in Tower mode.");

            // Verify exact laser-to-shot hit parity across multiple yaw/pitch angles (including during active recoil)
            (float yaw, float pitch)[] testAngles =
            {
                (0f, 0f),
                (-18f, 4f),
                (14f, -3f),
                (25f, 6f),
            };

            foreach (var (yaw, pitch) in testAngles)
            {
                rifle.SetAim(yaw, pitch);
                yield return null;

                Assert.IsTrue(laser.HasHit, $"Laser should hit wall at yaw={yaw}, pitch={pitch}.");
                Assert.IsTrue(laser.DotRenderer.enabled, "Laser dot must be enabled when hitting a surface.");

                Vector3 laserPoint = laser.CurrentEndPoint;
                Collider laserCollider = laser.CurrentHitCollider;

                ShotResult shot = rifle.Fire();
                Assert.IsTrue(shot.Hit, $"Rifle shot must hit at yaw={yaw}, pitch={pitch}.");
                Assert.AreSame(laserCollider, shot.Collider,
                    $"Rifle shot must hit the exact collider marked by the laser (yaw={yaw}, pitch={pitch}).");
                Assert.Less(Vector3.Distance(laserPoint, shot.Point), 0.005f,
                    $"Rifle shot must hit the exact point marked by the laser (laser={laserPoint}, shot={shot.Point}).");

                // Immediately after firing (while visual recoil is active), laser must stay locked on exact rest shot point
                laser.RefreshLaser();
                Assert.Less(Vector3.Distance(laser.CurrentEndPoint, shot.Point), 0.005f,
                    "Laser must remain aligned with rest-pose shot ray during visual recoil.");
            }

            // Aim laser directly onto the TestTarget head/body and verify shot kills the exact target
            Vector3 targetHead = target.transform.position + Vector3.up * 1.62f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 localDir = rifle.transform.InverseTransformDirection(targetHead - rifle.Muzzle.position);
                MountedRifle.DirectionToAim(localDir, out float y, out float p);
                rifle.SetAim(y, p);
            }

            yield return null;
            Assert.IsTrue(laser.HasHit);
            HitZone laserZone = laser.CurrentHitCollider != null ? laser.CurrentHitCollider.GetComponent<HitZone>() : null;
            Assert.IsNotNull(laserZone, "Laser should land on the TestTarget HitZone.");
            Vector3 headLaserPoint = laser.CurrentEndPoint;

            ShotResult headShot = rifle.Fire();
            Assert.IsTrue(headShot.Hit);
            Assert.AreSame(laserZone, headShot.Zone, "Sniper must hit the exact HitZone the laser dot is on.");
            Assert.Less(Vector3.Distance(headLaserPoint, headShot.Point), 0.005f);
            Assert.IsFalse(target.IsAlive, "Sniper shot where laser dot sat must kill the target.");

            // Switching to Drone mode hides the sniper laser; returning to Tower mode restores it
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            yield return null;
            Assert.IsFalse(laser.IsLaserVisible, "Sniper laser must hide in Drone mode.");
            Assert.IsFalse(laser.Beam.enabled);
            Assert.IsFalse(laser.DotRenderer.enabled);

            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            yield return null;
            Assert.IsTrue(laser.IsLaserVisible, "Sniper laser must reappear in Tower mode.");
            Assert.IsTrue(laser.Beam.enabled);
        }

        [UnityTest]
        public IEnumerator SidearmLaser_HiddenWhenHolstered_VisibleWhenHeld_ExactHitParity_HiddenInDroneMode()
        {
            GameObject rigGo = new GameObject("SyntheticRig");
            rigGo.transform.SetParent(_root.transform, false);
            PlayerRigRefs rig = rigGo.AddComponent<PlayerRigRefs>();
            rig.Root = rigGo.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            rig.Head = headGo.transform;

            GameObject sidearmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SidearmPrefabPath);
            Assert.IsNotNull(sidearmPrefab, "Sidearm prefab missing.");

            GameObject sidearmGo = Object.Instantiate(sidearmPrefab, Vector3.zero, Quaternion.identity, _root.transform);
            SidearmController sidearm = sidearmGo.GetComponent<SidearmController>();
            SidearmHolster holster = sidearmGo.GetComponentInChildren<SidearmHolster>(true);
            WeaponLaserSight laser = sidearmGo.GetComponentInChildren<WeaponLaserSight>(true);

            Assert.IsNotNull(sidearm, "SidearmController missing on Sidearm.prefab.");
            Assert.IsNotNull(laser, "WeaponLaserSight missing on Sidearm.prefab.");
            Assert.IsNotNull(laser.Beam, "Laser LineRenderer missing on Sidearm.prefab.");
            Assert.IsNotNull(laser.Dot, "LaserDot missing on Sidearm.prefab.");
            Assert.IsTrue(laser.RequireHeld, "Sidearm laser should only appear while held.");
            Assert.AreEqual(2, laser.Beam.gameObject.layer, "Sidearm laser beam must be on Ignore Raycast layer.");
            Assert.AreEqual(2, laser.Dot.gameObject.layer, "Sidearm laser dot must be on Ignore Raycast layer.");

            holster.SetPlayerRig(rig);

            FakeInteractable gripInteractable = sidearm.GripHandle.gameObject.AddComponent<FakeInteractable>();
            sidearm.GripHandle.SetInteractables(new MonoBehaviour[] { gripInteractable });

            GameObject handGo = new GameObject("RightHand");
            handGo.transform.SetParent(_root.transform, false);
            handGo.transform.position = new Vector3(0.25f, 1.35f, 0.35f);
            handGo.transform.rotation = Quaternion.identity;
            FakeHand hand = handGo.AddComponent<FakeHand>();

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(_root.transform, false);
            wall.transform.position = new Vector3(0f, 1.5f, 12f);
            wall.transform.localScale = new Vector3(20f, 10f, 0.4f);

            yield return new WaitForFixedUpdate();
            yield return null;

            // Holstered -> laser must be hidden
            Assert.IsFalse(sidearm.IsHeld);
            Assert.IsFalse(laser.IsLaserVisible, "Sidearm laser must be hidden while holstered.");
            Assert.IsFalse(laser.Beam.enabled);
            Assert.IsFalse(laser.DotRenderer.enabled);

            // Grab the pistol -> laser turns on and matches Fire() hit spot across angles
            gripInteractable.SetSelector(hand);
            yield return null;
            yield return null;

            Assert.IsTrue(sidearm.IsHeld);
            Assert.IsTrue(laser.IsLaserVisible, "Sidearm laser must be visible when held in Tower mode.");
            Assert.IsTrue(laser.Beam.enabled);

            Quaternion[] handRotations =
            {
                Quaternion.Euler(0f, 0f, 0f),
                Quaternion.Euler(-5f, 12f, 0f),
                Quaternion.Euler(6f, -15f, 0f),
            };

            foreach (Quaternion rot in handRotations)
            {
                handGo.transform.rotation = rot;
                yield return null;

                Assert.IsTrue(laser.HasHit, $"Sidearm laser should hit wall at rot={rot.eulerAngles}.");
                Assert.IsTrue(laser.DotRenderer.enabled);

                Vector3 laserPoint = laser.CurrentEndPoint;
                Collider laserCollider = laser.CurrentHitCollider;

                ShotResult shot = sidearm.Fire();
                Assert.IsTrue(shot.Hit, "Sidearm shot must hit the wall.");
                Assert.AreSame(laserCollider, shot.Collider, "Sidearm shot must hit the exact collider marked by the laser.");
                Assert.Less(Vector3.Distance(laserPoint, shot.Point), 0.005f,
                    $"Sidearm shot must hit the exact laser point (laser={laserPoint}, shot={shot.Point}).");
            }

            // Drone mode hides the sidearm laser
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            yield return null;
            Assert.IsFalse(laser.IsLaserVisible, "Sidearm laser must hide in Drone mode.");
            Assert.IsFalse(laser.Beam.enabled);
            Assert.IsFalse(laser.DotRenderer.enabled);

            // Releasing pistol in Tower mode keeps laser hidden until held again
            gripInteractable.SetSelector(null);
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            yield return null;
            Assert.IsFalse(laser.IsLaserVisible, "Holstered sidearm laser must stay hidden after returning to Tower mode.");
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
            public Handedness Handedness => Handedness.Right;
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
            public event Action WhenPreprocessed { add { } remove { } }
            public event Action WhenProcessed { add { } remove { } }
            public event Action WhenPostprocessed { add { } remove { } }
            public event Action<InteractorStateChangeArgs> WhenStateChanged { add { } remove { } }

            public bool IsButtonUsageAnyActive(ControllerButtonUsage buttonUsage) => false;
            public bool IsButtonUsageAllActive(ControllerButtonUsage buttonUsage) => false;
            public bool TryGetPose(out Pose pose)
            {
                pose = new Pose(transform.position, transform.rotation);
                return true;
            }

            public bool TryGetPointerPose(out Pose pose)
            {
                pose = new Pose(transform.position, transform.rotation);
                return true;
            }
        }
    }
}
