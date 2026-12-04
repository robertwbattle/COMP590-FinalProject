using BlindSpot.Haptics;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Physical magazine reload controller on the Rifle prefab (WPN-07).
    /// Manages the ledge-mounted unlimited ammo pouch, grabbing the seated magazine (or pressing A/X)
    /// to drop it as a falling physics magazine (despawns after 5 s), carrying a fresh magazine from
    /// the pouch to the magazine well, and snapping it into place to load 5 rounds.
    /// Automatically hides the pouch and yields to WPN-03 timed reload when RifleAction.ReloadMode
    /// is set to Button.
    /// </summary>
    [DisallowMultipleComponent]
    public class RifleMagazineReload : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private RifleAction _action;
        [SerializeField] private Transform _magazineWell;
        [SerializeField] private GameObject _seatedMagazineVisual;
        [SerializeField] private RifleHandle _seatedMagazineHandle;
        [SerializeField] private GameObject _magazineWellGuide;

        [Header("Ledge Ammo Pouch (Unlimited Fresh Magazines)")]
        [SerializeField] private GameObject _ammoPouchRoot;
        [SerializeField] private RifleHandle _pouchHandle;
        [SerializeField] private GameObject _heldMagazineVisual;

        [Header("Dropped Magazine Physics")]
        [SerializeField] private Rigidbody _droppedMagazinePrefab;
        [SerializeField, Min(0.05f)] private float _insertSnapRadius = 0.14f;
        [SerializeField, Min(0.5f)] private float _droppedMagazineLifetimeSeconds = 5f;

        private bool _isHoldingFreshMagazine;
        private bool _waitForPouchRelease;
        private bool _seatedWasHeld;
        private int _droppedSpawnCount;
        private Rigidbody _lastDroppedMagazine;

        public RifleAction Action => _action;
        public Transform MagazineWell => _magazineWell;
        public GameObject SeatedMagazineVisual => _seatedMagazineVisual;
        public RifleHandle SeatedMagazineHandle => _seatedMagazineHandle;
        public GameObject MagazineWellGuide => _magazineWellGuide;
        public GameObject AmmoPouchRoot => _ammoPouchRoot;
        public RifleHandle PouchHandle => _pouchHandle;
        public GameObject HeldMagazineVisual => _heldMagazineVisual;
        public Rigidbody DroppedMagazinePrefab => _droppedMagazinePrefab;
        public float InsertSnapRadius => _insertSnapRadius;
        public float DroppedMagazineLifetimeSeconds => _droppedMagazineLifetimeSeconds;

        public bool IsHoldingFreshMagazine => _isHoldingFreshMagazine;
        public int DroppedSpawnCount => _droppedSpawnCount;
        public Rigidbody LastDroppedMagazine => _lastDroppedMagazine;

        private void Awake()
        {
            if (_action == null)
            {
                _action = GetComponent<RifleAction>();
            }
        }

        private void OnEnable()
        {
            if (_action != null)
            {
                _action.MagazineDropped += HandleMagazineDropped;
                _action.MagazineInserted += HandleMagazineInserted;
                _action.ReloadModeChanged += HandleReloadModeChanged;
            }

            if (_heldMagazineVisual != null)
            {
                _heldMagazineVisual.SetActive(false);
            }

            SyncVisuals();
        }

        private void OnDisable()
        {
            if (_action != null)
            {
                _action.MagazineDropped -= HandleMagazineDropped;
                _action.MagazineInserted -= HandleMagazineInserted;
                _action.ReloadModeChanged -= HandleReloadModeChanged;
            }

            _isHoldingFreshMagazine = false;
            _waitForPouchRelease = false;
            _seatedWasHeld = false;

            if (_heldMagazineVisual != null)
            {
                _heldMagazineVisual.SetActive(false);
            }
        }

        private void Update()
        {
            StepPhysicalReload();
        }

        /// <summary>Advances one frame of physical reload handling. Exposed for deterministic PlayMode tests.</summary>
        public void StepPhysicalReload()
        {
            if (_action == null)
            {
                return;
            }

            bool physical = _action.ReloadMode == RifleReloadMode.Physical;
            if (!physical)
            {
                if (_isHoldingFreshMagazine)
                {
                    _isHoldingFreshMagazine = false;
                    if (_heldMagazineVisual != null) _heldMagazineVisual.SetActive(false);
                }

                _waitForPouchRelease = false;
                _seatedWasHeld = false;
                SyncVisuals();
                return;
            }

            if (_seatedMagazineHandle != null)
            {
                _seatedMagazineHandle.Refresh();
            }

            if (_pouchHandle != null)
            {
                _pouchHandle.Refresh();
            }

            // 1. Grabbing the seated magazine directly drops/ejects it from the rifle
            bool seatedHeld = _seatedMagazineHandle != null && _seatedMagazineHandle.IsHeld;
            if (seatedHeld && !_seatedWasHeld && _action.HasMagazineInserted)
            {
                _action.TryDropMagazine();
            }

            _seatedWasHeld = seatedHeld;

            // 2. Grabbing the ledge ammo pouch picks up a fresh magazine (unlimited supply)
            bool pouchHeld = _pouchHandle != null && _pouchHandle.IsHeld;
            if (!pouchHeld)
            {
                if (_isHoldingFreshMagazine)
                {
                    HandleFreshMagazineReleased();
                }

                _waitForPouchRelease = false;
            }
            else if (!_isHoldingFreshMagazine && !_waitForPouchRelease)
            {
                BeginHoldingFreshMagazine();
            }

            // 3. Move held fresh magazine with hand and snap into empty well when in range
            if (_isHoldingFreshMagazine)
            {
                UpdateHeldMagazinePose();

                if (!_action.HasMagazineInserted && IsHeldMagazineWithinSnapRadius())
                {
                    CompletePhysicalInsertion();
                }
            }

            SyncVisuals();
        }

        private void BeginHoldingFreshMagazine()
        {
            _isHoldingFreshMagazine = true;
            if (_heldMagazineVisual != null)
            {
                _heldMagazineVisual.SetActive(true);
            }

            UpdateHeldMagazinePose();

            if (WeaponHaptics.TryGetHapticHand(_pouchHandle, out HapticHand hand))
            {
                HapticsArbitrator.TryPlayPulse(
                    hand,
                    HapticPriority.UtilityTick,
                    WeaponHaptics.BoltTickFrequency,
                    WeaponHaptics.BoltTickAmplitude,
                    WeaponHaptics.BoltTickDuration);
            }
        }

        private void UpdateHeldMagazinePose()
        {
            if (_heldMagazineVisual == null || _pouchHandle == null)
            {
                return;
            }

            if (_pouchHandle.TryGetHandPose(out Pose pose))
            {
                _heldMagazineVisual.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        private bool IsHeldMagazineWithinSnapRadius()
        {
            if (_magazineWell == null || _heldMagazineVisual == null)
            {
                return false;
            }

            return Vector3.Distance(_heldMagazineVisual.transform.position, _magazineWell.position) <= _insertSnapRadius;
        }

        private void CompletePhysicalInsertion()
        {
            HapticHand? insertingHand = null;
            if (WeaponHaptics.TryGetHapticHand(_pouchHandle, out HapticHand hand))
            {
                insertingHand = hand;
            }

            if (_action.TryInsertMagazine(_action.MagazineCapacity, insertingHand))
            {
                _isHoldingFreshMagazine = false;
                _waitForPouchRelease = true;
                if (_heldMagazineVisual != null)
                {
                    _heldMagazineVisual.SetActive(false);
                }
            }
        }

        private void HandleFreshMagazineReleased()
        {
            if (!_action.HasMagazineInserted && IsHeldMagazineWithinSnapRadius())
            {
                CompletePhysicalInsertion();
                return;
            }

            if (_heldMagazineVisual != null)
            {
                SpawnDroppedMagazine(
                    _heldMagazineVisual.transform.position,
                    _heldMagazineVisual.transform.rotation,
                    Vector3.down * 0.2f);
                _heldMagazineVisual.SetActive(false);
            }

            _isHoldingFreshMagazine = false;
        }

        private void HandleMagazineDropped()
        {
            Vector3 spawnPos = _magazineWell != null ? _magazineWell.position : transform.position;
            Quaternion spawnRot = _magazineWell != null ? _magazineWell.rotation : transform.rotation;
            Vector3 dropVel = _magazineWell != null ? (-_magazineWell.up * 0.45f) : (Vector3.down * 0.45f);
            SpawnDroppedMagazine(spawnPos, spawnRot, dropVel);
            SyncVisuals();
        }

        private void HandleMagazineInserted()
        {
            SyncVisuals();
        }

        private void HandleReloadModeChanged(RifleReloadMode mode)
        {
            if (mode == RifleReloadMode.Button)
            {
                _isHoldingFreshMagazine = false;
                _waitForPouchRelease = false;
                if (_heldMagazineVisual != null)
                {
                    _heldMagazineVisual.SetActive(false);
                }
            }

            SyncVisuals();
        }

        private void SpawnDroppedMagazine(Vector3 worldPos, Quaternion worldRot, Vector3 initialVelocity)
        {
            if (_droppedMagazinePrefab == null)
            {
                return;
            }

            Rigidbody mag = Instantiate(_droppedMagazinePrefab, worldPos, worldRot);
            mag.name = "DroppedMagazine";
            mag.isKinematic = false;
            mag.useGravity = true;
            mag.linearVelocity = initialVelocity;
            mag.angularVelocity = new Vector3(1.5f, 0.8f, -1.2f);

            _droppedSpawnCount++;
            _lastDroppedMagazine = mag;
            Destroy(mag.gameObject, _droppedMagazineLifetimeSeconds);
        }

        private void SyncVisuals()
        {
            if (_action == null)
            {
                return;
            }

            bool physical = _action.ReloadMode == RifleReloadMode.Physical;

            if (_ammoPouchRoot != null && _ammoPouchRoot.activeSelf != physical)
            {
                _ammoPouchRoot.SetActive(physical);
            }

            if (_seatedMagazineVisual != null && _seatedMagazineVisual.activeSelf != _action.HasMagazineInserted)
            {
                _seatedMagazineVisual.SetActive(_action.HasMagazineInserted);
            }

            if (_magazineWellGuide != null)
            {
                bool showGuide = physical && !_action.HasMagazineInserted && _isHoldingFreshMagazine;
                if (_magazineWellGuide.activeSelf != showGuide)
                {
                    _magazineWellGuide.SetActive(showGuide);
                }
            }
        }
    }
}
