using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Audio.Tests
{
    public class DroneHeartbeatPlayModeTests
    {
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RunState = RunState.Playing;
            GameSignals.CurrentMode = PlayerMode.Tower;
            GameSignals.DroneDangerSeconds = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }

            spawned.Clear();
            GameSignals.Reset();
        }

        private DroneHeartbeat SpawnPresenceHeartbeat()
        {
            GameObject listenerGo = new GameObject("TestListener");
            listenerGo.AddComponent<AudioListener>();
            spawned.Add(listenerGo);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            Assert.IsNotNull(prefab, $"Expected Presence.prefab at {PresencePrefabPath}");

            GameObject instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            spawned.Add(instance);

            DroneHeartbeat heartbeat = instance.GetComponentInChildren<DroneHeartbeat>(true);
            Assert.IsNotNull(heartbeat, "Presence instance must contain DroneHeartbeat.");
            return heartbeat;
        }

        [UnityTest]
        public IEnumerator DroneMode_SilentBelow5s_RampsVolumeAndTempoTo20s()
        {
            DroneHeartbeat heartbeat = SpawnPresenceHeartbeat();
            yield return null;

            GameSignals.RaiseModeChanged(PlayerMode.Drone);

            // Below 5 s -> completely silent
            GameSignals.DroneDangerSeconds = 4.9f;
            heartbeat.StepHeartbeat(0.1f);
            Assert.AreEqual(0f, heartbeat.CurrentNormalizedVolume, 0.0001f);
            Assert.AreEqual(0f, heartbeat.CurrentVolume, 0.0001f);
            Assert.IsFalse(heartbeat.IsAudible);

            // Early danger (5.5 s) -> low volume, near 70 bpm
            GameSignals.DroneDangerSeconds = 5.5f;
            heartbeat.ResetTelemetry();
            for (int i = 0; i < 60; i++)
            {
                heartbeat.StepHeartbeat(0.1f); // 6.0 s elapsed
            }

            int slowBeats = heartbeat.BeatCount;
            float lowVolume = heartbeat.CurrentVolume;
            float lowBpm = heartbeat.CurrentBpm;
            Assert.Greater(lowVolume, 0f);
            Assert.Less(lowVolume, heartbeat.MaxVolume * 0.2f);
            Assert.AreEqual(72.33f, lowBpm, 1.5f);

            // Full danger (20 s) -> full volume, 140 bpm (~2x beat rate)
            GameSignals.DroneDangerSeconds = 20f;
            heartbeat.ResetTelemetry();
            for (int i = 0; i < 60; i++)
            {
                heartbeat.StepHeartbeat(0.1f); // 6.0 s elapsed
            }

            int fastBeats = heartbeat.BeatCount;
            Assert.AreEqual(1f, heartbeat.CurrentNormalizedVolume, 0.001f);
            Assert.AreEqual(heartbeat.MaxVolume, heartbeat.CurrentVolume, 0.001f);
            Assert.AreEqual(140f, heartbeat.CurrentBpm, 0.1f);
            Assert.Greater(fastBeats, slowBeats, "Heartbeat tempo at 20 s must produce more beats than near 5 s.");
            Assert.GreaterOrEqual(fastBeats, 13, "6 s at 140 bpm should fire ~14 beats.");
            Assert.LessOrEqual(slowBeats, 9, "6 s near 72 bpm should fire ~7-8 beats.");
        }

        [UnityTest]
        public IEnumerator ReturningToTower_FadesOutWithin2Seconds_EvenWhileDangerRemainsHigh()
        {
            DroneHeartbeat heartbeat = SpawnPresenceHeartbeat();
            yield return null;

            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            GameSignals.DroneDangerSeconds = 20f;
            heartbeat.StepHeartbeat(0.05f);
            Assert.AreEqual(1f, heartbeat.CurrentNormalizedVolume, 0.001f);

            // Switch back to Tower while danger meter stays high (draining slowly)
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            GameSignals.DroneDangerSeconds = 18.5f;

            // Halfway (~1.0 s) -> about half volume
            for (int i = 0; i < 20; i++)
            {
                heartbeat.StepHeartbeat(0.05f);
            }

            Assert.AreEqual(0.5f, heartbeat.CurrentNormalizedVolume, 0.08f,
                "Heartbeat should be roughly half-faded 1 s after returning to Tower.");

            // After 2.05 s total -> completely faded out even though danger is still 16 s
            GameSignals.DroneDangerSeconds = 16f;
            for (int i = 0; i < 21; i++)
            {
                heartbeat.StepHeartbeat(0.05f);
            }

            Assert.AreEqual(0f, heartbeat.CurrentNormalizedVolume, 0.001f,
                "Heartbeat must finish fading out within ~2 s of returning to Tower.");
            Assert.AreEqual(0f, heartbeat.CurrentVolume, 0.001f);
            Assert.IsFalse(heartbeat.IsAudible);
        }

        [UnityTest]
        public IEnumerator RunEnded_StopsHeartbeatImmediately_AndResumesOnRunStarted()
        {
            DroneHeartbeat heartbeat = SpawnPresenceHeartbeat();
            yield return null;

            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            GameSignals.DroneDangerSeconds = 20f;
            heartbeat.StepHeartbeat(0.05f);
            Assert.IsTrue(heartbeat.IsAudible);

            GameSignals.RunState = RunState.GameOver;
            GameSignals.RaiseRunEnded(default);

            Assert.AreEqual(0f, heartbeat.CurrentNormalizedVolume, 0.0001f);
            Assert.AreEqual(0f, heartbeat.CurrentVolume, 0.0001f);
            Assert.IsFalse(heartbeat.IsAudible);
            Assert.IsTrue(heartbeat.IsStoppedByRunEnd);

            // Stays silent while GameOver even if danger is non-zero
            heartbeat.StepHeartbeat(0.1f);
            Assert.IsFalse(heartbeat.IsAudible);

            // Resumes cleanly on new run
            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            GameSignals.DroneDangerSeconds = 15f;
            heartbeat.StepHeartbeat(0.05f);
            Assert.IsTrue(heartbeat.IsAudible);
            Assert.Greater(heartbeat.CurrentVolume, 0f);
        }

        [UnityTest]
        public IEnumerator SignalsDebuggerAutoRamp_DrivesHeartbeatBuildAndSpeedup()
        {
            DroneHeartbeat heartbeat = SpawnPresenceHeartbeat();
            GameObject debugGo = new GameObject("SignalsDebugger");
            SignalsDebugger debugger = debugGo.AddComponent<SignalsDebugger>();
            spawned.Add(debugGo);
            yield return null;

            GameSignals.RunState = RunState.Ready; // Matches sandbox default state
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            GameSignals.DroneDangerSeconds = 0f;

            // Ramp 0 -> 4 s: still silent
            for (int i = 0; i < 40; i++)
            {
                debugger.StepAutoRampDanger(0.1f);
                heartbeat.StepHeartbeat(0.1f);
            }

            Assert.AreEqual(0f, heartbeat.CurrentVolume, 0.001f, "Should remain silent below 5 s during auto ramp.");

            // Ramp 4 -> 12.5 s: building volume and tempo
            for (int i = 0; i < 85; i++)
            {
                debugger.StepAutoRampDanger(0.1f);
                heartbeat.StepHeartbeat(0.1f);
            }

            float midVol = heartbeat.CurrentVolume;
            float midBpm = heartbeat.CurrentBpm;
            Assert.Greater(midVol, 0.1f);
            Assert.Greater(midBpm, 95f);

            // Ramp 12.5 -> 20.5 s: reaches full volume and 140 bpm
            for (int i = 0; i < 80; i++)
            {
                debugger.StepAutoRampDanger(0.1f);
                heartbeat.StepHeartbeat(0.1f);
            }

            Assert.AreEqual(heartbeat.MaxVolume, heartbeat.CurrentVolume, 0.01f);
            Assert.AreEqual(140f, heartbeat.CurrentBpm, 0.5f);
        }
    }
}
