using System.Collections;
using System.Collections.Generic;
using BlindSpot.Drone;
using BlindSpot.Haptics;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace BlindSpot.GameFlow.Tests
{
    public class CaughtSequencePlayModeTests
    {
        private const string GameFlowPrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";

        private sealed class FakeHapticsBackend : IHapticsBackend
        {
            public readonly List<(HapticHand hand, float freq, float amp)> Calls = new List<(HapticHand, float, float)>();
            public float LastLeftAmp;
            public float LastRightAmp;

            public void SetVibration(HapticHand singleHand, float frequency, float amplitude)
            {
                Calls.Add((singleHand, frequency, amplitude));
                if (singleHand == HapticHand.Left)
                {
                    LastLeftAmp = amplitude;
                }
                else if (singleHand == HapticHand.Right)
                {
                    LastRightAmp = amplitude;
                }
            }
        }

        private GameObject eventSystemGo;
        private GameObject rigRoot;
        private PlayerRigRefs rigRefs;
        private GameObject gameFlowInstance;
        private RunFlowController runFlow;
        private RunScreensController runScreens;
        private CaughtSequenceController caughtSequence;
        private FakeHapticsBackend fakeHaptics;
        private float fakeClock;
        private readonly List<GameObject> extraObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            HapticsArbitrator.Reset();

            fakeClock = 10f;
            fakeHaptics = new FakeHapticsBackend();
            HapticsArbitrator.SetBackendForTesting(fakeHaptics, () => fakeClock);

            eventSystemGo = new GameObject("TestEventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<PointableCanvasModule>();

            rigRoot = new GameObject("TestPlayerRig");
            rigRoot.transform.position = new Vector3(0f, 8f, 0f);
            rigRoot.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            rigRefs = rigRoot.AddComponent<PlayerRigRefs>();
            rigRefs.Root = rigRoot.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigRoot.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            headGo.transform.localRotation = Quaternion.identity;
            Camera cam = headGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            headGo.AddComponent<AudioListener>();
            rigRefs.Head = headGo.transform;

            GameObject leftHand = new GameObject("LeftHand");
            leftHand.transform.SetParent(rigRoot.transform, false);
            rigRefs.LeftHand = leftHand.transform;

            GameObject rightHand = new GameObject("RightHand");
            rightHand.transform.SetParent(rigRoot.transform, false);
            rigRefs.RightHand = rightHand.transform;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameFlowPrefabPath);
            Assert.IsNotNull(prefab, "GameFlow.prefab must exist at " + GameFlowPrefabPath);

            gameFlowInstance = Object.Instantiate(prefab);
            runFlow = gameFlowInstance.GetComponent<RunFlowController>();
            runScreens = gameFlowInstance.GetComponentInChildren<RunScreensController>(true);
            caughtSequence = gameFlowInstance.GetComponentInChildren<CaughtSequenceController>(true);

            Assert.IsNotNull(runFlow, "RunFlowController missing on GameFlow.prefab");
            Assert.IsNotNull(runScreens, "RunScreensController missing on GameFlow.prefab");
            Assert.IsNotNull(caughtSequence, "CaughtSequenceController missing on GameFlow.prefab");

            caughtSequence.SetDependencies(runScreens, rigRefs);
        }

        [TearDown]
        public void TearDown()
        {
            if (gameFlowInstance != null)
            {
                Object.DestroyImmediate(gameFlowInstance);
            }

            if (rigRoot != null)
            {
                Object.DestroyImmediate(rigRoot);
            }

            if (eventSystemGo != null)
            {
                Object.DestroyImmediate(eventSystemGo);
            }

            for (int i = 0; i < extraObjects.Count; i++)
            {
                if (extraObjects[i] != null)
                {
                    Object.DestroyImmediate(extraObjects[i]);
                }
            }

            extraObjects.Clear();
            HapticsArbitrator.Reset();
            GameSignals.Reset();
        }

        [UnityTest]
        public IEnumerator PlayerCaught_RunsFullSequenceBehindHead_ThenShowsGameOverPanel_WithoutMovingCamera()
        {
            yield return null;

            Assert.IsTrue(runFlow.StartRun(), "Run should start cleanly from Ready.");
            Assert.IsFalse(runScreens.GameOverPanelRoot.activeSelf, "GameOver panel must be hidden while Playing.");

            Vector3 initialHeadPos = rigRefs.Head.position;
            Quaternion initialHeadRot = rigRefs.Head.rotation;

            // Verify spatialized routing on prefab
            Assert.IsNotNull(caughtSequence.BehindHeadBreathSource);
            Assert.IsNotNull(caughtSequence.BehindHeadActionSource);
            Assert.IsTrue(caughtSequence.BehindHeadBreathSource.spatialize);
            Assert.IsTrue(caughtSequence.BehindHeadActionSource.spatialize);
            Assert.AreEqual(1f, caughtSequence.BehindHeadBreathSource.spatialBlend, 0.001f);
            Assert.AreEqual(1f, caughtSequence.BehindHeadActionSource.spatialBlend, 0.001f);
            Assert.IsNotNull(caughtSequence.BehindHeadBreathSource.outputAudioMixerGroup);
            Assert.AreEqual("Enemies", caughtSequence.BehindHeadBreathSource.outputAudioMixerGroup.name);
            Assert.IsNotNull(caughtSequence.BehindHeadActionSource.outputAudioMixerGroup);
            Assert.AreEqual("Enemies", caughtSequence.BehindHeadActionSource.outputAudioMixerGroup.name);
            Assert.IsNotNull(caughtSequence.CloseBreathClip);
            Assert.IsNotNull(caughtSequence.CloseFootstepClip);
            Assert.IsNotNull(caughtSequence.GrabHitClip);

            GameSignals.RaisePlayerCaught(null);

            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
            Assert.IsTrue(caughtSequence.IsSequencePlaying, "Caught sequence should start immediately on PlayerCaught.");
            Assert.IsTrue(caughtSequence.BreathPlayed, "Close breath should play immediately at start of sequence.");
            Assert.IsFalse(runScreens.GameOverPanelRoot.activeSelf, "GameOver panel must stay hidden while sequence runs.");
            Assert.IsFalse(caughtSequence.IsBlackCutActive, "Black cut must not happen before grab hit.");

            // Breath must be spatialized right behind the player's head
            Vector3 flatForward = Vector3.ProjectOnPlane(rigRefs.Head.forward, Vector3.up).normalized;
            Vector3 breathOffset = caughtSequence.LastBreathWorldPosition - rigRefs.Head.position;
            Assert.Less(Vector3.Dot(breathOffset, flatForward), -0.25f, "Breath source should be behind the head.");
            Assert.Less(breathOffset.magnitude, 1.0f, "Breath source should be close behind the head.");

            // Advance to first footstep
            caughtSequence.StepSequence(0.10f);
            Assert.AreEqual(1, caughtSequence.FootstepsPlayed, "First close footstep should play.");
            Assert.Less(Vector3.Dot(caughtSequence.LastActionWorldPosition - rigRefs.Head.position, flatForward), -0.35f);

            // Advance to second footstep (closer)
            caughtSequence.StepSequence(0.26f);
            Assert.AreEqual(2, caughtSequence.FootstepsPlayed, "Second closer footstep should play.");

            // Advance to sharp grab hit + both-hand rumble
            List<HapticPulseRecord> pulses = new List<HapticPulseRecord>();
            HapticsArbitrator.PulsePlayed += pulses.Add;
            try
            {
                caughtSequence.StepSequence(0.22f); // total 0.58 s
                Assert.IsTrue(caughtSequence.GrabHitPlayed, "Sharp grab/hit sound should play.");
                Assert.IsTrue(caughtSequence.RumbleTriggered, "Strong two-hand rumble should trigger.");
                Assert.Greater(fakeHaptics.LastLeftAmp, 0.8f, "Left controller should receive strong rumble.");
                Assert.Greater(fakeHaptics.LastRightAmp, 0.8f, "Right controller should receive strong rumble.");
                Assert.AreEqual(2, pulses.Count, "Rumble must fire through HapticsArbitrator on both hands.");

                // Lower-priority threat warning must be blocked by HapticsArbitrator priority rule
                bool threatAllowed = HapticsArbitrator.TryPlayPulse(
                    HapticHand.Both,
                    HapticPriority.ThreatWarning,
                    0.3f,
                    0.4f,
                    0.15f);
                Assert.IsFalse(threatAllowed, "ThreatWarning must not cut off higher-priority grab rumble.");
            }
            finally
            {
                HapticsArbitrator.PulsePlayed -= pulses.Add;
            }

            // Advance past hard cut to black (0.60 s)
            caughtSequence.StepSequence(0.05f); // total 0.63 s
            Assert.IsTrue(caughtSequence.IsBlackCutActive, "Hard cut to black should activate at ~0.60 s.");
            Assert.IsNotNull(caughtSequence.BlackCutRenderer);
            Assert.IsTrue(caughtSequence.BlackCutRenderer.enabled, "Black cut quad renderer must be enabled.");
            Assert.IsFalse(runScreens.GameOverPanelRoot.activeSelf, "GameOver panel must stay hidden during black cut.");

            // Camera must NEVER move or rotate
            Assert.AreEqual(initialHeadPos, rigRefs.Head.position, "Camera position must never move during caught sequence.");
            Assert.AreEqual(initialHeadRot, rigRefs.Head.rotation, "Camera rotation must never change during caught sequence.");

            // Advance past total duration (~1.2 s)
            caughtSequence.StepSequence(0.60f); // total 1.23 s
            Assert.IsFalse(caughtSequence.IsSequencePlaying, "Sequence should complete at ~1.2 s.");
            Assert.IsFalse(caughtSequence.IsBlackCutActive, "Black cut must clear when panel shows.");
            Assert.IsFalse(caughtSequence.BlackCutRenderer.enabled, "Black cut quad must be disabled after sequence.");
            Assert.IsTrue(runScreens.CanvasRoot.activeSelf, "Canvas root should be visible after sequence.");
            Assert.IsTrue(runScreens.GameOverPanelRoot.activeSelf, "GameOver panel should show right after the sequence.");

            // Camera still untouched at end
            Assert.AreEqual(initialHeadPos, rigRefs.Head.position);
            Assert.AreEqual(initialHeadRot, rigRefs.Head.rotation);
        }

        [UnityTest]
        public IEnumerator RunStarted_MidSequence_StopsAudioHapticsClearsBlackCut_AndNothingLeaks()
        {
            yield return null;

            Assert.IsTrue(runFlow.StartRun());
            GameSignals.RaisePlayerCaught(null);

            // Advance right into the active rumble + black cut window
            caughtSequence.StepSequence(0.65f);
            Assert.IsTrue(caughtSequence.IsSequencePlaying);
            Assert.IsTrue(caughtSequence.IsBlackCutActive);
            Assert.IsTrue(caughtSequence.BlackCutRenderer.enabled);
            Assert.Greater(fakeHaptics.LastLeftAmp, 0.8f);
            Assert.Greater(fakeHaptics.LastRightAmp, 0.8f);

            // Restart immediately mid-sequence
            Assert.IsTrue(runFlow.StartRun(), "Restart must work right away even mid-sequence.");

            Assert.AreEqual(RunState.Playing, GameSignals.RunState);
            Assert.IsFalse(caughtSequence.IsSequencePlaying, "Sequence must stop immediately on RunStarted.");
            Assert.IsFalse(caughtSequence.IsBlackCutActive, "Black cut must clear immediately on RunStarted.");
            Assert.IsFalse(caughtSequence.BlackCutRenderer.enabled, "Black cut quad must be disabled on RunStarted.");
            Assert.IsFalse(caughtSequence.BehindHeadBreathSource.isPlaying, "Breath audio must stop on RunStarted.");
            Assert.IsFalse(caughtSequence.BehindHeadActionSource.isPlaying, "Action audio must stop on RunStarted.");
            Assert.AreEqual(0f, fakeHaptics.LastLeftAmp, 0.001f, "Left haptics must stop immediately on RunStarted.");
            Assert.AreEqual(0f, fakeHaptics.LastRightAmp, 0.001f, "Right haptics must stop immediately on RunStarted.");
            Assert.IsFalse(runScreens.IsGameOverPanelSuppressed, "Panel suppression must reset on RunStarted.");
            Assert.IsFalse(runScreens.GameOverPanelRoot.activeSelf, "GameOver panel must stay hidden during new run.");

            // Ensure nothing leaks or re-triggers in subsequent frames
            caughtSequence.StepSequence(1.0f);
            yield return null;
            Assert.IsFalse(caughtSequence.IsSequencePlaying);
            Assert.IsFalse(caughtSequence.IsBlackCutActive);
            Assert.IsFalse(runScreens.GameOverPanelRoot.activeSelf);
        }

        [UnityTest]
        public IEnumerator PlayerCaught_InDroneMode_ReturnsToTowerAndCompletesCleanly()
        {
            GameObject anchorsGo = new GameObject("TowerAnchors");
            extraObjects.Add(anchorsGo);
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            GameObject launchGo = new GameObject("DroneLaunch");
            launchGo.transform.SetParent(anchorsGo.transform, false);
            launchGo.transform.position = new Vector3(0f, 12f, 6f);
            anchors.DroneLaunch = launchGo.transform;

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(dronePrefab, "Drone.prefab must exist at " + DronePrefabPath);
            GameObject droneGo = Object.Instantiate(dronePrefab);
            extraObjects.Add(droneGo);

            DroneModeController droneMode = droneGo.GetComponent<DroneModeController>();
            Assert.IsNotNull(droneMode);
            droneMode.SetReferences(rigRefs, anchors);

            yield return null;

            Assert.IsTrue(runFlow.StartRun());
            droneMode.SwitchModeImmediate(PlayerMode.Drone);
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);

            // Trigger PlayerCaught while flying the drone
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
            Assert.IsTrue(caughtSequence.IsSequencePlaying);
            Assert.IsFalse(runScreens.GameOverPanelRoot.activeSelf);

            // Wait in real time for Drone's ~0.30 s return fade to complete
            yield return new WaitForSecondsRealtime(0.40f);
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode, "Player should return to Tower before black cut finishes.");

            // Let remaining caught sequence finish (~1.2 s total)
            yield return new WaitForSecondsRealtime(0.95f);
            Assert.IsFalse(caughtSequence.IsSequencePlaying, "Sequence should finish after ~1.2 s total.");
            Assert.IsFalse(caughtSequence.IsBlackCutActive, "Black cut must be cleared at end of sequence.");
            Assert.IsTrue(runScreens.GameOverPanelRoot.activeSelf, "GameOver panel must appear cleanly in Tower mode.");
        }
    }
}
