using System.Collections.Generic;
using BlindSpot.Haptics;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Audio
{
    /// <summary>
    /// Child prefab controller inside Presence.prefab (AUD-02).
    /// Each frame during RunState.Playing (in both Tower and Drone modes), checks
    /// GameSignals.ActiveEnemies against TowerAnchors.Nest and emits soft, short
    /// haptic warning pulses to both controllers:
    ///   - ~1.5 s interval at 40 m, accelerating smoothly as enemies close in
    ///   - ~0.25 s interval when any alive enemy is on the stairs (IsOnStairs)
    ///   - Silent when no alive enemy is within 40 m or outside RunState.Playing
    /// Routes pulses through HapticsArbitrator at HapticPriority.ThreatWarning so
    /// weapon recoil (WPN-06) is never cut off.
    /// </summary>
    [DisallowMultipleComponent]
    public class ThreatHaptics : MonoBehaviour
    {
        [Header("Distance & Cadence")]
        [SerializeField] private float maxWarningDistanceMeters = 40f;
        [SerializeField] private float farIntervalSeconds = 1.5f;
        [SerializeField] private float nearIntervalSeconds = 0.42f;
        [SerializeField] private float stairsIntervalSeconds = 0.25f;

        [Header("Soft Pulse Profile (Distinct from Recoil)")]
        [SerializeField, Range(0f, 1f)] private float pulseFrequency = 0.25f;
        [SerializeField, Range(0f, 1f)] private float farPulseAmplitude = 0.16f;
        [SerializeField, Range(0f, 1f)] private float nearPulseAmplitude = 0.24f;
        [SerializeField, Range(0f, 1f)] private float stairsPulseAmplitude = 0.28f;
        [SerializeField] private float pulseDurationSeconds = 0.055f;

        [Header("Optional Nest Override (Tests)")]
        [SerializeField] private Transform nestOverride;

        private TowerAnchors cachedAnchors;
        private float nextAnchorLookupTime;
        private float timeSinceLastPulse;
        private bool wasWarningActive;

        public float MaxWarningDistanceMeters => maxWarningDistanceMeters;
        public float FarIntervalSeconds => farIntervalSeconds;
        public float NearIntervalSeconds => nearIntervalSeconds;
        public float StairsIntervalSeconds => stairsIntervalSeconds;
        public float PulseFrequency => pulseFrequency;
        public float FarPulseAmplitude => farPulseAmplitude;
        public float NearPulseAmplitude => nearPulseAmplitude;
        public float StairsPulseAmplitude => stairsPulseAmplitude;
        public float PulseDurationSeconds => pulseDurationSeconds;

        public float ClosestEnemyDistance { get; private set; } = float.PositiveInfinity;
        public bool AnyEnemyOnStairs { get; private set; }
        public float CurrentIntervalSeconds { get; private set; } = float.PositiveInfinity;
        public bool IsWarningActive { get; private set; }
        public int PulsesTriggeredCount { get; private set; }

        public Transform NestOverride
        {
            get => nestOverride;
            set => nestOverride = value;
        }

        private void OnEnable()
        {
            timeSinceLastPulse = 0f;
            wasWarningActive = false;
            IsWarningActive = false;
            ClosestEnemyDistance = float.PositiveInfinity;
            AnyEnemyOnStairs = false;
            CurrentIntervalSeconds = float.PositiveInfinity;
        }

        private void OnDisable()
        {
            wasWarningActive = false;
            IsWarningActive = false;
        }

        private void Update()
        {
            StepHaptics(Time.deltaTime);
        }

        /// <summary>
        /// Evaluates closest active enemy distance and triggers soft threat pulses when due.
        /// Exposed for deterministic PlayMode testing.
        /// </summary>
        public void StepHaptics(float dt)
        {
            if (GameSignals.RunState != RunState.Playing)
            {
                ClearWarningState();
                return;
            }

            Vector3 nestPos = ResolveNestPosition();
            EvaluateClosestThreat(nestPos, out float closestDist, out bool anyOnStairs);

            ClosestEnemyDistance = closestDist;
            AnyEnemyOnStairs = anyOnStairs;

            bool withinRange = anyOnStairs || closestDist <= maxWarningDistanceMeters;
            if (!withinRange)
            {
                ClearWarningState();
                return;
            }

            float interval = ComputePulseInterval(closestDist, anyOnStairs);
            float amplitude = ComputePulseAmplitude(closestDist, anyOnStairs);

            CurrentIntervalSeconds = interval;
            IsWarningActive = true;

            if (!wasWarningActive)
            {
                // Fire an immediate first cue when threat first enters warning range
                wasWarningActive = true;
                timeSinceLastPulse = 0f;
                EmitThreatPulse(amplitude);
                return;
            }

            timeSinceLastPulse += Mathf.Max(0f, dt);
            if (timeSinceLastPulse >= interval)
            {
                timeSinceLastPulse -= interval;
                if (timeSinceLastPulse >= interval)
                {
                    timeSinceLastPulse = 0f;
                }

                EmitThreatPulse(amplitude);
            }
        }

        public float ComputePulseInterval(float distanceMeters, bool anyOnStairs)
        {
            if (anyOnStairs)
            {
                return Mathf.Max(0.05f, stairsIntervalSeconds);
            }

            float t = Mathf.Clamp01(distanceMeters / Mathf.Max(1f, maxWarningDistanceMeters));
            return Mathf.Lerp(nearIntervalSeconds, farIntervalSeconds, t);
        }

        public float ComputePulseAmplitude(float distanceMeters, bool anyOnStairs)
        {
            if (anyOnStairs)
            {
                return Mathf.Clamp01(stairsPulseAmplitude);
            }

            float t = Mathf.Clamp01(distanceMeters / Mathf.Max(1f, maxWarningDistanceMeters));
            return Mathf.Clamp01(Mathf.Lerp(nearPulseAmplitude, farPulseAmplitude, t));
        }

        private void EmitThreatPulse(float amplitude)
        {
            if (HapticsArbitrator.TryPlayPulse(
                HapticHand.Both,
                HapticPriority.ThreatWarning,
                pulseFrequency,
                amplitude,
                pulseDurationSeconds))
            {
                PulsesTriggeredCount++;
            }
        }

        private void ClearWarningState()
        {
            wasWarningActive = false;
            IsWarningActive = false;
            ClosestEnemyDistance = float.PositiveInfinity;
            AnyEnemyOnStairs = false;
            CurrentIntervalSeconds = float.PositiveInfinity;
            timeSinceLastPulse = 0f;
        }

        private static void EvaluateClosestThreat(Vector3 nestPos, out float closestDistance, out bool anyOnStairs)
        {
            closestDistance = float.PositiveInfinity;
            anyOnStairs = false;

            IReadOnlyList<IEnemyInfo> active = GameSignals.ActiveEnemies;
            for (int i = 0; i < active.Count; i++)
            {
                IEnemyInfo enemy = active[i];
                if (enemy == null || !enemy.IsAlive || enemy.Transform == null)
                {
                    continue;
                }

                if (enemy.IsOnStairs)
                {
                    anyOnStairs = true;
                }

                float dist = Vector3.Distance(nestPos, enemy.Transform.position);
                if (dist < closestDistance)
                {
                    closestDistance = dist;
                }
            }
        }

        private Vector3 ResolveNestPosition()
        {
            if (nestOverride != null)
            {
                return nestOverride.position;
            }

            if (cachedAnchors == null && Time.unscaledTime >= nextAnchorLookupTime)
            {
                cachedAnchors = FindFirstObjectByType<TowerAnchors>();
                nextAnchorLookupTime = Time.unscaledTime + 0.5f;
            }

            if (cachedAnchors != null && cachedAnchors.Nest != null)
            {
                return cachedAnchors.Nest.position;
            }

            return Vector3.zero;
        }
    }
}
