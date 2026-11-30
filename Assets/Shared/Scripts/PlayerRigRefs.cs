using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>References to key transforms on the VR player rig; authored on PlayerRig (FND-03), read by Drone, Sidearm, UI, and Presence.</summary>
    public class PlayerRigRefs : MonoBehaviour
    {
        public Transform Root;
        public Transform Head;
        public Transform LeftHand;
        public Transform RightHand;
    }
}
