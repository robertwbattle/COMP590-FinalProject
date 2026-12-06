using System;
using BlindSpot.Haptics;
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

        [Header("Recoil & Haptics")]
        [Tooltip("Upward pitch kick (degrees) applied to the rifle pivot and scope on every shot.")]
        [SerializeField] private float _recoilKickDegrees = 3f;
        [Tooltip("Seconds to reach peak upward kick after a shot.")]
        [SerializeField] private float _recoilRiseSeconds = 0.025f;
        [Tooltip("Total seconds for the visual recoil kick to rise and settle cleanly back to original aim.")]
        [SerializeField] private float _recoilSettleSeconds = 0.28f;
        [SerializeField] private float _recoilHapticFrequency = WeaponHaptics.RifleShotFrequency;
        [SerializeField] private float _recoilHapticAmplitude = WeaponHaptics.RifleShotAmplitude;
        [SerializeField] private float _recoilHapticDuration = WeaponHaptics.RifleShotDuration;

        [Header("Effects")]
        [SerializeField] private MuzzleFlash _muzzleFlash;
        [SerializeField] private AudioSource _shotAudio;
        [SerializeField] private ImpactMarkers _impactMarkers;

        private float _yaw;
        private float _pitch;
        private bool _recoilActive;
        private float _recoilPitch;
        private float _recoilStartPitch;
        private float _recoilPeakPitch;
        private float _recoilElapsed;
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
        public float RecoilKickDegrees => _recoilKickDegrees;
        public float RecoilSettleSeconds => _recoilSettleSeconds;
        public float CurrentRecoilPitch => _recoilPitch;
        public bool IsRecoiling => _recoilActive || _recoilPitch > 0.001f;

        private void Awake()
        {
            ReadPivot();
        }

        private void Update()
        {
            if (_grip != null) _grip.Refresh();
            if (_foreEnd != null) _foreEnd.Refresh();

            UpdateAim(Time.deltaTime);
            UpdateRecoil(Time.deltaTime);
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
            SetAimInternal(Mathf.LerpAngle(_yaw, targetYaw, t), Mathf.Lerp(_pitch, targetPitch, t));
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
            ClearRecoil();
            SetAimInternal(yaw, pitch);
        }

        private void SetAimInternal(float yaw, float pitch)
        {
            ClampAim(ref yaw, ref pitch);
            _yaw = yaw;
            _pitch = pitch;
            ApplyPivotRotation();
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

        // ------------------------------------------------------------- Recoil

        /// <summary>Clears any active visual recoil kick immediately.</summary>
        public void ClearRecoil()
        {
            _recoilActive = false;
            _recoilPitch = 0f;
            _recoilStartPitch = 0f;
            _recoilPeakPitch = 0f;
            _recoilElapsed = 0f;
            ApplyPivotRotation();
        }

        private void ApplyPivotRotation()
        {
            if (_pivot != null)
            {
                _pivot.localRotation = Quaternion.Euler(-(_pitch + _recoilPitch), _yaw, 0f);
            }
        }

        private void TriggerRecoil()
        {
            if (_recoilKickDegrees <= 0f)
            {
                return;
            }

            _recoilStartPitch = _recoilPitch;
            _recoilPeakPitch = Mathf.Clamp(_recoilPitch + _recoilKickDegrees, 0f, _recoilKickDegrees * 1.5f);
            _recoilElapsed = 0f;
            _recoilActive = true;
        }

        private void UpdateRecoil(float dt)
        {
            if (!_recoilActive)
            {
                return;
            }

            _recoilElapsed += dt;
            float total = Mathf.Max(0.02f, _recoilSettleSeconds);
            float rise = Mathf.Clamp(_recoilRiseSeconds, 0.005f, total * 0.4f);

            if (_recoilElapsed <= rise)
            {
                float r = Mathf.Clamp01(_recoilElapsed / rise);
                float easeOut = Mathf.Sin(r * Mathf.PI * 0.5f);
                _recoilPitch = Mathf.Lerp(_recoilStartPitch, _recoilPeakPitch, easeOut);
            }
            else if (_recoilElapsed < total)
            {
                float u = Mathf.Clamp01((_recoilElapsed - rise) / Mathf.Max(0.01f, total - rise));
                float remaining = 1f - u;
                _recoilPitch = _recoilPeakPitch * remaining * remaining;
            }
            else
            {
                _recoilActive = false;
                _recoilPitch = 0f;
                _recoilStartPitch = 0f;
                _recoilPeakPitch = 0f;
            }

            ApplyPivotRotation();
        }

        private void PlayShotHaptics()
        {
            RifleHandle boltHandle = _action != null ? _action.BoltHandle : null;
            WeaponHaptics.PlayOnHoldingHands(
                HapticPriority.WeaponRecoil,
                _recoilHapticFrequency,
                _recoilHapticAmplitude,
                _recoilHapticDuration,
                _grip,
                _foreEnd,
                boltHandle);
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

        /// <summary>
        /// Computes the exact rest-pose shot ray (muzzle origin and forward direction) used by
        /// <see cref="Fire"/> and weapon laser sights, unaffected by transient visual recoil.
        /// </summary>
        public void GetAimRay(out Vector3 origin, out Vector3 direction)
        {
            GetAimBasis(out origin, out direction, out _);
        }

        /// <summary>
        /// Computes the exact rest-pose muzzle origin, forward direction, and up vector used by
        /// <see cref="Fire"/> and weapon laser sights, unaffected by transient visual recoil.
        /// </summary>
        public void GetAimBasis(out Vector3 origin, out Vector3 direction, out Vector3 up)
        {
            if (_pivot != null && _muzzle != null)
            {
                Vector3 muzzleLocalToPivot = _pivot.InverseTransformPoint(_muzzle.position);
                Quaternion restPivotWorldRot = transform.rotation * Quaternion.Euler(-_pitch, _yaw, 0f);
                origin = _pivot.position + restPivotWorldRot * muzzleLocalToPivot;
                direction = restPivotWorldRot * Vector3.forward;
                up = restPivotWorldRot * Vector3.up;
            }
            else if (_muzzle != null)
            {
                origin = _muzzle.position;
                direction = _muzzle.forward;
                up = _muzzle.up;
            }
            else
            {
                origin = transform.position;
                direction = transform.forward;
                up = transform.up;
            }
        }

        /// <summary>Fires one shot now, ignoring who holds the rifle and the ammo (tests and tools).</summary>
        public ShotResult Fire()
        {
            GetAimRay(out Vector3 origin, out Vector3 direction);

            var result = new ShotResult { Origin = origin, Direction = direction };

            var trace = RiflePenetration.Trace(gameObject.scene.GetPhysicsScene(), origin, direction,
                _range, _hitMask, _impactMarkers);
            if (trace.Hit)
            {
                var hit = trace.LastHit;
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
                            ThroughWall = trace.PenetratedSurfaces > 0,
                        }, zone.Zone);
                    }
                }
                else if (trace.Stopped && _impactMarkers != null)
                {
                    _impactMarkers.Place(hit.point, hit.normal, hit.collider.transform);
                }
            }

            if (_muzzleFlash != null) _muzzleFlash.Flash();
            if (_shotAudio != null && _shotAudio.clip != null) _shotAudio.PlayOneShot(_shotAudio.clip);

            TriggerRecoil();
            PlayShotHaptics();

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
