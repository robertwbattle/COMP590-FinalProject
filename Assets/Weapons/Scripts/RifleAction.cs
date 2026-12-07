using System;
using BlindSpot.Haptics;
using Oculus.Interaction.Input;
using UnityEngine;

namespace BlindSpot.Weapons
{
    public enum ChamberState { Empty, Loaded, Spent }

    public enum RifleReloadMode
    {
        Physical = 0,
        Button = 1
    }

    /// <summary>
    /// The rifle's magazine, chamber, bolt, and reload (physical magazine swap from WPN-07,
    /// with WPN-03 timed button reload preserved behind the ReloadMode setting).
    /// A shot needs a loaded round and a closed bolt, and leaves a spent case.
    /// Pulling the bolt back ejects whatever is in the chamber. Pushing it forward
    /// loads the next round from the magazine.
    /// </summary>
    public class RifleAction : MonoBehaviour
    {
        [Header("Ammo & Reload Mode")]
        [SerializeField] private RifleReloadMode _reloadMode = RifleReloadMode.Physical;
        [SerializeField] private int _magazineCapacity = 5;
        [SerializeField] private float _reloadSeconds = 2f;
        [Tooltip("Rounds in the magazine at start (one more starts in the chamber).")]
        [SerializeField] private int _startMagazine = 4;
        [SerializeField] private ChamberState _startChamber = ChamberState.Loaded;

        [Header("Bolt")]
        [SerializeField] private MountedRifle _rifle;
        [SerializeField] private RifleHandle _boltHandle;
        [Tooltip("Moves back with the bolt (the knob the hand holds).")]
        [SerializeField] private Transform _boltSlide;
        [Tooltip("How far the hand pulls the bolt back, in meters.")]
        [SerializeField] private float _boltStroke = 0.09f;
        [Tooltip("Where cases come out.")]
        [SerializeField] private Transform _ejectionPort;
        [SerializeField] private Rigidbody _casingPrefab;
        [SerializeField] private ShellCasingPool _casingPool;

        [Header("Sounds")]
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioClip _boltBack;
        [SerializeField] private AudioClip _boltForward;
        [SerializeField] private AudioClip _reload;
        [SerializeField] private AudioClip _dryClick;

        [Header("Haptics")]
        [SerializeField] private float _boltTickFrequency = WeaponHaptics.BoltTickFrequency;
        [SerializeField] private float _boltTickAmplitude = WeaponHaptics.BoltTickAmplitude;
        [SerializeField] private float _boltTickDuration = WeaponHaptics.BoltTickDuration;
        [SerializeField] private float _reloadHapticFrequency = WeaponHaptics.ReloadFrequency;
        [SerializeField] private float _reloadHapticAmplitude = WeaponHaptics.ReloadAmplitude;
        [SerializeField] private float _reloadHapticDuration = WeaponHaptics.ReloadDuration;

        private int _magazine;
        private bool _hasMagazineInserted = true;
        private ChamberState _chamber;
        private float _boltTravel;      // 0 closed, 1 fully back
        private bool _boltOpened;       // reached the back since it was last closed
        private bool _reloading;
        private float _reloadEndTime;
        private Vector3 _boltSlideRest;

        private bool _boltHeld;
        private float _boltGrabProjection;
        private float _boltGrabTravel;
        private bool _reloadButtonWasPressed;
        private HapticHand? _lastBoltHand;
        private HapticHand? _lastReloadHand;

        public event Action Changed;
        public event Action BoltOpened;
        public event Action BoltClosed;
        public event Action ReloadCompleted;
        public event Action MagazineDropped;
        public event Action MagazineInserted;
        public event Action<RifleReloadMode> ReloadModeChanged;

        public RifleReloadMode ReloadMode
        {
            get => _reloadMode;
            set
            {
                if (_reloadMode == value)
                {
                    return;
                }

                _reloadMode = value;
                if (_reloadMode == RifleReloadMode.Button)
                {
                    if (!_hasMagazineInserted)
                    {
                        _hasMagazineInserted = true;
                        _magazine = 0;
                    }
                }
                else
                {
                    _reloading = false;
                }

                ReloadModeChanged?.Invoke(_reloadMode);
                Changed?.Invoke();
            }
        }

        public RifleHandle BoltHandle => _boltHandle;
        public ShellCasingPool CasingPool => _casingPool;
        public int MagazineCount => _magazine;
        public int MagazineCapacity => _magazineCapacity;
        public bool HasMagazineInserted => _hasMagazineInserted;
        public ChamberState Chamber => _chamber;
        public float BoltTravel => _boltTravel;
        public bool IsBoltClosed => _boltTravel <= 0.01f;
        public bool IsReloading => _reloading;
        public float ReloadSecondsLeft => _reloading ? Mathf.Max(0f, _reloadEndTime - Time.time) : 0f;
        public bool CanFire => _chamber == ChamberState.Loaded && IsBoltClosed;

        private void Awake()
        {
            _hasMagazineInserted = true;
            _magazine = Mathf.Clamp(_startMagazine, 0, _magazineCapacity);
            _chamber = _startChamber;
            if (_boltSlide != null) _boltSlideRest = _boltSlide.localPosition;
        }

        private void Update()
        {
            if (_boltHandle != null) _boltHandle.Refresh();
            UpdateBoltFromHand();
            UpdateReloadButton();

            if (_reloading && Time.time >= _reloadEndTime)
            {
                _reloading = false;
                _hasMagazineInserted = true;
                _magazine = _magazineCapacity;
                PlayReloadCompleteHaptics();
                ReloadCompleted?.Invoke();
                Changed?.Invoke();
            }
        }

        // ------------------------------------------------------------ Firing

        /// <summary>Uses the chambered round if the rifle can fire. Plays a dry click if it can't.</summary>
        public bool TryUseRound()
        {
            if (!CanFire)
            {
                Play(_dryClick);
                return false;
            }

            _chamber = ChamberState.Spent;
            Changed?.Invoke();
            return true;
        }

        // -------------------------------------------------------------- Bolt

        private void UpdateBoltFromHand()
        {
            bool held = _boltHandle != null && _boltHandle.IsHeld;
            if (held && _boltHandle.TryGetHandPosition(out var hand))
            {
                if (WeaponHaptics.TryGetHapticHand(_boltHandle, out HapticHand hapticHand))
                {
                    _lastBoltHand = hapticHand;
                }

                float projection = BoltProjection(hand);
                if (!_boltHeld)
                {
                    _boltHeld = true;
                    _boltGrabProjection = projection;
                    _boltGrabTravel = _boltTravel;
                }

                SetBoltTravel(_boltGrabTravel + (projection - _boltGrabProjection) / _boltStroke);
            }
            else if (_boltHeld)
            {
                // Let go: the bolt finishes the way it was going.
                _boltHeld = false;
                SetBoltTravel(_boltTravel < 0.5f ? 0f : 1f);
            }
        }

        /// <summary>How far back along the barrel a point is, in meters.</summary>
        private float BoltProjection(Vector3 worldPoint)
        {
            var pivot = _rifle != null ? _rifle.Pivot : transform;
            return Vector3.Dot(worldPoint - pivot.position, -pivot.forward);
        }

        /// <summary>Moves the bolt (0 closed, 1 fully back) and runs the eject and load steps.</summary>
        public void SetBoltTravel(float travel)
        {
            float before = _boltTravel;
            _boltTravel = Mathf.Clamp01(travel);

            if (!_boltOpened && _boltTravel >= 0.95f)
            {
                _boltOpened = true;
                if (_chamber != ChamberState.Empty)
                {
                    Eject(_chamber);
                    _chamber = ChamberState.Empty;
                }

                Play(_boltBack);
                PlayBoltTickHaptics();
                BoltOpened?.Invoke();
                Changed?.Invoke();
            }
            else if (_boltOpened && _boltTravel <= 0.01f)
            {
                _boltOpened = false;
                if (_chamber == ChamberState.Empty && _hasMagazineInserted && _magazine > 0)
                {
                    _magazine--;
                    _chamber = ChamberState.Loaded;
                }

                Play(_boltForward);
                PlayBoltTickHaptics();
                BoltClosed?.Invoke();
                Changed?.Invoke();
            }
            else if (Mathf.Abs(before - _boltTravel) > 0.0001f)
            {
                Changed?.Invoke();
            }

            if (_boltSlide != null)
            {
                var back = _rifle != null ? _rifle.Pivot.InverseTransformDirection(-_rifle.Pivot.forward) : Vector3.back;
                _boltSlide.localPosition = _boltSlideRest + back * (_boltTravel * _boltStroke);
            }
        }

        /// <summary>Pulls the bolt all the way back, then pushes it forward.</summary>
        public void CycleBolt()
        {
            SetBoltTravel(1f);
            SetBoltTravel(0f);
        }

        private void Eject(ChamberState what)
        {
            if (_ejectionPort == null) return;

            ShellCasingPool pool = _casingPool != null ? _casingPool : GetComponent<ShellCasingPool>();
            if (pool != null)
            {
                pool.Eject(_ejectionPort, what);
                return;
            }

            if (_casingPrefab == null) return;
            var casing = Instantiate(_casingPrefab, _ejectionPort.position, _ejectionPort.rotation);
            casing.name = what == ChamberState.Spent ? "SpentCase" : "LiveRound";
            casing.linearVelocity = _ejectionPort.right * 1.6f + _ejectionPort.up * 1.2f;
            casing.angularVelocity = UnityEngine.Random.insideUnitSphere * 15f;
            Destroy(casing.gameObject, 6f);
        }

        // ------------------------------------------------------------ Reload

        private void UpdateReloadButton()
        {
            bool pressed = IsReloadButtonPressed(_rifle != null ? _rifle.Grip : null)
                           || IsReloadButtonPressed(_rifle != null ? _rifle.ForeEnd : null)
                           || IsReloadButtonPressed(_boltHandle);
            if (pressed && !_reloadButtonWasPressed)
            {
                if (_reloadMode == RifleReloadMode.Physical)
                {
                    TryDropMagazine();
                }
                else
                {
                    StartReload();
                }
            }

            _reloadButtonWasPressed = pressed;
        }

        private static bool IsReloadButtonPressed(RifleHandle handle)
        {
            // A on the right controller and X on the left are both the primary button.
            return handle != null && handle.IsHeld && handle.IsButtonPressed(ControllerButtonUsage.PrimaryButton);
        }

        /// <summary>Drops the currently seated magazine (WPN-07 physical reload).</summary>
        public bool TryDropMagazine()
        {
            if (!_hasMagazineInserted)
            {
                return false;
            }

            _hasMagazineInserted = false;
            _magazine = 0;
            _reloading = false;

            Play(_boltBack != null ? _boltBack : _dryClick);
            WeaponHaptics.PlayOnHoldingHands(
                HapticPriority.UtilityTick,
                _boltTickFrequency,
                _boltTickAmplitude,
                _boltTickDuration,
                _rifle != null ? _rifle.Grip : null,
                _rifle != null ? _rifle.ForeEnd : null,
                _boltHandle);

            MagazineDropped?.Invoke();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Seats a fresh magazine into the empty magazine well (WPN-07 physical reload).</summary>
        public bool TryInsertMagazine(int rounds = -1, HapticHand? insertingHand = null)
        {
            if (_hasMagazineInserted)
            {
                return false;
            }

            _hasMagazineInserted = true;
            _magazine = rounds < 0 ? _magazineCapacity : Mathf.Clamp(rounds, 0, _magazineCapacity);
            _reloading = false;

            if (insertingHand.HasValue)
            {
                _lastReloadHand = insertingHand.Value;
            }
            else if (WeaponHaptics.TryGetHoldingHands(
                out HapticHand holdingHands,
                _rifle != null ? _rifle.Grip : null,
                _rifle != null ? _rifle.ForeEnd : null,
                _boltHandle))
            {
                _lastReloadHand = holdingHands;
            }

            Play(_reload != null ? _reload : _boltForward);
            PlayReloadCompleteHaptics();
            MagazineInserted?.Invoke();
            ReloadCompleted?.Invoke();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Starts a timed WPN-03 button reload unless one is running or the magazine is full.</summary>
        public bool StartReload()
        {
            if (_reloading || (_hasMagazineInserted && _magazine >= _magazineCapacity)) return false;
            _reloading = true;
            _reloadEndTime = Time.time + _reloadSeconds;
            if (WeaponHaptics.TryGetHoldingHands(
                out HapticHand holdingHands,
                _rifle != null ? _rifle.Grip : null,
                _rifle != null ? _rifle.ForeEnd : null,
                _boltHandle))
            {
                _lastReloadHand = holdingHands;
            }
            Play(_reload);
            Changed?.Invoke();
            return true;
        }

        // ----------------------------------------------------------- Haptics

        private void PlayBoltTickHaptics()
        {
            if (WeaponHaptics.TryGetHapticHand(_boltHandle, out HapticHand boltHand))
            {
                HapticsArbitrator.TryPlayPulse(
                    boltHand,
                    HapticPriority.UtilityTick,
                    _boltTickFrequency,
                    _boltTickAmplitude,
                    _boltTickDuration);
                return;
            }

            if (_lastBoltHand.HasValue)
            {
                HapticsArbitrator.TryPlayPulse(
                    _lastBoltHand.Value,
                    HapticPriority.UtilityTick,
                    _boltTickFrequency,
                    _boltTickAmplitude,
                    _boltTickDuration);
                return;
            }

            WeaponHaptics.PlayOnHoldingHands(
                HapticPriority.UtilityTick,
                _boltTickFrequency,
                _boltTickAmplitude,
                _boltTickDuration,
                _rifle != null ? _rifle.Grip : null,
                _rifle != null ? _rifle.ForeEnd : null);
        }

        private void PlayReloadCompleteHaptics()
        {
            WeaponHaptics.PlayOnHoldingHandsOrFallback(
                HapticPriority.UtilityTick,
                _reloadHapticFrequency,
                _reloadHapticAmplitude,
                _reloadHapticDuration,
                _lastReloadHand,
                _rifle != null ? _rifle.Grip : null,
                _rifle != null ? _rifle.ForeEnd : null,
                _boltHandle);
            _lastReloadHand = null;
        }

        private void Play(AudioClip clip)
        {
            if (_audio != null && clip != null) _audio.PlayOneShot(clip);
        }
    }
}
