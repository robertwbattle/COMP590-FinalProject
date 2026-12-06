using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace BlindSpot.Enemies
{
    public enum NavigationPhase
    {
        Idle = 0,
        FollowingRoute = 1,
        ApproachingStairs = 2,
        ClimbingStairs = 3,
        CaughtPlayer = 4,
        Stopped = 5
    }

    /// <summary>Moves an Enemy along an assigned waypoint route, then to TowerAnchors.StairBottom and up to StairTop using NavMeshAgent with waypoint fallback.</summary>
    [RequireComponent(typeof(EnemyController))]
    public class EnemyNavigator : MonoBehaviour
    {
        [Header("Speeds")]
        [SerializeField] private float walkSpeed = WaveConfig.DefaultBaseWalkSpeed;
        [SerializeField] private float stairSpeed = WaveConfig.DefaultBaseStairSpeed;

        [Header("Tower Slowdown")]
        [Tooltip("Horizontal distance from the sniper tower base/stairs where non-flanker enemies slow down.")]
        [SerializeField] private float towerSlowRadius = 10f;
        [Tooltip("Walk speed multiplier applied once a non-flanker enemy reaches the sniper tower area.")]
        [SerializeField] private float towerApproachSpeedMultiplier = 0.7f;

        [Header("Street Pauses")]
        [Tooltip("If true, street enemies periodically stop briefly instead of moving nonstop.")]
        [SerializeField] private bool enableStreetPauses = true;
        [SerializeField] private float minWalkSecondsBeforePause = 4.0f;
        [SerializeField] private float maxWalkSecondsBeforePause = 7.5f;
        [SerializeField] private float minPauseDuration = 1.4f;
        [SerializeField] private float maxPauseDuration = 2.6f;

        [Header("Arrival Thresholds")]
        [SerializeField] private float waypointReachRadius = 0.85f;
        [SerializeField] private float stairBottomReachRadius = 0.95f;
        [SerializeField] private float stairTopReachRadius = 0.5f;

        [Header("NavMesh & Fallback")]
        [SerializeField] private float navMeshSnapRadius = 2.5f;
        [SerializeField] private bool allowWaypointFallback = true;
        [SerializeField] private float fallbackTurnSpeed = 8f;

        private EnemyController enemyController;
        private NavMeshAgent agent;

        private readonly List<Vector3> routeWaypoints = new List<Vector3>();
        private int currentWaypointIndex;
        private TowerAnchors towerAnchors;
        private Vector3 stairBottomPos;
        private Vector3 stairTopPos;
        private Vector3 towerCenterPos;
        private bool hasTowerCenter;

        private NavigationPhase phase = NavigationPhase.Idle;
        private bool useFallbackMovement;
        private bool hasCaughtPlayer;
        private bool stoppedByRunEnded;
        private Vector3 previousPosition;

        private float nextPauseCountdown;
        private float pauseRemaining;
        private int pauseCount;

        public NavigationPhase Phase => phase;
        public float WalkSpeed => walkSpeed;
        public float StairSpeed
        {
            get => stairSpeed;
            set
            {
                stairSpeed = Mathf.Max(0.1f, value);
                if (phase == NavigationPhase.ClimbingStairs && agent != null && agent.enabled)
                {
                    agent.speed = stairSpeed;
                }
            }
        }

        public float TowerSlowRadius => towerSlowRadius;
        public float TowerApproachSpeedMultiplier => towerApproachSpeedMultiplier;
        public bool IsNearTower => EvaluateNearTower();
        public float CurrentTargetSpeed => ComputeEffectiveMoveSpeed();
        public bool IsPaused => pauseRemaining > 0f;
        public int PauseCount => pauseCount;
        public bool IsUsingFallback => useFallbackMovement;

        private void Awake()
        {
            enemyController = GetComponent<EnemyController>();
            agent = GetComponent<NavMeshAgent>();
            previousPosition = transform.position;
        }

        private void OnEnable()
        {
            hasCaughtPlayer = false;
            stoppedByRunEnded = false;
            previousPosition = transform.position;
            ClearStreetPause();

            if (enemyController != null)
            {
                enemyController.Died += HandleDied;
            }

            GameSignals.RunEnded += HandleRunEnded;

            // If spawned in a scene without a NavMesh (for example ENM-01 damage sandbox), keep agent disabled until a route is set.
            if (agent != null && !agent.isOnNavMesh && phase == NavigationPhase.Idle)
            {
                agent.enabled = false;
            }
        }

        private void OnDisable()
        {
            if (enemyController != null)
            {
                enemyController.Died -= HandleDied;
            }

            GameSignals.RunEnded -= HandleRunEnded;
        }

        /// <summary>Assigns an ordered list of waypoints and tower anchors and begins walking toward the tower.</summary>
        public void SetRoute(
            IReadOnlyList<Vector3> waypoints,
            TowerAnchors anchors,
            float assignedWalkSpeed = WaveConfig.DefaultBaseWalkSpeed,
            float? assignedStairSpeed = null)
        {
            if (enemyController == null)
            {
                enemyController = GetComponent<EnemyController>();
            }

            if (agent == null)
            {
                agent = GetComponent<NavMeshAgent>();
            }

            if (enemyController == null || !enemyController.IsAlive)
            {
                return;
            }

            walkSpeed = Mathf.Max(0.1f, assignedWalkSpeed);
            stairSpeed = assignedStairSpeed.HasValue
                ? Mathf.Max(0.1f, assignedStairSpeed.Value)
                : Mathf.Max(0.1f, assignedWalkSpeed * Mathf.Clamp(towerApproachSpeedMultiplier, 0.25f, 1f));

            routeWaypoints.Clear();
            if (waypoints != null)
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    routeWaypoints.Add(waypoints[i]);
                }
            }

            towerAnchors = anchors != null ? anchors : FindFirstObjectByType<TowerAnchors>();
            if (towerAnchors != null && towerAnchors.StairBottom != null && towerAnchors.StairTop != null)
            {
                stairBottomPos = towerAnchors.StairBottom.position;
                stairTopPos = towerAnchors.StairTop.position;
                hasTowerCenter = towerAnchors.Nest != null;
                towerCenterPos = hasTowerCenter ? towerAnchors.Nest.position : stairBottomPos;
            }
            else
            {
                Debug.LogWarning($"[EnemyNavigator] {name} has no valid TowerAnchors (StairBottom/StairTop).");
                StopNavigation(NavigationPhase.Stopped);
                return;
            }

            hasCaughtPlayer = false;
            stoppedByRunEnded = false;
            currentWaypointIndex = 0;
            previousPosition = transform.position;
            pauseCount = 0;
            ClearStreetPause();
            ScheduleNextStreetPause();

            TryAttachToNavMesh();

            if (routeWaypoints.Count > 0)
            {
                EnterPhase(NavigationPhase.FollowingRoute);
                SetTargetPosition(routeWaypoints[0]);
            }
            else
            {
                EnterPhase(NavigationPhase.ApproachingStairs);
                SetTargetPosition(stairBottomPos);
            }
        }

        public void SetRoute(
            IReadOnlyList<Transform> waypoints,
            TowerAnchors anchors,
            float assignedWalkSpeed = WaveConfig.DefaultBaseWalkSpeed,
            float? assignedStairSpeed = null)
        {
            List<Vector3> positions = new List<Vector3>();
            if (waypoints != null)
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    if (waypoints[i] != null)
                    {
                        positions.Add(waypoints[i].position);
                    }
                }
            }

            SetRoute(positions, anchors, assignedWalkSpeed, assignedStairSpeed);
        }

        public void ConfigureStreetPausesForTesting(
            bool enabled,
            float minWalkSeconds = 4.0f,
            float maxWalkSeconds = 7.5f,
            float minPauseSeconds = 1.4f,
            float maxPauseSeconds = 2.6f)
        {
            enableStreetPauses = enabled;
            minWalkSecondsBeforePause = Mathf.Max(0.05f, minWalkSeconds);
            maxWalkSecondsBeforePause = Mathf.Max(minWalkSecondsBeforePause, maxWalkSeconds);
            minPauseDuration = Mathf.Max(0.05f, minPauseSeconds);
            maxPauseDuration = Mathf.Max(minPauseDuration, maxPauseSeconds);
            ClearStreetPause();
            ScheduleNextStreetPause();
        }

        public void StopNavigation(NavigationPhase stopPhase = NavigationPhase.Stopped)
        {
            phase = stopPhase;
            ClearStreetPause();

            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.ResetPath();
                    agent.velocity = Vector3.zero;
                }

                agent.enabled = false;
            }

            if (enemyController != null)
            {
                enemyController.SetNavigationState(Vector3.zero, false);
            }
        }

        private void Update()
        {
            if (phase == NavigationPhase.Idle ||
                phase == NavigationPhase.CaughtPlayer ||
                phase == NavigationPhase.Stopped)
            {
                if (enemyController != null)
                {
                    enemyController.SetNavigationState(Vector3.zero, false);
                }

                previousPosition = transform.position;
                return;
            }

            if (enemyController == null || !enemyController.IsAlive || stoppedByRunEnded)
            {
                StopNavigation(NavigationPhase.Stopped);
                return;
            }

            if (TickStreetPause(Time.deltaTime))
            {
                enemyController.SetNavigationState(Vector3.zero, false);
                previousPosition = transform.position;
                return;
            }

            if (useFallbackMovement)
            {
                TickFallbackMovement();
            }
            else
            {
                TickNavMeshMovement();
            }

            Vector3 realVelocity = ComputeRealVelocity();
            bool onStairs = phase == NavigationPhase.ClimbingStairs;
            enemyController.SetNavigationState(realVelocity, onStairs);
            previousPosition = transform.position;
        }

        private bool IsFlanker => enemyController != null && enemyController.IsFlanker;

        private bool EvaluateNearTower()
        {
            if (phase == NavigationPhase.ClimbingStairs)
            {
                return true;
            }

            if (IsFlanker)
            {
                return false;
            }

            if (phase == NavigationPhase.ApproachingStairs)
            {
                return true;
            }

            if (phase != NavigationPhase.FollowingRoute || towerSlowRadius <= 0f)
            {
                return false;
            }

            float radiusSq = towerSlowRadius * towerSlowRadius;
            if (HorizontalDistanceSq(transform.position, stairBottomPos) <= radiusSq)
            {
                return true;
            }

            return hasTowerCenter && HorizontalDistanceSq(transform.position, towerCenterPos) <= radiusSq;
        }

        private float ComputeEffectiveMoveSpeed()
        {
            if (phase == NavigationPhase.ClimbingStairs)
            {
                return stairSpeed;
            }

            if (EvaluateNearTower())
            {
                float mult = Mathf.Clamp(towerApproachSpeedMultiplier, 0.25f, 1f);
                return Mathf.Max(0.1f, walkSpeed * mult);
            }

            return walkSpeed;
        }

        private static float HorizontalDistanceSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private void ScheduleNextStreetPause()
        {
            if (!enableStreetPauses)
            {
                nextPauseCountdown = float.PositiveInfinity;
                return;
            }

            float min = Mathf.Max(0.05f, minWalkSecondsBeforePause);
            float max = Mathf.Max(min, maxWalkSecondsBeforePause);
            nextPauseCountdown = Random.Range(min, max);
        }

        private void ClearStreetPause()
        {
            pauseRemaining = 0f;
            if (!useFallbackMovement && agent != null && agent.enabled && agent.isOnNavMesh &&
                phase != NavigationPhase.Stopped && phase != NavigationPhase.CaughtPlayer && phase != NavigationPhase.Idle)
            {
                agent.isStopped = false;
            }
        }

        private bool TickStreetPause(float dt)
        {
            if (!enableStreetPauses || phase != NavigationPhase.FollowingRoute || IsFlanker)
            {
                if (pauseRemaining > 0f)
                {
                    ClearStreetPause();
                }

                return false;
            }

            if (pauseRemaining > 0f)
            {
                pauseRemaining -= dt;
                if (pauseRemaining <= 0f)
                {
                    pauseRemaining = 0f;
                    ScheduleNextStreetPause();
                    if (!useFallbackMovement && agent != null && agent.enabled && agent.isOnNavMesh)
                    {
                        agent.isStopped = false;
                    }

                    return false;
                }

                if (!useFallbackMovement && agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;
                }

                return true;
            }

            nextPauseCountdown -= dt;
            if (nextPauseCountdown <= 0f)
            {
                float min = Mathf.Max(0.05f, minPauseDuration);
                float max = Mathf.Max(min, maxPauseDuration);
                pauseRemaining = Random.Range(min, max);
                pauseCount++;

                if (!useFallbackMovement && agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;
                }

                return true;
            }

            return false;
        }

        private void TryAttachToNavMesh()
        {
            useFallbackMovement = false;

            if (agent == null)
            {
                useFallbackMovement = allowWaypointFallback;
                return;
            }

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSnapRadius, NavMesh.AllAreas))
            {
                agent.enabled = true;
                if (!agent.isOnNavMesh)
                {
                    agent.Warp(hit.position);
                }

                if (agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.autoBraking = false;
                    agent.stoppingDistance = 0f;
                    agent.acceleration = Mathf.Max(agent.acceleration, 12f);
                    agent.angularSpeed = Mathf.Max(agent.angularSpeed, 360f);
                    return;
                }
            }

            // No NavMesh found near spawn position
            agent.enabled = false;
            useFallbackMovement = allowWaypointFallback;
        }

        private void EnterPhase(NavigationPhase nextPhase)
        {
            phase = nextPhase;
            if (phase != NavigationPhase.FollowingRoute)
            {
                ClearStreetPause();
            }

            if (!useFallbackMovement && agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.speed = ComputeEffectiveMoveSpeed();

                if (phase == NavigationPhase.ClimbingStairs)
                {
                    // Disable agent-to-agent avoidance on stairs so 5 simultaneous climbers never deadlock.
                    agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                }
                else
                {
                    agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                }
            }

            if (enemyController != null)
            {
                enemyController.SetNavigationState(ComputeRealVelocity(), phase == NavigationPhase.ClimbingStairs);
            }
        }

        private void SetTargetPosition(Vector3 worldTarget)
        {
            if (useFallbackMovement || agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                return;
            }

            Vector3 destination = worldTarget;
            if (NavMesh.SamplePosition(worldTarget, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                destination = hit.position;
            }

            if (!agent.SetDestination(destination) && allowWaypointFallback)
            {
                agent.enabled = false;
                useFallbackMovement = true;
            }
        }

        private void TickNavMeshMovement()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                if (allowWaypointFallback)
                {
                    useFallbackMovement = true;
                    TickFallbackMovement();
                }

                return;
            }

            if (!agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathInvalid && allowWaypointFallback)
            {
                agent.enabled = false;
                useFallbackMovement = true;
                TickFallbackMovement();
                return;
            }

            float effectiveSpeed = ComputeEffectiveMoveSpeed();
            if (!Mathf.Approximately(agent.speed, effectiveSpeed))
            {
                agent.speed = effectiveSpeed;
            }

            switch (phase)
            {
                case NavigationPhase.FollowingRoute:
                {
                    Vector3 target = routeWaypoints[currentWaypointIndex];
                    if (HasReachedPoint(target, waypointReachRadius, checkVertical: false))
                    {
                        currentWaypointIndex++;
                        if (currentWaypointIndex < routeWaypoints.Count)
                        {
                            SetTargetPosition(routeWaypoints[currentWaypointIndex]);
                        }
                        else
                        {
                            EnterPhase(NavigationPhase.ApproachingStairs);
                            SetTargetPosition(stairBottomPos);
                        }
                    }

                    break;
                }

                case NavigationPhase.ApproachingStairs:
                {
                    if (HasReachedPoint(stairBottomPos, stairBottomReachRadius, checkVertical: true, verticalTolerance: 1.5f))
                    {
                        EnterPhase(NavigationPhase.ClimbingStairs);
                        SetTargetPosition(stairTopPos);
                    }

                    break;
                }

                case NavigationPhase.ClimbingStairs:
                {
                    if (HasReachedStairTop())
                    {
                        HandleReachedStairTop();
                    }

                    break;
                }
            }
        }

        private void TickFallbackMovement()
        {
            Vector3 target;

            switch (phase)
            {
                case NavigationPhase.FollowingRoute:
                    target = routeWaypoints[currentWaypointIndex];
                    break;
                case NavigationPhase.ApproachingStairs:
                    target = stairBottomPos;
                    break;
                case NavigationPhase.ClimbingStairs:
                    target = stairTopPos;
                    break;
                default:
                    return;
            }

            float speed = ComputeEffectiveMoveSpeed();
            Vector3 toTarget = target - transform.position;
            float step = speed * Time.deltaTime;
            if (toTarget.sqrMagnitude <= step * step)
            {
                transform.position = target;
            }
            else
            {
                Vector3 dir = toTarget.normalized;
                transform.position += dir * step;

                Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
                if (flatDir.sqrMagnitude > 0.0001f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, fallbackTurnSpeed * Time.deltaTime);
                }
            }

            if (phase == NavigationPhase.FollowingRoute && HasReachedPoint(target, waypointReachRadius, checkVertical: false))
            {
                currentWaypointIndex++;
                if (currentWaypointIndex >= routeWaypoints.Count)
                {
                    EnterPhase(NavigationPhase.ApproachingStairs);
                }
            }
            else if (phase == NavigationPhase.ApproachingStairs &&
                     HasReachedPoint(stairBottomPos, stairBottomReachRadius, checkVertical: true, verticalTolerance: 1.5f))
            {
                EnterPhase(NavigationPhase.ClimbingStairs);
            }
            else if (phase == NavigationPhase.ClimbingStairs && HasReachedStairTop())
            {
                HandleReachedStairTop();
            }
        }

        private bool HasReachedPoint(Vector3 target, float radius, bool checkVertical, float verticalTolerance = 1.0f)
        {
            Vector3 delta = target - transform.position;
            float horizontalSq = delta.x * delta.x + delta.z * delta.z;
            if (horizontalSq > radius * radius)
            {
                return false;
            }

            if (checkVertical && Mathf.Abs(delta.y) > verticalTolerance)
            {
                return false;
            }

            return true;
        }

        private bool HasReachedStairTop()
        {
            return Vector3.Distance(transform.position, stairTopPos) <= stairTopReachRadius;
        }

        private void HandleReachedStairTop()
        {
            if (hasCaughtPlayer || stoppedByRunEnded || enemyController == null || !enemyController.IsAlive)
            {
                return;
            }

            hasCaughtPlayer = true;
            StopNavigation(NavigationPhase.CaughtPlayer);
            GameSignals.RaisePlayerCaught(enemyController);
        }

        private Vector3 ComputeRealVelocity()
        {
            if (!useFallbackMovement && agent != null && agent.enabled && agent.isOnNavMesh)
            {
                if (agent.velocity.sqrMagnitude > 0.0001f)
                {
                    return agent.velocity;
                }
            }

            if (Time.deltaTime > 0f)
            {
                return (transform.position - previousPosition) / Time.deltaTime;
            }

            return Vector3.zero;
        }

        private void HandleDied(EnemyController controller, KillInfo killInfo)
        {
            StopNavigation(NavigationPhase.Stopped);
        }

        private void HandleRunEnded(RunResult result)
        {
            stoppedByRunEnded = true;
            StopNavigation(NavigationPhase.Stopped);
        }
    }
}
