using System.Collections;
using System.Collections.Generic;
using BlindSpot.Haptics;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlindSpot.Audio.Tests
{
    public class ThreatHapticsPlayModeTests
    {
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string SandboxScenePath = "Assets/Amit/Audio/Scenes/ThreatHapticsSandbox.unity";

        private readonly List<GameObject> spawned = new List<GameObject>();
        private Scene? loadedSandboxScene;
        private RecordingBackend backend;
        private float fakeTime;

        private sealed class RecordingBackend : IHapticsBackend
        {
            public readonly List<(HapticHand Hand, float Frequency, float Amplitude, float Time)> Calls =
                new List<(HapticHand, float, float, float)>();

            public float CurrentTime;

            public void SetVibration(HapticHand singleHand, float frequency, float amplitude)
            {
                Calls.Add((singleHand, frequency, amplitude, CurrentTime));
            }

            public int CountActiveCalls(HapticHand hand)
            {
                int count = 0;
                for (int i = 0; i < Calls.Count; i++)
                {
                    if (Calls[i].Hand == hand && Calls[i].Amplitude > 0f)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        private sealed class FakeEnemy : IEnemyInfo
        {
            public Transform Transform { get; }
            public Vector3 Velocity { get; set; }
            public bool IsAlive { get; set; } = true;
            public bool IsOnStairs { get; set; }
            public bool IsFlanker { get; set; }

            public FakeEnemy(Transform transform)
            {
                Transform = transform;
            }
        }

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            HapticsArbitrator.Reset();
            loadedSandboxScene = null;
            fakeTime = 1f;
            backend = new RecordingBackend { CurrentTime = fakeTime };
            HapticsArbitrator.SetBackendForTesting(backend, () => fakeTime);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }
            spawned.Clear();

            if (loadedSandboxScene.HasValue && loadedSandboxScene.Value.IsValid() && loadedSandboxScene.Value.isLoaded)
            {
                Scene fallback = SceneManager.CreateScene("ThreatHapticsCleanupScene");
                SceneManager.SetActiveScene(fallback);
                SceneManager.UnloadSceneAsync(loadedSandboxScene.Value);
            }

            loadedSandboxScene = null;
            HapticsArbitrator.Reset();
            GameSignals.Reset();
        }

        private ThreatHaptics SpawnThreatHaptics(out Transform nestTransform)
        {
#if UNITY_EDITOR
            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
#else
            GameObject presencePrefab = null;
#endif
            Assert.IsNotNull(presencePrefab, $"Missing Presence.prefab at {PresencePrefabPath}");

            GameObject nestGo = new GameObject("MockNest");
            nestGo.transform.position = new Vector3(0f, 15f, 3.8f);
            spawned.Add(nestGo);
            nestTransform = nestGo.transform;

            GameObject presenceGo = Object.Instantiate(presencePrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(presenceGo);

            ThreatHaptics haptics = presenceGo.GetComponentInChildren<ThreatHaptics>(true);
            Assert.IsNotNull(haptics, "Presence must contain ThreatHaptics.");
            haptics.NestOverride = nestTransform;
            return haptics;
        }

        private FakeEnemy RegisterEnemy(string name, Vector3 pos, bool isOnStairs = false)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            spawned.Add(go);

            FakeEnemy enemy = new FakeEnemy(go.transform)
            {
                IsAlive = true,
                IsOnStairs = isOnStairs
            };
            GameSignals.Register(enemy);
            return enemy;
        }

        private void Advance(ThreatHaptics haptics, float totalSeconds, float dt = 0.05f)
        {
            int steps = Mathf.RoundToInt(totalSeconds / dt);
            for (int i = 0; i < steps; i++)
            {
                fakeTime += dt;
                backend.CurrentTime = fakeTime;
                HapticsArbitrator.Tick(fakeTime);
                haptics.StepHaptics(dt);
            }
        }

        [UnityTest]
        public IEnumerator ThreatHaptics_SilentOutsidePlayingOrOutOfRange_AndPulsesBothHandsWithin40m()
        {
            ThreatHaptics haptics = SpawnThreatHaptics(out Transform nest);
            yield return null;

            FakeEnemy enemy = RegisterEnemy("EnemyFar", nest.position + new Vector3(0f, 0f, 50f));

            // Ready state -> no pulses even if close
            GameSignals.RunState = RunState.Ready;
            enemy.Transform.position = nest.position + new Vector3(0f, 0f, 10f);
            Advance(haptics, 2.0f);
            Assert.AreEqual(0, haptics.PulsesTriggeredCount, "Must not pulse in RunState.Ready.");
            Assert.AreEqual(0, backend.CountActiveCalls(HapticHand.Left));
            Assert.AreEqual(0, backend.CountActiveCalls(HapticHand.Right));

            // GameOver state -> no pulses
            GameSignals.RunState = RunState.GameOver;
            Advance(haptics, 2.0f);
            Assert.AreEqual(0, haptics.PulsesTriggeredCount, "Must not pulse in RunState.GameOver.");

            // Playing, beyond 40 m -> no pulses
            GameSignals.RunState = RunState.Playing;
            enemy.Transform.position = nest.position + new Vector3(0f, 0f, 45f);
            Advance(haptics, 2.0f);
            Assert.AreEqual(0, haptics.PulsesTriggeredCount, "Must not pulse when closest enemy is > 40 m.");

            // Playing, within 40 m -> pulses BOTH controllers softly
            enemy.Transform.position = nest.position + new Vector3(0f, 0f, 38f);
            Advance(haptics, 0.1f);
            Assert.GreaterOrEqual(haptics.PulsesTriggeredCount, 1);
            Assert.GreaterOrEqual(backend.CountActiveCalls(HapticHand.Left), 1, "Threat pulse must trigger left controller.");
            Assert.GreaterOrEqual(backend.CountActiveCalls(HapticHand.Right), 1, "Threat pulse must trigger right controller.");
        }

        [UnityTest]
        public IEnumerator ThreatHaptics_SpeedsUpWithProximity_FastestOnStairs_AndWorksInDroneMode()
        {
            ThreatHaptics haptics = SpawnThreatHaptics(out Transform nest);
            yield return null;

            GameSignals.RunState = RunState.Playing;
            GameSignals.CurrentMode = PlayerMode.Tower;

            FakeEnemy enemy = RegisterEnemy("Approacher", nest.position + new Vector3(0f, 0f, 40f));

            // Measure pulses over 3 seconds at 40 m (~1.5 s interval)
            int startFar = haptics.PulsesTriggeredCount;
            Advance(haptics, 3.0f);
            int pulsesAt40m = haptics.PulsesTriggeredCount - startFar;
            float intervalAt40m = haptics.CurrentIntervalSeconds;
            Assert.AreEqual(1.5f, intervalAt40m, 0.05f, "Interval at 40 m should be ~1.5 s.");

            // Move to 10 m -> faster pulses
            enemy.Transform.position = nest.position + new Vector3(0f, 0f, 10f);
            int startNear = haptics.PulsesTriggeredCount;
            Advance(haptics, 3.0f);
            int pulsesAt10m = haptics.PulsesTriggeredCount - startNear;
            float intervalAt10m = haptics.CurrentIntervalSeconds;
            Assert.Less(intervalAt10m, intervalAt40m, "Pulse interval must get faster as enemy gets closer.");
            Assert.Greater(pulsesAt10m, pulsesAt40m, "Closer enemy must trigger more pulses in the same window.");

            // Put enemy on stairs -> fastest (~0.25 s)
            enemy.IsOnStairs = true;
            int startStairs = haptics.PulsesTriggeredCount;
            Advance(haptics, 2.0f);
            int pulsesOnStairs = haptics.PulsesTriggeredCount - startStairs;
            Assert.AreEqual(0.25f, haptics.CurrentIntervalSeconds, 0.02f, "Stairs interval must be ~0.25 s.");
            Assert.GreaterOrEqual(pulsesOnStairs, 7, "Stairs should pulse ~4 times per second.");

            // Switch to Drone mode -> pulses must continue uninterrupted
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            int startDrone = haptics.PulsesTriggeredCount;
            Advance(haptics, 1.5f);
            int pulsesInDrone = haptics.PulsesTriggeredCount - startDrone;
            Assert.GreaterOrEqual(pulsesInDrone, 5, "Threat warning pulses must continue in Drone mode.");
        }

        [UnityTest]
        public IEnumerator ThreatHaptics_NeverCutsOffActiveWeaponRecoilPulse()
        {
            ThreatHaptics haptics = SpawnThreatHaptics(out Transform nest);
            yield return null;

            GameSignals.RunState = RunState.Playing;
            RegisterEnemy("StairThreat", nest.position + new Vector3(0f, 0f, 5f), isOnStairs: true);

            // Start a strong rifle recoil pulse on both hands for 0.15 s
            bool recoilStarted = HapticsArbitrator.TryPlayPulse(
                HapticHand.Both,
                HapticPriority.WeaponRecoil,
                frequency: 0.9f,
                amplitude: 0.95f,
                durationSeconds: 0.15f);
            Assert.IsTrue(recoilStarted);

            int callsAfterRecoil = backend.Calls.Count;

            // ThreatHaptics tries to fire immediately while recoil is still active (0.05 s elapsed < 0.15 s)
            fakeTime += 0.05f;
            backend.CurrentTime = fakeTime;
            haptics.StepHaptics(0.05f);

            // Verify ZERO ThreatWarning calls overwrote or stopped either controller during recoil
            Assert.AreEqual(callsAfterRecoil, backend.Calls.Count,
                "Threat warning must not overwrite or stop active weapon recoil on either controller.");
            Assert.IsTrue(HapticsArbitrator.IsRecoilActive(HapticHand.Left));
            Assert.IsTrue(HapticsArbitrator.IsRecoilActive(HapticHand.Right));

            // Test single-hand sidearm recoil on Right hand: Left can still receive threat pulse, Right stays untouched!
            HapticsArbitrator.Reset();
            HapticsArbitrator.SetBackendForTesting(backend, () => fakeTime);
            backend.Calls.Clear();

            Assert.IsTrue(HapticsArbitrator.TryPlayPulse(
                HapticHand.Right,
                HapticPriority.WeaponRecoil,
                frequency: 0.85f,
                amplitude: 0.85f,
                durationSeconds: 0.12f));

            bool threatAcceptedLeftOnly = HapticsArbitrator.TryPlayPulse(
                HapticHand.Both,
                HapticPriority.ThreatWarning,
                frequency: 0.25f,
                amplitude: 0.2f,
                durationSeconds: 0.05f);
            Assert.IsTrue(threatAcceptedLeftOnly, "Unoccupied left hand can still receive threat pulse.");

            // Check that Right hand was NEVER touched after the initial recoil call
            int rightCalls = 0;
            for (int i = 0; i < backend.Calls.Count; i++)
            {
                if (backend.Calls[i].Hand == HapticHand.Right)
                {
                    rightCalls++;
                    Assert.AreEqual(0.85f, backend.Calls[i].Amplitude, 0.001f,
                        "Right hand recoil must remain completely uninterrupted.");
                }
            }
            Assert.AreEqual(1, rightCalls, "Threat warning must not send a second call to the recoiling right hand.");
        }

        [UnityTest]
        public IEnumerator ThreatHapticsSandbox_LoadsCleanlyWithPresenceAndApproachingTarget()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#endif
            Scene active = SceneManager.GetActiveScene();
            loadedSandboxScene = active;
            Assert.AreEqual("ThreatHapticsSandbox", active.name);

            yield return null;

            ThreatHaptics haptics = Object.FindFirstObjectByType<ThreatHaptics>();
            Assert.IsNotNull(haptics, "ThreatHapticsSandbox must contain Presence with ThreatHaptics.");

            GameSignals.RunState = RunState.Playing;
            yield return null;
            yield return null;

            Assert.IsTrue(haptics.IsWarningActive,
                "Approaching TestTarget in ThreatHapticsSandbox should activate threat warning during Playing.");
        }
    }
}
