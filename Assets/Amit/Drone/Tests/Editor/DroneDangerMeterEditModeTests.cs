using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEngine;

namespace BlindSpot.Drone.Tests
{
    public class DroneDangerMeterEditModeTests
    {
        private GameObject _host;
        private DroneDangerMeter _meter;
        private DroneDangerConfig _config;
        private List<DangerStage> _stageEvents;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            _stageEvents = new List<DangerStage>();
            GameSignals.DangerStageChanged += stage => _stageEvents.Add(stage);

            _config = ScriptableObject.CreateInstance<DroneDangerConfig>();
            _config.fillRatePerSecond = 1f;
            _config.drainRatePerSecond = 2f;
            _config.maxDangerSeconds = 30f;
            _config.footstepsThresholdSeconds = 10f;
            _config.stairsThresholdSeconds = 20f;

            _host = new GameObject("DroneDangerMeterTestHost");
            _meter = _host.AddComponent<DroneDangerMeter>();
            _meter.SetConfig(_config);
            _meter.BindSignals();

            GameSignals.RunState = RunState.Playing;
            GameSignals.CurrentMode = PlayerMode.Tower;
        }

        [TearDown]
        public void TearDown()
        {
            if (_meter != null) _meter.UnbindSignals();
            if (_host != null) Object.DestroyImmediate(_host);
            if (_config != null) Object.DestroyImmediate(_config);
            GameSignals.Reset();
        }

        [Test]
        public void DroneMode_FillsAt1PerSecond_ClampsAt30_AndRaisesStageOncePerBoundary()
        {
            GameSignals.CurrentMode = PlayerMode.Drone;

            // Tick 0.5 s x 19 = 9.5 s -> still Safe, 0 stage events
            for (int i = 0; i < 19; i++)
            {
                _meter.Tick(0.5f);
            }

            Assert.AreEqual(9.5f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
            Assert.AreEqual(0, _stageEvents.Count, "Should stay Safe below 10 s.");

            // Cross 10 s -> Footsteps fires once
            _meter.Tick(0.5f);
            Assert.AreEqual(10f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);
            CollectionAssert.AreEqual(new[] { DangerStage.Footsteps }, _stageEvents);

            // Multiple ticks inside [10, 20) -> no duplicate events
            for (int i = 0; i < 19; i++)
            {
                _meter.Tick(0.5f);
            }

            Assert.AreEqual(19.5f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);
            Assert.AreEqual(1, _stageEvents.Count, "DangerStageChanged must not fire every frame.");

            // Cross 20 s -> Stairs fires once
            _meter.Tick(0.5f);
            Assert.AreEqual(20f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);
            CollectionAssert.AreEqual(new[] { DangerStage.Footsteps, DangerStage.Stairs }, _stageEvents);

            // Tick past 30 s -> clamps at 30, still only 2 total stage events
            for (int i = 0; i < 30; i++)
            {
                _meter.Tick(0.5f);
            }

            Assert.AreEqual(30f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);
            Assert.AreEqual(2, _stageEvents.Count);
        }

        [Test]
        public void TowerMode_DrainsAt2PerSecond_AndClampsAtZero()
        {
            GameSignals.CurrentMode = PlayerMode.Drone;
            _meter.Tick(26f);
            Assert.AreEqual(26f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);
            _stageEvents.Clear();

            // Switch to Tower: drains at 2/s
            GameSignals.CurrentMode = PlayerMode.Tower;

            // 3 s in tower -> 26 - 6 = 20 s (still Stairs)
            _meter.Tick(3f);
            Assert.AreEqual(20f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);
            Assert.AreEqual(0, _stageEvents.Count);

            // +0.5 s -> 19 s (drops to Footsteps once)
            _meter.Tick(0.5f);
            Assert.AreEqual(19f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);
            CollectionAssert.AreEqual(new[] { DangerStage.Footsteps }, _stageEvents);

            // +5 s -> 9 s (drops to Safe once)
            _meter.Tick(5f);
            Assert.AreEqual(9f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
            CollectionAssert.AreEqual(new[] { DangerStage.Footsteps, DangerStage.Safe }, _stageEvents);

            // +10 s -> clamps at 0, no extra events
            _meter.Tick(10f);
            Assert.AreEqual(0f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
            Assert.AreEqual(2, _stageEvents.Count);
        }

        [Test]
        public void DroneTowerDroneSequence_TracksExactSecondsAndTransitions()
        {
            // Drone 14 s -> 14 s (Footsteps)
            GameSignals.CurrentMode = PlayerMode.Drone;
            _meter.Tick(14f);
            Assert.AreEqual(14f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            // Tower 3 s -> 14 - 6 = 8 s (Safe)
            GameSignals.CurrentMode = PlayerMode.Tower;
            _meter.Tick(3f);
            Assert.AreEqual(8f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);

            // Drone 4 s -> 8 + 4 = 12 s (Footsteps again)
            GameSignals.CurrentMode = PlayerMode.Drone;
            _meter.Tick(4f);
            Assert.AreEqual(12f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            // Drone 9 s -> 12 + 9 = 21 s (Stairs)
            _meter.Tick(9f);
            Assert.AreEqual(21f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);

            // Tower 1 s -> 21 - 2 = 19 s (Footsteps)
            GameSignals.CurrentMode = PlayerMode.Tower;
            _meter.Tick(1f);
            Assert.AreEqual(19f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            // Drone 1.5 s -> 19 + 1.5 = 20.5 s (Stairs again)
            GameSignals.CurrentMode = PlayerMode.Drone;
            _meter.Tick(1.5f);
            Assert.AreEqual(20.5f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);

            CollectionAssert.AreEqual(
                new[]
                {
                    DangerStage.Footsteps,
                    DangerStage.Safe,
                    DangerStage.Footsteps,
                    DangerStage.Stairs,
                    DangerStage.Footsteps,
                    DangerStage.Stairs,
                },
                _stageEvents);
        }

        [Test]
        public void OnlyCountsWhilePlaying_AndResetsOnRunStartedAndRunEnded()
        {
            GameSignals.CurrentMode = PlayerMode.Drone;

            // Ready state: no change
            GameSignals.RunState = RunState.Ready;
            _meter.Tick(12f);
            Assert.AreEqual(0f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
            Assert.AreEqual(0, _stageEvents.Count);

            // Playing: fills to 15 s (Footsteps)
            GameSignals.RunState = RunState.Playing;
            _meter.Tick(15f);
            Assert.AreEqual(15f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            // GameOver state: does not tick
            GameSignals.RunState = RunState.GameOver;
            _meter.Tick(10f);
            Assert.AreEqual(15f, GameSignals.DroneDangerSeconds, 0.001f);

            // RunEnded resets to 0 and Safe
            GameSignals.RaiseRunEnded(new RunResult { Score = 50, WaveReached = 1 });
            Assert.AreEqual(0f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);

            // Fill again then RunStarted resets to 0 and Safe
            GameSignals.RunState = RunState.Playing;
            _meter.Tick(22f);
            Assert.AreEqual(22f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);

            GameSignals.RaiseRunStarted();
            Assert.AreEqual(0f, GameSignals.DroneDangerSeconds, 0.001f);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
        }

        [Test]
        public void CustomConfigThresholds_AreRespected()
        {
            _config.footstepsThresholdSeconds = 4f;
            _config.stairsThresholdSeconds = 8f;
            _config.maxDangerSeconds = 12f;

            GameSignals.CurrentMode = PlayerMode.Drone;
            _meter.Tick(4f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            _meter.Tick(4f);
            Assert.AreEqual(DangerStage.Stairs, GameSignals.DangerStage);

            _meter.Tick(10f);
            Assert.AreEqual(12f, GameSignals.DroneDangerSeconds, 0.001f);
        }
    }
}
