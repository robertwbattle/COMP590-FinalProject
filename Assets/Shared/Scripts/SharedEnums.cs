namespace BlindSpot.Shared
{
    /// <summary>Lifecycle state of a run; written by GameFlow (GFL-01), read by all systems.</summary>
    public enum RunState
    {
        Ready,
        Playing,
        GameOver
    }

    /// <summary>Active player viewpoint mode; written by Drone (DRN-01), read by HUD, danger meter, and Presence.</summary>
    public enum PlayerMode
    {
        Tower,
        Drone
    }

    /// <summary>Drone-time danger threshold stage; written by Drone (DRN-07), read by EnemyDirector flanker and Presence.</summary>
    public enum DangerStage
    {
        Safe,
        Footsteps,
        Stairs
    }

    /// <summary>Weapon kind for hit and kill reports; written by Weapons (WPN-01, WPN-05), read by Enemies and Scoring.</summary>
    public enum WeaponType
    {
        Rifle,
        Sidearm
    }

    /// <summary>Body region struck on an enemy collider; authored on Enemy and TestTarget HitZones, read by Weapons and Enemies.</summary>
    public enum HitZoneType
    {
        Body,
        Head
    }
}
