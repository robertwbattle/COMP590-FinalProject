using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Casts a weapon-aligned laser beam and impact dot along the exact rest-pose shot ray
    /// used by <see cref="MountedRifle"/> or <see cref="SidearmController"/>, ensuring the
    /// laser dot marks the exact point a shot will hit.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class WeaponLaserSight : MonoBehaviour
    {
        [Header("Weapon Reference (set one)")]
        [SerializeField] private MountedRifle _rifle;
        [SerializeField] private SidearmController _sidearm;

        [Header("Visuals")]
        [SerializeField] private LineRenderer _beam;
        [SerializeField] private Transform _dot;
        [SerializeField] private Renderer _dotRenderer;

        [Header("Visibility")]
        [Tooltip("When enabled, the laser is only visible while the weapon is actively held (used by the holstered sidearm).")]
        [SerializeField] private bool _requireHeld;
        [SerializeField] private bool _hideInDroneMode = true;

        [Header("Geometry & Sizing")]
        [Tooltip("Vertical offset (meters) of the beam's visual start point from the muzzle along rest up so the beam sits on the under-barrel rail and clears the scope's near clip plane while terminating on the exact shot impact point.")]
        [SerializeField] private float _emitterVerticalOffset = -0.028f;
        [SerializeField] private float _beamStartWidth = 0.0022f;
        [SerializeField] private float _beamEndWidth = 0.006f;
        [SerializeField] private float _dotSurfaceOffset = 0.008f;
        [SerializeField] private float _dotBaseDiameter = 0.018f;
        [SerializeField] private float _dotDistanceScale = 0.002f;
        [SerializeField] private float _dotMinDiameter = 0.02f;
        [SerializeField] private float _dotMaxDiameter = 0.24f;

        private bool _isVisible;
        private bool _hasHit;
        private Vector3 _currentOrigin;
        private Vector3 _currentDirection = Vector3.forward;
        private Vector3 _currentEndPoint;
        private Vector3 _currentHitNormal = Vector3.back;
        private Collider _currentHitCollider;

        public MountedRifle Rifle => _rifle;
        public SidearmController Sidearm => _sidearm;
        public LineRenderer Beam => _beam;
        public Transform Dot => _dot;
        public Renderer DotRenderer => _dotRenderer;
        public bool RequireHeld => _requireHeld;
        public bool HideInDroneMode => _hideInDroneMode;

        public bool IsLaserVisible => _isVisible;
        public bool HasHit => _hasHit;
        public Vector3 CurrentOrigin => _currentOrigin;
        public Vector3 CurrentDirection => _currentDirection;
        public Vector3 CurrentEndPoint => _currentEndPoint;
        public Vector3 CurrentHitNormal => _currentHitNormal;
        public Collider CurrentHitCollider => _currentHitCollider;

        private void Awake()
        {
            if (_rifle == null && _sidearm == null)
            {
                _rifle = GetComponentInParent<MountedRifle>();
                if (_rifle == null)
                {
                    _sidearm = GetComponentInParent<SidearmController>();
                }
            }

            if (_dotRenderer == null && _dot != null)
            {
                _dotRenderer = _dot.GetComponent<Renderer>();
            }

            ConfigureBeam();
        }

        private void OnEnable()
        {
            GameSignals.ModeChanged += HandleModeChanged;
            if (_sidearm != null)
            {
                _sidearm.HeldChanged += HandleSidearmHeldChanged;
            }

            RefreshLaser();
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            if (_sidearm != null)
            {
                _sidearm.HeldChanged -= HandleSidearmHeldChanged;
            }

            _isVisible = false;
            _hasHit = false;
            _currentHitCollider = null;
            SetVisualsEnabled(false, false);
        }

        private void LateUpdate()
        {
            RefreshLaser();
        }

        private void HandleModeChanged(PlayerMode _)
        {
            RefreshLaser();
        }

        private void HandleSidearmHeldChanged(bool _)
        {
            RefreshLaser();
        }

        /// <summary>
        /// Immediately recomputes visibility, raycast hit, beam endpoints, and dot transform
        /// using the weapon's exact rest-pose shot ray.
        /// </summary>
        public void RefreshLaser()
        {
            if (!ShouldShowLaser())
            {
                _isVisible = false;
                _hasHit = false;
                _currentHitCollider = null;
                SetVisualsEnabled(false, false);
                return;
            }

            Vector3 origin;
            Vector3 direction;
            Vector3 up;
            float range;
            int hitMask;

            if (_rifle != null)
            {
                _rifle.GetAimBasis(out origin, out direction, out up);
                range = _rifle.Range;
                hitMask = _rifle.HitMask.value;
            }
            else if (_sidearm != null)
            {
                _sidearm.GetAimBasis(out origin, out direction, out up);
                range = _sidearm.Range;
                hitMask = SidearmController.BuildSafeHitMask(_sidearm.HitMask).value;
            }
            else
            {
                _isVisible = false;
                _hasHit = false;
                _currentHitCollider = null;
                SetVisualsEnabled(false, false);
                return;
            }

            if (direction.sqrMagnitude < 1e-6f || range <= 0f)
            {
                _isVisible = false;
                _hasHit = false;
                _currentHitCollider = null;
                SetVisualsEnabled(false, false);
                return;
            }

            direction.Normalize();
            _currentOrigin = origin;
            _currentDirection = direction;

            float distance;
            PhysicsScene physicsScene = gameObject.scene.GetPhysicsScene();
            if (physicsScene.Raycast(origin, direction, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                _hasHit = true;
                _currentEndPoint = hit.point;
                _currentHitNormal = hit.normal;
                _currentHitCollider = hit.collider;
                distance = hit.distance;
            }
            else
            {
                _hasHit = false;
                _currentEndPoint = origin + direction * range;
                _currentHitNormal = -direction;
                _currentHitCollider = null;
                distance = range;
            }

            if (_beam != null)
            {
                Vector3 beamStart = distance > 0.08f
                    ? origin + up * _emitterVerticalOffset
                    : origin;
                _beam.startWidth = _beamStartWidth;
                _beam.endWidth = _beamEndWidth;
                _beam.SetPosition(0, beamStart);
                _beam.SetPosition(1, _currentEndPoint);
            }

            if (_hasHit && _dot != null)
            {
                _dot.position = _currentEndPoint + _currentHitNormal * _dotSurfaceOffset;
                float diameter = Mathf.Clamp(
                    _dotBaseDiameter + distance * _dotDistanceScale,
                    _dotMinDiameter,
                    _dotMaxDiameter);
                _dot.localScale = Vector3.one * diameter;
            }

            _isVisible = true;
            SetVisualsEnabled(true, _hasHit);
        }

        private bool ShouldShowLaser()
        {
            if (_hideInDroneMode && GameSignals.CurrentMode == PlayerMode.Drone)
            {
                return false;
            }

            if (_rifle != null)
            {
                return !_requireHeld || _rifle.IsHeld;
            }

            if (_sidearm != null)
            {
                return !_requireHeld || _sidearm.IsHeld;
            }

            return false;
        }

        private void ConfigureBeam()
        {
            if (_beam == null)
            {
                return;
            }

            _beam.useWorldSpace = true;
            _beam.positionCount = 2;
            _beam.startWidth = _beamStartWidth;
            _beam.endWidth = _beamEndWidth;
            _beam.shadowCastingMode = ShadowCastingMode.Off;
            _beam.receiveShadows = false;
        }

        private void SetVisualsEnabled(bool beamVisible, bool dotVisible)
        {
            if (_beam != null && _beam.enabled != beamVisible)
            {
                _beam.enabled = beamVisible;
            }

            if (_dotRenderer != null && _dotRenderer.enabled != dotVisible)
            {
                _dotRenderer.enabled = dotVisible;
            }
        }
    }
}
