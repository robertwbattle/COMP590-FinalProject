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
    public class ShellCasingsPlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";

        private GameObject root;
        private GameObject floorGo;
        private MountedRifle rifle;
        private RifleAction action;
        private ShellCasingPool pool;
        private FakeInteractable gripInteractable;
        private FakeHand rightHand;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            root = new GameObject("ShellCasingsTestRoot");

            floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floorGo.name = "TestNestFloor";
            floorGo.transform.SetParent(root.transform, false);
            floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            floorGo.transform.localScale = new Vector3(20f, 0.5f, 20f);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            Assert.IsNotNull(prefab, "Rifle.prefab missing at " + RiflePrefabPath);

            GameObject instance = Object.Instantiate(prefab, new Vector3(0f, 1.1f, 0f), Quaternion.identity, root.transform);
            rifle = instance.GetComponent<MountedRifle>();
            action = instance.GetComponent<RifleAction>();
            pool = instance.GetComponent<ShellCasingPool>();

            Assert.IsNotNull(rifle);
            Assert.IsNotNull(action);
            Assert.IsNotNull(pool, "ShellCasingPool must be wired onto Rifle.prefab.");

            gripInteractable = rifle.Grip.gameObject.AddComponent<FakeInteractable>();
            rifle.Grip.SetInteractables(new MonoBehaviour[] { gripInteractable });

            GameObject handGo = new GameObject("FakeRightHand");
            handGo.transform.SetParent(root.transform, false);
            handGo.transform.position = rifle.Grip.transform.position;
            rightHand = handGo.AddComponent<FakeHand>();
            rightHand.Handedness = Handedness.Right;
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            GameSignals.Reset();
        }

        private IEnumerator HoldGrip()
        {
            rightHand.transform.position = rifle.Grip.transform.position;
            gripInteractable.SetSelector(rightHand);
            yield return null;
            Assert.IsTrue(rifle.Grip.IsHeld, "Grip should be held by fake hand.");
        }

        [UnityTest]
        public IEnumerator EjectCount_MatchesShotsFired_AndEmptyBoltPullEjectsNothing()
        {
            yield return HoldGrip();

            Assert.AreEqual(0, pool.TotalEjectedCount);
            Assert.AreEqual(0, pool.ActiveCasingCount);

            for (int shot = 1; shot <= 5; shot++)
            {
                Assert.IsTrue(rifle.TryFire(), $"Shot {shot} should fire.");
                action.CycleBolt();
                Assert.AreEqual(shot, pool.SpentEjectedCount, $"Spent eject count should match shot {shot}.");
                Assert.AreEqual(shot, pool.TotalEjectedCount);
                Assert.AreEqual(shot, pool.ActiveCasingCount);
            }

            // Chamber and magazine are now empty; working the bolt should eject nothing
            for (int i = 0; i < 3; i++)
            {
                action.CycleBolt();
            }

            Assert.AreEqual(5, pool.SpentEjectedCount, "Empty bolt pulls must not increment spent eject count.");
            Assert.AreEqual(5, pool.TotalEjectedCount, "Empty bolt pulls must eject nothing.");
            Assert.AreEqual(5, pool.ActiveCasingCount);
        }

        [UnityTest]
        public IEnumerator PoolCap_HoldsAtTwenty_RecyclesOldest_AndClearsOnRunStarted()
        {
            yield return HoldGrip();

            Assert.AreEqual(20, pool.MaxFloorCasings, "Default floor casing cap should be 20.");

            ShellCasing firstCasing = null;
            int shots = 0;

            while (shots < 25)
            {
                if (!action.CanFire)
                {
                    if (action.MagazineCount == 0 && action.Chamber == ChamberState.Empty)
                    {
                        action.TryDropMagazine();
                        action.TryInsertMagazine(action.MagazineCapacity);
                        action.CycleBolt();
                    }
                    else
                    {
                        action.CycleBolt();
                    }
                }

                Assert.IsTrue(rifle.TryFire(), $"Shot {shots + 1} should fire.");
                shots++;
                action.CycleBolt();

                if (shots == 1)
                {
                    firstCasing = pool.ActiveCasings[0];
                    Assert.IsNotNull(firstCasing);
                }

                Assert.LessOrEqual(pool.ActiveCasingCount, 20, "Active floor casings must never exceed cap of 20.");
            }

            Assert.AreEqual(25, pool.SpentEjectedCount);
            Assert.AreEqual(20, pool.ActiveCasingCount, "Floor casing count must hold at 20.");
            Assert.AreEqual(5, pool.RecycledCount, "Shots 21..25 should recycle the 5 oldest casings.");
            Assert.LessOrEqual(pool.TotalInstantiatedCount, 20, "Pool must not instantiate more than 20 casings.");

            // Oldest casing should have been recycled (moved to near the tail of active list, no longer index 0)
            Assert.AreNotSame(firstCasing, pool.ActiveCasings[0], "Oldest casing should be recycled rather than staying oldest.");

            // RunStarted clears every casing off the floor
            GameSignals.RaiseRunStarted();
            Assert.AreEqual(0, pool.ActiveCasingCount, "RunStarted must clear all active casings.");
            Assert.IsFalse(firstCasing.gameObject.activeSelf, "Cleared casings must be deactivated.");
        }

        [UnityTest]
        public IEnumerator Casing_BouncesWithWeaponsClink_StopsSimulatingAtRest_AndUsesIgnoreRaycastLayer()
        {
            yield return HoldGrip();

            Assert.IsNotNull(pool.WeaponsMixerGroup, "ShellCasingPool must route audio to Weapons mixer group.");
            Assert.AreEqual("Weapons", pool.WeaponsMixerGroup.name);
            Assert.IsNotNull(pool.ClinkClip, "CasingClink clip must be wired onto ShellCasingPool.");

            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(rifle.TryFire());
                action.CycleBolt();
            }

            int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            int playerMask = LayerMask.GetMask("Player");

            for (int i = 0; i < pool.ActiveCasings.Count; i++)
            {
                ShellCasing c = pool.ActiveCasings[i];
                Assert.AreEqual(ignoreRaycastLayer, c.gameObject.layer, "Casings must use Ignore Raycast layer.");
                Assert.AreNotEqual(0, c.CasingCollider.excludeLayers.value & playerMask, "Casings must exclude Player layer.");
                Assert.IsFalse(c.IsAtRest, "Freshly ejected casing should be simulating physics.");
            }

            // Simulate up to 4.5 s until all 3 casings have bounced and come to rest
            float waited = 0f;
            while (waited < 4.5f)
            {
                bool allAtRest = true;
                for (int i = 0; i < pool.ActiveCasings.Count; i++)
                {
                    if (!pool.ActiveCasings[i].IsAtRest)
                    {
                        allAtRest = false;
                        break;
                    }
                }

                if (allAtRest)
                {
                    break;
                }

                yield return new WaitForFixedUpdate();
                waited += Time.fixedDeltaTime;
            }

            Assert.GreaterOrEqual(pool.TotalClinksPlayed, 3, "Each bouncing casing should play at least one metallic clink.");
            Assert.GreaterOrEqual(pool.LastClinkPitch, 0.85f);
            Assert.LessOrEqual(pool.LastClinkPitch, 1.20f);

            for (int i = 0; i < pool.ActiveCasings.Count; i++)
            {
                ShellCasing c = pool.ActiveCasings[i];
                Assert.IsTrue(c.gameObject.activeSelf, "Resting casings must remain visible on the floor.");
                Assert.IsTrue(c.IsAtRest, "Casing must stop simulating once at rest.");
                Assert.IsTrue(c.Body.isKinematic, "Resting casing Rigidbody must be kinematic.");
                Assert.IsFalse(c.CasingCollider.enabled, "Resting casing Collider must be disabled so it never blocks grabbing.");
            }
        }

        private class FakeInteractable : MonoBehaviour, IInteractableView
        {
            private readonly List<IInteractorView> selecting = new List<IInteractorView>();

            public void SetSelector(IInteractorView interactor)
            {
                selecting.Clear();
                if (interactor != null) selecting.Add(interactor);
            }

            public object Data => null;
            public InteractableState State => selecting.Count > 0 ? InteractableState.Select : InteractableState.Normal;
            public int MaxInteractors => 1;
            public int MaxSelectingInteractors => 1;
            public IEnumerable<IInteractorView> InteractorViews => selecting;
            public IEnumerable<IInteractorView> SelectingInteractorViews => selecting;
            public event Action<InteractableStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewRemoved { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewRemoved { add { } remove { } }
        }

        private class FakeHand : MonoBehaviour, IInteractorView, IController
        {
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

            public bool TryGetPose(out Pose pose)
            {
                pose = new Pose(transform.position, transform.rotation);
                return true;
            }

            public bool TryGetPointerPose(out Pose pose) => TryGetPose(out pose);
            public bool IsButtonUsageAnyActive(ControllerButtonUsage buttonUsage) => false;
            public bool IsButtonUsageAllActive(ControllerButtonUsage buttonUsage) => false;
        }
    }
}
