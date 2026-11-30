using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class DroneDangerMeterPlayModeTests
    {
        private const string SandboxScenePath = "Assets/Amit/Drone/Scenes/DangerMeterSandbox.unity";

        private Scene _loadedScene;
        private DroneModeController _mode;
        private DroneDangerMeter _meter;
        private SignalsDebugger _debugger;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameSignals.Reset();
            var op = EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            while (!op.isDone) yield return null;
            _loadedScene = SceneManager.GetActiveScene();
            yield return null;

            _mode = Object.FindFirstObjectByType<DroneModeController>();
            _meter = Object.FindFirstObjectByType<DroneDangerMeter>();
            _debugger = Object.FindFirstObjectByType<SignalsDebugger>();

            Assert.IsNotNull(_mode, "DroneModeController missing in DangerMeterSandbox.");
            Assert.IsNotNull(_meter, "DroneDangerMeter missing in DangerMeterSandbox.");
            Assert.IsNotNull(_debugger, "SignalsDebugger missing in DangerMeterSandbox.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameSignals.Reset();
            Scene clean = SceneManager.CreateScene($"CleanAfterDRN07_{System.Guid.NewGuid():N}");
            SceneManager.SetActiveScene(clean);
            if (_loadedScene.IsValid() && _loadedScene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(_loadedScene);
                while (unload != null && !unload.isDone) yield return null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator MeterIsInvisibleInHeadset_AndUpdatesSignalsDebuggerAcrossModeSwitches()
        {
            // Verify zero visible renderers or canvases on DroneDangerMeter
            Assert.AreEqual(0, _meter.GetComponentsInChildren<Renderer>(true).Length,
                "Danger meter must not render any visible geometry in the headset.");
            Assert.AreEqual(0, _meter.GetComponentsInChildren<Canvas>(true).Length,
                "Danger meter must not render any UI Canvas in the headset.");
            Assert.IsFalse(_debugger.AutoRampDanger,
                "SignalsDebugger autoRampDanger must default to false when DroneDangerMeter is active.");

            var transitions = new List<DangerStage>();
            GameSignals.DangerStageChanged += stage => transitions.Add(stage);

            // Start run and switch to Drone mode
            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            _mode.SwitchModeImmediate(PlayerMode.Drone);
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);

            // Let Update run a few real frames and verify meter fills and SignalsDebugger mirrors it
            float startSeconds = GameSignals.DroneDangerSeconds;
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(GameSignals.DroneDangerSeconds, startSeconds + 0.1f,
                "Danger meter should fill automatically during Update in Drone mode.");
            Assert.AreEqual(GameSignals.DroneDangerSeconds, _meter.LiveDangerSeconds, 0.01f);

            // Drive across 10 s and 20 s thresholds cleanly
            _meter.Tick(10f);
            yield return null;
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            _meter.Tick(10f);
            yield return null;
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);
            CollectionAssert.AreEqual(new[] { DangerStage.Footsteps, DangerStage.Stairs }, transitions,
                "DangerStageChanged must fire once per stage boundary, never every frame.");

            // Switch back to Tower mode and verify automatic 2/s draining
            _mode.SwitchModeImmediate(PlayerMode.Tower);
            float towerStart = GameSignals.DroneDangerSeconds;
            yield return new WaitForSeconds(0.2f);
            Assert.Less(GameSignals.DroneDangerSeconds, towerStart - 0.25f,
                "Danger meter should drain at ~2/s automatically in Tower mode.");

            // RunEnded resets meter to 0 and Safe
            GameSignals.RaiseRunEnded(new RunResult { Score = 0, WaveReached = 1 });
            Assert.AreEqual(0f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
        }

        [UnityTest]
        public IEnumerator YieldsToSignalsDebugger_WhenAutoRampIsEnabled()
        {
            GameSignals.RunState = RunState.Playing;
            _mode.SwitchModeImmediate(PlayerMode.Tower);

            // When SignalsDebugger auto-ramp is active, DroneDangerMeter yields so they never fight
            _debugger.AutoRampDanger = true;
            _debugger.SetDangerSeconds(12f);
            yield return new WaitForSeconds(0.15f);

            Assert.IsTrue(_meter.YieldedToSignalsDebugger,
                "DroneDangerMeter should yield when SignalsDebugger.AutoRampDanger is enabled.");
            Assert.Greater(GameSignals.DroneDangerSeconds, 12f,
                "SignalsDebugger ramp should rise uncontested instead of being drained by Tower mode.");
        }
    }
}
