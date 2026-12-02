using System;
using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>WPN-04: ordered rifle hits through at most two marked colliders.</summary>
    public static class RiflePenetration
    {
        const int MaxSurfaces = 2;
        const float ExitPadding = 0.01f;

        public struct TraceResult
        {
            public bool Hit;
            public RaycastHit LastHit;
            public int PenetratedSurfaces;
            public bool Stopped;
        }

        public static TraceResult Trace(PhysicsScene scene, Vector3 origin, Vector3 direction,
            float range, int layerMask, ImpactMarkers markers)
        {
            var result = new TraceResult();
            if (direction.sqrMagnitude < 0.000001f || range <= 0f) return result;
            direction.Normalize();
            // Grow on saturation: truncating an unordered hit buffer can omit the nearest blocker.
            var hits = new RaycastHit[16];
            int count;
            while (true)
            {
                count = scene.Raycast(origin, direction, hits, range, layerMask, QueryTriggerInteraction.Ignore);
                if (count < hits.Length) break;
                Array.Resize(ref hits, hits.Length * 2);
            }
            Array.Sort(hits, 0, count, HitOrder.Instance);
            var crossed = new HashSet<Collider>();
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!crossed.Add(hit.collider)) continue;
                result.Hit = true;
                result.LastHit = hit;
                if (!hit.collider.GetComponent<PenetrableSurface>() || result.PenetratedSurfaces == MaxSurfaces)
                {
                    result.Stopped = true;
                    return result;
                }

                result.PenetratedSurfaces++;
                if (markers == null) continue;
                markers.Place(hit.point, hit.normal, hit.collider.transform);
                FindExit(hit, origin, direction, out var exitPoint, out var exitNormal);
                // Do not show an exit beyond the rifle's remaining range.
                if (Vector3.Dot(exitPoint - origin, direction) <= range)
                    markers.Place(exitPoint, exitNormal, hit.collider.transform);
            }
            return result;
        }

        static void FindExit(RaycastHit entry, Vector3 origin, Vector3 direction,
            out Vector3 point, out Vector3 normal)
        {
            var bounds = entry.collider.bounds;
            var absoluteDirection = new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z));
            float farDistance = Vector3.Dot(bounds.center - origin, direction)
                + Vector3.Dot(bounds.extents, absoluteDirection) + ExitPadding;
            var ray = new Ray(origin + direction * farDistance, -direction);
            if (entry.collider.Raycast(ray, out var exit, farDistance - entry.distance + ExitPadding))
            {
                point = exit.point;
                normal = exit.normal;
                return;
            }
            // A marked single-sided mesh has zero thickness: mark both faces at its entry point.
            point = entry.point;
            normal = -entry.normal;
        }

        sealed class HitOrder : IComparer<RaycastHit>
        {
            public static readonly HitOrder Instance = new HitOrder();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
