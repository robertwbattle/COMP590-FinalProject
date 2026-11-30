using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Enemies
{
    public enum RouteKind
    {
        Open = 0,
        Covered = 1,
        Back = 2
    }

    /// <summary>Ordered waypoint route that leads an enemy from a spawn point toward the tower stairwell.</summary>
    public class EnemyRoute : MonoBehaviour
    {
        [SerializeField] private RouteKind kind = RouteKind.Open;
        [SerializeField] private Transform[] waypoints;

        public RouteKind Kind
        {
            get => kind;
            set => kind = value;
        }

        public IReadOnlyList<Transform> Waypoints => waypoints;

        public void SetWaypoints(Transform[] orderedWaypoints)
        {
            waypoints = orderedWaypoints;
        }

        public List<Vector3> GetWaypointPositions()
        {
            List<Vector3> positions = new List<Vector3>();

            if (waypoints != null && waypoints.Length > 0)
            {
                for (int i = 0; i < waypoints.Length; i++)
                {
                    if (waypoints[i] != null)
                    {
                        positions.Add(waypoints[i].position);
                    }
                }

                return positions;
            }

            // Fallback: use direct children in sibling order
            for (int i = 0; i < transform.childCount; i++)
            {
                positions.Add(transform.GetChild(i).position);
            }

            return positions;
        }

        private void OnDrawGizmos()
        {
            List<Vector3> pts = GetWaypointPositions();
            if (pts.Count == 0)
            {
                return;
            }

            Gizmos.color = kind switch
            {
                RouteKind.Open => new Color(0.25f, 0.85f, 0.35f, 0.9f),
                RouteKind.Covered => new Color(0.95f, 0.78f, 0.2f, 0.9f),
                RouteKind.Back => new Color(0.92f, 0.28f, 0.28f, 0.9f),
                _ => Color.white
            };

            for (int i = 0; i < pts.Count; i++)
            {
                Gizmos.DrawSphere(pts[i] + Vector3.up * 0.25f, 0.28f);
                if (i + 1 < pts.Count)
                {
                    Gizmos.DrawLine(pts[i] + Vector3.up * 0.25f, pts[i + 1] + Vector3.up * 0.25f);
                }
            }
        }
    }
}
