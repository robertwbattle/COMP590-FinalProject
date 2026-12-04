using System.Collections;
using System.Collections.Generic;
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
    public class EnemySpatialAudioPlayModeTests
    {
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";
        private const string SandboxScenePath = "Assets/Amit/Audio/Scenes/EnemyAudioSandbox.unity";

        private readonly List<GameObject> spawned = new List<GameObject>();
        private Scene? loadedSandboxScene;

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
            loadedSandboxScene = null;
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
                Scene fallback = SceneManager.CreateScene("EnemyAudioCleanupScene");
                SceneManager.SetActiveScene(fallback);
                SceneManager.UnloadSceneAsync(loadedSandboxScene.Value);
            }

            loadedSandboxScene = null;
            GameSignals.Reset();
        }

        private EnemyAudioManager SpawnPresenceAndListener(out Transform listenerTransform)
        {
#if UNITY_EDITOR
            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
#else
            GameObject presencePrefab = null;
#endif
            Assert.IsNotNull(presencePrefab, $"Missing Presence.prefab at {PresencePrefabPath}");

            GameObject listenerGo = new GameObject("TestTowerListener");
            listenerGo.AddComponent<AudioListener>();
            listenerGo.transform.position = new Vector3(0f, 16.6f, 3.8f);
            spawned.Add(listenerGo);
            listenerTransform = listenerGo.transform;

            GameObject presenceGo = Object.Instantiate(presencePrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(presenceGo);

            EnemyAudioManager manager = presenceGo.GetComponentInChildren<EnemyAudioManager>(true);
            Assert.IsNotNull(manager, "Presence must contain EnemyAudioManager.");
            manager.ListenerOverride = listenerTransform;
            return manager;
        }

        private FakeEnemy CreateFakeEnemy(string name, Vector3 pos, Vector3 velocity, bool isOnStairs = false)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            spawned.Add(go);

            FakeEnemy enemy = new FakeEnemy(go.transform)
            {
                Velocity = velocity,
                IsAlive = true,
                IsOnStairs = isOnStairs
            };

            GameSignals.Register(enemy);
            GameSignals.RaiseEnemySpawned(enemy);
            return enemy;
        }

        [UnityTest]
        public IEnumerator SpawnedEnemy_GetsFollowingEmitter_AndUnbindsOnDeathOrRemoval()
        {
            EnemyAudioManager manager = SpawnPresenceAndListener(out _);
            yield return null;

            FakeEnemy enemy = CreateFakeEnemy("WalkerA", new Vector3(4f, 0f, 18f), Vector3.forward * 2f);
            manager.StepAudio(0.05f);

            Assert.AreEqual(1, manager.ActiveVoiceCount);
            Assert.IsTrue(manager.TryGetEmitterForEnemy(enemy, out EnemyAudioEmitter emitter));
            Assert.IsTrue(emitter.gameObject.activeSelf);
            Assert.AreEqual(enemy.Transform.position.x, emitter.transform.position.x, 0.01f);
            Assert.AreEqual(enemy.Transform.position.z, emitter.transform.position.z, 0.01f);

            // Move enemy and verify emitter follows
            enemy.Transform.position = new Vector3(-7f, 0f, 25f);
            manager.StepAudio(0.05f);
            Assert.AreEqual(-7f, emitter.transform.position.x, 0.01f);
            Assert.AreEqual(25f, emitter.transform.position.z, 0.01f);

            // Kill enemy and verify emitter immediately unbinds and disables
            enemy.IsAlive = false;
            GameSignals.Unregister(enemy);
            GameSignals.RaiseEnemyKilled(new KillInfo { Position = enemy.Transform.position });

            Assert.AreEqual(0, manager.ActiveVoiceCount);
            Assert.IsFalse(manager.TryGetEmitterForEnemy(enemy, out _));
            Assert.IsFalse(emitter.IsBound);
            Assert.IsFalse(emitter.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Footsteps_ScaleWithVelocity_AndStairsUseCreaksAndEcho()
        {
            EnemyAudioManager manager = SpawnPresenceAndListener(out _);
            yield return null;

            // Stationary enemy produces 0 steps
            FakeEnemy idle = CreateFakeEnemy("IdleEnemy", new Vector3(0f, 0f, 15f), Vector3.zero, isOnStairs: false);
            for (int i = 0; i < 40; i++)
            {
                manager.StepAudio(0.05f);
            }
            Assert.IsTrue(manager.TryGetEmitterForEnemy(idle, out EnemyAudioEmitter idleEmitter));
            Assert.AreEqual(0, idleEmitter.FootstepCount, "Stationary enemy should not emit footsteps.");

            // Slow vs fast ground walkers
            FakeEnemy slow = CreateFakeEnemy("SlowEnemy", new Vector3(-5f, 0f, 15f), Vector3.forward * 1.2f, isOnStairs: false);
            FakeEnemy fast = CreateFakeEnemy("FastEnemy", new Vector3(5f, 0f, 15f), Vector3.forward * 3.6f, isOnStairs: false);
            for (int i = 0; i < 60; i++)
            {
                manager.StepAudio(0.05f);
            }
            Assert.IsTrue(manager.TryGetEmitterForEnemy(slow, out EnemyAudioEmitter slowEmitter));
            Assert.IsTrue(manager.TryGetEmitterForEnemy(fast, out EnemyAudioEmitter fastEmitter));
            Assert.Greater(slowEmitter.FootstepCount, 0);
            Assert.Greater(fastEmitter.FootstepCount, slowEmitter.FootstepCount,
                $"Faster enemy ({fastEmitter.FootstepCount} steps) should step faster than slower enemy ({slowEmitter.FootstepCount} steps).");
            Assert.IsFalse(fastEmitter.StairEchoFilter.enabled, "Ground walker must not enable stair echo.");

            // Switch to stairs and verify stair clips + echo filter turn on
            fast.IsOnStairs = true;
            int beforeStairSteps = fastEmitter.StairStepCount;
            for (int i = 0; i < 30; i++)
            {
                manager.StepAudio(0.05f);
            }
            Assert.IsTrue(fastEmitter.StairEchoFilter.enabled, "Stair climber must enable stairwell echo filter.");
            Assert.Greater(fastEmitter.StairStepCount, beforeStairSteps, "Stair climber must emit stair footsteps.");
            Assert.IsTrue(fastEmitter.LastFootstepWasOnStairs);
        }

        [UnityTest]
        public IEnumerator VoiceBarks_PlayWithin30m_AndStaySilentBeyond30m()
        {
            EnemyAudioManager manager = SpawnPresenceAndListener(out Transform listener);
            yield return null;

            // Place one enemy at 12 m from listener (within 30 m) and one at 36 m (beyond 30 m)
            FakeEnemy nearEnemy = CreateFakeEnemy("NearBarker", listener.position + new Vector3(0f, 0f, 12f), Vector3.zero);
            FakeEnemy farEnemy = CreateFakeEnemy("FarSilent", listener.position + new Vector3(0f, 0f, 36f), Vector3.zero);

            // Advance 15 seconds (> maxBarkInterval 12 s)
            for (int i = 0; i < 150; i++)
            {
                manager.StepAudio(0.1f);
            }

            Assert.IsTrue(manager.TryGetEmitterForEnemy(nearEnemy, out EnemyAudioEmitter nearEmitter));
            Assert.IsTrue(manager.TryGetEmitterForEnemy(farEnemy, out EnemyAudioEmitter farEmitter));
            Assert.GreaterOrEqual(nearEmitter.BarkCount, 1, "Enemy within 30 m should bark within 15 s.");
            Assert.AreEqual(0, farEmitter.BarkCount, "Enemy beyond 30 m must not bark.");
        }

        [UnityTest]
        public IEnumerator WaveFiveStress_CapsAtEightVoices_AndClosestEightAlwaysWin()
        {
            EnemyAudioManager manager = SpawnPresenceAndListener(out Transform listener);
            yield return null;

            const int totalEnemies = 15;
            List<FakeEnemy> enemies = new List<FakeEnemy>(totalEnemies);
            for (int i = 0; i < totalEnemies; i++)
            {
                float dist = 6f + i * 3f; // 6 m, 9 m, ..., 48 m
                FakeEnemy e = CreateFakeEnemy($"Wave5_{i:D2}", listener.position + new Vector3(0f, 0f, dist), Vector3.forward * 2f);
                enemies.Add(e);
            }

            manager.StepAudio(0.05f);

            Assert.AreEqual(EnemyAudioManager.HardMaxVoices, manager.ActiveVoiceCount,
                "Active voices must be capped at 8 even with 15 wave-5 enemies alive.");

            for (int i = 0; i < totalEnemies; i++)
            {
                bool hasVoice = manager.TryGetEmitterForEnemy(enemies[i], out _);
                if (i < EnemyAudioManager.HardMaxVoices)
                {
                    Assert.IsTrue(hasVoice, $"Closest enemy #{i} should hold one of the 8 voices.");
                }
                else
                {
                    Assert.IsFalse(hasVoice, $"Far enemy #{i} must not hold a voice when 8 closer enemies exist.");
                }
            }

            // Move the farthest enemy right next to the tower (2 m) -> it must steal a voice from enemy #7
            enemies[totalEnemies - 1].Transform.position = listener.position + new Vector3(0f, 0f, 2f);
            manager.StepAudio(0.05f);

            Assert.AreEqual(EnemyAudioManager.HardMaxVoices, manager.ActiveVoiceCount,
                "Active voices must remain capped at 8 after reprioritization.");
            Assert.IsTrue(manager.TryGetEmitterForEnemy(enemies[totalEnemies - 1], out _),
                "Newly closest enemy must immediately win a voice slot.");
            Assert.IsFalse(manager.TryGetEmitterForEnemy(enemies[EnemyAudioManager.HardMaxVoices - 1], out _),
                "Former 8th-closest enemy must yield its voice slot.");
        }

        [UnityTest]
        public IEnumerator EnemyAudioSandbox_StairEmitterIsBehindNest_AndStaysAtTowerListenerInDroneMode()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#endif
            Scene active = SceneManager.GetActiveScene();
            loadedSandboxScene = active;
            Assert.AreEqual("EnemyAudioSandbox", active.name);

            yield return null;
            yield return null;

            EnemyAudioManager manager = Object.FindFirstObjectByType<EnemyAudioManager>();
            TowerAnchors anchors = Object.FindFirstObjectByType<TowerAnchors>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(anchors);

            // Find the stair walker TestTarget
            TestTarget[] targets = Object.FindObjectsByType<TestTarget>(FindObjectsSortMode.None);
            TestTarget stairWalker = null;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i].IsOnStairs)
                {
                    stairWalker = targets[i];
                    break;
                }
            }

            Assert.IsNotNull(stairWalker, "EnemyAudioSandbox must contain a stairwell TestTarget (IsOnStairs = true).");
            Assert.IsTrue(manager.TryGetEmitterForEnemy(stairWalker, out EnemyAudioEmitter stairEmitter),
                "Stair walker must have a bound 3D EnemyAudioEmitter.");
            Assert.IsTrue(stairEmitter.StairEchoFilter.enabled,
                "Stair walker emitter must enable stairwell echo.");

            // Verify stairwell emitter sits behind the player facing down Center Avenue from the Nest
            Vector3 nestForward = anchors.Nest.forward;
            Vector3 toStairs = stairEmitter.transform.position - anchors.Nest.position;
            toStairs.y = 0f;
            Assert.Less(Vector3.Dot(nestForward.normalized, toStairs.normalized), 0f,
                "Stairwell footsteps must originate from behind the player at the rifle.");

            // Switch to Drone mode and confirm tower listener stays at the Nest so rear stair audio persists
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            yield return null;

            AudioListener activeListener = Object.FindFirstObjectByType<AudioListener>();
            Assert.IsNotNull(activeListener);
            float listenerDistFromNest = Vector3.Distance(activeListener.transform.position, anchors.Nest.position);
            Assert.Less(listenerDistFromNest, 4f,
                "AudioListener must remain at the tower nest in Drone mode so rear stair footsteps are still heard from behind.");
            Assert.IsTrue(manager.TryGetEmitterForEnemy(stairWalker, out _),
                "Stair walker must remain tracked and audible in Drone mode.");
        }

        [UnityTest]
        public IEnumerator DestroyedLiveEnemy_UnbindsVoiceWithoutThrowing_AndAllowsNewEnemyToBind()
        {
            EnemyAudioManager manager = SpawnPresenceAndListener(out Transform listener);
            yield return null;

            GameObject firstGo = new GameObject("DestroyedLiveEnemy");
            firstGo.transform.position = listener.position + new Vector3(0f, 0f, 12f);
            spawned.Add(firstGo);
            TestTarget firstEnemy = firstGo.AddComponent<TestTarget>();

            manager.StepAudio(0.05f);

            Assert.IsTrue(firstEnemy.IsAlive, "TestTarget should be alive before Destroy.");
            Assert.AreEqual(1, manager.ActiveVoiceCount);
            Assert.IsTrue(manager.TryGetEmitterForEnemy(firstEnemy, out EnemyAudioEmitter firstEmitter));
            Assert.IsTrue(firstEmitter.IsBound);

            // Destroy the GameObject while the enemy is still alive (outside normal despawn)
            Object.Destroy(firstGo);
            yield return null;

            Assert.DoesNotThrow(() => manager.StepAudio(0.05f));
            Assert.AreEqual(0, manager.ActiveVoiceCount, "Voice must unbind after live enemy is destroyed.");
            Assert.AreEqual(0, manager.TrackedEnemyCount, "Destroyed enemy must be pruned from tracked list.");
            Assert.IsFalse(firstEmitter.IsBound, "Emitter must report unbound after enemy destruction.");
            Assert.IsFalse(firstEmitter.gameObject.activeSelf, "Unbound emitter should be deactivated.");

            // Verify audio continues working for a newly spawned enemy
            GameObject secondGo = new GameObject("RecoveredLiveEnemy");
            secondGo.transform.position = listener.position + new Vector3(0f, 0f, 10f);
            spawned.Add(secondGo);
            TestTarget secondEnemy = secondGo.AddComponent<TestTarget>();

            Assert.DoesNotThrow(() => manager.StepAudio(0.05f));
            Assert.AreEqual(1, manager.ActiveVoiceCount, "New enemy must still receive a pooled voice.");
            Assert.IsTrue(manager.TryGetEmitterForEnemy(secondEnemy, out EnemyAudioEmitter secondEmitter));
            Assert.IsTrue(secondEmitter.IsBound);
        }
    }
}
