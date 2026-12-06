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
    public class EnemyNavigationPlayModeTests
    {
        private const string EnemyPrefabPath = "Assets/Amit/Enemies/Prefabs/Enemy.prefab";
        private const string MockTowerPrefabPath = "Assets/Amit/Enemies/Prefabs/MockTower.prefab";
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject enemyPrefab;
        private GameObject mockTowerPrefab;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            Time.timeScale = 1f;
#if UNITY_EDITOR
            enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            mockTowerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MockTowerPrefabPath);
#endif
            Assert.IsNotNull(enemyPrefab, $"Expected Enemy prefab at {EnemyPrefabPath}");
            Assert.IsNotNull(mockTowerPrefab, $"Expected MockTower prefab at {MockTowerPrefabPath}");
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

        private GameObject SpawnTracked(GameObject prefab, Vector3 pos)
        {
            GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
            spawned.Add(go);
            return go;
        }

        [UnityTest]
        public IEnumerator AllThreeRoutes_TenOutOfTenReachStairTop_PlayerCaughtFiresOnce_AndIsOnStairsOnlyOnStairs()
        {
            GameObject tower = SpawnTracked(mockTowerPrefab, Vector3.zero);
            TowerAnchors anchors = tower.GetComponent<TowerAnchors>();
            EnemyRoute[] routes = tower.GetComponentsInChildren<EnemyRoute>();
            Assert.IsNotNull(anchors);
            Assert.AreEqual(3, routes.Length, "MockTower should define 3 test routes.");

            yield return null;

            // Speed up simulation wall time while testing realistic navigation across 10 trials x 3 routes = 30 runs.
            Time.timeScale = 8f;

            Dictionary<IEnemyInfo, int> caughtCounts = new Dictionary<IEnemyInfo, int>();
            GameSignals.PlayerCaught += enemy =>
            {
                if (!caughtCounts.ContainsKey(enemy)) caughtCounts[enemy] = 0;
                caughtCounts[enemy]++;
            };

            const int trialsPerRoute = 10;
            const int batchSize = 5;

            for (int r = 0; r < routes.Length; r++)
            {
                List<Vector3> pts = routes[r].GetWaypointPositions();
                Assert.GreaterOrEqual(pts.Count, 2, $"Route {routes[r].name} must have waypoints.");

                for (int batchStart = 0; batchStart < trialsPerRoute; batchStart += batchSize)
                {
                    int count = Mathf.Min(batchSize, trialsPerRoute - batchStart);
                    List<EnemyController> controllers = new List<EnemyController>(count);
                    List<EnemyNavigator> navigators = new List<EnemyNavigator>(count);
                    bool[] sawFalseBeforeStairs = new bool[count];
                    bool[] sawTrueOnStairs = new bool[count];
                    bool[] sawMovingVelocity = new bool[count];

                    for (int i = 0; i < count; i++)
                    {
                        Vector3 jitter = new Vector3((i - 2) * 0.35f, 0f, (i % 2) * 0.35f);
                        GameObject go = SpawnTracked(enemyPrefab, pts[0] + jitter);
                        EnemyController ctrl = go.GetComponent<EnemyController>();
                        EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
                        Assert.IsNotNull(ctrl);
                        Assert.IsNotNull(nav);

                        nav.SetRoute(pts, anchors, 1.5f, 1.5f);
                        controllers.Add(ctrl);
                        navigators.Add(nav);
                    }

                    float timeoutSimSeconds = 60f;
                    float elapsedSim = 0f;
                    while (elapsedSim < timeoutSimSeconds)
                    {
                        bool allCaught = true;
                        for (int i = 0; i < count; i++)
                        {
                            EnemyController ctrl = controllers[i];
                            EnemyNavigator nav = navigators[i];

                            if (nav.Phase == NavigationPhase.FollowingRoute || nav.Phase == NavigationPhase.ApproachingStairs)
                            {
                                Assert.IsFalse(ctrl.IsOnStairs, "IsOnStairs must be false before StairBottom.");
                                sawFalseBeforeStairs[i] = true;
                            }
                            else if (nav.Phase == NavigationPhase.ClimbingStairs)
                            {
                                Assert.IsTrue(ctrl.IsOnStairs, "IsOnStairs must be true while climbing stairs.");
                                sawTrueOnStairs[i] = true;
                            }

                            if (ctrl.Velocity.magnitude > 0.35f)
                            {
                                sawMovingVelocity[i] = true;
                            }

                            if (nav.Phase != NavigationPhase.CaughtPlayer)
                            {
                                allCaught = false;
                            }
                        }

                        if (allCaught)
                        {
                            break;
                        }

                        elapsedSim += Time.deltaTime;
                        yield return null;
                    }

                    // Give a couple of frames to verify no duplicate PlayerCaught events fire after arrival
                    yield return null;
                    yield return null;

                    for (int i = 0; i < count; i++)
                    {
                        EnemyController ctrl = controllers[i];
                        EnemyNavigator nav = navigators[i];
                        float distToTop = Vector3.Distance(ctrl.transform.position, anchors.StairTop.position);

                        Assert.AreEqual(NavigationPhase.CaughtPlayer, nav.Phase,
                            $"Enemy {batchStart + i} on {routes[r].name} failed to reach StairTop (phase={nav.Phase}, dist={distToTop:F2}m).");
                        Assert.LessOrEqual(distToTop, 0.55f, $"Enemy on {routes[r].name} should stop within 0.5 m of StairTop.");
                        Assert.IsTrue(sawFalseBeforeStairs[i], "Enemy must have IsOnStairs == false before reaching StairBottom.");
                        Assert.IsTrue(sawTrueOnStairs[i], "Enemy must have IsOnStairs == true on stairs.");
                        Assert.IsFalse(ctrl.IsOnStairs, "IsOnStairs must become false after stopping at StairTop.");
                        Assert.IsTrue(sawMovingVelocity[i], "Enemy Velocity must reflect real movement.");
                        Assert.AreEqual(Vector3.zero, ctrl.Velocity, "Enemy Velocity must be zero after stopping at StairTop.");
                        Assert.IsTrue(caughtCounts.TryGetValue(ctrl, out int c) && c == 1,
                            $"PlayerCaught must fire exactly once per enemy (got {(caughtCounts.ContainsKey(ctrl) ? caughtCounts[ctrl] : 0)}).");

                        Object.DestroyImmediate(ctrl.gameObject);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator FiveSimultaneousStairClimbers_AllReachStairTopWithoutJamming()
        {
            GameObject tower = SpawnTracked(mockTowerPrefab, Vector3.zero);
            TowerAnchors anchors = tower.GetComponent<TowerAnchors>();
            yield return null;

            Time.timeScale = 5f;

            int caughtTotal = 0;
            GameSignals.PlayerCaught += _ => caughtTotal++;

            List<EnemyNavigator> climbers = new List<EnemyNavigator>();
            Vector3 basePos = anchors.StairBottom.position;

            for (int i = 0; i < 5; i++)
            {
                Vector3 offset = new Vector3((i - 2) * 0.45f, 0f, -0.5f - (i % 2) * 0.35f);
                GameObject go = SpawnTracked(enemyPrefab, basePos + offset);
                EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
                nav.SetRoute(System.Array.Empty<Vector3>(), anchors, 1.5f, 1.5f);
                climbers.Add(nav);
            }

            float elapsedSim = 0f;
            while (elapsedSim < 35f && caughtTotal < 5)
            {
                elapsedSim += Time.deltaTime;
                yield return null;
            }

            yield return null;
            Assert.AreEqual(5, caughtTotal, "All 5 simultaneous stair climbers must reach StairTop and raise PlayerCaught once each.");
            for (int i = 0; i < climbers.Count; i++)
            {
                Assert.AreEqual(NavigationPhase.CaughtPlayer, climbers[i].Phase);
            }
        }

        [UnityTest]
        public IEnumerator KillingEnemyMidRoute_StopsMovement_AndNeverRaisesPlayerCaught()
        {
            GameObject tower = SpawnTracked(mockTowerPrefab, Vector3.zero);
            TowerAnchors anchors = tower.GetComponent<TowerAnchors>();
            EnemyRoute route = tower.GetComponentInChildren<EnemyRoute>();
            yield return null;

            Time.timeScale = 3f;

            int caughtTotal = 0;
            GameSignals.PlayerCaught += _ => caughtTotal++;

            List<Vector3> pts = route.GetWaypointPositions();
            GameObject go = SpawnTracked(enemyPrefab, pts[0]);
            EnemyController ctrl = go.GetComponent<EnemyController>();
            EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
            nav.SetRoute(pts, anchors, 1.5f, 1.5f);

            // Wait until enemy is actively moving
            float waitSim = 0f;
            while (waitSim < 5f && ctrl.Velocity.magnitude < 0.3f)
            {
                waitSim += Time.deltaTime;
                yield return null;
            }

            Assert.Greater(ctrl.Velocity.magnitude, 0.3f, "Enemy should be moving before being killed.");

            // Kill enemy mid-route
            ctrl.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            Vector3 deathPos = ctrl.transform.position;

            Assert.AreEqual(NavigationPhase.Stopped, nav.Phase);
            Assert.AreEqual(Vector3.zero, ctrl.Velocity);

            // Advance a few frames before death destruction completes
            for (int f = 0; f < 10; f++)
            {
                yield return null;
                if (ctrl != null)
                {
                    Assert.Less(Vector3.Distance(deathPos, ctrl.transform.position), 0.05f,
                        "Dead enemy must not continue moving.");
                }
            }

            Assert.AreEqual(0, caughtTotal, "Dead enemy must never raise PlayerCaught.");
        }

        [UnityTest]
        public IEnumerator RunEndedSignal_StopsEveryActiveEnemyImmediately()
        {
            GameObject tower = SpawnTracked(mockTowerPrefab, Vector3.zero);
            TowerAnchors anchors = tower.GetComponent<TowerAnchors>();
            EnemyRoute[] routes = tower.GetComponentsInChildren<EnemyRoute>();
            yield return null;

            Time.timeScale = 3f;

            int caughtTotal = 0;
            GameSignals.PlayerCaught += _ => caughtTotal++;

            List<EnemyController> controllers = new List<EnemyController>();
            List<EnemyNavigator> navigators = new List<EnemyNavigator>();

            for (int i = 0; i < routes.Length; i++)
            {
                List<Vector3> pts = routes[i].GetWaypointPositions();
                GameObject go = SpawnTracked(enemyPrefab, pts[0]);
                EnemyController ctrl = go.GetComponent<EnemyController>();
                EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
                nav.SetRoute(pts, anchors, 1.5f, 1.5f);
                controllers.Add(ctrl);
                navigators.Add(nav);
            }

            // Wait until all 3 enemies are moving
            float waitSim = 0f;
            while (waitSim < 5f)
            {
                bool allMoving = true;
                for (int i = 0; i < controllers.Count; i++)
                {
                    if (controllers[i].Velocity.magnitude < 0.3f) allMoving = false;
                }

                if (allMoving) break;
                waitSim += Time.deltaTime;
                yield return null;
            }

            // Raise RunEnded
            GameSignals.RaiseRunEnded(new RunResult { Score = 500, WaveReached = 2 });

            Vector3[] frozenPositions = new Vector3[controllers.Count];
            for (int i = 0; i < controllers.Count; i++)
            {
                frozenPositions[i] = controllers[i].transform.position;
                Assert.AreEqual(NavigationPhase.Stopped, navigators[i].Phase);
                Assert.AreEqual(Vector3.zero, controllers[i].Velocity);
            }

            // Advance 1.5 simulated seconds to confirm none move after RunEnded
            float holdSim = 0f;
            while (holdSim < 1.5f)
            {
                holdSim += Time.deltaTime;
                yield return null;
            }

            for (int i = 0; i < controllers.Count; i++)
            {
                Assert.Less(Vector3.Distance(frozenPositions[i], controllers[i].transform.position), 0.05f,
                    "Enemy must stay stopped after RunEnded.");
                Assert.AreEqual(Vector3.zero, controllers[i].Velocity);
            }

            Assert.AreEqual(0, caughtTotal);
        }

        [UnityTest]
        public IEnumerator RealTownPrefab_EnemyClimbsSwitchbackStairsToStairTop()
        {
#if UNITY_EDITOR
            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
#else
            GameObject townPrefab = null;
#endif
            Assert.IsNotNull(townPrefab, $"Expected WLD-01 Town prefab at {TownPrefabPath}");

            GameObject town = SpawnTracked(townPrefab, Vector3.zero);
            TowerAnchors anchors = town.GetComponent<TowerAnchors>();
            Assert.IsNotNull(anchors);
            yield return null;

            Time.timeScale = 8f;

            int caughtTotal = 0;
            GameSignals.PlayerCaught += _ => caughtTotal++;

            Vector3 startPos = anchors.StairBottom.position + new Vector3(0f, 0f, -3.5f);
            GameObject go = SpawnTracked(enemyPrefab, startPos);
            EnemyController ctrl = go.GetComponent<EnemyController>();
            EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
            nav.SetRoute(System.Array.Empty<Vector3>(), anchors, 1.5f, 4.0f);

            bool sawOnStairs = false;
            float elapsedSim = 0f;
            while (elapsedSim < 35f && caughtTotal == 0)
            {
                if (ctrl.IsOnStairs) sawOnStairs = true;
                elapsedSim += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(1, caughtTotal, "Enemy must climb WLD-01 Town stairs and raise PlayerCaught once.");
            Assert.IsTrue(sawOnStairs, "Enemy must report IsOnStairs == true while climbing Town stairs.");
            Assert.LessOrEqual(Vector3.Distance(ctrl.transform.position, anchors.StairTop.position), 0.55f);
        }
        [UnityTest]
        public IEnumerator Enemy_SlowsDownNearTowerAndOnStairs_ComparedToOpenStreet()
        {
            GameObject tower = SpawnTracked(mockTowerPrefab, Vector3.zero);
            TowerAnchors anchors = tower.GetComponent<TowerAnchors>();
            EnemyRoute[] routes = tower.GetComponentsInChildren<EnemyRoute>();
            Assert.Greater(routes.Length, 0);
            yield return null;

            Time.timeScale = 5f;

            List<Vector3> pts = routes[0].GetWaypointPositions();
            GameObject go = SpawnTracked(enemyPrefab, pts[0]);
            EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
            nav.ConfigureStreetPausesForTesting(false, 10f, 10f, 1f, 1f);
            nav.SetRoute(pts, anchors, WaveConfig.DefaultBaseWalkSpeed, WaveConfig.DefaultBaseStairSpeed);

            float streetSpeed = -1f;
            float nearTowerSpeed = -1f;
            float stairSpeed = -1f;
            float elapsedSim = 0f;

            while (elapsedSim < 70f && nav.Phase != NavigationPhase.CaughtPlayer)
            {
                if (nav.Phase == NavigationPhase.FollowingRoute && !nav.IsNearTower && streetSpeed < 0f)
                {
                    streetSpeed = nav.CurrentTargetSpeed;
                }
                else if (nav.IsNearTower && nav.Phase != NavigationPhase.ClimbingStairs && nearTowerSpeed < 0f)
                {
                    nearTowerSpeed = nav.CurrentTargetSpeed;
                }
                else if (nav.Phase == NavigationPhase.ClimbingStairs && stairSpeed < 0f)
                {
                    stairSpeed = nav.CurrentTargetSpeed;
                }

                elapsedSim += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(NavigationPhase.CaughtPlayer, nav.Phase, "Enemy must complete route to StairTop.");
            Assert.AreEqual(WaveConfig.DefaultBaseWalkSpeed, streetSpeed, 0.01f,
                "Open-street speed must match slower base walk speed.");
            Assert.Greater(nearTowerSpeed, 0f, "Enemy must enter near-tower slowdown zone.");
            Assert.Less(nearTowerSpeed, streetSpeed * 0.85f,
                $"Enemy must slow down near the sniper tower (near={nearTowerSpeed:F2} vs street={streetSpeed:F2}).");
            Assert.AreEqual(WaveConfig.DefaultBaseStairSpeed, stairSpeed, 0.01f,
                "Stair climb speed must match slower base stair speed.");
            Assert.Less(stairSpeed, streetSpeed,
                $"Enemy must climb sniper tower stairs slower than street walking (stairs={stairSpeed:F2} vs street={streetSpeed:F2}).");
        }

        [UnityTest]
        public IEnumerator Enemy_PausesPeriodicallyOnStreet_HaltsVelocity_AndResumesToReachTower()
        {
            GameObject tower = SpawnTracked(mockTowerPrefab, Vector3.zero);
            TowerAnchors anchors = tower.GetComponent<TowerAnchors>();
            EnemyRoute[] routes = tower.GetComponentsInChildren<EnemyRoute>();
            Assert.Greater(routes.Length, 0);
            yield return null;

            Time.timeScale = 5f;

            List<Vector3> pts = routes[0].GetWaypointPositions();
            GameObject go = SpawnTracked(enemyPrefab, pts[0]);
            EnemyController ctrl = go.GetComponent<EnemyController>();
            EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
            nav.ConfigureStreetPausesForTesting(true, 1.0f, 1.5f, 0.8f, 1.0f);
            nav.SetRoute(pts, anchors, 1.2f, 0.8f);

            bool sawPausedWithZeroVelocity = false;
            bool sawResumedAfterPause = false;
            float elapsedSim = 0f;

            while (elapsedSim < 75f && nav.Phase != NavigationPhase.CaughtPlayer)
            {
                if (nav.IsPaused)
                {
                    if (ctrl.Velocity.sqrMagnitude < 0.0001f)
                    {
                        sawPausedWithZeroVelocity = true;
                    }
                }
                else if (nav.PauseCount > 0 && ctrl.Velocity.magnitude > 0.2f)
                {
                    sawResumedAfterPause = true;
                }

                elapsedSim += Time.deltaTime;
                yield return null;
            }

            Assert.GreaterOrEqual(nav.PauseCount, 1, "Enemy must pause at least once while walking the street route.");
            Assert.IsTrue(sawPausedWithZeroVelocity, "Enemy must report zero velocity while paused.");
            Assert.IsTrue(sawResumedAfterPause, "Enemy must resume moving after a street pause.");
            Assert.AreEqual(NavigationPhase.CaughtPlayer, nav.Phase,
                "Enemy must still reach StairTop after street pauses.");
        }
    }
}

