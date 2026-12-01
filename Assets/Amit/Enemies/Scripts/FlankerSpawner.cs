using System;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace BlindSpot.Enemies
{
    /// <summary>
    /// Listens to GameSignals.DangerStageChanged during a run and spawns one flanker at
    /// TowerAnchors.BackApproach each time danger crosses out of Safe into Footsteps.
    /// The flanker reaches StairBottom in ~10 seconds (around 20 s of drone time), then climbs
    /// the stairs like any enemy and keeps coming even if the player returns to Tower mode.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyDirector))]
    public class FlankerSpawner : MonoBehaviour
    {
        public const float DefaultTargetApproachSeconds = 10f;
        private const float DefaultStairBottomReachRadius = 0.95f;
        private const float MinApproachWalkSpeed = 0.5f;
        private const float MaxApproachWalkSpeed = 4.0f;

        [Header("References")]
        [SerializeField] private EnemyDirector enemyDirector;
        [SerializeField] private TowerAnchors towerAnchors;

        [Header("Approach Timing")]
        [Tooltip("Target travel time in seconds from TowerAnchors.BackApproach to TowerAnchors.StairBottom.")]
        [SerializeField] private float targetApproachSeconds = DefaultTargetApproachSeconds;
        [Tooltip("Matches EnemyNavigator.stairBottomReachRadius so arrival hits StairBottom at targetApproachSeconds.")]
        [SerializeField] private float stairBottomReachRadius = DefaultStairBottomReachRadius;

        private bool isBound;
        private bool isArmed = true;
        private int spawnedFlankerCount;
        private EnemyController lastSpawnedFlanker;

        public event Action<EnemyController> FlankerSpawned;

        public EnemyDirector EnemyDirector
        {
            get => enemyDirector;
            set => enemyDirector = value;
        }

        public TowerAnchors TowerAnchors
        {
            get => towerAnchors;
            set => towerAnchors = value;
        }

        public float TargetApproachSeconds
        {
            get => targetApproachSeconds;
            set => targetApproachSeconds = Mathf.Max(0.5f, value);
        }

        public bool IsArmed => isArmed;
        public int SpawnedFlankerCount => spawnedFlankerCount;
        public EnemyController LastSpawnedFlanker => lastSpawnedFlanker;

        private void Awake()
        {
            EnsureReferences();
        }

        private void OnEnable()
        {
            EnsureReferences();
            BindSignals();
        }

        private void OnDisable()
        {
            UnbindSignals();
        }

        /// <summary>Subscribes to GameSignals (idempotent; also usable from EditMode tests).</summary>
        public void BindSignals()
        {
            if (isBound)
            {
                return;
            }

            isBound = true;
            isArmed = GameSignals.DangerStage == DangerStage.Safe;
            GameSignals.DangerStageChanged += HandleDangerStageChanged;
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
        }

        /// <summary>Unsubscribes from GameSignals (idempotent).</summary>
        public void UnbindSignals()
        {
            if (!isBound)
            {
                return;
            }

            isBound = false;
            GameSignals.DangerStageChanged -= HandleDangerStageChanged;
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
        }

        private void HandleRunStarted()
        {
            EnsureReferences();
            isArmed = GameSignals.DangerStage == DangerStage.Safe;
            spawnedFlankerCount = 0;
            lastSpawnedFlanker = null;
        }

        private void HandleRunEnded(RunResult result)
        {
            isArmed = true;
            lastSpawnedFlanker = null;
        }

        private void HandleDangerStageChanged(DangerStage stage)
        {
            if (stage == DangerStage.Safe)
            {
                isArmed = true;
                return;
            }

            if (GameSignals.RunState != RunState.Playing)
            {
                isArmed = false;
                return;
            }

            if (!isArmed)
            {
                return;
            }

            if (stage == DangerStage.Footsteps || stage == DangerStage.Stairs)
            {
                SpawnBackApproachFlanker();
            }
        }

        private void SpawnBackApproachFlanker()
        {
            EnsureReferences();

            if (enemyDirector == null)
            {
                Debug.LogWarning("[FlankerSpawner] Missing EnemyDirector reference; cannot spawn flanker.");
                return;
            }

            TowerAnchors anchors = ResolveTowerAnchors();
            if (anchors == null || anchors.BackApproach == null)
            {
                Debug.LogWarning("[FlankerSpawner] Missing TowerAnchors or BackApproach anchor; cannot spawn flanker.");
                return;
            }

            if (enemyDirector.TowerAnchors == null)
            {
                enemyDirector.TowerAnchors = anchors;
            }

            Vector3 spawnPos = anchors.BackApproach.position;
            Quaternion spawnRot = anchors.BackApproach.rotation;
            float? walkSpeedOverride = null;

            if (anchors.StairBottom != null)
            {
                Vector3 stairBottomPos = anchors.StairBottom.position;
                Vector3 toStairs = stairBottomPos - spawnPos;
                toStairs.y = 0f;
                if (toStairs.sqrMagnitude > 0.001f)
                {
                    spawnRot = Quaternion.LookRotation(toStairs.normalized, Vector3.up);
                }

                walkSpeedOverride = ComputeApproachWalkSpeed(spawnPos, stairBottomPos);
            }

            EnemyController flanker = enemyDirector.SpawnFlankerAtPosition(
                spawnPos,
                spawnRot,
                walkSpeedOverride: walkSpeedOverride);

            if (flanker != null)
            {
                isArmed = false;
                spawnedFlankerCount++;
                lastSpawnedFlanker = flanker;
                FlankerSpawned?.Invoke(flanker);
            }
        }

        /// <summary>Computes the approach walk speed so the flanker reaches StairBottom in targetApproachSeconds.</summary>
        public float ComputeApproachWalkSpeed(Vector3 spawnPos, Vector3 stairBottomPos)
        {
            float pathLength = MeasureApproachPathLength(spawnPos, stairBottomPos);
            float effectiveDistance = Mathf.Max(0.5f, pathLength - Mathf.Max(0f, stairBottomReachRadius));
            float duration = Mathf.Max(0.5f, targetApproachSeconds);
            return Mathf.Clamp(effectiveDistance / duration, MinApproachWalkSpeed, MaxApproachWalkSpeed);
        }

        private static float MeasureApproachPathLength(Vector3 spawnPos, Vector3 stairBottomPos)
        {
            if (NavMesh.SamplePosition(spawnPos, out NavMeshHit startHit, 2.5f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(stairBottomPos, out NavMeshHit endHit, 1.5f, NavMesh.AllAreas))
            {
                NavMeshPath path = new NavMeshPath();
                if (NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete &&
                    path.corners != null &&
                    path.corners.Length >= 2)
                {
                    float total = 0f;
                    for (int i = 1; i < path.corners.Length; i++)
                    {
                        total += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    }

                    if (total > 0.1f)
                    {
                        return total;
                    }
                }
            }

            return Vector3.Distance(spawnPos, stairBottomPos);
        }

        private TowerAnchors ResolveTowerAnchors()
        {
            if (towerAnchors != null)
            {
                return towerAnchors;
            }

            if (enemyDirector != null && enemyDirector.TowerAnchors != null)
            {
                towerAnchors = enemyDirector.TowerAnchors;
                return towerAnchors;
            }

            towerAnchors = FindFirstObjectByType<TowerAnchors>();
            return towerAnchors;
        }

        private void EnsureReferences()
        {
            if (enemyDirector == null)
            {
                enemyDirector = GetComponent<EnemyDirector>();
            }

            if (towerAnchors == null)
            {
                if (enemyDirector != null && enemyDirector.TowerAnchors != null)
                {
                    towerAnchors = enemyDirector.TowerAnchors;
                }
                else
                {
                    towerAnchors = FindFirstObjectByType<TowerAnchors>();
                }
            }
        }
    }
}
