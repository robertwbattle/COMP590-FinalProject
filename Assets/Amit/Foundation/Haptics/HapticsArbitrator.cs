using System;
using UnityEngine;

namespace BlindSpot.Haptics
{
    public enum HapticHand
    {
        Left,
        Right,
        Both
    }

    /// <summary>
    /// Priority levels for controller haptic pulses.
    /// Higher-priority pulses (WeaponRecoil) always preempt and block lower-priority pulses
    /// (ThreatWarning) on the same hand until their duration expires, so recoil is never cut off.
    /// </summary>
    public enum HapticPriority
    {
        ThreatWarning = 0,
        UtilityTick = 1,
        WeaponRecoil = 2
    }

    public readonly struct HapticPulseRecord
    {
        public readonly HapticHand Hand;
        public readonly HapticPriority Priority;
        public readonly float Frequency;
        public readonly float Amplitude;
        public readonly float DurationSeconds;
        public readonly float Timestamp;

        public HapticPulseRecord(
            HapticHand hand,
            HapticPriority priority,
            float frequency,
            float amplitude,
            float durationSeconds,
            float timestamp)
        {
            Hand = hand;
            Priority = priority;
            Frequency = frequency;
            Amplitude = amplitude;
            DurationSeconds = durationSeconds;
            Timestamp = timestamp;
        }
    }

    public interface IHapticsBackend
    {
        void SetVibration(HapticHand singleHand, float frequency, float amplitude);
    }

    internal sealed class OvrHapticsBackend : IHapticsBackend
    {
        public void SetVibration(HapticHand singleHand, float frequency, float amplitude)
        {
            OVRInput.Controller controller = singleHand == HapticHand.Left
                ? OVRInput.Controller.LTouch
                : OVRInput.Controller.RTouch;
            OVRInput.SetControllerVibration(frequency, amplitude, controller);
        }
    }

    /// <summary>
    /// Lightweight per-frame driver that cleanly turns off Quest controller vibration
    /// once each hand's scheduled pulse duration elapses.
    /// </summary>
    internal sealed class HapticsPulseRunner : MonoBehaviour
    {
        private void Update()
        {
            HapticsArbitrator.Tick(HapticsArbitrator.Now);
        }
    }

    /// <summary>
    /// Central haptics priority arbitrator shared inside Assets/Amit/Foundation/Haptics/
    /// by AUD-02 (ThreatHaptics) and WPN-06 (WeaponRecoil / Bolt / Reload ticks).
    /// </summary>
    public static class HapticsArbitrator
    {
        private struct ChannelState
        {
            public bool IsActive;
            public HapticPriority Priority;
            public float ActiveUntil;
        }

        private static readonly OvrHapticsBackend DefaultBackend = new OvrHapticsBackend();
        private static IHapticsBackend backend = DefaultBackend;
        private static Func<float> clock;
        private static HapticsPulseRunner runner;

        private static ChannelState leftChannel;
        private static ChannelState rightChannel;

        public static event Action<HapticPulseRecord> PulsePlayed;

        public static float Now => clock != null ? clock() : Time.unscaledTime;

        public static float RecoilPlayingUntilLeft =>
            leftChannel.IsActive && leftChannel.Priority >= HapticPriority.WeaponRecoil
                ? leftChannel.ActiveUntil
                : 0f;

        public static float RecoilPlayingUntilRight =>
            rightChannel.IsActive && rightChannel.Priority >= HapticPriority.WeaponRecoil
                ? rightChannel.ActiveUntil
                : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            StopAllImmediate();
            backend = DefaultBackend;
            clock = null;
            PulsePlayed = null;
            leftChannel = default;
            rightChannel = default;
            if (runner != null)
            {
                UnityEngine.Object.DestroyImmediate(runner.gameObject);
                runner = null;
            }
        }

        public static void SetBackendForTesting(IHapticsBackend testBackend, Func<float> testClock = null)
        {
            backend = testBackend ?? DefaultBackend;
            clock = testClock;
        }

        public static bool IsRecoilActive(HapticHand hand)
        {
            float now = Now;
            bool leftRecoil = leftChannel.IsActive && leftChannel.Priority >= HapticPriority.WeaponRecoil && now < leftChannel.ActiveUntil;
            bool rightRecoil = rightChannel.IsActive && rightChannel.Priority >= HapticPriority.WeaponRecoil && now < rightChannel.ActiveUntil;

            switch (hand)
            {
                case HapticHand.Left: return leftRecoil;
                case HapticHand.Right: return rightRecoil;
                default: return leftRecoil || rightRecoil;
            }
        }

        /// <summary>
        /// Attempts to play a haptic pulse on the requested hand(s).
        /// Returns true if at least one targeted hand accepted and played the pulse.
        /// Lower-priority pulses (e.g. ThreatWarning) never cut off an active higher-priority
        /// pulse (e.g. WeaponRecoil) on the same hand.
        /// </summary>
        public static bool TryPlayPulse(
            HapticHand hand,
            HapticPriority priority,
            float frequency,
            float amplitude,
            float durationSeconds)
        {
            float clampedFreq = Mathf.Clamp01(frequency);
            float clampedAmp = Mathf.Clamp01(amplitude);
            float clampedDuration = Mathf.Max(0.005f, durationSeconds);
            float now = Now;

            EnsureRunnerIfPlaying();

            bool playedAny = false;
            if (hand == HapticHand.Left || hand == HapticHand.Both)
            {
                if (TryPlaySingleHand(HapticHand.Left, ref leftChannel, priority, clampedFreq, clampedAmp, clampedDuration, now))
                {
                    playedAny = true;
                }
            }

            if (hand == HapticHand.Right || hand == HapticHand.Both)
            {
                if (TryPlaySingleHand(HapticHand.Right, ref rightChannel, priority, clampedFreq, clampedAmp, clampedDuration, now))
                {
                    playedAny = true;
                }
            }

            return playedAny;
        }

        /// <summary>
        /// Stops expired pulses cleanly so controllers never get stuck vibrating.
        /// </summary>
        public static void Tick(float currentTime)
        {
            if (leftChannel.IsActive && currentTime >= leftChannel.ActiveUntil)
            {
                leftChannel = default;
                backend.SetVibration(HapticHand.Left, 0f, 0f);
            }

            if (rightChannel.IsActive && currentTime >= rightChannel.ActiveUntil)
            {
                rightChannel = default;
                backend.SetVibration(HapticHand.Right, 0f, 0f);
            }
        }

        public static void StopAllImmediate()
        {
            if (leftChannel.IsActive)
            {
                leftChannel = default;
                backend?.SetVibration(HapticHand.Left, 0f, 0f);
            }

            if (rightChannel.IsActive)
            {
                rightChannel = default;
                backend?.SetVibration(HapticHand.Right, 0f, 0f);
            }
        }

        private static bool TryPlaySingleHand(
            HapticHand singleHand,
            ref ChannelState channel,
            HapticPriority priority,
            float frequency,
            float amplitude,
            float durationSeconds,
            float now)
        {
            // Never interrupt an active higher-priority pulse (e.g., ThreatWarning never cuts off WeaponRecoil)
            if (channel.IsActive && now < channel.ActiveUntil && priority < channel.Priority)
            {
                return false;
            }

            channel.IsActive = true;
            channel.Priority = priority;
            channel.ActiveUntil = now + durationSeconds;

            backend.SetVibration(singleHand, frequency, amplitude);
            PulsePlayed?.Invoke(new HapticPulseRecord(singleHand, priority, frequency, amplitude, durationSeconds, now));
            return true;
        }

        private static void EnsureRunnerIfPlaying()
        {
            if (!Application.isPlaying || runner != null)
            {
                return;
            }

            GameObject go = new GameObject("HapticsPulseRunner");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            runner = go.AddComponent<HapticsPulseRunner>();
        }
    }
}
