using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BlindSpot.Weapons.Tests
{
    public class RifleActionPlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";

        private GameObject _root;
        private MountedRifle _rifle;
        private RifleAction _action;
        private AmmoDisplay _ammoDisplay;
        private TextMesh _ammoText;
        private FakeInteractable _gripInteractable;
        private FakeInteractable _boltInteractable;
        private FakeHand _rightHand;
        private FakeHand _leftHand;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("RifleActionTestRoot");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            Assert.IsNotNull(prefab, "Rifle prefab missing");

            var instance = Object.Instantiate(prefab, new Vector3(0f, 1.1f, 0f), Quaternion.identity, _root.transform);
            _rifle = instance.GetComponent<MountedRifle>();
            _action = instance.GetComponent<RifleAction>();
            _ammoDisplay = instance.GetComponentInChildren<AmmoDisplay>(true);
            _ammoText = _ammoDisplay != null ? _ammoDisplay.GetComponent<TextMesh>() : null;

            Assert.IsNotNull(_rifle, "MountedRifle missing on Rifle prefab");
            Assert.IsNotNull(_action, "RifleAction missing on Rifle prefab");
            Assert.IsNotNull(_ammoDisplay, "AmmoDisplay missing on Rifle prefab");
            Assert.IsNotNull(_ammoText, "AmmoDisplay TextMesh missing on Rifle prefab");

            _gripInteractable = _rifle.Grip.gameObject.AddComponent<FakeInteractable>();
            _rifle.Grip.SetInteractables(new MonoBehaviour[] { _gripInteractable });

            var boltHandle = _rifle.transform.Find("Pivot/BoltSlide/BoltHandle")?.GetComponent<RifleHandle>();
            Assert.IsNotNull(boltHandle, "BoltHandle missing on Rifle prefab");
            _boltInteractable = boltHandle.gameObject.AddComponent<FakeInteractable>();
            boltHandle.SetInteractables(new MonoBehaviour[] { _boltInteractable });

            _rightHand = CreateFakeHand("RightHand", Handedness.Right, _rifle.Grip.transform.position);
            _leftHand = CreateFakeHand("LeftHand", Handedness.Left, boltHandle.transform.position);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (rb.name == "SpentCase" || rb.name == "LiveRound" || rb.name == "DroppedMagazine")
                {
                    Object.Destroy(rb.gameObject);
                }
            }

            Object.Destroy(_root);
        }

        private FakeHand CreateFakeHand(string name, Handedness handedness, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.position = position;
            var hand = go.AddComponent<FakeHand>();
            hand.Handedness = handedness;
            return hand;
        }

        private IEnumerator HoldGrip()
        {
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _gripInteractable.SetSelector(_rightHand);
            yield return null;
            Assert.IsTrue(_rifle.Grip.IsHeld, "Grip should be held by fake right hand");
        }

        private IEnumerator PullTrigger()
        {
            _rightHand.SetButton(ControllerButtonUsage.TriggerButton, true);
            yield return null;
            _rightHand.SetButton(ControllerButtonUsage.TriggerButton, false);
            yield return null;
        }

        private IEnumerator WorkBoltByHand()
        {
            var boltSlide = _rifle.transform.Find("Pivot/BoltSlide");
            Assert.IsNotNull(boltSlide);

            _leftHand.transform.position = boltSlide.position;
            _boltInteractable.SetSelector(_leftHand);
            yield return null;

            // Pull back 10 cm along -pivot.forward (stroke is 9 cm)
            _leftHand.transform.position = boltSlide.position - _rifle.Pivot.forward * 0.10f;
            yield return null;
            Assert.GreaterOrEqual(_action.BoltTravel, 0.95f, "Pulling bolt handle back 10 cm must open bolt");

            // Push forward back to closed
            _leftHand.transform.position = boltSlide.position + _rifle.Pivot.forward * 0.10f;
            yield return null;
            Assert.IsTrue(_action.IsBoltClosed, "Pushing bolt handle forward must close bolt");

            _boltInteractable.SetSelector(null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FiveShots_WorkBoltBetweenEach_ThenDryClick()
        {
            yield return HoldGrip();

            int shotsFired = 0;
            _rifle.Fired += _ => shotsFired++;

            Assert.AreEqual(4, _action.MagazineCount);
            Assert.AreEqual(ChamberState.Loaded, _action.Chamber);
            Assert.IsTrue(_action.CanFire);

            for (int shot = 1; shot <= 5; shot++)
            {
                Assert.IsTrue(_rifle.TryFire(), $"Shot {shot} should fire");
                Assert.AreEqual(shot, shotsFired);
                Assert.AreEqual(ChamberState.Spent, _action.Chamber, $"Shot {shot} leaves a spent case");
                Assert.IsFalse(_action.CanFire, "Cannot fire with spent case in chamber");

                // Pull bolt back: ejects visible spent case
                _action.SetBoltTravel(1f);
                Assert.AreEqual(ChamberState.Empty, _action.Chamber, "Opening bolt ejects spent case");
                Assert.IsFalse(_action.IsBoltClosed);

                var casings = GameObject.Find("SpentCase");
                Assert.IsNotNull(casings, $"Shot {shot} should eject a visible SpentCase");
                Object.Destroy(casings);
                yield return null;

                // Push bolt forward: loads next round while magazine has ammo
                _action.SetBoltTravel(0f);
                Assert.IsTrue(_action.IsBoltClosed);

                if (shot < 5)
                {
                    Assert.AreEqual(ChamberState.Loaded, _action.Chamber, $"After cycling shot {shot}, next round is chambered");
                    Assert.AreEqual(4 - shot, _action.MagazineCount);
                }
                else
                {
                    Assert.AreEqual(ChamberState.Empty, _action.Chamber, "After 5th shot and bolt cycle, chamber is empty");
                    Assert.AreEqual(0, _action.MagazineCount);
                }
            }

            // 6th trigger pull must dry-click and not fire
            Assert.IsFalse(_rifle.TryFire(), "Empty rifle must dry-click and return false");
            Assert.AreEqual(5, shotsFired, "Dry click must not fire a shot");
        }

        [UnityTest]
        public IEnumerator CannotFireTwiceWithoutWorkingBolt()
        {
            yield return HoldGrip();

            int shotsFired = 0;
            _rifle.Fired += _ => shotsFired++;

            yield return PullTrigger();
            Assert.AreEqual(1, shotsFired, "First trigger pull fires");
            Assert.AreEqual(ChamberState.Spent, _action.Chamber);

            // Second trigger pull without working bolt
            yield return PullTrigger();
            Assert.AreEqual(1, shotsFired, "Second trigger pull without working bolt must not fire");
            Assert.IsFalse(_rifle.TryFire(), "TryFire must return false while spent case is chambered");

            // Opening bolt without closing still cannot fire
            _action.SetBoltTravel(1f);
            Assert.IsFalse(_rifle.TryFire(), "Cannot fire while bolt is open");

            // Closing bolt chambers next round and allows firing
            _action.SetBoltTravel(0f);
            Assert.IsTrue(_action.CanFire);
            yield return PullTrigger();
            Assert.AreEqual(2, shotsFired, "After working bolt, next trigger pull fires");
        }

        [UnityTest]
        public IEnumerator ReloadButton_TakesTwoSeconds_ThenWorkBoltAndFire()
        {
            _action.ReloadMode = RifleReloadMode.Button;
            yield return HoldGrip();

            // Empty all 5 rounds
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(_rifle.TryFire());
                _action.CycleBolt();
            }

            Assert.AreEqual(0, _action.MagazineCount);
            Assert.AreEqual(ChamberState.Empty, _action.Chamber);
            Assert.IsFalse(_rifle.TryFire());
            yield return null;
            Assert.AreEqual("0\nRELOAD", _ammoText.text);

            // Press A/X (PrimaryButton) on held grip hand to start 2 s reload
            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, true);
            yield return null;
            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, false);

            Assert.IsTrue(_action.IsReloading, "PrimaryButton on held grip must start reload");
            Assert.Greater(_action.ReloadSecondsLeft, 1.5f);

            // Mid-reload check (~0.8 s in): still reloading, display shows countdown
            yield return new WaitForSeconds(0.8f);
            Assert.IsTrue(_action.IsReloading, "Reload must not finish early");
            Assert.AreEqual(0, _action.MagazineCount);
            StringAssert.StartsWith("0\nRELOAD ", _ammoText.text, "Ammo display must show reload countdown mid-reload");
            Assert.IsFalse(_rifle.TryFire(), "Cannot fire while chamber is empty mid-reload");

            // Wait past 2 s total reload time
            yield return new WaitForSeconds(1.35f);
            Assert.IsFalse(_action.IsReloading, "Reload must finish after 2 s");
            Assert.AreEqual(5, _action.MagazineCount, "Reload must fill magazine to 5");
            Assert.AreEqual(ChamberState.Empty, _action.Chamber, "Chamber stays empty until bolt is worked");
            Assert.IsFalse(_rifle.TryFire(), "Must work bolt before firing from empty chamber");

            yield return null;
            Assert.AreEqual("5\nWORK BOLT", _ammoText.text);

            // Work bolt to chamber a round, then fire
            _action.CycleBolt();
            Assert.AreEqual(4, _action.MagazineCount);
            Assert.AreEqual(ChamberState.Loaded, _action.Chamber);
            yield return null;
            Assert.AreEqual("4+1\n", _ammoText.text);

            Assert.IsTrue(_rifle.TryFire(), "Rifle must fire after reload and bolt cycle");
        }

        [UnityTest]
        public IEnumerator AmmoDisplay_AccurateInEveryState_AndReadableFromAimPosition()
        {
            yield return HoldGrip();
            yield return null;

            // Start state: 4 in mag + 1 loaded
            Assert.AreEqual("4+1\n", _ammoText.text);

            // After firing: spent case
            Assert.IsTrue(_rifle.TryFire());
            yield return null;
            Assert.AreEqual("4 SPENT\nWORK BOLT", _ammoText.text);

            // Bolt open: ejected spent case
            _action.SetBoltTravel(1f);
            yield return null;
            Assert.AreEqual("4\nBOLT OPEN", _ammoText.text);

            // Bolt closed: 3 in mag + 1 loaded
            _action.SetBoltTravel(0f);
            yield return null;
            Assert.AreEqual("3+1\n", _ammoText.text);

            // Check placement and facing relative to shooter aiming eye behind the butt/scope
            var renderer = _ammoDisplay.GetComponent<MeshRenderer>();
            Assert.IsNotNull(renderer);
            Assert.IsTrue(renderer.enabled);
            Assert.IsNotNull(renderer.sharedMaterial);

            Vector3 eyePos = _rifle.Pivot.TransformPoint(new Vector3(0f, 0.13f, -0.70f));
            Vector3 toEye = (eyePos - _ammoDisplay.transform.position).normalized;
            // Unity TextMesh front face points along -forward
            float facingDot = Vector3.Dot(-_ammoDisplay.transform.forward, toEye);
            Assert.Greater(facingDot, 0.8f, "AmmoDisplay must face toward the aiming eye");

            float dist = Vector3.Distance(eyePos, _ammoDisplay.transform.position);
            Assert.Greater(dist, 0.2f, "AmmoDisplay should not be too close to the eye");
            Assert.Less(dist, 0.6f, "AmmoDisplay should be near the scope and easy to read");
        }

        [UnityTest]
        public IEnumerator BoltCanBeWorked_WhileGripHandStaysHeld_WithoutJumpingAim()
        {
            _rifle.SetAim(15f, -5f);
            yield return HoldGrip();
            yield return null;

            float yawBefore = _rifle.Yaw;
            float pitchBefore = _rifle.Pitch;

            // Fire first shot with grip hand
            Assert.IsTrue(_rifle.TryFire());
            Assert.AreEqual(ChamberState.Spent, _action.Chamber);

            // Work bolt with left hand while right hand stays on grip
            yield return WorkBoltByHand();

            Assert.IsTrue(_rifle.Grip.IsHeld, "Grip hand must stay held while working the bolt");
            Assert.AreEqual(ChamberState.Loaded, _action.Chamber, "Working bolt by hand must chamber next round");
            Assert.AreEqual(3, _action.MagazineCount);
            Assert.AreEqual(yawBefore, _rifle.Yaw, 0.5f, "Working bolt must not jump rifle yaw");
            Assert.AreEqual(pitchBefore, _rifle.Pitch, 0.5f, "Working bolt must not jump rifle pitch");

            // Immediately fire next shot with the still-held grip hand
            Assert.IsTrue(_rifle.TryFire(), "Should fire immediately after working bolt with grip still held");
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

            public bool IsButtonUsageAnyActive(ControllerButtonUsage buttonUsage) =>
                (_activeButtons & buttonUsage) != 0;

            public bool IsButtonUsageAllActive(ControllerButtonUsage buttonUsage) =>
                (_activeButtons & buttonUsage) == buttonUsage;
        }
    }
}
