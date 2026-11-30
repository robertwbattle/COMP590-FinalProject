using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>World-space axis-aligned bounding box for the town; authored on Town (WLD-01), read by Drone (DRN-02) to clamp flight.</summary>
    public class MapBounds : MonoBehaviour
    {
        [SerializeField] private Vector3 center = Vector3.zero;
        [SerializeField] private Vector3 size = new Vector3(160f, 50f, 160f);

        public Bounds Bounds
        {
            get
            {
                Vector3 worldCenter = transform.TransformPoint(center);
                Vector3 lossy = transform.lossyScale;
                Vector3 worldSize = new Vector3(
                    Mathf.Abs(size.x * lossy.x),
                    Mathf.Abs(size.y * lossy.y),
                    Mathf.Abs(size.z * lossy.z));
                return new Bounds(worldCenter, worldSize);
            }
            set
            {
                center = transform.InverseTransformPoint(value.center);
                Vector3 lossy = transform.lossyScale;
                size = new Vector3(
                    Mathf.Approximately(lossy.x, 0f) ? value.size.x : value.size.x / Mathf.Abs(lossy.x),
                    Mathf.Approximately(lossy.y, 0f) ? value.size.y : value.size.y / Mathf.Abs(lossy.y),
                    Mathf.Approximately(lossy.z, 0f) ? value.size.z : value.size.z / Mathf.Abs(lossy.z));
            }
        }

        public bool Contains(Vector3 worldPoint) => Bounds.Contains(worldPoint);

        public Vector3 ClampPoint(Vector3 worldPoint) => Bounds.ClosestPoint(worldPoint);

        private void OnDrawGizmosSelected()
        {
            Bounds b = Bounds;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
