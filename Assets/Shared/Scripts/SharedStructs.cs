using System;
using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Payload describing a single weapon hit; constructed by Weapons (WPN-01, WPN-05), consumed by IDamageable targets.</summary>
    [Serializable]
    public struct HitInfo
    {
        public WeaponType Weapon;
        public float Damage;
        public Vector3 Point;
        public Vector3 Direction;
        public bool ThroughWall;
    }

    /// <summary>Payload describing an enemy death; raised by Enemy (ENM-01) and TestTarget, read by Scoring (GFL-02) and outlines (DRN-05).</summary>
    [Serializable]
    public struct KillInfo
    {
        public WeaponType Weapon;
        public bool Headshot;
        public bool ThroughWall;
        public bool WasTagged;
        public bool IsFlanker;
        public Vector3 Position;
    }

    /// <summary>Summary of a finished run; raised with RunEnded by GameFlow (GFL-01), read by Scoring (GFL-02) and GameOver UI (GFL-03).</summary>
    [Serializable]
    public struct RunResult
    {
        public int Score;
        public int WaveReached;
    }
}
