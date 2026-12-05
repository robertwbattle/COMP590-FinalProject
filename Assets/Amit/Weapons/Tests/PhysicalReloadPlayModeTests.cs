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
    public class PhysicalReloadPlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";

        private GameObject _root;
        private MountedRifle _rifle;
        private RifleAction _action;
        private RifleMagazineReload _magReload;
        private AmmoDisplay _ammoDisplay;
        private TextMesh _ammoText;

        private FakeInteractable _gripInteractable;
        private FakeInteractable _seatedMagInteractable;
        private FakeInteractable _pouchInteractable;
        private FakeHand _rightHand;
        private FakeHand _leftHand;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("PhysicalReloadTestRoot");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            Assert.IsNotNull(prefab, $"Expected Rifle.prefab at {RiflePrefabPath}");

            GameObject instance = Object.Instantiate(prefab, new Vector3(0f, 1.1f, 0f), Quaternion.identity, _root.transform);
            _rifle = instance.GetComponent<MountedRifle>();
            _action = instance.GetComponent<RifleAction>();
            _magReload = instance.GetComponent<RifleMagazineReload>();
            _ammoDisplay = instance.GetComponentInChildren<AmmoDisplay>(true);
            _ammoText = _ammoDisplay != null ? _ammoDisplay.GetComponent<TextMesh>() : null;

            Assert.IsNotNull(_rifle);
            Assert.IsNotNull(_action);
            Assert.IsNotNull(_magReload, "Rifle.prefab must have RifleMagazineReload component.");
            Assert.IsNotNull(_ammoDisplay);
            Assert.IsNotNull(_ammoText);

            _gripInteractable = _rifle.Grip.gameObject.AddComponent<FakeInteractable>();
            _rifle.Grip.SetInteractables(new MonoBehaviour[] { _gripInteractable });

            _seatedMagInteractable = _magReload.SeatedMagazineHandle.gameObject.AddComponent<FakeInteractable>();
            _magReload.SeatedMagazineHandle.SetInteractables(new MonoBehaviour[] { _seatedMagInteractable });

            _pouchInteractable = _magReload.PouchHandle.gameObject.AddComponent<FakeInteractable>();
            _magReload.PouchHandle.SetInteractables(new MonoBehaviour[] { _pouchInteractable });

            _rightHand = CreateFakeHand("RightHand", Handedness.Right, _rifle.Grip.transform.position);
            _leftHand = CreateFakeHand("LeftHand", Handedness.Left, _magReload.AmmoPouchRoot.transform.position);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Rigidbody rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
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
            GameObject go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.position = position;
            FakeHand hand = go.AddComponent<FakeHand>();
            hand.Handedness = handedness;
            return hand;
        }

        [UnityTest]
        public IEnumerator RiflePrefab_DefaultsToPhysicalReload_WithAmmoPouchAndMagazineWell()
        {
            yield return null;

            Assert.AreEqual(RifleReloadMode.Physical, _action.ReloadMode);
            Assert.IsTrue(_action.HasMagazineInserted);
            Assert.IsNotNull(_magReload.AmmoPouchRoot);
            Assert.IsTrue(_magReload.AmmoPouchRoot.activeSelf, "Ammo pouch must be active on ledge in Physical reload mode.");
            Assert.IsNotNull(_magReload.MagazineWell);
            Assert.IsNotNull(_magReload.SeatedMagazineVisual);
            Assert.IsTrue(_magReload.SeatedMagazineVisual.activeSelf);
            Assert.IsNotNull(_magReload.DroppedMagazinePrefab);
            Assert.AreEqual(5f, _magReload.DroppedMagazineLifetimeSeconds, 0.01f);
            Assert.GreaterOrEqual(_magReload.InsertSnapRadius, 0.10f, "Snap radius should be forgiving for VR insertion.");
            Assert.Less(Vector3.Distance(_magReload.AmmoPouchRoot.transform.position, _rifle.transform.position), 0.6f,
                "Ammo pouch must sit on the ledge within easy reach of the rifle.");
        }

        [UnityTest]
        public IEnumerator PhysicalReload_DropWithButton_GrabFromPouch_InsertIntoWell_WorkBolt_AndFire()
        {
            _gripInteractable.SetSelector(_rightHand);
            yield return null;

            // Empty all 5 rounds
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(_rifle.TryFire());
                _action.CycleBolt();
            }

            Assert.AreEqual(0, _action.MagazineCount);
            Assert.AreEqual(ChamberState.Empty, _action.Chamber);
            yield return null;
            Assert.AreEqual("0\nDROP MAG", _ammoText.text);

            // Press A/X (PrimaryButton) on held grip to drop the empty magazine
            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, true);
            yield return null;
            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, false);
            yield return null;

            Assert.IsFalse(_action.HasMagazineInserted, "Pressing A/X in Physical mode must drop the magazine.");
            Assert.IsFalse(_magReload.SeatedMagazineVisual.activeSelf, "Seated magazine mesh must hide after drop.");
            Assert.AreEqual(1, _magReload.DroppedSpawnCount, "Dropping magazine must spawn a falling DroppedMagazine.");
            Assert.IsNotNull(_magReload.LastDroppedMagazine);
            Assert.IsTrue(_magReload.LastDroppedMagazine.useGravity, "Dropped magazine must fall with gravity.");
            Assert.AreEqual("0\nINSERT MAG", _ammoText.text);

            // Grab a fresh magazine from the ledge pouch with left hand
            _leftHand.transform.position = _magReload.AmmoPouchRoot.transform.position;
            _pouchInteractable.SetSelector(_leftHand);
            yield return null;

            Assert.IsTrue(_magReload.IsHoldingFreshMagazine, "Grabbing AmmoPouch must give the hand a fresh magazine.");
            Assert.IsTrue(_magReload.HeldMagazineVisual.activeSelf);
            Assert.IsTrue(_magReload.MagazineWellGuide.activeSelf, "Guide highlight should appear while carrying a fresh mag to an empty well.");

            // Bring fresh magazine close to the MagazineWell -> snaps in and fills 5 rounds
            _leftHand.transform.position = _magReload.MagazineWell.position + new Vector3(0.03f, -0.04f, 0f);
            yield return null;

            Assert.IsTrue(_action.HasMagazineInserted, "Bringing fresh magazine to MagazineWell must snap it in.");
            Assert.AreEqual(5, _action.MagazineCount, "Inserting a fresh magazine must give 5 rounds.");
            Assert.IsFalse(_magReload.IsHoldingFreshMagazine);
            Assert.IsFalse(_magReload.HeldMagazineVisual.activeSelf);
            Assert.IsTrue(_magReload.SeatedMagazineVisual.activeSelf);
            Assert.AreEqual(ChamberState.Empty, _action.Chamber, "Chamber stays empty until bolt is worked.");
            Assert.IsFalse(_rifle.TryFire(), "Cannot fire until bolt is worked.");
            Assert.AreEqual("5\nWORK BOLT", _ammoText.text);

            _pouchInteractable.SetSelector(null);
            yield return null;

            // Work bolt as usual, then fire
            _action.CycleBolt();
            yield return null;
            Assert.AreEqual(4, _action.MagazineCount);
            Assert.AreEqual(ChamberState.Loaded, _action.Chamber);
            Assert.AreEqual("4+1\n", _ammoText.text);
            Assert.IsTrue(_rifle.TryFire(), "Rifle must fire cleanly after physical reload and bolt cycle.");
        }

        [UnityTest]
        public IEnumerator PhysicalReload_GrabbingSeatedMagazine_DropsMagazine()
        {
            yield return null;
            Assert.IsTrue(_action.HasMagazineInserted);

            // Grab seated magazine directly with left hand
            _leftHand.transform.position = _magReload.SeatedMagazineVisual.transform.position;
            _seatedMagInteractable.SetSelector(_leftHand);
            yield return null;

            Assert.IsFalse(_action.HasMagazineInserted, "Grabbing the seated magazine must drop it.");
            Assert.AreEqual(0, _action.MagazineCount);
            Assert.AreEqual(1, _magReload.DroppedSpawnCount);
            Assert.IsNotNull(_magReload.LastDroppedMagazine);
            Assert.AreEqual(ChamberState.Loaded, _action.Chamber, "Chambered round stays chambered when magazine is dropped.");
            Assert.AreEqual("0+1\nINSERT MAG", _ammoText.text);

            _seatedMagInteractable.SetSelector(null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PhysicalReload_UnlimitedMagazinesFromPouch_AndDroppedUnusedMagFalls()
        {
            yield return null;

            // Grab 3 magazines in a row from the pouch and drop them away from the well (unlimited supply)
            for (int i = 1; i <= 3; i++)
            {
                _leftHand.transform.position = _magReload.AmmoPouchRoot.transform.position;
                _pouchInteractable.SetSelector(_leftHand);
                yield return null;
                Assert.IsTrue(_magReload.IsHoldingFreshMagazine, $"Grab #{i} from unlimited pouch must succeed.");

                // Release away from the magazine well
                _leftHand.transform.position = _magReload.AmmoPouchRoot.transform.position + new Vector3(-0.35f, 0.1f, 0f);
                _pouchInteractable.SetSelector(null);
                yield return null;

                Assert.IsFalse(_magReload.IsHoldingFreshMagazine);
                Assert.AreEqual(i, _magReload.DroppedSpawnCount, $"Releasing fresh mag #{i} away from well must drop it.");
            }
        }

        [UnityTest]
        public IEnumerator ReloadModeSetting_SwitchesCleanlyBetweenPhysicalAndButtonReload()
        {
            _gripInteractable.SetSelector(_rightHand);
            yield return null;

            // Empty rifle
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(_rifle.TryFire());
                _action.CycleBolt();
            }

            // Switch to Button mode: pouch hides, PrimaryButton starts 2 s WPN-03 reload
            _action.ReloadMode = RifleReloadMode.Button;
            yield return null;

            Assert.IsFalse(_magReload.AmmoPouchRoot.activeSelf, "Ammo pouch must hide in Button reload mode.");
            Assert.AreEqual("0\nRELOAD", _ammoText.text);

            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, true);
            yield return null;
            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, false);
            yield return null;

            Assert.IsTrue(_action.IsReloading, "PrimaryButton in Button mode must start WPN-03 timed reload.");
            Assert.IsTrue(_action.HasMagazineInserted, "Button mode must not drop the magazine.");

            // Switch back to Physical mode: cancels button reload timer, restores pouch, PrimaryButton drops mag
            _action.ReloadMode = RifleReloadMode.Physical;
            yield return null;

            Assert.IsFalse(_action.IsReloading, "Switching to Physical mode must cancel button reload timer.");
            Assert.IsTrue(_magReload.AmmoPouchRoot.activeSelf, "Ammo pouch must reappear in Physical mode.");
            Assert.AreEqual("0\nDROP MAG", _ammoText.text);

            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, true);
            yield return null;
            _rightHand.SetButton(ControllerButtonUsage.PrimaryButton, false);
            yield return null;

            Assert.IsFalse(_action.HasMagazineInserted, "PrimaryButton in Physical mode must drop the magazine.");
            Assert.AreEqual("0\nINSERT MAG", _ammoText.text);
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
