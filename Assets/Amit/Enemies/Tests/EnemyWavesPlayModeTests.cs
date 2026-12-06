using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace BlindSpot.Enemies.Tests
{
    public class EnemyWavesPlayModeTests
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

        private (GameObject town, EnemyDirector director, WaveConfig fastConfig) SpawnTownAndDirector()
        {
            GameObject town = Object.Instantiate(townPrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(town);

            GameObject dirGo = Object.Instantiate(directorPrefab, Vector3.zero, Quaternion.identity);
            spawned.Add(dirGo);

            EnemyDirector director = dirGo.GetComponent<EnemyDirector>();
            Assert.IsNotNull(director);
            director.TowerAnchors = town.GetComponent<TowerAnchors>();

            // Clone WaveConfig with short test intervals while preserving exact counts, +8% speed, and route unlock rules
            WaveConfig fastConfig = Object.Instantiate(defaultWaveConfig);
            fastConfig.SetTimingOverridesForTesting(0.01f, 0.015f, 0.05f);
            director.WaveConfig = fastConfig;

            return (town, director, fastConfig);
        }

        [UnityTest]
        public IEnumerator DefaultWaveConfigAndDirectorPrefab_MatchTicketRequirements()
        {
            Assert.AreEqual(Vector3.zero, directorPrefab.transform.position, "EnemyDirector root must sit at world origin.");
            Assert.AreEqual(Quaternion.identity, directorPrefab.transform.rotation, "EnemyDirector root must have no rotation.");

            Assert.AreEqual(5, defaultWaveConfig.Wave1EnemyCount);
            Assert.AreEqual(2, defaultWaveConfig.EnemiesAddedPerWave);
            Assert.AreEqual(WaveConfig.DefaultBaseWalkSpeed, defaultWaveConfig.BaseWalkSpeed, 0.001f);
            Assert.AreEqual(WaveConfig.DefaultBaseStairSpeed, defaultWaveConfig.BaseStairSpeed, 0.001f);
            Assert.Less(defaultWaveConfig.BaseStairSpeed, defaultWaveConfig.BaseWalkSpeed,
                "Enemies must slow down when climbing the sniper tower stairs.");
            Assert.AreEqual(0.08f, defaultWaveConfig.SpeedIncreasePerWave, 0.0001f);
            Assert.AreEqual(2.0f, defaultWaveConfig.MinSpawnInterval, 0.001f);
            Assert.AreEqual(4.0f, defaultWaveConfig.MaxSpawnInterval, 0.001f);
            Assert.AreEqual(10.0f, defaultWaveConfig.BreatherSeconds, 0.001f);

            EnemyDirector dir = directorPrefab.GetComponent<EnemyDirector>();
            Assert.IsNotNull(dir);
            Assert.GreaterOrEqual(dir.SpawnPoints.Count, 4, "EnemyDirector must have at least 4 edge spawn points.");

            int openCount = 0, coveredCount = 0, backCount = 0;
            for (int i = 0; i < dir.Routes.Count; i++)
            {
                if (dir.Routes[i].Kind == RouteKind.Open) openCount++;
                else if (dir.Routes[i].Kind == RouteKind.Covered) coveredCount++;
                else if (dir.Routes[i].Kind == RouteKind.Back) backCount++;
            }

            Assert.GreaterOrEqual(openCount, 3, "Need at least 3 open routes.");
            Assert.GreaterOrEqual(coveredCount, 2, "Need at least 2 covered routes.");
            Assert.GreaterOrEqual(backCount, 2, "Need at least 2 back routes.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Waves1To5_CorrectCountsSpeedsEvents_AndAllRoutesUsedByWave3()
        {
            var (_, director, fastConfig) = SpawnTownAndDirector();
            yield return null;

            List<int> startedWaves = new List<int>();
            List<int> clearedWaves = new List<int>();
            Dictionary<int, int> waveSpawnCounts = new Dictionary<int, int>();
            Dictionary<int, float> waveSpeeds = new Dictionary<int, float>();
            HashSet<EnemyRoute> wave1Routes = new HashSet<EnemyRoute>();
            HashSet<EnemyRoute> routesUsedByWave3 = new HashSet<EnemyRoute>();
            List<EnemyController> pendingToKill = new List<EnemyController>();

            GameSignals.WaveStarted += w =>
            {
                startedWaves.Add(w);
                Assert.AreEqual(w, GameSignals.CurrentWave, "GameSignals.CurrentWave must match WaveStarted(N).");
            };

            GameSignals.WaveCleared += w => clearedWaves.Add(w);

            director.EnemySpawnedOnRoute += (enemy, route, wave) =>
            {
                if (!waveSpawnCounts.ContainsKey(wave)) waveSpawnCounts[wave] = 0;
                waveSpawnCounts[wave]++;

                EnemyNavigator nav = enemy.GetComponent<EnemyNavigator>();
                waveSpeeds[wave] = nav.WalkSpeed;

                if (wave == 1) wave1Routes.Add(route);
                if (wave <= 3) routesUsedByWave3.Add(route);

                pendingToKill.Add(enemy);
            };

            GameSignals.RaiseRunStarted();

            float timeout = 15f;
            float elapsed = 0f;
            while (clearedWaves.Count < 5 && elapsed < timeout)
            {
                // Kill newly spawned wave enemies so we cycle cleanly through waves 1..5
                for (int i = pendingToKill.Count - 1; i >= 0; i--)
                {
                    EnemyController enemy = pendingToKill[i];
                    if (enemy != null && enemy.IsAlive)
                    {
                        enemy.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
                    }
                    pendingToKill.RemoveAt(i);
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Object.DestroyImmediate(fastConfig);

            // Verify WaveStarted / WaveCleared fired once per wave 1..5
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, startedWaves.GetRange(0, Mathf.Min(5, startedWaves.Count)));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, clearedWaves);

            // Verify enemy counts: 5, 7, 9, 11, 13
            int[] expectedCounts = { 5, 7, 9, 11, 13 };
            for (int w = 1; w <= 5; w++)
            {
                Assert.AreEqual(expectedCounts[w - 1], waveSpawnCounts[w], $"Wave {w} should spawn {expectedCounts[w - 1]} enemies.");
                float expectedSpeed = WaveConfig.DefaultBaseWalkSpeed * Mathf.Pow(1.08f, w - 1);
                Assert.AreEqual(expectedSpeed, waveSpeeds[w], 0.005f, $"Wave {w} speed should increase 8% per wave.");
                if (w > 1)
                {
                    Assert.Greater(waveSpeeds[w], waveSpeeds[w - 1], $"Wave {w} must be faster than wave {w - 1}.");
                }
            }

            // Wave 1 uses only open routes
            foreach (EnemyRoute r in wave1Routes)
            {
                Assert.AreEqual(RouteKind.Open, r.Kind, "Wave 1 must use open routes; covered and back routes start at wave 2.");
            }

            // By wave 3, every route has been used at least once
            Assert.AreEqual(director.Routes.Count, routesUsedByWave3.Count,
                $"By wave 3 every route ({director.Routes.Count}) must have been used at least once (used {routesUsedByWave3.Count}).");
        }

        [UnityTest]
        public IEnumerator Flankers_DoNotCountTowardWaveClear_AndRunEndedRemovesAllEnemiesAndResetsToWave1()
        {
            var (_, director, fastConfig) = SpawnTownAndDirector();
            yield return null;

            List<int> startedWaves = new List<int>();
            List<int> clearedWaves = new List<int>();
            List<EnemyController> wave1Enemies = new List<EnemyController>();

            GameSignals.WaveStarted += w => startedWaves.Add(w);
            GameSignals.WaveCleared += w => clearedWaves.Add(w);
            director.EnemySpawnedOnRoute += (enemy, route, wave) =>
            {
                if (wave == 1 && !enemy.IsFlanker)
                {
                    wave1Enemies.Add(enemy);
                }
            };

            GameSignals.RaiseRunStarted();

            // Spawn a flanker right away
            EnemyController flanker = director.SpawnFlanker();
            Assert.IsNotNull(flanker);
            Assert.IsTrue(flanker.IsFlanker, "Spawned flanker must have IsFlanker = true.");

            // Wait for all 5 wave 1 enemies to spawn
            float wait = 0f;
            while (wave1Enemies.Count < 5 && wait < 5f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(5, wave1Enemies.Count);

            // Kill all 5 wave enemies while leaving the flanker alive
            for (int i = 0; i < wave1Enemies.Count; i++)
            {
                wave1Enemies[i].TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            }

            yield return null;
            Assert.IsTrue(flanker.IsAlive, "Flanker should still be alive.");
            Assert.AreEqual(1, clearedWaves.Count, "Wave 1 must clear even while a flanker is still alive.");
            Assert.AreEqual(1, clearedWaves[0]);

            // Wait until Wave 2 starts and spawns at least one enemy
            wait = 0f;
            while ((startedWaves.Count < 2 || GameSignals.ActiveEnemies.Count < 2) && wait < 5f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(2, GameSignals.CurrentWave);

            // Raise RunEnded: stops spawning and removes every enemy (including flanker)
            GameSignals.RaiseRunEnded(new RunResult { Score = 500, WaveReached = 2 });
            Assert.AreEqual(0, GameSignals.ActiveEnemies.Count, "No ActiveEnemies may remain after RunEnded.");
            Assert.AreEqual(0, director.TotalSpawnedAliveCount);

            yield return null;
            Assert.IsTrue(flanker == null, "Flanker GameObject must be destroyed on RunEnded.");

            // Start a fresh run: must restart at Wave 1
            startedWaves.Clear();
            GameSignals.RaiseRunStarted();
            Assert.AreEqual(1, GameSignals.CurrentWave, "New RunStarted must restart fresh at Wave 1.");
            Assert.AreEqual(1, startedWaves.Count);
            Assert.AreEqual(1, startedWaves[0]);

            Object.DestroyImmediate(fastConfig);
        }

        [UnityTest]
        public IEnumerator CoveredRoutes_OccludedFromNestForMostOfRoute_AndAllRoutesHaveNavMeshPathsToStairTop()
        {
            var (town, director, fastConfig) = SpawnTownAndDirector();
            TowerAnchors anchors = town.GetComponent<TowerAnchors>();
            Assert.IsNotNull(anchors);
            yield return null;

            Vector3 nestEye = anchors.Nest.position + new Vector3(0f, 1.6f, 0f);
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int envMask = enemyLayer >= 0 ? ~(1 << enemyLayer) : ~0;

            for (int i = 0; i < director.Routes.Count; i++)
            {
                EnemyRoute route = director.Routes[i];
                List<Vector3> pts = route.GetWaypointPositions();
                Assert.GreaterOrEqual(pts.Count, 3, $"Route {route.name} must have waypoints.");

                // Verify complete NavMesh path from route start to StairTop
                Assert.IsTrue(NavMesh.SamplePosition(pts[0], out NavMeshHit startHit, 3f, NavMesh.AllAreas),
                    $"Route {route.name} start must lie on Town NavMesh.");
                Assert.IsTrue(NavMesh.SamplePosition(anchors.StairTop.position, out NavMeshHit topHit, 2f, NavMesh.AllAreas),
                    "Town StairTop must lie on Town NavMesh.");
                NavMeshPath path = new NavMeshPath();
                Assert.IsTrue(NavMesh.CalculatePath(startHit.position, topHit.position, NavMesh.AllAreas, path) &&
                              path.status == NavMeshPathStatus.PathComplete,
                    $"Route {route.name} must have a PathComplete NavMesh route to StairTop.");

                // For covered routes, sample densely along segments and verify >= 70% occluded from Nest
                if (route.Kind == RouteKind.Covered)
                {
                    int totalSamples = 0;
                    int occludedSamples = 0;
                    for (int seg = 0; seg < pts.Count - 1; seg++)
                    {
                        Vector3 a = pts[seg];
                        Vector3 b = pts[seg + 1];
                        int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 2.5f));
                        for (int s = 0; s < steps; s++)
                        {
                            Vector3 sample = Vector3.Lerp(a, b, (float)s / steps) + new Vector3(0f, 1.5f, 0f);
                            totalSamples++;
                            if (Physics.Linecast(nestEye, sample, envMask))
                            {
                                occludedSamples++;
                            }
                        }
                    }

                    float occludedFraction = (float)occludedSamples / Mathf.Max(1, totalSamples);
                    Debug.Log($"[ENM-03] {route.name} occluded from Nest: {occludedSamples}/{totalSamples} ({occludedFraction * 100f:F1}%).");
                    Assert.GreaterOrEqual(occludedFraction, 0.70f,
                        $"Covered route {route.name} must be hidden from Nest for most of the route (got {occludedFraction * 100f:F1}%).");
                }
            }

            Object.DestroyImmediate(fastConfig);
        }
    }
}
