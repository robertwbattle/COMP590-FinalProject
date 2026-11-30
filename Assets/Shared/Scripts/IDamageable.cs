namespace BlindSpot.Shared
{
    /// <summary>Damage receiver implemented by Enemy (ENM-01) and TestTarget; called by Weapons (WPN-01, WPN-05).</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeHit(HitInfo hit, HitZoneType zone);
    }
}
