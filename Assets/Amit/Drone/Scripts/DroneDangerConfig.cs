using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Tuning asset for the hidden drone-time danger meter (DRN-07).
    /// Controls fill/drain rates, clamp ceiling, and DangerStage thresholds.
    /// </summary>
    [CreateAssetMenu(fileName = "DroneDangerConfig", menuName = "BlindSpot/Drone/Danger Config")]
    public class DroneDangerConfig : ScriptableObject
    {
        [Header("Rates & Range")]
        [Tooltip("Seconds added per real second spent in Drone mode.")]
        [Min(0.01f)] public float fillRatePerSecond = 1f;

        [Tooltip("Seconds drained per real second spent in Tower mode.")]
        [Min(0.01f)] public float drainRatePerSecond = 2f;

        [Tooltip("Upper clamp for DroneDangerSeconds.")]
        [Min(1f)] public float maxDangerSeconds = 30f;

        [Header("Stage Thresholds (seconds)")]
        [Tooltip("Below this value the danger stage is Safe; at or above enters Footsteps.")]
        [Min(0.1f)] public float footstepsThresholdSeconds = 10f;

        [Tooltip("At or above this value the danger stage is Stairs.")]
        [Min(0.2f)] public float stairsThresholdSeconds = 20f;

        /// <summary>Maps a clamped danger value in seconds to its DangerStage.</summary>
        public DangerStage EvaluateStage(float seconds)
        {
            float stairsThreshold = Mathf.Max(footstepsThresholdSeconds, stairsThresholdSeconds);
            if (seconds >= stairsThreshold)
            {
                return DangerStage.Stairs;
            }

            if (seconds >= footstepsThresholdSeconds)
            {
                return DangerStage.Footsteps;
            }

            return DangerStage.Safe;
        }
    }
}
