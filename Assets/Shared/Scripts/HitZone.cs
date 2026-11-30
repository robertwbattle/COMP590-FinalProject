using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Marks an enemy collider with its body zone and IDamageable owner; authored on Enemy (ENM-01) and TestTarget colliders, read by Weapons.</summary>
    public class HitZone : MonoBehaviour
    {
        [SerializeField] private HitZoneType zone = HitZoneType.Body;
        [SerializeField] private MonoBehaviour ownerBehaviour;

        private IDamageable cachedOwner;

        public HitZoneType Zone
        {
            get => zone;
            set => zone = value;
        }

        public IDamageable Owner
        {
            get
            {
                if (cachedOwner != null)
                {
                    return cachedOwner;
                }

                if (ownerBehaviour is IDamageable explicitOwner)
                {
                    cachedOwner = explicitOwner;
                    return cachedOwner;
                }

                cachedOwner = GetComponentInParent<IDamageable>();
                return cachedOwner;
            }
            set
            {
                cachedOwner = value;
                ownerBehaviour = value as MonoBehaviour;
            }
        }

        private void Awake()
        {
            _ = Owner;
        }
    }
}
