using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Read-only runtime enemy snapshot implemented by Enemy (ENM-01, ENM-02) and TestTarget; read by Drone, GameFlow, and Presence.</summary>
    public interface IEnemyInfo
    {
        Transform Transform { get; }
        Vector3 Velocity { get; }
        bool IsAlive { get; }
        bool IsOnStairs { get; }
        bool IsFlanker { get; }
    }
}
