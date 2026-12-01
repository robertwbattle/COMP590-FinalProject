using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Enemies.Tests
{
    public class FlankerPlayModeTests
    {
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string DirectorPrefabPath = "Assets/Amit/Enemies/Prefabs/EnemyDirector.prefab";
        private const string WaveConfigPath = "Assets/Amit/Enemies/Config/WaveConfig.asset";

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject townPrefab;
        private GameObject directorPrefab;
        private WaveConfig defaultWaveConfig;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            Time.timeScale = 1f;
#if UNITY_EDITOR
            townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            directorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DirectorPrefabPath);
            defaultWaveConfig = AssetDatabase.LoadAssetAtPath<WaveConfig>(WaveConfigPath);
#endif
            Assert.IsNotNull(townPrefab, $"Expected Town prefab at {TownPrefabPath}");
            Assert.IsNotNull(directorPrefab, $"Expected EnemyDirector prefab at {DirectorPrefabPath}");
            Assert.IsNotNull(defaultWaveConfig, $"Expected WaveConfig asset at {WaveConfigPath}");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            // Destroy every enemy spawned during the test so no colliders leak into later tests.
            EnemyController[] leftoverEnemies = Object.FindObjectsByType<EnemyController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < leftoverEnemies.Length; i++)
            {
                if (leftoverEnemies[i] != null)
                {
                    Object.DestroyImmediate(leftoverEnemies[i].gameObject);
                }
            }

            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }

            spawned.Clear();
            GameSignals.Reset();
        }

        private (GameObject town, TowerAnchors anchors, EnemyDirector director, FlankerSpawner spawner, SignalsDebugger debugger) SpawnFlankerSetup()
        {
            GameObject town = Object.Instantiate(townPrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(town);
            TowerAnchors anchors = town.GetComponent<TowerAnchors>();
            Assert.IsNotNull(anchors);
            Assert.IsNotNull(anchors.BackApproach);
            Assert.IsNotNull(anchors.StairBottom);
            Assert.IsNotNull(anchors.StairTop);
            Assert.IsNotNull(anchors.RifleMount);

            GameObject dirGo = Object.Instantiate(directorPrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(dirGo);

            EnemyDirector director = dirGo.GetComponent<EnemyDirector>();
            FlankerSpawner spawner = dirGo.GetComponent<FlankerSpawner>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(spawner, "EnemyDirector.prefab must include FlankerSpawner.");

            director.TowerAnchors = anchors;
            spawner.TowerAnchors = anchors;

            GameObject dbgGo = new GameObject("TestSignalsDebugger");
            spawned.Add(dbgGo);
            SignalsDebugger debugger = dbgGo.AddComponent<SignalsDebugger>();

            return (town, anchors, director, spawner, debugger);
        }

        [UnityTest]
        public IEnumerator EnemyDirectorPrefab_HasFlankerSpawnerWired()
        {
            FlankerSpawner spawner = directorPrefab.GetComponent<FlankerSpawner>();
            Assert.IsNotNull(spawner, "EnemyDirector.prefab must have a FlankerSpawner component.");
            Assert.AreEqual(directorPrefab.GetComponent<EnemyDirector>(), spawner.EnemyDirector,
                "FlankerSpawner.EnemyDirector should be wired on EnemyDirector.prefab.");
            Assert.AreEqual(10f, spawner.TargetApproachSeconds, 0.001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SignalsDebuggerRamp_0To25s_SpawnsAt10s_OccludedFromRifle_ReachesStairsAt20s()
        {
            var (_, anchors, _, spawner, debugger) = SpawnFlankerSetup();
            yield return null;

            List<IEnemyInfo> spawnedEvents = new List<IEnemyInfo>();
            GameSignals.EnemySpawned += enemy => spawnedEvents.Add(enemy);

            debugger.SetRunState(RunState.Playing);
            debugger.SetDangerSeconds(0f);

            // Speed up simulation so 25 simulated seconds completes in ~5 real seconds.
            Time.timeScale = 5f;

            float spawnDangerSeconds = -1f;
            float stairsDangerSeconds = -1f;
            EnemyController flanker = null;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int envMask = enemyLayer >= 0 ? ~(1 << enemyLayer) : ~0;
            Vector3 rifleEyePos = anchors.RifleMount.position + new Vector3(0f, 0.65f, -0.55f);
            int approachSightSamples = 0;
            int approachOccludedSamples = 0;

            float simElapsed = 0f;
            while (simElapsed < 24.5f)
            {
                float dt = Time.deltaTime;
                simElapsed += dt;
                debugger.StepAutoRampDanger(dt);

                if (flanker == null && spawner.SpawnedFlankerCount > 0)
                {
                    flanker = spawner.LastSpawnedFlanker;
                    spawnDangerSeconds = GameSignals.DroneDangerSeconds;
                    Assert.LessOrEqual(Vector3.Distance(flanker.transform.position, anchors.BackApproach.position), 0.25f,
                        "Flanker must spawn at TowerAnchors.BackApproach.");
                }

                if (flanker != null && !flanker.IsOnStairs)
                {
                    approachSightSamples++;
                    Vector3 flankerHead = flanker.transform.position + Vector3.up * 1.55f;
                    if (Physics.Linecast(rifleEyePos, flankerHead, envMask))
                    {
                        approachOccludedSamples++;
                    }
                }

                if (flanker != null && flanker.IsOnStairs && stairsDangerSeconds < 0f)
                {
                    stairsDangerSeconds = GameSignals.DroneDangerSeconds;
                }

                yield return null;
            }

            Time.timeScale = 1f;

            Assert.AreEqual(1, spawner.SpawnedFlankerCount, "Exactly 1 flanker should spawn during 0 -> 25 s ramp.");
            Assert.AreEqual(1, spawnedEvents.Count, "EnemySpawned should fire once.");
            Assert.IsTrue(spawnedEvents[0].IsFlanker, "EnemySpawned must report IsFlanker = true immediately.");

            Assert.AreEqual(10f, spawnDangerSeconds, 0.75f,
                $"Flanker should spawn when danger crosses 10 s (spawned at {spawnDangerSeconds:F2} s).");
            Assert.Greater(stairsDangerSeconds, 0f, "Flanker should have reached StairBottom during the 0 -> 25 s ramp.");
            Assert.AreEqual(20f, stairsDangerSeconds, 2.0f,
                $"Flanker must reach StairBottom at 20 s +/- 2 s (reached at {stairsDangerSeconds:F2} s).");

            Assert.Greater(approachSightSamples, 0);
            Assert.AreEqual(approachSightSamples, approachOccludedSamples,
                $"Flanker approach from BackApproach to StairBottom must be completely occluded from the rifle position ({approachOccludedSamples}/{approachSightSamples} occluded).");
        }

        [UnityTest]
        public IEnumerator Ramp15_HoldAbove10_DropTo5_RampAgain_SpawnsSecondFlankerOnlyAfterSafe()
        {
            var (_, _, _, spawner, debugger) = SpawnFlankerSetup();
            yield return null;

            debugger.SetRunState(RunState.Playing);

            // 0 -> 15 s: spawns 1st flanker
            debugger.SetDangerSeconds(0f);
            debugger.SetDangerSeconds(10.5f);
            debugger.SetDangerSeconds(15f);
            Assert.AreEqual(1, spawner.SpawnedFlankerCount, "Crossing 10 s should spawn 1 flanker.");

            // Hold above 10 s (including crossing into Stairs and back to Footsteps): must NOT spawn extra flankers
            debugger.SetDangerSeconds(22f);
            debugger.SetDangerSeconds(25f);
            debugger.SetDangerSeconds(14f);
            debugger.SetDangerSeconds(10.1f);
            debugger.SetDangerSeconds(21f);
            Assert.AreEqual(1, spawner.SpawnedFlankerCount, "Holding above 10 s must not spawn extra flankers.");

            // Drop to 5 s (Safe): re-arms without spawning
            debugger.SetDangerSeconds(5f);
            Assert.IsTrue(spawner.IsArmed, "Dropping back to Safe must re-arm FlankerSpawner.");
            Assert.AreEqual(1, spawner.SpawnedFlankerCount);

            // Ramp back above 10 s: spawns 2nd flanker
            debugger.SetDangerSeconds(12f);
            Assert.AreEqual(2, spawner.SpawnedFlankerCount, "Crossing into Footsteps again after Safe must spawn a 2nd flanker.");
        }

        [UnityTest]
        public IEnumerator Flanker_KeepsApproachingAfterTowerReturn_KillReportsIsFlanker_AndDoesNotBlockWaveClear()
        {
            var (_, anchors, director, spawner, debugger) = SpawnFlankerSetup();

            WaveConfig fastConfig = Object.Instantiate(defaultWaveConfig);
            fastConfig.SetTimingOverridesForTesting(0.01f, 0.015f, 10f);
            director.WaveConfig = fastConfig;

            yield return null;

            List<EnemyController> wave1Enemies = new List<EnemyController>();
            List<int> clearedWaves = new List<int>();
            List<KillInfo> kills = new List<KillInfo>();

            GameSignals.WaveCleared += w => clearedWaves.Add(w);
            GameSignals.EnemyKilled += k => kills.Add(k);
            director.EnemySpawnedOnRoute += (enemy, route, wave) =>
            {
                if (wave == 1 && !enemy.IsFlanker)
                {
                    wave1Enemies.Add(enemy);
                }
            };

            // Start run in Drone mode and trigger a flanker
            debugger.SetRunState(RunState.Playing);
            GameSignals.RaiseRunStarted();
            debugger.SetCurrentMode(PlayerMode.Drone);
            debugger.SetDangerSeconds(11f);

            EnemyController flanker = spawner.LastSpawnedFlanker;
            Assert.IsNotNull(flanker);
            Assert.IsTrue(flanker.IsFlanker);

            float initialDistToStairs = Vector3.Distance(flanker.transform.position, anchors.StairBottom.position);

            // Immediately return to Tower mode and drain danger back to Safe
            debugger.SetCurrentMode(PlayerMode.Tower);
            debugger.SetDangerSeconds(0f);

            // Wait for wave 1 enemies to spawn and let the flanker walk for ~1.5 simulated seconds
            Time.timeScale = 3f;
            float wait = 0f;
            while ((wave1Enemies.Count < 5 || wait < 1.5f) && wait < 5f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            Time.timeScale = 1f;

            Assert.AreEqual(5, wave1Enemies.Count);
            Assert.IsTrue(flanker.IsAlive, "Flanker must stay alive after returning to Tower mode.");
            float afterDistToStairs = Vector3.Distance(flanker.transform.position, anchors.StairBottom.position);
            Assert.Less(afterDistToStairs, initialDistToStairs - 0.8f,
                "Flanker must keep walking toward StairBottom even after returning to Tower mode.");

            // Kill all 5 wave 1 enemies while leaving the flanker alive -> wave 1 must still clear
            for (int i = 0; i < wave1Enemies.Count; i++)
            {
                wave1Enemies[i].TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            }

            yield return null;
            Assert.AreEqual(1, clearedWaves.Count, "Wave 1 must clear even while the flanker is alive.");

            // Kill the flanker -> EnemyKilled must report IsFlanker = true
            kills.Clear();
            flanker.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Sidearm }, HitZoneType.Body);
            Assert.AreEqual(1, kills.Count);
            Assert.IsTrue(kills[0].IsFlanker, "Killing a flanker must report IsFlanker = true in EnemyKilled.");
            Assert.AreEqual(WeaponType.Sidearm, kills[0].Weapon);

            Object.DestroyImmediate(fastConfig);
        }

        [UnityTest]
        public IEnumerator Flanker_DoesNotSpawnOutsidePlaying_AndReachingStairTopRaisesPlayerCaught()
        {
            var (_, _, _, spawner, debugger) = SpawnFlankerSetup();
            yield return null;

            // Ready state: no flanker spawns
            debugger.SetRunState(RunState.Ready);
            debugger.SetDangerSeconds(0f);
            debugger.SetDangerSeconds(12f);
            Assert.AreEqual(0, spawner.SpawnedFlankerCount, "Flanker must not spawn while RunState is Ready.");

            // GameOver state: no flanker spawns
            debugger.SetRunState(RunState.GameOver);
            debugger.SetDangerSeconds(0f);
            debugger.SetDangerSeconds(12f);
            Assert.AreEqual(0, spawner.SpawnedFlankerCount, "Flanker must not spawn while RunState is GameOver.");

            // Playing state: re-arm at Safe, then cross into Footsteps
            debugger.SetRunState(RunState.Playing);
            debugger.SetDangerSeconds(0f);
            debugger.SetDangerSeconds(12f);
            Assert.AreEqual(1, spawner.SpawnedFlankerCount, "Flanker should spawn when Playing.");

            EnemyController flanker = spawner.LastSpawnedFlanker;
            Assert.IsNotNull(flanker);
            EnemyNavigator nav = flanker.GetComponent<EnemyNavigator>();
            Assert.IsNotNull(nav);
            // Keep approach/climb brisk inside this test so it completes well within timeout
            nav.StairSpeed = 4.5f;

            IEnemyInfo caughtBy = null;
            GameSignals.PlayerCaught += e => caughtBy = e;

            Time.timeScale = 5f;
            float simElapsed = 0f;
            while (caughtBy == null && simElapsed < 35f)
            {
                simElapsed += Time.deltaTime;
                yield return null;
            }
            Time.timeScale = 1f;

            Assert.IsNotNull(caughtBy, "Flanker reaching StairTop must raise PlayerCaught.");
            Assert.AreSame(flanker, caughtBy);
            Assert.IsTrue(caughtBy.IsFlanker, "PlayerCaught enemy must report IsFlanker = true.");
        }
    }
}
