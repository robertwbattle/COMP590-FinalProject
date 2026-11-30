using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>Placeholder impact markers for shots that hit anything but an enemy. Reuses a small pool.</summary>
    public class ImpactMarkers : MonoBehaviour
    {
        [SerializeField] private GameObject _markerPrefab;
        [SerializeField] private int _maxMarkers = 24;
        [SerializeField] private float _lifetime = 20f;

        private readonly Queue<GameObject> _pool = new Queue<GameObject>();
        private readonly List<(GameObject marker, float expires)> _live = new List<(GameObject, float)>();

        public int LiveCount => _live.Count;

        public GameObject Place(Vector3 point, Vector3 normal, Transform surface)
        {
            if (_markerPrefab == null) return null;

            GameObject marker;
            if (_live.Count >= _maxMarkers)
            {
                marker = _live[0].marker;
                _live.RemoveAt(0);
            }
            else if (_pool.Count > 0)
            {
                marker = _pool.Dequeue();
            }
            else
            {
                marker = Instantiate(_markerPrefab);
                marker.name = _markerPrefab.name;
            }

            // Not parented to the surface, so scaled surfaces don't distort the marker.
            marker.transform.SetParent(transform, true);
            marker.transform.SetPositionAndRotation(point + normal * 0.005f, Quaternion.LookRotation(-normal));
            marker.SetActive(true);
            _live.Add((marker, Time.time + _lifetime));
            return marker;
        }

        private void Update()
        {
            while (_live.Count > 0 && _live[0].expires <= Time.time)
            {
                var marker = _live[0].marker;
                _live.RemoveAt(0);
                if (marker != null)
                {
                    marker.SetActive(false);
                    _pool.Enqueue(marker);
                }
            }
        }
    }
}
