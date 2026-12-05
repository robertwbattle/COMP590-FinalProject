using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.NestClutter
{
    /// <summary>
    /// Root organizer for static and grabbable nest clutter props (POL-07).
    /// Ensures every grabbable item resets cleanly on GameSignals.RunStarted.
    /// </summary>
    public class NestClutterController : MonoBehaviour
    {
        [SerializeField] private GrabbableClutterItem[] grabbableItems;
        [SerializeField] private GameObject[] staticItems;

        public IReadOnlyList<GrabbableClutterItem> GrabbableItems => grabbableItems;
        public IReadOnlyList<GameObject> StaticItems => staticItems;

        private void Awake()
        {
            if (grabbableItems == null || grabbableItems.Length == 0)
            {
                grabbableItems = GetComponentsInChildren<GrabbableClutterItem>(true);
            }
        }

        private void OnEnable()
        {
            GameSignals.RunStarted += HandleRunStarted;
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
        }

        public void ResetAllGrabbableItems()
        {
            if (grabbableItems == null)
            {
                return;
            }

            for (int i = 0; i < grabbableItems.Length; i++)
            {
                if (grabbableItems[i] != null)
                {
                    grabbableItems[i].ResetForNewRun();
                }
            }
        }

        private void HandleRunStarted()
        {
            ResetAllGrabbableItems();
        }
    }
}
