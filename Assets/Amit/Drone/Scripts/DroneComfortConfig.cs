using UnityEngine;

namespace BlindSpot.Drone
{
    public enum DroneVignetteStrength
    {
        Off = 0,
        Low = 1,
        High = 2
    }

    public enum DroneTurnMode
    {
        Snap = 0,
        Smooth = 1
    }

    /// <summary>
    /// Single comfort configuration asset for drone flight (DRN-03):
    /// vignette strength (Off / Low / High, default Low) and turn mode (Snap / Smooth, default Snap).
    /// </summary>
    [CreateAssetMenu(fileName = "DroneComfortConfig", menuName = "BlindSpot/Drone/Comfort Config")]
    public class DroneComfortConfig : ScriptableObject
    {
        [Header("Comfort Settings")]
        [Tooltip("Peripheral narrowing strength during drone movement/turning. Default: Low.")]
        public DroneVignetteStrength vignetteStrength = DroneVignetteStrength.Low;

        [Tooltip("Drone horizontal turning style. Default: Snap.")]
        public DroneTurnMode turnMode = DroneTurnMode.Snap;

        [Header("Smooth Turn")]
        [Tooltip("Yaw rotation speed in degrees/sec when Turn Mode is set to Smooth.")]
        [Range(30f, 180f)] public float smoothTurnDegreesPerSecond = 90f;

        [Header("Vignette Response")]
        [Tooltip("Maximum vignette opacity when strength is Low.")]
        [Range(0.1f, 1f)] public float lowMaxIntensity = 0.65f;

        [Tooltip("Maximum vignette opacity when strength is High.")]
        [Range(0.2f, 1f)] public float highMaxIntensity = 0.92f;

        [Tooltip("Inner clear-view radius (normalized 0..1) at full motion for Low strength.")]
        [Range(0.15f, 0.85f)] public float lowMinApertureRadius = 0.44f;

        [Tooltip("Inner clear-view radius (normalized 0..1) at full motion for High strength.")]
        [Range(0.10f, 0.70f)] public float highMinApertureRadius = 0.28f;

        [Tooltip("Clear-view radius when fully stopped.")]
        [Range(0.85f, 1.2f)] public float openApertureRadius = 1.0f;

        [Tooltip("Soft feather width at the edge of the vignette opening.")]
        [Range(0.05f, 0.45f)] public float featherWidth = 0.22f;

        [Tooltip("How quickly the vignette narrows when motion or turning starts.")]
        [Min(0.5f)] public float closeSpeed = 8f;

        [Tooltip("How quickly the vignette opens back up once stopped.")]
        [Min(0.5f)] public float openSpeed = 4.5f;

        [Tooltip("How strongly turning drives the vignette relative to linear flight speed.")]
        [Range(0.2f, 1.5f)] public float turnWeight = 0.85f;

        [Tooltip("Brief vignette impulse duration (seconds) when a snap turn triggers.")]
        [Range(0.05f, 0.5f)] public float snapTurnImpulseDuration = 0.22f;

        public float GetMaxIntensity()
        {
            switch (vignetteStrength)
            {
                case DroneVignetteStrength.Off: return 0f;
                case DroneVignetteStrength.High: return highMaxIntensity;
                default: return lowMaxIntensity;
            }
        }

        public float GetMinApertureRadius()
        {
            switch (vignetteStrength)
            {
                case DroneVignetteStrength.High: return highMinApertureRadius;
                default: return lowMinApertureRadius;
            }
        }
    }
}
