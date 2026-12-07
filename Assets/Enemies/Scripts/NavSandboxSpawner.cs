using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Enemies
{
    /// <summary>Sandbox helper for EnemyNavigationSandbox to spawn enemies on the 3 test routes or 5 simultaneous stair climbers.</summary>
    public class NavSandboxSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private TowerAnchors towerAnchors;
        [SerializeField] private EnemyRoute[] routes;
        [SerializeField] private float walkSpeed = 1.5f;
        [SerializeField] private float stairSpeed = 1.5f;
        [SerializeField] private bool spawnOnePerRouteOnStart = true;

        private int caughtCount;

        private void OnEnable()
        {
            GameSignals.PlayerCaught += HandlePlayerCaught;
        }

        private void OnDisable()
        {
            GameSignals.PlayerCaught -= HandlePlayerCaught;
        }

        private void Start()
        {
            if (spawnOnePerRouteOnStart && routes != null)
            {
                for (int i = 0; i < routes.Length; i++)
                {
                    SpawnOnRoute(i);
                }
            }
        }

        public EnemyNavigator SpawnOnRoute(int routeIndex)
        {
            if (enemyPrefab == null || routes == null || routeIndex < 0 || routeIndex >= routes.Length || routes[routeIndex] == null)
            {
                return null;
            }

            var points = routes[routeIndex].GetWaypointPositions();
            Vector3 spawnPos = points.Count > 0 ? points[0] : transform.position;
            GameObject go = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);
            EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
            if (nav != null)
            {
                nav.SetRoute(points, towerAnchors, walkSpeed, stairSpeed);
            }

            return nav;
        }

        public void SpawnFiveStairClimbers()
        {
            if (enemyPrefab == null || towerAnchors == null || towerAnchors.StairBottom == null)
            {
                return;
            }

            Vector3 basePos = towerAnchors.StairBottom.position;
            for (int i = 0; i < 5; i++)
            {
                Vector3 offset = new Vector3((i - 2) * 0.45f, 0f, -0.6f - (i % 2) * 0.45f);
                GameObject go = Instantiate(enemyPrefab, basePos + offset, Quaternion.identity);
                EnemyNavigator nav = go.GetComponent<EnemyNavigator>();
                if (nav != null)
                {
                    nav.SetRoute(System.Array.Empty<Vector3>(), towerAnchors, walkSpeed, stairSpeed);
                }
            }
        }

        private void HandlePlayerCaught(IEnemyInfo enemy)
        {
            caughtCount++;
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(12, 96, 300, 140), "Enemy Navigation Sandbox");
            GUI.Label(new Rect(24, 118, 280, 20),
                $"Active: {GameSignals.ActiveEnemies.Count} | PlayerCaught: {caughtCount}");

            if (GUI.Button(new Rect(24, 142, 130, 26), "Spawn All 3 Routes"))
            {
                if (routes != null)
                {
                    for (int i = 0; i < routes.Length; i++) SpawnOnRoute(i);
                }
            }

            if (GUI.Button(new Rect(164, 142, 136, 26), "Spawn 5 Climbers"))
            {
                SpawnFiveStairClimbers();
            }

            if (GUI.Button(new Rect(24, 176, 130, 26), "Raise RunEnded"))
            {
                GameSignals.RaiseRunEnded(new RunResult { Score = GameSignals.Score, WaveReached = GameSignals.CurrentWave });
            }
        }
    }
}
