using System;
using BlindSpot.Haptics;
using BlindSpot.Shared;
using Oculus.Interaction.Input;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Hip-holstered sidearm for close-range stairwell defense.
    /// Grip near the holster with either hand to draw; release (or switch to Drone mode) to return
    /// immediately to the holster. Fires 30 m hitscan rounds for 50 damage (WeaponType.Sidearm),
    /// ignoring Player and Drone layers, with an 8-round magazine and 1.5 s A/X reload.
    /// </summary>
    [DisallowMultipleComponent]
    public class SidearmController : MonoBehaviour
    {
        public const int DefaultMagazineCapacity = 8;
        public const float DefaultReloadSeconds = 1.5f;
        public const float DefaultDamage = 50f;
        public const float DefaultRange = 30f;

        [Header("Parts")]
        [SerializeField] private SidearmHolster _holster;
        [SerializeField] private Transform _pistolRoot;
        [SerializeField] private Transform _recoilPivot;
        [SerializeField] private Transform _muzzle;
        [SerializeField] private RifleHandle _gripHandle;
        [SerializeField] private Renderer[] _pistolRenderers;

        [Header("Hand Alignment")]
        [SerializeField] private Vector3 _handPositionOffset = new Vector3(0f, -0.02f, 0.04f);
        [SerializeField] private Vector3 _handRotationOffset = new Vector3(0f, 0f, 0f);

        [Header("Firing")]
        [SerializeField] private float _damage = DefaultDamage;
        [SerializeField] private float _range = DefaultRange;
        [Tooltip("Layers a shot can hit. Player and Drone are always excluded.")]
        [SerializeField] private LayerMask _hitMask = ~0;

        [Header("Magazine & Reload")]
        [SerializeField] private int _magazineCapacity = DefaultMagazineCapacity;
        [SerializeField] private float _reloadSeconds = DefaultReloadSeconds;

        [Header("Recoil & Haptics")]
        [Tooltip("Upward muzzle flip (degrees) applied to RecoilPivot on each shot.")]
        [SerializeField] private float _recoilKickDegrees = 6f;
        [Tooltip("Rearward kick (meters) applied to RecoilPivot on each shot.")]
        [SerializeField] private float _recoilKickBackMeters = 0.012f;
        [Tooltip("Seconds for the sidearm recoil kick to settle cleanly back to rest.")]
        [SerializeField] private float _recoilSettleSeconds = 0.18f;
        [SerializeField] private float _recoilHapticFrequency = WeaponHaptics.SidearmShotFrequency;
        [SerializeField] private float _recoilHapticAmplitude = WeaponHaptics.SidearmShotAmplitude;
        [SerializeField] private float _recoilHapticDuration = WeaponHaptics.SidearmShotDuration;
        [SerializeField] private float _reloadHapticFrequency = WeaponHaptics.ReloadFrequency;
        [SerializeField] private float _reloadHapticAmplitude = WeaponHaptics.ReloadAmplitude;
        [SerializeField] private float _reloadHapticDuration = WeaponHaptics.ReloadDuration;

        [Header("Effects & Audio")]
        [SerializeField] private MuzzleFlash _muzzleFlash;
        [SerializeField] private ImpactMarkers _impactMarkers;
        [SerializeField] private AudioSource _shotAudio;
        [SerializeField] private AudioSource _actionAudio;
        [SerializeField] private AudioClip _shotClip;
        [SerializeField] private AudioClip _dryClickClip;
        [SerializeField] private AudioClip _reloadClip;
        [SerializeField] private AudioClip _holsterClip;

        private int _currentAmmo;
        private bool _isReloading;
        private float _reloadEndTime;
        private bool _wasHeld;
        private bool _forceHolsteredInDrone;
        private bool _triggerWasPressed;
        private bool _reloadButtonWasPressed;

        private Vector3 _recoilPivotRestPos;
        private Quaternion _recoilPivotRestRot = Quaternion.identity;
        private Vector3 _muzzleRestLocalPos;
        private Vector3 _muzzleRestLocalForward = Vector3.forward;
        private Vector3 _muzzleRestLocalUp = Vector3.up;
        private bool _hasCachedRestPose;
        private float _recoilPitch;
        private float _recoilPeakPitch;
        private float _recoilKickBack;
        private float _recoilPeakKickBack;
        private float _recoilElapsed;
        private HapticHand? _lastReloadHand;

        public event Action<ShotResult> Fired;
        public event Action ReloadStarted;
        public event Action ReloadCompleted;
        public event Action<bool> HeldChanged;
        public event Action AmmoChanged;

        public SidearmHolster Holster => _holster;
        public Transform PistolRoot => _pistolRoot != null ? _pistolRoot : transform;
        public Transform RecoilPivot => _recoilPivot;
        public Transform Muzzle => _muzzle;
        public RifleHandle GripHandle => _gripHandle;
        public float Damage => _damage;
        public float Range => _range;
        public LayerMask HitMask => _hitMask;
        public int CurrentAmmo => _currentAmmo;
        public int MagazineCapacity => _magazineCapacity;
        public float ReloadSeconds => _reloadSeconds;
        public bool IsReloading => _isReloading;
        public float ReloadSecondsLeft => _isReloading ? Mathf.Max(0f, _reloadEndTime - Time.time) : 0f;
        public bool IsHeld => !_forceHolsteredInDrone && _gripHandle != null && _gripHandle.IsHeld;
        public bool IsHolstered => !IsHeld;
        public float RecoilKickDegrees => _recoilKickDegrees;
        public float RecoilSettleSeconds => _recoilSettleSeconds;
        public float CurrentRecoilPitch => _recoilPitch;
        public bool IsRecoiling => _recoilPitch > 0.001f || _recoilKickBack > 0.0001f;

        private void Awake()
        {
            if (_holster == null)
            {
                _holster = GetComponent<SidearmHolster>();
            }

            CacheRestPose();
            _hitMask = BuildSafeHitMask(_hitMask);
            _currentAmmo = Mathf.Max(1, _magazineCapacity);
            SnapToHolster();
        }

        private void CacheRestPose()
        {
            if (_hasCachedRestPose)
            {
                return;
            }

            if (_recoilPivot != null)
            {
                _recoilPivotRestPos = _recoilPivot.localPosition;
                _recoilPivotRestRot = _recoilPivot.localRotation;
            }

            if (_muzzle != null)
            {
                _muzzleRestLocalPos = PistolRoot.InverseTransformPoint(_muzzle.position);
                Vector3 localFwd = PistolRoot.InverseTransformDirection(_muzzle.forward);
                _muzzleRestLocalForward = localFwd.sqrMagnitude > 1e-6f ? localFwd.normalized : Vector3.forward;
                Vector3 localUp = PistolRoot.InverseTransformDirection(_muzzle.up);
                _muzzleRestLocalUp = localUp.sqrMagnitude > 1e-6f ? localUp.normalized : Vector3.up;
            }

            _hasCachedRestPose = true;
        }

        private void OnEnable()
        {
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.RunStarted += HandleRunStarted;
            _forceHolsteredInDrone = GameSignals.CurrentMode == PlayerMode.Drone;
            if (_forceHolsteredInDrone)
            {
                SnapToHolster();
            }
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.RunStarted -= HandleRunStarted;
        }

        private void Update()
        {
            if (_gripHandle != null)
            {
                _gripHandle.Refresh();
            }

            if (_isReloading && Time.time >= _reloadEndTime)
            {
                CompleteReload();
            }

            bool heldNow = IsHeld;
            if (heldNow != _wasHeld)
            {
                _wasHeld = heldNow;
                if (!heldNow)
                {
                    _triggerWasPressed = false;
                    _reloadButtonWasPressed = false;
                    SnapToHolster();
                    PlayAction(_holsterClip, 0.9f);
                }
                else
                {
                    FollowHoldingHand();
                    PlayAction(_holsterClip, 1.15f);
                }

                HeldChanged?.Invoke(heldNow);
            }

            if (heldNow)
            {
                FollowHoldingHand();
                UpdateRecoil(Time.deltaTime);
                UpdateTriggerInput();
                UpdateReloadInput();
            }
            else
            {
                SnapToHolster();
            }
        }

        private void LateUpdate()
        {
            bool visible = GameSignals.CurrentMode != PlayerMode.Drone;
            SetPistolVisible(visible);

            if (IsHeld)
            {
                FollowHoldingHand();
            }
            else
            {
                SnapToHolster();
            }
        }

        /// <summary>Forces the sidearm back into the holster immediately (e.g. on Drone mode switch).</summary>
        public void ForceHolster()
        {
            bool wasHeld = _wasHeld;
            _wasHeld = false;
            _triggerWasPressed = false;
            _reloadButtonWasPressed = false;
            SnapToHolster();

            if (wasHeld)
            {
                HeldChanged?.Invoke(false);
            }
        }

        /// <summary>Attempts to fire when held and loaded; plays a dry click if empty or reloading.</summary>
        public bool TryFire()
        {
            if (!IsHeld)
            {
                return false;
            }

            if (_isReloading || _currentAmmo <= 0)
            {
                PlayAction(_dryClickClip, 1f);
                return false;
            }

            _currentAmmo--;
            AmmoChanged?.Invoke();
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
            CacheRestPose();

            if (_recoilPivot != null && _muzzle != null)
            {
                origin = PistolRoot.TransformPoint(_muzzleRestLocalPos);
                Vector3 worldFwd = PistolRoot.TransformDirection(_muzzleRestLocalForward);
                direction = worldFwd.sqrMagnitude > 1e-6f ? worldFwd.normalized : PistolRoot.forward;
                Vector3 worldUp = PistolRoot.TransformDirection(_muzzleRestLocalUp);
                up = worldUp.sqrMagnitude > 1e-6f ? worldUp.normalized : PistolRoot.up;
            }
            else
            {
                Transform originTransform = _muzzle != null ? _muzzle : PistolRoot;
                origin = originTransform.position;
                direction = originTransform.forward;
                up = originTransform.up;
            }
        }

        /// <summary>Fires one 30 m hitscan round from the muzzle immediately (also usable by tests/tools).</summary>
        public ShotResult Fire()
        {
            GetAimRay(out Vector3 origin, out Vector3 direction);

            ShotResult result = new ShotResult { Origin = origin, Direction = direction };

            int mask = BuildSafeHitMask(_hitMask);
            if (gameObject.scene.GetPhysicsScene().Raycast(origin, direction, out RaycastHit hit, _range, mask, QueryTriggerInteraction.Ignore))
            {
                result.Hit = true;
                result.Point = hit.point;
                result.Normal = hit.normal;
                result.Collider = hit.collider;

                HitZone zone = hit.collider.GetComponent<HitZone>();
                if (zone != null && zone.Owner != null)
                {
                    result.Zone = zone;
                    if (zone.Owner.IsAlive)
                    {
                        zone.Owner.TakeHit(new HitInfo
                        {
                            Weapon = WeaponType.Sidearm,
                            Damage = _damage,
                            Point = hit.point,
                            Direction = direction,
                            ThroughWall = false
                        }, zone.Zone);
                    }
                }
                else if (_impactMarkers != null)
                {
                    _impactMarkers.Place(hit.point, hit.normal, hit.collider.transform);
                }
            }

            if (_muzzleFlash != null)
            {
                _muzzleFlash.Flash();
            }

            if (_shotAudio != null && _shotClip != null)
            {
                _shotAudio.pitch = UnityEngine.Random.Range(1.48f, 1.62f);
                _shotAudio.PlayOneShot(_shotClip, 0.85f);
            }

            TriggerRecoil();
            PlayShotHaptics();

            Fired?.Invoke(result);
            return result;
        }

        /// <summary>Starts the 1.5 s reload unless already reloading or magazine is full.</summary>
        public bool StartReload()
        {
            if (_isReloading || _currentAmmo >= _magazineCapacity)
            {
                return false;
            }

            _isReloading = true;
            _reloadEndTime = Time.time + Mathf.Max(0.05f, _reloadSeconds);
            if (WeaponHaptics.TryGetHapticHand(_gripHandle, out HapticHand hand))
            {
                _lastReloadHand = hand;
            }
            PlayAction(_reloadClip, 1.25f);
            ReloadStarted?.Invoke();
            AmmoChanged?.Invoke();
            return true;
        }

        private void CompleteReload()
        {
            _isReloading = false;
            _currentAmmo = _magazineCapacity;
            PlayReloadCompleteHaptics();
            AmmoChanged?.Invoke();
            ReloadCompleted?.Invoke();
        }

        // --------------------------------------------------- Recoil & Haptics

        private void TriggerRecoil()
        {
            if (_recoilPivot == null)
            {
                return;
            }

            _recoilPeakPitch = Mathf.Clamp(_recoilPitch + _recoilKickDegrees, 0f, _recoilKickDegrees * 1.5f);
            _recoilPeakKickBack = Mathf.Clamp(_recoilKickBack + _recoilKickBackMeters, 0f, _recoilKickBackMeters * 1.5f);
            _recoilPitch = _recoilPeakPitch;
            _recoilKickBack = _recoilPeakKickBack;
            _recoilElapsed = 0f;
            ApplyRecoilPose();
        }

        private void UpdateRecoil(float dt)
        {
            if (!IsRecoiling)
            {
                return;
            }

            _recoilElapsed += dt;
            float duration = Mathf.Max(0.01f, _recoilSettleSeconds);
            float u = Mathf.Clamp01(_recoilElapsed / duration);
            if (u >= 1f)
            {
                ClearRecoil();
            }
            else
            {
                float remaining = 1f - u;
                float ease = remaining * remaining;
                _recoilPitch = _recoilPeakPitch * ease;
                _recoilKickBack = _recoilPeakKickBack * ease;
                ApplyRecoilPose();
            }
        }

        private void ClearRecoil()
        {
            _recoilPitch = 0f;
            _recoilPeakPitch = 0f;
            _recoilKickBack = 0f;
            _recoilPeakKickBack = 0f;
            _recoilElapsed = 0f;
            ApplyRecoilPose();
        }

        private void ApplyRecoilPose()
        {
            if (_recoilPivot == null)
            {
                return;
            }

            _recoilPivot.localPosition = _recoilPivotRestPos + Vector3.back * _recoilKickBack;
            _recoilPivot.localRotation = _recoilPivotRestRot * Quaternion.Euler(-_recoilPitch, 0f, 0f);
        }

        private void PlayShotHaptics()
        {
            WeaponHaptics.PlayOnHoldingHands(
                HapticPriority.WeaponRecoil,
                _recoilHapticFrequency,
                _recoilHapticAmplitude,
                _recoilHapticDuration,
                _gripHandle);
        }

        private void PlayReloadCompleteHaptics()
        {
            WeaponHaptics.PlayOnHoldingHandsOrFallback(
                HapticPriority.UtilityTick,
                _reloadHapticFrequency,
                _reloadHapticAmplitude,
                _reloadHapticDuration,
                _lastReloadHand,
                _gripHandle);
            _lastReloadHand = null;
        }

        // -------------------------------------------------------------- Input

        private void UpdateTriggerInput()
        {
            bool pressed = _gripHandle != null && _gripHandle.IsTriggerPressed;
            if (pressed && !_triggerWasPressed)
            {
                TryFire();
            }

            _triggerWasPressed = pressed;
        }

        private void UpdateReloadInput()
        {
            // PrimaryButton is A on right controller and X on left controller.
            bool pressed = _gripHandle != null && _gripHandle.IsButtonPressed(ControllerButtonUsage.PrimaryButton);
            if (pressed && !_reloadButtonWasPressed)
            {
                StartReload();
            }

            _reloadButtonWasPressed = pressed;
        }

        private void FollowHoldingHand()
        {
            if (_gripHandle == null || !_gripHandle.TryGetHandPose(out Pose handPose))
            {
                return;
            }

            Quaternion rot = handPose.rotation * Quaternion.Euler(_handRotationOffset);
            Vector3 pos = handPose.position + handPose.rotation * _handPositionOffset;
            PistolRoot.SetPositionAndRotation(pos, rot);
        }

        private void SnapToHolster()
        {
            ClearRecoil();
            if (_holster == null || _pistolRoot == null)
            {
                return;
            }

            Transform socket = _holster.HolsterSocket;
            _pistolRoot.SetPositionAndRotation(socket.position, socket.rotation);
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            if (mode == PlayerMode.Drone)
            {
                _forceHolsteredInDrone = true;
                ForceHolster();
            }
            else
            {
                _forceHolsteredInDrone = false;
                if (_gripHandle != null)
                {
                    _gripHandle.Refresh();
                }

                if (!IsHeld)
                {
                    SnapToHolster();
                }
            }
        }

        private void HandleRunStarted()
        {
            _isReloading = false;
            _lastReloadHand = null;
            _currentAmmo = _magazineCapacity;
            AmmoChanged?.Invoke();
        }

        private void SetPistolVisible(bool visible)
        {
            if (_pistolRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _pistolRenderers.Length; i++)
            {
                if (_pistolRenderers[i] != null && _pistolRenderers[i].enabled != visible)
                {
                    _pistolRenderers[i].enabled = visible;
                }
            }
        }

        private void PlayAction(AudioClip clip, float pitch)
        {
            if (_actionAudio != null && clip != null)
            {
                _actionAudio.pitch = pitch;
                _actionAudio.PlayOneShot(clip);
            }
        }

        public static LayerMask BuildSafeHitMask(LayerMask baseMask)
        {
            int mask = baseMask.value;
            int playerLayer = LayerMask.NameToLayer("Player");
            int droneLayer = LayerMask.NameToLayer("Drone");
            if (playerLayer >= 0) mask &= ~(1 << playerLayer);
            if (droneLayer >= 0) mask &= ~(1 << droneLayer);
            return mask;
        }
    }
}
