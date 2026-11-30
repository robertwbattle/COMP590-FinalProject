using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Moves a sandbox TestTarget smoothly up a mock stairwell along ordered waypoints,
    /// looping back to the bottom when reaching the top while still alive.
    /// </summary>
    public class MockStairTargetWalker : MonoBehaviour
    {
        [SerializeField] private Transform[] _waypoints;
        [SerializeField] private float _speed = 1.4f;
        [SerializeField] private int _startWaypointIndex;

        private TestTarget _target;
        private int _currentIndex;

        public Transform[] Waypoints => _waypoints;

        private void Awake()
        {
            _target = GetComponent<TestTarget>();
            if (_waypoints != null && _waypoints.Length > 0)
            {
                _currentIndex = Mathf.Clamp(_startWaypointIndex, 0, _waypoints.Length - 1);
            }
        }

        private void Update()
        {
            if (_waypoints == null || _waypoints.Length < 2)
            {
                return;
            }

            if (_target != null && !_target.IsAlive)
            {
                return;
            }

            Transform goal = _waypoints[_currentIndex];
            if (goal == null)
            {
                return;
            }

            Vector3 toGoal = goal.position - transform.position;
            float step = Mathf.Max(0.1f, _speed) * Time.deltaTime;
            if (toGoal.sqrMagnitude <= step * step)
            {
                transform.position = goal.position;
                _currentIndex++;
                if (_currentIndex >= _waypoints.Length)
                {
                    _currentIndex = 1;
                    if (_waypoints[0] != null)
                    {
                        transform.position = _waypoints[0].position;
                    }
                }
            }
            else
            {
                Vector3 dir = toGoal.normalized;
                transform.position += dir * step;
                Vector3 flat = new Vector3(dir.x, 0f, dir.z);
                if (flat.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                }
            }
        }
    }
}
