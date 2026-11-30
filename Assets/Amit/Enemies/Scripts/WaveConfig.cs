using UnityEngine;

namespace BlindSpot.Enemies
{
    /// <summary>Wave progression and spawn pacing configuration for EnemyDirector.</summary>
    [CreateAssetMenu(menuName = "BlindSpot/Enemies/Wave Config", fileName = "WaveConfig")]
    public class WaveConfig : ScriptableObject
    {
        public const int DefaultWave1Count = 5;
        public const int DefaultAddedPerWave = 2;
        public const float DefaultBaseWalkSpeed = 1.5f;
        public const float DefaultBaseStairSpeed = 3.6f;
        public const float DefaultSpeedIncreasePerWave = 0.08f;
        public const float DefaultMinSpawnInterval = 2.0f;
        public const float DefaultMaxSpawnInterval = 4.0f;
        public const float DefaultBreatherSeconds = 10.0f;

        [Header("Wave Counts")]
        [SerializeField] private int wave1EnemyCount = DefaultWave1Count;
        [SerializeField] private int enemiesAddedPerWave = DefaultAddedPerWave;

        [Header("Speed Scaling")]
        [SerializeField] private float baseWalkSpeed = DefaultBaseWalkSpeed;
        [SerializeField] private float baseStairSpeed = DefaultBaseStairSpeed;
        [SerializeField] private float speedIncreasePerWave = DefaultSpeedIncreasePerWave;

        [Header("Pacing")]
        [SerializeField] private float minSpawnInterval = DefaultMinSpawnInterval;
        [SerializeField] private float maxSpawnInterval = DefaultMaxSpawnInterval;
        [SerializeField] private float breatherSeconds = DefaultBreatherSeconds;

        [Header("Route Mix")]
        [SerializeField] private int coveredAndBackUnlockWave = 2;

        public int Wave1EnemyCount => wave1EnemyCount;
        public int EnemiesAddedPerWave => enemiesAddedPerWave;
        public float BaseWalkSpeed => baseWalkSpeed;
        public float BaseStairSpeed => baseStairSpeed;
        public float SpeedIncreasePerWave => speedIncreasePerWave;
        public float MinSpawnInterval => minSpawnInterval;
        public float MaxSpawnInterval => maxSpawnInterval;
        public float BreatherSeconds => breatherSeconds;
        public int CoveredAndBackUnlockWave => coveredAndBackUnlockWave;

        public int GetEnemyCountForWave(int wave)
        {
            int clampedWave = Mathf.Max(1, wave);
            return Mathf.Max(1, wave1EnemyCount + (clampedWave - 1) * enemiesAddedPerWave);
        }

        public float GetSpeedMultiplierForWave(int wave)
        {
            int clampedWave = Mathf.Max(1, wave);
            return Mathf.Pow(1f + Mathf.Max(0f, speedIncreasePerWave), clampedWave - 1);
        }

        public float GetWalkSpeedForWave(int wave)
        {
            return baseWalkSpeed * GetSpeedMultiplierForWave(wave);
        }

        public float GetStairSpeedForWave(int wave)
        {
            return baseStairSpeed * GetSpeedMultiplierForWave(wave);
        }

        public bool AreCoveredAndBackUnlocked(int wave)
        {
            return wave >= Mathf.Max(1, coveredAndBackUnlockWave);
        }

        public float SampleSpawnInterval()
        {
            float min = Mathf.Max(0f, minSpawnInterval);
            float max = Mathf.Max(min, maxSpawnInterval);
            return Random.Range(min, max);
        }

        public void SetTimingOverridesForTesting(float minInterval, float maxInterval, float breather)
        {
            minSpawnInterval = Mathf.Max(0f, minInterval);
            maxSpawnInterval = Mathf.Max(minSpawnInterval, maxInterval);
            breatherSeconds = Mathf.Max(0f, breather);
        }
    }
}
