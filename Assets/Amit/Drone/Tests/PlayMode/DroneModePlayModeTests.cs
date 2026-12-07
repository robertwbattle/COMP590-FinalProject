using System;
using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class DroneModePlayModeTests
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";

        private GameObject testRoot;
        private PlayerRigRefs rigRefs;
        private TowerAnchors anchors;
        private DroneModeController drone;
        private AudioListener cameraListener;
        private MeshRenderer leftHandRenderer;
        private MeshRenderer rightHandRenderer;
        private FakeInteractor fakeInteractor;

        private sealed class FakeInteractor : MonoBehaviour, IInteractor
        {
            public int UnselectCalls { get; private set; }
            public bool IsSelecting { get; set; } = true;

            public int Identifier => 42;
            public object CandidateProperties => null;
            public InteractorState State => IsSelecting ? InteractorState.Select : InteractorState.Normal;
            public bool HasCandidate => false;
            public bool HasInteractable => IsSelecting;
            public bool HasSelectedInteractable => IsSelecting;
            public int MaxIterations { get; set; }
            public bool IsRootDriver { get; set; }
            public bool ShouldHover => false;
            public bool ShouldUnhover => false;
            public bool ShouldSelect => false;
            public bool ShouldUnselect => false;
            public IActiveState ActiveState => null;
            public object Data => null;

            public event Action<InteractorStateChangeArgs> WhenStateChanged;
            public event Action WhenPreprocessed;
            public event Action WhenProcessed;
            public event Action WhenPostprocessed;

            public void Preprocess() => WhenPreprocessed?.Invoke();
            public void Process() => WhenProcessed?.Invoke();
            public void Postprocess() => WhenPostprocessed?.Invoke();
            public void ProcessCandidate() { }
            public void Hover() { }
            public void Unhover() { }
            public void Select() { IsSelecting = true; }
            public void Unselect()
            {
                UnselectCalls++;
                IsSelecting = false;
                WhenStateChanged?.Invoke(default);
            }
            public void Enable() { enabled = true; }
            public void Disable() { enabled = false; }
            public void Drive() { }
        }

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            testRoot = new GameObject("DroneTestRoot");

            GameObject anchorsGo = new GameObject("TowerAnchors");
            anchorsGo.transform.SetParent(testRoot.transform, false);
            anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 15f, 3.8f), Quaternion.identity);
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(2.5f, 17f, 6f), Quaternion.identity);
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 0f, -6f), Quaternion.identity);

            GameObject rigGo = new GameObject("MockPlayerRig");
            rigGo.transform.SetParent(testRoot.transform, false);
            rigGo.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            rigRefs = rigGo.AddComponent<PlayerRigRefs>();
            rigRefs.Root = rigGo.transform;

            GameObject headGo = new GameObject("CenterEyeAnchor");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0.04f, 1.62f, -0.02f);
            headGo.transform.localRotation = Quaternion.Euler(5f, 12f, 0f);
            headGo.AddComponent<Camera>();
            cameraListener = headGo.AddComponent<AudioListener>();
            rigRefs.Head = headGo.transform;

            GameObject leftHand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leftHand.name = "LeftHandVisual";
            leftHand.transform.SetParent(rigGo.transform, false);
            leftHandRenderer = leftHand.GetComponent<MeshRenderer>();
            rigRefs.LeftHand = leftHand.transform;

            GameObject rightHand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rightHand.name = "RightHandVisual";
            rightHand.transform.SetParent(rigGo.transform, false);
            rightHandRenderer = rightHand.GetComponent<MeshRenderer>();
            fakeInteractor = rightHand.AddComponent<FakeInteractor>();
            rigRefs.RightHand = rightHand.transform;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(prefab, $"Missing Drone prefab at {DronePrefabPath}");
            GameObject droneGo = UnityEngine.Object.Instantiate(prefab, testRoot.transform);
            drone = droneGo.GetComponent<DroneModeController>();
            Assert.IsNotNull(drone);
            drone.SetReferences(rigRefs, anchors);
        }

        [TearDown]
        public void TearDown()
        {
            if (testRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(testRoot);
            }

            GameSignals.Reset();
        }

        [UnityTest]
        public IEnumerator DronePrefab_IsOnDroneLayer_HasBeaconAndCameraPoint()
        {
            yield return null;

            int expectedDroneLayer = LayerMask.NameToLayer("Drone");
            Assert.AreEqual(8, expectedDroneLayer, "Drone physics layer must be layer 8.");

            Transform[] allTransforms = drone.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in allTransforms)
            {
                Assert.AreEqual(expectedDroneLayer, t.gameObject.layer,
                    $"Transform '{t.name}' should be on Drone layer ({expectedDroneLayer}).");
            }

            Assert.IsNotNull(drone.GetComponentInChildren<DroneBeaconBlink>(true));
            Assert.IsNotNull(drone.CameraPoint);
            Assert.IsNotNull(drone.GetComponent<DroneScreenFader>());
            Assert.AreEqual(anchors.DroneLaunch.position, drone.transform.position);
        }

        [UnityTest]
        public IEnumerator TwentyConsecutiveSwitches_ZeroDrift_HandsAndInteractorsRestored_AndFadeCompletes()
        {
            GameSignals.RunState = RunState.Playing;
            drone.PlaceAtDebugTownSpot();
            Vector3 hoveredDronePos = drone.transform.position;
            Quaternion hoveredDroneRot = drone.transform.rotation;

            List<PlayerMode> receivedModes = new List<PlayerMode>();
            GameSignals.ModeChanged += mode => receivedModes.Add(mode);

            drone.FadeDurationSeconds = 0.05f;
            Assert.IsTrue(drone.ToggleMode());
            Assert.IsTrue(drone.IsTransitioning);
            while (drone.IsTransitioning)
            {
                yield return null;
            }

            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);
            Assert.AreEqual(1, fakeInteractor.UnselectCalls, "Held item interactor must be unselected on switch to drone.");
            Assert.IsFalse(fakeInteractor.enabled, "Tower interactors must be disabled in drone mode.");
            Assert.IsFalse(leftHandRenderer.enabled, "Left hand must be hidden in drone mode.");
            Assert.IsFalse(rightHandRenderer.enabled, "Right hand must be hidden in drone mode.");
            Assert.IsFalse(drone.DroneVisualsRoot.activeSelf, "Drone self-visuals hidden while inside drone.");
            Assert.Less(Vector3.Distance(rigRefs.Head.position, drone.CameraPoint.position), 0.01f,
                "Head must land at Drone CameraPoint in drone mode.");

            Assert.IsTrue(drone.ToggleMode());
            while (drone.IsTransitioning)
            {
                yield return null;
            }

            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            Assert.IsTrue(leftHandRenderer.enabled);
            Assert.IsTrue(rightHandRenderer.enabled);
            Assert.IsTrue(fakeInteractor.enabled);
            Assert.IsTrue(drone.DroneVisualsRoot.activeSelf);

            drone.FadeDurationSeconds = 0f;
            for (int i = 0; i < 19; i++)
            {
                Assert.IsTrue(drone.ToggleMode());
                Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);
                Assert.IsFalse(leftHandRenderer.enabled);
                Assert.IsFalse(rightHandRenderer.enabled);

                Assert.IsTrue(drone.ToggleMode());
                Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
                Assert.IsTrue(leftHandRenderer.enabled);
                Assert.IsTrue(rightHandRenderer.enabled);
            }

            Assert.AreEqual(40, receivedModes.Count, "ModeChanged must fire once per switch.");
            for (int i = 0; i < receivedModes.Count; i++)
            {
                Assert.AreEqual(i % 2 == 0 ? PlayerMode.Drone : PlayerMode.Tower, receivedModes[i]);
            }

            Assert.Less(Vector3.Distance(rigRefs.Root.position, anchors.Nest.position), 0.0001f,
                "Tower position must have zero drift after 20 switches.");
            Assert.Less(Quaternion.Angle(rigRefs.Root.rotation, anchors.Nest.rotation), 0.001f,
                "Tower rotation must have zero drift after 20 switches.");
            Assert.Less(Vector3.Distance(drone.transform.position, hoveredDronePos), 0.0001f,
                "Drone must stay hovering where it was after returning to tower.");
            Assert.Less(Quaternion.Angle(drone.transform.rotation, hoveredDroneRot), 0.001f);
        }

        [UnityTest]
        public IEnumerator NestAudioListener_StaysAtNestAndCopiesHeadRotation_InDroneMode()
        {
            drone.FadeDurationSeconds = 0f;
            drone.PlaceAtDebugTownSpot();

            Assert.IsTrue(drone.ToggleMode());
            yield return null;

            Assert.IsFalse(cameraListener.enabled, "Camera's own AudioListener must be disabled.");
            Assert.IsNotNull(drone.NestAudioListener);
            Assert.IsTrue(drone.NestAudioListener.Listener.enabled);

            rigRefs.Head.localRotation = Quaternion.Euler(15f, -40f, 0f);
            yield return null;

            Vector3 expectedEarPos = anchors.Nest.position + (anchors.Nest.rotation * rigRefs.Head.localPosition);
            Assert.Less(Vector3.Distance(drone.NestAudioListener.transform.position, expectedEarPos), 0.01f,
                "AudioListener must remain physically at the tower nest while in drone mode.");
            Assert.Less(Quaternion.Angle(drone.NestAudioListener.transform.rotation, rigRefs.Head.rotation), 0.1f,
                "AudioListener must follow head rotation.");
        }

        [UnityTest]
        public IEnumerator RunLifecycle_ResetsDroneAndTowerMode_AndBlocksToggleInGameOver()
        {
            drone.FadeDurationSeconds = 0f;

            GameSignals.RunState = RunState.Ready;
            drone.PlaceAtDebugTownSpot();
            Assert.IsTrue(drone.ToggleMode());
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);

            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            yield return null;

            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            Assert.Less(Vector3.Distance(drone.transform.position, anchors.DroneLaunch.position), 0.001f);

            drone.PlaceAtDebugTownSpot();
            Assert.IsTrue(drone.ToggleMode());
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);

            GameSignals.RunState = RunState.GameOver;
            GameSignals.RaiseRunEnded(new RunResult { Score = 100, WaveReached = 1 });
            yield return null;

            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);

            Assert.IsFalse(drone.ToggleMode(), "Mode toggle must be ignored in GameOver.");
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
        }

        [UnityTest]
        public IEnumerator RaisedPlayerRigPose_PreservedAcrossDroneSwitchesAndRunStarted()
        {
            drone.FadeDurationSeconds = 0f;

            // Simulate Main.unity raised PlayerRig (+ seated startup lift), higher and further forward than TowerAnchors.Nest.
            Vector3 raisedPose = new Vector3(0f, 15.75f, 3.95f);
            rigRefs.Root.SetPositionAndRotation(raisedPose, Quaternion.identity);

            // Clicking Start while already in Tower mode must keep the raised pose (never snap down to anchors.Nest).
            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            yield return null;

            Assert.Less(Vector3.Distance(rigRefs.Root.position, raisedPose), 0.0001f,
                "RunStarted in Tower mode must preserve the raised PlayerRig height.");

            drone.PlaceAtDebugTownSpot();
            Assert.IsTrue(drone.ToggleMode());
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);
            yield return null;

            Vector3 expectedEarPos = raisedPose + rigRefs.Head.localPosition;
            Assert.Less(Vector3.Distance(drone.NestAudioListener.transform.position, expectedEarPos), 0.01f,
                "NestAudioListener must reflect the raised PlayerRig pose in Drone mode.");

            Assert.IsTrue(drone.ToggleMode());
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            yield return null;

            Assert.Less(Vector3.Distance(rigRefs.Root.position, raisedPose), 0.0001f,
                "Returning from Drone mode must restore the raised PlayerRig pose without snapping down to anchors.Nest.");
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go.transform;
        }
    }
}
