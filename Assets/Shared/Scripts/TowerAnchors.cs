using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Key reference transforms on the clock tower; authored on Town (WLD-01), read by Enemies, Drone, Rifle, and scene integration.</summary>
    public class TowerAnchors : MonoBehaviour
    {
        public Transform Nest;
        public Transform RifleMount;
        public Transform StairBottom;
        public Transform StairTop;
        public Transform BackApproach;
        public Transform DroneLaunch;
    }
}
