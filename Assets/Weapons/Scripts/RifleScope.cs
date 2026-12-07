using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Magnified optical scope for the mounted rifle.
    /// Aligns its RenderTexture camera onto the barrel/muzzle axis so the crosshair center
    /// has zero parallax at every range (25 m, 75 m, 150 m+), dynamically matches the scope
    /// camera FOV to the lens's angular size from the viewer's eye divided by magnification
    /// for true 4x optical zoom at any eye relief, and only renders while the rifle is held.
    /// </summary>
    public class RifleScope : MonoBehaviour
    {
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ActiveId = Shader.PropertyToID("_Active");

        [Header("References")]
        [SerializeField] private MountedRifle _rifle;
        [SerializeField] private Camera _scopeCamera;
        [SerializeField] private MeshRenderer _lensRenderer;
        [Tooltip("Optional viewer eye override; uses Camera.main or PlayerRigRefs.Head if unassigned.")]
        [SerializeField] private Transform _eyeTransform;

        [Header("Optics")]
        [SerializeField] private float _magnification = 4f;
        [Tooltip("Fallback eye-to-lens distance (m) used when no main camera is present.")]
        [SerializeField] private float _fallbackEyeDistance = 0.15f;
        [SerializeField] private float _minFieldOfView = 2f;
        [SerializeField] private float _maxFieldOfView = 30f;
        [SerializeField] private float _nearClip = 0.15f;
        [SerializeField] private float _farClip = 350f;
        [SerializeField] private bool _alignCameraToMuzzleAxis = true;

        [Header("Performance")]
        [Tooltip("Square RenderTexture resolution (1024 default; lower to 512 if GPU-bound).")]
        [SerializeField] private int _resolution = 1024;
        [Tooltip("1 = render every frame while held; 2 = every 2nd frame, etc.")]
        [SerializeField] private int _updateIntervalFrames = 1;

        private RenderTexture _renderTexture;
        private Material _lensMaterialInstance;
        private PlayerRigRefs _cachedRigRefs;
        private int _frameCounter;
        private bool _wasActive;

        public MountedRifle Rifle => _rifle;
        public Camera ScopeCamera => _scopeCamera;
        public MeshRenderer LensRenderer => _lensRenderer;
        public RenderTexture TargetTexture => _renderTexture;
        public float Magnification => _magnification;
        public int Resolution => _resolution;
        public int UpdateIntervalFrames => _updateIntervalFrames;
        public bool IsActive => _rifle != null && _rifle.IsHeld;
        public int CameraRenderCount { get; private set; }

        /// <summary>Physical diameter of the circular lens quad in meters.</summary>
        public float LensDiameter => _lensRenderer != null
            ? Mathf.Max(0.01f, _lensRenderer.transform.lossyScale.y)
            : 0.06f;

        private void Awake()
        {
            if (_rifle == null)
            {
                _rifle = GetComponentInParent<MountedRifle>();
            }

            if (_lensRenderer != null && _lensRenderer.sharedMaterial != null)
            {
                _lensMaterialInstance = new Material(_lensRenderer.sharedMaterial);
                _lensRenderer.sharedMaterial = _lensMaterialInstance;
            }

            ConfigureCamera();
            AllocateRenderTexture();
            AlignCameraToMuzzle();
            UpdateEyeRelativeFieldOfView();
            ApplyActiveState(false);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            if (_scopeCamera != null)
            {
                _scopeCamera.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_rifle == null)
            {
                _rifle = GetComponentInParent<MountedRifle>();
            }

            bool active = _rifle != null && _rifle.IsHeld;
            if (active != _wasActive)
            {
                ApplyActiveState(active);
            }

            if (!active || _scopeCamera == null)
            {
                return;
            }

            AlignCameraToMuzzle();
            UpdateEyeRelativeFieldOfView();

            if (_updateIntervalFrames <= 1)
            {
                if (!_scopeCamera.enabled)
                {
                    _scopeCamera.enabled = true;
                }
            }
            else
            {
                if (_scopeCamera.enabled)
                {
                    _scopeCamera.enabled = false;
                }

                if (_frameCounter % _updateIntervalFrames == 0 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    _scopeCamera.Render();
                }

                _frameCounter++;
            }
        }

        /// <summary>Updates RenderTexture resolution and frame update interval at runtime.</summary>
        public void Configure(int resolution, int updateIntervalFrames)
        {
            int clampedRes = Mathf.Clamp(resolution, 128, 2048);
            int clampedInterval = Mathf.Max(1, updateIntervalFrames);

            bool resChanged = clampedRes != _resolution || _renderTexture == null;
            _resolution = clampedRes;
            _updateIntervalFrames = clampedInterval;
            _frameCounter = 0;

            if (resChanged)
            {
                AllocateRenderTexture();
            }

            ApplyActiveState(IsActive);
        }

        /// <summary>Updates scope optical magnification and recalculates camera FOV.</summary>
        public void SetMagnification(float magnification)
        {
            _magnification = Mathf.Max(1f, magnification);
            UpdateEyeRelativeFieldOfView();
        }

        /// <summary>Overrides the eye transform used for dynamic FOV computation (null reverts to Camera.main).</summary>
        public void SetEyeTransform(Transform eye)
        {
            _eyeTransform = eye;
            UpdateEyeRelativeFieldOfView();
        }

        /// <summary>Aligns the scope camera position and rotation onto the rifle muzzle ray.</summary>
        public void AlignCameraToMuzzle()
        {
            if (!_alignCameraToMuzzleAxis || _scopeCamera == null || _rifle == null || _rifle.Muzzle == null)
            {
                return;
            }

            _scopeCamera.transform.SetPositionAndRotation(_rifle.Muzzle.position, _rifle.Muzzle.rotation);
        }

        /// <summary>
        /// Sets the scope camera vertical FOV from the lens's angular size as seen by the viewer's
        /// eye divided by magnification, producing true Nx apparent magnification at any eye distance.
        /// </summary>
        public void UpdateEyeRelativeFieldOfView()
        {
            if (_scopeCamera == null) return;

            float eyeDistance = _fallbackEyeDistance;
            Transform eye = ResolveEyeTransform();
            if (eye != null && _lensRenderer != null)
            {
                eyeDistance = Vector3.Distance(eye.position, _lensRenderer.transform.position);
            }

            _scopeCamera.fieldOfView = ComputeEyeRelativeFieldOfView(
                LensDiameter, eyeDistance, _magnification, _minFieldOfView, _maxFieldOfView);
        }

        /// <summary>Computes scope vertical FOV = (lens angular diameter from eye) / magnification, clamped.</summary>
        public static float ComputeEyeRelativeFieldOfView(
            float lensDiameter,
            float eyeDistance,
            float magnification,
            float minFov = 2f,
            float maxFov = 30f)
        {
            float radius = Mathf.Max(0.005f, lensDiameter * 0.5f);
            float dist = Mathf.Max(0.05f, eyeDistance);
            float mag = Mathf.Max(1f, magnification);

            float lensAngularDiameterDeg = 2f * Mathf.Atan(radius / dist) * Mathf.Rad2Deg;
            float fov = lensAngularDiameterDeg / mag;
            return Mathf.Clamp(fov, minFov, maxFov);
        }

        private Transform ResolveEyeTransform()
        {
            if (_eyeTransform != null)
            {
                return _eyeTransform;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam != _scopeCamera)
            {
                return mainCam.transform;
            }

            if (_cachedRigRefs == null)
            {
                _cachedRigRefs = FindFirstObjectByType<PlayerRigRefs>();
            }

            return _cachedRigRefs != null ? _cachedRigRefs.Head : null;
        }

        private void ConfigureCamera()
        {
            if (_scopeCamera == null) return;

            _scopeCamera.fieldOfView = ComputeEyeRelativeFieldOfView(
                LensDiameter, _fallbackEyeDistance, _magnification, _minFieldOfView, _maxFieldOfView);
            _scopeCamera.nearClipPlane = _nearClip;
            _scopeCamera.farClipPlane = _farClip;
            _scopeCamera.depth = -10f;
            _scopeCamera.clearFlags = CameraClearFlags.Skybox;
            _scopeCamera.allowMSAA = false;

            // Render everything except the Player layer (hands/rifle) so enemies, town,
            // and DRN-05 through-wall outlines render identically to the main camera.
            int playerLayer = LayerMask.NameToLayer("Player");
            _scopeCamera.cullingMask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;
            _scopeCamera.enabled = false;
        }

        private void AllocateRenderTexture()
        {
            ReleaseRenderTexture();

            int res = Mathf.Clamp(_resolution, 128, 2048);
            _renderTexture = new RenderTexture(res, res, 24, RenderTextureFormat.Default)
            {
                name = $"RifleScopeRT_{res}",
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            bool hasGraphicsDevice = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (hasGraphicsDevice)
            {
                _renderTexture.Create();
            }

            if (_scopeCamera != null)
            {
                _scopeCamera.targetTexture = hasGraphicsDevice ? _renderTexture : null;
            }

            if (_lensMaterialInstance != null)
            {
                _lensMaterialInstance.SetTexture(MainTexId, _renderTexture);
            }
        }

        private void ApplyActiveState(bool active)
        {
            _wasActive = active;
            _frameCounter = 0;

            if (_lensMaterialInstance != null)
            {
                _lensMaterialInstance.SetFloat(ActiveId, active ? 1f : 0f);
            }

            if (_scopeCamera != null)
            {
                _scopeCamera.enabled = active && _updateIntervalFrames <= 1;
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext _, Camera cam)
        {
            if (cam == _scopeCamera)
            {
                CameraRenderCount++;
            }
        }

        private void ReleaseRenderTexture()
        {
            if (_scopeCamera != null && _scopeCamera.targetTexture == _renderTexture)
            {
                _scopeCamera.targetTexture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }

        private void OnDestroy()
        {
            ReleaseRenderTexture();
            if (_lensMaterialInstance != null)
            {
                Destroy(_lensMaterialInstance);
                _lensMaterialInstance = null;
            }
        }
    }
}
