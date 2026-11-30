using System;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// The bipod-mounted rifle. The root sits where the bipod feet rest, with +Z as the
    /// center of the firing arc. The pivot turns around the bipod point, inside the arc,
    /// following the hands that hold it. The index trigger of the hand on the grip fires
    /// a hitscan shot from the muzzle along the barrel.
    /// </summary>
    public class MountedRifle : MonoBehaviour
    {
        [Header("Parts")]
        [SerializeField] private Transform _pivot;
        [SerializeField] private Transform _muzzle;
        [SerializeField] private RifleHandle _grip;
        [SerializeField] private RifleHandle _foreEnd;

        [Header("Aim limits (degrees)")]
        [SerializeField] private float _yawLimit = 60f;
        [SerializeField] private float _pitchDownLimit = 30f;
        [SerializeField] private float _pitchUpLimit = 10f;

        [Tooltip("How fast the rifle catches up with the hands. Higher is snappier, lower is smoother.")]
        [SerializeField] private float _aimSharpness = 25f;

        [Header("Firing")]
        [SerializeField] private float _damage = 100f;
        [SerializeField] private float _range = 300f;
        [Tooltip("Layers a shot can hit. Leave Player and Drone out.")]
        [SerializeField] private LayerMask _hitMask = ~0;

        [Tooltip("Magazine, chamber, and bolt. A shot needs a loaded round.")]
        [SerializeField] private RifleAction _action;

        [Header("Effects")]
        [SerializeField] private MuzzleFlash _muzzleFlash;
        [SerializeField] private AudioSource _shotAudio;
        [SerializeField] private ImpactMarkers _impactMarkers;

        private float _yaw;
        private float _pitch;
        private bool _triggerWasPressed;

        private int _driveMode;
        private Vector3 _baseVector;
        private Vector3 _baseForward;

        /// <summary>Raised after every shot. The hit zone is null when the shot hit no enemy.</summary>
        public event Action<ShotResult> Fired;

        public Transform Pivot => _pivot;
        public Transform Muzzle => _muzzle;
        public RifleHandle Grip => _grip;
        public RifleHandle ForeEnd => _foreEnd;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public float YawLimit => _yawLimit;
        public float PitchDownLimit => _pitchDownLimit;
        public float PitchUpLimit => _pitchUpLimit;
        public float Range => _range;
        public LayerMask HitMask => _hitMask;
        public bool IsHeld => (_grip != null && _grip.IsHeld) || (_foreEnd != null && _foreEnd.IsHeld);
        public RifleAction Action => _action;

        private void Awake()
        {
            ReadPivot();
        }

        private void Update()
        {
            if (_grip != null) _grip.Refresh();
            if (_foreEnd != null) _foreEnd.Refresh();

            UpdateAim(Time.deltaTime);
            UpdateTrigger();
        }

        private void ReadPivot()
        {
            if (_pivot == null) return;
            var f = transform.InverseTransformDirection(_pivot.forward);
            _yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            _pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        // ---------------------------------------------------------------- Aim

        private void UpdateAim(float dt)
        {
            int mode = DriveMode();
            if (mode == 0)
            {
                _driveMode = 0;
                return; // Released: stay exactly where it was left.
            }

            if (!TryGetDriveVector(mode, out var vector))
            {
                return;
            }

            if (mode != _driveMode)
            {
                // A hand grabbed or let go: start from where the rifle is now, so it never jumps.
                _driveMode = mode;
                _baseVector = vector;
                _baseForward = AimToDirection(_yaw, _pitch);
                return;
            }

            var target = Quaternion.FromToRotation(_baseVector, vector) * _baseForward;
            DirectionToAim(target, out var targetYaw, out var targetPitch);
            ClampAim(ref targetYaw, ref targetPitch);

            float t = 1f - Mathf.Exp(-_aimSharpness * dt);
            SetAim(Mathf.LerpAngle(_yaw, targetYaw, t), Mathf.Lerp(_pitch, targetPitch, t));
        }

        private int DriveMode()
        {
            bool grip = _grip != null && _grip.IsHeld;
            bool fore = _foreEnd != null && _foreEnd.IsHeld;
            return (grip ? 1 : 0) | (fore ? 2 : 0);
        }

        /// <summary>The vector the hands define, in the rifle root's local space.</summary>
        private bool TryGetDriveVector(int mode, out Vector3 vector)
        {
            vector = Vector3.zero;
            Vector3 grip = default, fore = default;
            bool hasGrip = (mode & 1) != 0 && _grip.TryGetHandPosition(out grip);
            bool hasFore = (mode & 2) != 0 && _foreEnd.TryGetHandPosition(out fore);

            Vector3 world;
            if (hasGrip && hasFore) world = fore - grip;           // the line between the hands
            else if (hasGrip) world = _pivot.position - grip;      // rear hand swings it around the bipod
            else if (hasFore) world = fore - _pivot.position;      // front hand alone
            else return false;

            if (world.sqrMagnitude < 1e-6f) return false;
            vector = transform.InverseTransformDirection(world);
            return true;
        }

        /// <summary>Sets the aim directly (degrees, clamped). Positive pitch is up.</summary>
        public void SetAim(float yaw, float pitch)
        {
            ClampAim(ref yaw, ref pitch);
            _yaw = yaw;
            _pitch = pitch;
            if (_pivot != null)
            {
                _pivot.localRotation = Quaternion.Euler(-_pitch, _yaw, 0f);
            }
        }

        public void ClampAim(ref float yaw, ref float pitch)
        {
            yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, yaw), -_yawLimit, _yawLimit);
            pitch = Mathf.Clamp(pitch, -_pitchDownLimit, _pitchUpLimit);
        }

        public static Vector3 AimToDirection(float yaw, float pitch)
        {
            return Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
        }

        public static void DirectionToAim(Vector3 direction, out float yaw, out float pitch)
        {
            direction.Normalize();
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------- Firing

        private void UpdateTrigger()
        {
            bool pressed = _grip != null && _grip.IsHeld && _grip.IsTriggerPressed;
            if (pressed && !_triggerWasPressed)
            {
                TryFire();
            }

            _triggerWasPressed = pressed;
        }

        /// <summary>
        /// Pulls the trigger: fires if the grip hand is holding the rifle and a round is
        /// chambered with the bolt closed, otherwise dry-clicks. Returns true if a shot was fired.
        /// </summary>
        public bool TryFire()
        {
            if (_grip == null || !_grip.IsHeld)
            {
                return false;
            }

            if (_action != null && !_action.TryUseRound())
            {
                return false;
            }

            Fire();
            return true;
        }

        /// <summary>Fires one shot now, ignoring who holds the rifle and the ammo (tests and tools).</summary>
        public ShotResult Fire()
        {
            var origin = _muzzle.position;
            var direction = _muzzle.forward;
            var result = new ShotResult { Origin = origin, Direction = direction };

            if (Physics.Raycast(origin, direction, out var hit, _range, _hitMask, QueryTriggerInteraction.Ignore))
            {
                result.Hit = true;
                result.Point = hit.point;
                result.Normal = hit.normal;
                result.Collider = hit.collider;

                var zone = hit.collider.GetComponent<HitZone>();
                if (zone != null && zone.Owner != null)
                {
                    result.Zone = zone;
                    if (zone.Owner.IsAlive)
                    {
                        zone.Owner.TakeHit(new HitInfo
                        {
                            Weapon = WeaponType.Rifle,
                            Damage = _damage,
                            Point = hit.point,
                            Direction = direction,
                            ThroughWall = false,
                        }, zone.Zone);
                    }
                }
                else if (_impactMarkers != null)
                {
                    _impactMarkers.Place(hit.point, hit.normal, hit.collider.transform);
                }
            }

            if (_muzzleFlash != null) _muzzleFlash.Flash();
            if (_shotAudio != null && _shotAudio.clip != null) _shotAudio.PlayOneShot(_shotAudio.clip);

            Fired?.Invoke(result);
            return result;
        }
    }

    /// <summary>What one rifle shot did.</summary>
    public struct ShotResult
    {
        public Vector3 Origin;
        public Vector3 Direction;
        public bool Hit;
        public Vector3 Point;
        public Vector3 Normal;
        public Collider Collider;
        public HitZone Zone;
    }
}
