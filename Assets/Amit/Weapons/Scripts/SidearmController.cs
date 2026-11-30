using System;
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

        private void Awake()
        {
            if (_holster == null)
            {
                _holster = GetComponent<SidearmHolster>();
            }

            _hitMask = BuildSafeHitMask(_hitMask);
            _currentAmmo = Mathf.Max(1, _magazineCapacity);
            SnapToHolster();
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

        /// <summary>Fires one 30 m hitscan round from the muzzle immediately (also usable by tests/tools).</summary>
        public ShotResult Fire()
        {
            Transform originTransform = _muzzle != null ? _muzzle : PistolRoot;
            Vector3 origin = originTransform.position;
            Vector3 direction = originTransform.forward;
            ShotResult result = new ShotResult { Origin = origin, Direction = direction };

            int mask = BuildSafeHitMask(_hitMask);
            if (Physics.Raycast(origin, direction, out RaycastHit hit, _range, mask, QueryTriggerInteraction.Ignore))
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
            PlayAction(_reloadClip, 1.25f);
            ReloadStarted?.Invoke();
            AmmoChanged?.Invoke();
            return true;
        }

        private void CompleteReload()
        {
            _isReloading = false;
            _currentAmmo = _magazineCapacity;
            AmmoChanged?.Invoke();
            ReloadCompleted?.Invoke();
        }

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
                if (!IsHeld)
                {
                    SnapToHolster();
                }
            }
        }

        private void HandleRunStarted()
        {
            _isReloading = false;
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
