using BlindSpot.Haptics;
using Oculus.Interaction.Input;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Shared weapon haptic pulse profiles and controller-hand routing through HapticsArbitrator.
    /// Shot recoil pulses use HapticPriority.WeaponRecoil so they are never cut off by AUD-02
    /// threat warnings, while bolt and reload feedback uses lighter HapticPriority.UtilityTick pulses.
    /// </summary>
    public static class WeaponHaptics
    {
        // Rifle shot: short, strong recoil kick on every controller holding the rifle
        public const float RifleShotFrequency = 0.85f;
        public const float RifleShotAmplitude = 0.95f;
        public const float RifleShotDuration = 0.12f;

        // Sidearm shot: crisp recoil pulse on the holding hand
        public const float SidearmShotFrequency = 0.75f;
        public const float SidearmShotAmplitude = 0.70f;
        public const float SidearmShotDuration = 0.08f;

        // Bolt end-of-travel tick: light, clearly weaker than a shot
        public const float BoltTickFrequency = 0.45f;
        public const float BoltTickAmplitude = 0.25f;
        public const float BoltTickDuration = 0.035f;

        // Reload finished confirmation: light pulse, clearly weaker than a shot
        public const float ReloadFrequency = 0.40f;
        public const float ReloadAmplitude = 0.30f;
        public const float ReloadDuration = 0.06f;

        public static bool TryGetHapticHand(RifleHandle handle, out HapticHand hand)
        {
            if (handle != null && handle.TryGetHandedness(out Handedness handedness))
            {
                hand = handedness == Handedness.Left ? HapticHand.Left : HapticHand.Right;
                return true;
            }

            hand = HapticHand.Right;
            return false;
        }

        public static bool TryGetHoldingHands(out HapticHand hands, params RifleHandle[] handles)
        {
            bool left = false;
            bool right = false;

            if (handles != null)
            {
                for (int i = 0; i < handles.Length; i++)
                {
                    if (TryGetHapticHand(handles[i], out HapticHand single))
                    {
                        if (single == HapticHand.Left) left = true;
                        else if (single == HapticHand.Right) right = true;
                    }
                }
            }

            if (left && right)
            {
                hands = HapticHand.Both;
                return true;
            }

            if (left)
            {
                hands = HapticHand.Left;
                return true;
            }

            if (right)
            {
                hands = HapticHand.Right;
                return true;
            }

            hands = HapticHand.Right;
            return false;
        }

        public static bool PlayOnHoldingHands(
            HapticPriority priority,
            float frequency,
            float amplitude,
            float durationSeconds,
            params RifleHandle[] handles)
        {
            if (!TryGetHoldingHands(out HapticHand hands, handles))
            {
                return false;
            }

            return HapticsArbitrator.TryPlayPulse(hands, priority, frequency, amplitude, durationSeconds);
        }

        public static bool PlayOnHoldingHandsOrFallback(
            HapticPriority priority,
            float frequency,
            float amplitude,
            float durationSeconds,
            HapticHand? fallbackHand,
            params RifleHandle[] handles)
        {
            if (TryGetHoldingHands(out HapticHand hands, handles))
            {
                return HapticsArbitrator.TryPlayPulse(hands, priority, frequency, amplitude, durationSeconds);
            }

            if (fallbackHand.HasValue)
            {
                return HapticsArbitrator.TryPlayPulse(fallbackHand.Value, priority, frequency, amplitude, durationSeconds);
            }

            return false;
        }
    }
}
