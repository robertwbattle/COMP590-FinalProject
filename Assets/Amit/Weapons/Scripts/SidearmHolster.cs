using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Weapons
{
    public enum HolsterSide
    {
        Right = 0,
        Left = 1
    }

    /// <summary>
    /// Tracks the player's waist via PlayerRigRefs: sits below the head on the right (or left) hip
    /// and turns with the head's horizontal yaw so the sidearm is always reachable without bumping
    /// into the mounted rifle.
    /// </summary>
    [DisallowMultipleComponent]
    public class SidearmHolster : MonoBehaviour
    {
        [Header("Rig Reference (auto-resolved via PlayerRigRefs if null)")]
        [SerializeField] private PlayerRigRefs _playerRig;

        [Header("Waist Offset Relative to Head")]
        [SerializeField] private HolsterSide _holsterSide = HolsterSide.Right;
        [Tooltip("Meters below Head.position (waist/hip height).")]
        [SerializeField] private float _verticalOffsetFromHead = -0.62f;
        [Tooltip("Meters laterally from head center to hip.")]
        [SerializeField] private float _sideOffset = 0.24f;
        [Tooltip("Meters forward from head center (kept near hip so it clears the mounted rifle).")]
        [SerializeField] private float _forwardOffset = 0.04f;
        [Tooltip("Holstered pistol pitch (degrees downward) and cant so the grip sits naturally for drawing.")]
        [SerializeField] private Vector3 _holsterSocketLocalEuler = new Vector3(58f, 0f, -8f);

        [Header("Parts")]
        [SerializeField] private Transform _holsterSocket;
        [SerializeField] private Renderer[] _holsterVisualRenderers;

        private float _lastValidYaw;
        private bool _hasValidYaw;

        public PlayerRigRefs PlayerRig => _playerRig;

        public HolsterSide HolsterSide
        {
            get => _holsterSide;
            set
            {
                _holsterSide = value;
                SyncHolsterPose();
            }
        }

        public Transform HolsterSocket => _holsterSocket != null ? _holsterSocket : transform;
        public float VerticalOffsetFromHead => _verticalOffsetFromHead;
        public float SideOffset => _sideOffset;
        public float ForwardOffset => _forwardOffset;
        public float CurrentYaw => _lastValidYaw;

        private void Awake()
        {
            ResolveRig();
            SyncHolsterPose();
        }

        private void OnEnable()
        {
            ResolveRig();
            SyncHolsterPose();
        }

        private void LateUpdate()
        {
            SyncHolsterPose();
        }

        public void SetPlayerRig(PlayerRigRefs rig)
        {
            _playerRig = rig;
            SyncHolsterPose();
        }

        /// <summary>Updates holster position and yaw immediately from PlayerRigRefs.Head.</summary>
        public void SyncHolsterPose()
        {
            if (_playerRig == null)
            {
                ResolveRig();
            }

            Transform head = _playerRig != null ? _playerRig.Head : null;
            if (head == null && _playerRig != null)
            {
                head = _playerRig.Root;
            }

            if (head == null)
            {
                return;
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flatForward.sqrMagnitude > 0.001f)
            {
                _lastValidYaw = Mathf.Atan2(flatForward.x, flatForward.z) * Mathf.Rad2Deg;
                _hasValidYaw = true;
            }
            else if (!_hasValidYaw)
            {
                _lastValidYaw = head.eulerAngles.y;
                _hasValidYaw = true;
            }

            Quaternion yawRot = Quaternion.Euler(0f, _lastValidYaw, 0f);
            float sideSign = _holsterSide == HolsterSide.Left ? -1f : 1f;
            Vector3 localOffset = new Vector3(sideSign * _sideOffset, _verticalOffsetFromHead, _forwardOffset);
            Vector3 targetPos = head.position + yawRot * localOffset;

            transform.SetPositionAndRotation(targetPos, yawRot);

            if (_holsterSocket != null)
            {
                Vector3 euler = _holsterSocketLocalEuler;
                euler.z = _holsterSide == HolsterSide.Left ? -_holsterSocketLocalEuler.z : _holsterSocketLocalEuler.z;
                _holsterSocket.localPosition = Vector3.zero;
                _holsterSocket.localRotation = Quaternion.Euler(euler);
            }

            SetVisualsVisible(GameSignals.CurrentMode != PlayerMode.Drone);
        }

        private void SetVisualsVisible(bool visible)
        {
            if (_holsterVisualRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _holsterVisualRenderers.Length; i++)
            {
                if (_holsterVisualRenderers[i] != null && _holsterVisualRenderers[i].enabled != visible)
                {
                    _holsterVisualRenderers[i].enabled = visible;
                }
            }
        }

        private void ResolveRig()
        {
            if (_playerRig == null)
            {
                _playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }
        }
    }
}
