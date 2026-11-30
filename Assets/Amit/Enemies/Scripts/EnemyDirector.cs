using System;
using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Enemies
{
    /// <summary>Spawns endless waves of enemies across town routes on RunStarted and clears all enemies on RunEnded.</summary>
    public class EnemyDirector : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private WaveConfig waveConfig;
        [SerializeField] private TowerAnchors towerAnchors;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private EnemyRoute[] routes;

        private readonly HashSet<EnemyController> aliveWaveEnemies = new HashSet<EnemyController>();
        private readonly HashSet<EnemyController> allSpawnedEnemies = new HashSet<EnemyController>();
        private readonly Dictionary<EnemyRoute, int> routeUsageCounts = new Dictionary<EnemyRoute, int>();
        private readonly List<EnemyRoute> candidateBuffer = new List<EnemyRoute>();

        private bool isRunning;
        private int currentWave;
        private int remainingToSpawnInWave;
        private float spawnTimer;
        private bool waitingInBreather;
        private float breatherTimer;
        private bool waveClearedRaised;

        public event Action<EnemyController, EnemyRoute, int> EnemySpawnedOnRoute;
        public event Action<EnemyController> FlankerSpawned;

        public WaveConfig WaveConfig
        {
            get => waveConfig;
            set => waveConfig = value;
        }

        public TowerAnchors TowerAnchors
        {
            get => towerAnchors;
            set => towerAnchors = value;
        }

        public IReadOnlyList<Transform> SpawnPoints => spawnPoints;
        public IReadOnlyList<EnemyRoute> Routes => routes;
        public int CurrentWave => currentWave;
        public bool IsRunning => isRunning;
        public bool IsInBreather => waitingInBreather;
        public float BreatherRemaining => waitingInBreather ? Mathf.Max(0f, breatherTimer) : 0f;
        public int AliveWaveEnemyCount => aliveWaveEnemies.Count;
        public int TotalSpawnedAliveCount => allSpawnedEnemies.Count;
        public IReadOnlyDictionary<EnemyRoute, int> RouteUsageCounts => routeUsageCounts;

        private void Awake()
        {
            EnsureReferences();
        }

        private void OnEnable()
        {
            EnsureReferences();
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
        }

        private void Update()
        {
            if (!isRunning)
            {
                return;
            }

            if (waitingInBreather)
            {
                breatherTimer -= Time.deltaTime;
                if (breatherTimer <= 0f)
                {
                    waitingInBreather = false;
                    StartWave(currentWave + 1);
                }

                return;
            }

            if (remainingToSpawnInWave > 0)
            {
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f)
                {
                    SpawnNextWaveEnemy();
                }
            }
            else if (!waveClearedRaised && aliveWaveEnemies.Count == 0)
            {
                CompleteCurrentWave();
            }
        }

        /// <summary>Spawns a flanker enemy (IsFlanker = true) along a route without counting toward wave clear.</summary>
        public EnemyController SpawnFlanker(EnemyRoute preferredRoute = null, float? walkSpeedOverride = null, float? stairSpeedOverride = null)
        {
            EnsureReferences();
            if (enemyPrefab == null)
            {
                return null;
            }

            EnemyRoute route = preferredRoute ?? PickRouteOfKind(RouteKind.Back) ?? PickFallbackRoute();
            int effectiveWave = Mathf.Max(1, currentWave);
            float walkSpeed = walkSpeedOverride ?? (waveConfig != null ? waveConfig.GetWalkSpeedForWave(effectiveWave) : WaveConfig.DefaultBaseWalkSpeed);
            float stairSpeed = stairSpeedOverride ?? (waveConfig != null ? waveConfig.GetStairSpeedForWave(effectiveWave) : WaveConfig.DefaultBaseStairSpeed);

            EnemyController controller = SpawnEnemyInternal(route, walkSpeed, stairSpeed, isFlanker: true, countsTowardWave: false);
            if (controller != null)
            {
                FlankerSpawned?.Invoke(controller);
            }

            return controller;
        }

        /// <summary>Spawns a flanker enemy (IsFlanker = true) directly at a world position (e.g. TowerAnchors.BackApproach) heading straight to StairBottom.</summary>
        public EnemyController SpawnFlankerAtPosition(
            Vector3 spawnPos,
            Quaternion spawnRot,
            float? walkSpeedOverride = null,
            float? stairSpeedOverride = null)
        {
            EnsureReferences();
            if (enemyPrefab == null)
            {
                return null;
            }

            int effectiveWave = Mathf.Max(1, currentWave);
            float walkSpeed = walkSpeedOverride ?? (waveConfig != null ? waveConfig.GetWalkSpeedForWave(effectiveWave) : WaveConfig.DefaultBaseWalkSpeed);
            float stairSpeed = stairSpeedOverride ?? (waveConfig != null ? waveConfig.GetStairSpeedForWave(effectiveWave) : WaveConfig.DefaultBaseStairSpeed);

            EnemyController controller = InstantiateAndConfigureEnemy(
                spawnPos,
                spawnRot,
                waypoints: null,
                route: null,
                walkSpeed: walkSpeed,
                stairSpeed: stairSpeed,
                isFlanker: true,
                countsTowardWave: false);

            if (controller != null)
            {
                FlankerSpawned?.Invoke(controller);
            }

            return controller;
        }

        /// <summary>Removes every spawned enemy immediately and unregisters them from ActiveEnemies.</summary>
        public void DespawnAllEnemies()
        {
            List<EnemyController> snapshot = new List<EnemyController>(allSpawnedEnemies);
            allSpawnedEnemies.Clear();
            aliveWaveEnemies.Clear();

            for (int i = 0; i < snapshot.Count; i++)
            {
                EnemyController enemy = snapshot[i];
                if (enemy != null)
                {
                    enemy.Died -= HandleEnemyDied;
                    // Deactivate synchronously so OnDisable unregisters from GameSignals.ActiveEnemies on this exact frame.
                    enemy.gameObject.SetActive(false);
                    Destroy(enemy.gameObject);
                }
            }
        }

        private void HandleRunStarted()
        {
            EnsureReferences();
            DespawnAllEnemies();

            routeUsageCounts.Clear();
            if (routes != null)
            {
                for (int i = 0; i < routes.Length; i++)
                {
                    if (routes[i] != null)
                    {
                        routeUsageCounts[routes[i]] = 0;
                    }
                }
            }

            isRunning = true;
            waitingInBreather = false;
            breatherTimer = 0f;
            currentWave = 0;

            StartWave(1);
        }

        private void HandleRunEnded(RunResult result)
        {
            isRunning = false;
            waitingInBreather = false;
            breatherTimer = 0f;
            remainingToSpawnInWave = 0;
            DespawnAllEnemies();
        }

        private void StartWave(int waveNumber)
        {
            currentWave = Mathf.Max(1, waveNumber);
            waveClearedRaised = false;
            waitingInBreather = false;
            aliveWaveEnemies.Clear();

            remainingToSpawnInWave = waveConfig != null
                ? waveConfig.GetEnemyCountForWave(currentWave)
                : WaveConfig.DefaultWave1Count + (currentWave - 1) * WaveConfig.DefaultAddedPerWave;

            // Spawn the first enemy of the wave promptly on the next tick.
            spawnTimer = 0f;

            GameSignals.RaiseWaveStarted(currentWave);
        }

        private void SpawnNextWaveEnemy()
        {
            if (remainingToSpawnInWave <= 0 || enemyPrefab == null)
            {
                return;
            }

            EnemyRoute route = SelectRouteForWave(currentWave);
            float walkSpeed = waveConfig != null ? waveConfig.GetWalkSpeedForWave(currentWave) : WaveConfig.DefaultBaseWalkSpeed;
            float stairSpeed = waveConfig != null ? waveConfig.GetStairSpeedForWave(currentWave) : WaveConfig.DefaultBaseStairSpeed;

            remainingToSpawnInWave--;
            SpawnEnemyInternal(route, walkSpeed, stairSpeed, isFlanker: false, countsTowardWave: true);

            if (remainingToSpawnInWave > 0)
            {
                spawnTimer = waveConfig != null
                    ? waveConfig.SampleSpawnInterval()
                    : UnityEngine.Random.Range(WaveConfig.DefaultMinSpawnInterval, WaveConfig.DefaultMaxSpawnInterval);
            }
        }

        private EnemyController SpawnEnemyInternal(
            EnemyRoute route,
            float walkSpeed,
            float stairSpeed,
            bool isFlanker,
            bool countsTowardWave)
        {
            List<Vector3> waypoints = route != null ? route.GetWaypointPositions() : new List<Vector3>();
            Vector3 spawnPos = ResolveSpawnPosition(waypoints);
            Quaternion spawnRot = Quaternion.identity;
            if (waypoints.Count >= 2)
            {
                Vector3 dir = waypoints[1] - waypoints[0];
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    spawnRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }

            return InstantiateAndConfigureEnemy(
                spawnPos,
                spawnRot,
                waypoints,
                route,
                walkSpeed,
                stairSpeed,
                isFlanker,
                countsTowardWave);
        }

        private EnemyController InstantiateAndConfigureEnemy(
            Vector3 spawnPos,
            Quaternion spawnRot,
            IReadOnlyList<Vector3> waypoints,
            EnemyRoute route,
            float walkSpeed,
            float stairSpeed,
            bool isFlanker,
            bool countsTowardWave)
        {
            GameObject instance;
            try
            {
                EnemyController.SetNextSpawnIsFlanker(isFlanker);
                instance = Instantiate(enemyPrefab, spawnPos, spawnRot);
            }
            finally
            {
                EnemyController.ClearNextSpawnIsFlanker();
            }

            EnemyController controller = instance.GetComponent<EnemyController>();
            EnemyNavigator navigator = instance.GetComponent<EnemyNavigator>();

            if (controller != null)
            {
                controller.IsFlanker = isFlanker;
                controller.Died += HandleEnemyDied;
                allSpawnedEnemies.Add(controller);
                if (countsTowardWave)
                {
                    aliveWaveEnemies.Add(controller);
                }
            }

            if (navigator != null)
            {
                navigator.SetRoute(waypoints, towerAnchors, walkSpeed, stairSpeed);
            }

            if (route != null)
            {
                routeUsageCounts.TryGetValue(route, out int count);
                routeUsageCounts[route] = count + 1;
            }

            EnemySpawnedOnRoute?.Invoke(controller, route, currentWave);
            return controller;
        }

        private void HandleEnemyDied(EnemyController enemy, KillInfo killInfo)
        {
            if (enemy != null)
            {
                enemy.Died -= HandleEnemyDied;
                aliveWaveEnemies.Remove(enemy);
                allSpawnedEnemies.Remove(enemy);
            }

            if (isRunning && !waitingInBreather && !waveClearedRaised &&
                remainingToSpawnInWave == 0 && aliveWaveEnemies.Count == 0)
            {
                CompleteCurrentWave();
            }
        }

        private void CompleteCurrentWave()
        {
            if (waveClearedRaised)
            {
                return;
            }

            waveClearedRaised = true;
            GameSignals.RaiseWaveCleared(currentWave);

            waitingInBreather = true;
            breatherTimer = waveConfig != null ? waveConfig.BreatherSeconds : WaveConfig.DefaultBreatherSeconds;
        }

        private EnemyRoute SelectRouteForWave(int wave)
        {
            if (routes == null || routes.Length == 0)
            {
                return null;
            }

            bool unlockedAll = waveConfig == null || waveConfig.AreCoveredAndBackUnlocked(wave);
            candidateBuffer.Clear();

            for (int i = 0; i < routes.Length; i++)
            {
                EnemyRoute r = routes[i];
                if (r == null) continue;
                if (!unlockedAll && r.Kind != RouteKind.Open) continue;
                candidateBuffer.Add(r);
            }

            if (candidateBuffer.Count == 0)
            {
                return PickFallbackRoute();
            }

            // Pick among the least-used eligible routes so route variety is fair and every route is guaranteed used by wave 3.
            int minUsage = int.MaxValue;
            for (int i = 0; i < candidateBuffer.Count; i++)
            {
                routeUsageCounts.TryGetValue(candidateBuffer[i], out int u);
                if (u < minUsage) minUsage = u;
            }

            List<EnemyRoute> leastUsed = new List<EnemyRoute>();
            for (int i = 0; i < candidateBuffer.Count; i++)
            {
                routeUsageCounts.TryGetValue(candidateBuffer[i], out int u);
                if (u == minUsage)
                {
                    leastUsed.Add(candidateBuffer[i]);
                }
            }

            int pick = UnityEngine.Random.Range(0, leastUsed.Count);
            return leastUsed[pick];
        }

        private EnemyRoute PickRouteOfKind(RouteKind kind)
        {
            if (routes == null) return null;
            candidateBuffer.Clear();
            for (int i = 0; i < routes.Length; i++)
            {
                if (routes[i] != null && routes[i].Kind == kind)
                {
                    candidateBuffer.Add(routes[i]);
                }
            }

            if (candidateBuffer.Count == 0) return null;
            return candidateBuffer[UnityEngine.Random.Range(0, candidateBuffer.Count)];
        }

        private EnemyRoute PickFallbackRoute()
        {
            if (routes == null) return null;
            for (int i = 0; i < routes.Length; i++)
            {
                if (routes[i] != null) return routes[i];
            }

            return null;
        }

        private Vector3 ResolveSpawnPosition(List<Vector3> waypoints)
        {
            if (waypoints != null && waypoints.Count > 0)
            {
                return waypoints[0];
            }

            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                Transform pt = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
                if (pt != null) return pt.position;
            }

            return transform.position;
        }

        private void EnsureReferences()
        {
            if (towerAnchors == null)
            {
                towerAnchors = FindFirstObjectByType<TowerAnchors>();
            }

            if (routes == null || routes.Length == 0)
            {
                routes = GetComponentsInChildren<EnemyRoute>(true);
            }
        }
    }
}
