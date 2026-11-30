using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.GameFlow.Tests
{
    public class RunFlowEditModeTests
    {
        private const string PrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";

        private GameObject instance;
        private RunFlowController controller;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"Expected GameFlow prefab at {PrefabPath}");

            instance = Object.Instantiate(prefab);
            controller = instance.GetComponent<RunFlowController>();
            Assert.IsNotNull(controller, "GameFlow prefab must contain RunFlowController.");

            controller.ResetToReady();
            controller.BindSignals();
        }

        [TearDown]
        public void TearDown()
        {
            if (controller != null)
            {
                controller.UnbindSignals();
            }

            if (instance != null)
            {
                Object.DestroyImmediate(instance);
            }

            GameSignals.Reset();
        }

        [Test]
        public void GameFlow_StartsInReadyState()
        {
            Assert.AreEqual(RunState.Ready, controller.CurrentState);
            Assert.AreEqual(RunState.Ready, GameSignals.RunState);
        }

        [Test]
        public void StartRun_FromReady_EntersPlayingOnce_AndDoubleStartIsIgnored()
        {
            int startedCount = 0;
            GameSignals.RunStarted += () => startedCount++;

            Assert.IsTrue(controller.StartRun(), "First StartRun from Ready should succeed.");
            Assert.AreEqual(RunState.Playing, controller.CurrentState);
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);
            Assert.AreEqual(1, startedCount);

            // Second StartRun while Playing must be ignored
            Assert.IsFalse(controller.StartRun(), "StartRun while Playing must be ignored.");
            Assert.AreEqual(RunState.Playing, controller.CurrentState);
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);
            Assert.AreEqual(1, startedCount, "RunStarted must not fire on double StartRun.");
        }

        [Test]
        public void PlayerCaught_WhilePlaying_EndsRunWithScoreAndWave()
        {
            List<RunResult> results = new List<RunResult>();
            GameSignals.RunEnded += r => results.Add(r);

            controller.StartRun();
            GameSignals.Score = 1350;
            GameSignals.CurrentWave = 4;

            GameSignals.RaisePlayerCaught(null);

            Assert.AreEqual(RunState.GameOver, controller.CurrentState);
            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
            Assert.AreEqual(1, results.Count, "RunEnded must fire once.");
            Assert.AreEqual(1350, results[0].Score);
            Assert.AreEqual(4, results[0].WaveReached);
            Assert.AreEqual(1350, controller.LastRunResult.Score);
            Assert.AreEqual(4, controller.LastRunResult.WaveReached);
        }

        [Test]
        public void PlayerCaught_OutsidePlaying_IsIgnored()
        {
            int endedCount = 0;
            GameSignals.RunEnded += _ => endedCount++;

            // Ready state: PlayerCaught must be ignored
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(RunState.Ready, controller.CurrentState);
            Assert.AreEqual(RunState.Ready, GameSignals.RunState);
            Assert.AreEqual(0, endedCount);

            // Playing -> GameOver
            controller.StartRun();
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(RunState.GameOver, controller.CurrentState);
            Assert.AreEqual(1, endedCount);

            // GameOver state: additional PlayerCaught must be ignored
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(RunState.GameOver, controller.CurrentState);
            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
            Assert.AreEqual(1, endedCount);
        }

        [Test]
        public void FullCycle_ReadyToPlayingToGameOverToPlaying_FiresEachEventOncePerStep()
        {
            int startedCount = 0;
            List<RunResult> endedResults = new List<RunResult>();
            GameSignals.RunStarted += () => startedCount++;
            GameSignals.RunEnded += r => endedResults.Add(r);

            // Start run 1
            Assert.IsTrue(controller.StartRun());
            Assert.AreEqual(1, startedCount);
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);

            // End run 1
            GameSignals.Score = 500;
            GameSignals.CurrentWave = 2;
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(1, endedResults.Count);
            Assert.AreEqual(500, endedResults[0].Score);
            Assert.AreEqual(2, endedResults[0].WaveReached);
            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);

            // Restart into run 2
            Assert.IsTrue(controller.StartRun());
            Assert.AreEqual(2, startedCount);
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);

            // End run 2 with updated score/wave
            GameSignals.Score = 2400;
            GameSignals.CurrentWave = 6;
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(2, endedResults.Count);
            Assert.AreEqual(2400, endedResults[1].Score);
            Assert.AreEqual(6, endedResults[1].WaveReached);
            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
        }
    }
}
