using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.GameFlow
{
    /// <summary>Point values for enemy kills; headshot and wall-bang bonuses apply only to rifle kills and stack.</summary>
    [CreateAssetMenu(menuName = "BlindSpot/GameFlow/Score Table", fileName = "ScoreTable")]
    public class ScoreTable : ScriptableObject
    {
        public const int DefaultRifleKill = 100;
        public const int DefaultRifleHeadshotBonus = 50;
        public const int DefaultRifleWallBangBonus = 150;
        public const int DefaultSidearmKill = 75;

        [Header("Rifle")]
        [SerializeField] private int rifleKillPoints = DefaultRifleKill;
        [SerializeField] private int rifleHeadshotBonus = DefaultRifleHeadshotBonus;
        [SerializeField] private int rifleWallBangBonus = DefaultRifleWallBangBonus;

        [Header("Sidearm")]
        [SerializeField] private int sidearmKillPoints = DefaultSidearmKill;

        public int RifleKillPoints => rifleKillPoints;
        public int RifleHeadshotBonus => rifleHeadshotBonus;
        public int RifleWallBangBonus => rifleWallBangBonus;
        public int SidearmKillPoints => sidearmKillPoints;

        public int Evaluate(KillInfo kill)
        {
            if (kill.Weapon == WeaponType.Rifle)
            {
                int total = rifleKillPoints;
                if (kill.Headshot)
                {
                    total += rifleHeadshotBonus;
                }

                if (kill.ThroughWall)
                {
                    total += rifleWallBangBonus;
                }

                return total;
            }

            // Sidearm kills do not receive rifle headshot or wall-bang bonuses.
            return sidearmKillPoints;
        }

        public static int EvaluateDefault(KillInfo kill)
        {
            if (kill.Weapon == WeaponType.Rifle)
            {
                int total = DefaultRifleKill;
                if (kill.Headshot) total += DefaultRifleHeadshotBonus;
                if (kill.ThroughWall) total += DefaultRifleWallBangBonus;
                return total;
            }

            return DefaultSidearmKill;
        }
    }
}
