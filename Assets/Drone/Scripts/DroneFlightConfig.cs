using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Single tuning asset for all drone flight speeds, acceleration, snap-turn,
    /// collision sphere, ground clearance, and MapBounds soft-stop parameters.
    /// </summary>
    [CreateAssetMenu(fileName = "DroneFlightConfig", menuName = "BlindSpot/Drone/Flight Config")]
    public class DroneFlightConfig : ScriptableObject
    {
        [Header("Speed & Response")]
        [Tooltip("Maximum horizontal flight speed in m/s.")]
        [Min(0.5f)] public float maxHorizontalSpeed = 8f;

        [Tooltip("Maximum vertical climb/descent speed in m/s.")]
        [Min(0.5f)] public float maxVerticalSpeed = 4f;

        [Tooltip("Approximate seconds to accelerate from 0 to top speed.")]
        [Min(0.01f)] public float accelerationTime = 0.3f;

        [Tooltip("Approximate seconds to decelerate from top speed to 0.")]
        [Min(0.01f)] public float decelerationTime = 0.3f;

        [Tooltip("Radial thumbstick deadzone.")]
        [Range(0f, 0.5f)] public float stickDeadzone = 0.12f;

        [Header("Snap Turn")]
        [Tooltip("Degrees rotated per right-stick horizontal snap turn.")]
        [Range(5f, 90f)] public float snapTurnDegrees = 30f;

        [Tooltip("Right-stick X magnitude needed to trigger a snap turn.")]
        [Range(0.2f, 0.95f)] public float snapTurnThreshold = 0.65f;

        [Tooltip("Right-stick X must drop below this magnitude before another snap turn fires.")]
        [Range(0.05f, 0.6f)] public float snapTurnResetThreshold = 0.30f;

        [Header("Collision & Clearance")]
        [Tooltip("Drone sphere collision radius in meters (~0.3 m fits easily through 1.2 m openings).")]
        [Min(0.05f)] public float collisionRadius = 0.3f;

        [Tooltip("Small separation skin kept from walls during sphere-cast sliding.")]
        [Min(0.002f)] public float collisionSkin = 0.02f;

        [Tooltip("Maximum collide-and-slide iterations per frame.")]
        [Range(1, 8)] public int maxSlideIterations = 4;

        [Tooltip("Minimum height above ground surfaces directly below the drone.")]
        [Min(0.1f)] public float minGroundClearance = 0.5f;

        [Tooltip("Downward ground probe distance in meters.")]
        [Min(1f)] public float groundCheckDistance = 50f;

        [Header("Map Bounds")]
        [Tooltip("Distance from MapBounds edges where outward speed softly tapers to zero.")]
        [Min(0.1f)] public float boundsSoftMargin = 2f;

        [Header("Drone Body Visuals")]
        [Tooltip("How fast the drone chassis turns to face its horizontal travel direction.")]
        [Min(0.5f)] public float bodyTurnSpeed = 10f;

        [Tooltip("Minimum horizontal speed (m/s) before rotating the drone visual body.")]
        [Min(0.01f)] public float minSpeedToTurnBody = 0.2f;
    }
}
