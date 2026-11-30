using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Short-range drone scanner and enemy tagging (DRN-04).
    /// In Drone mode: displays heat-style through-wall silhouettes for all alive enemies in
    /// GameSignals.ActiveEnemies within 15 m, shows a center-view reticle, and tags the enemy
    /// nearest the reticle inside a 5 deg cone on right index trigger (ignoring walls).
    /// </summary>
    public class DroneScanner : MonoBehaviour
    {
        private static readonly int ReticleColorId = Shader.PropertyToID("_Color");

        [Header("Scanner Settings")]
        [SerializeField] private float scannerRange = 15f;
        [SerializeField] private float tagConeDegrees = 5f;
        [SerializeField] private float tagFlashDuration = 0.25f;
        [SerializeField] private float reticleDistance = 1.5f;
        [SerializeField] private float reticleSize = 0.045f;

        [Header("Visuals & Audio")]
        [SerializeField] private Material heatSilhouetteMaterial;
        [SerializeField] private Material tagFlashMaterial;
        [SerializeField] private MeshRenderer reticleRenderer;
        [SerializeField] private Color reticleIdleColor = new Color(0.85f, 0.96f, 1f, 0.85f);
        [SerializeField] private Color reticleLockColor = new Color(1f, 0.68f, 0.16f, 0.98f);
        [SerializeField] private AudioSource pingAudioSource;
        [SerializeField] private AudioClip tagPingClip;

        [Header("References (auto-resolved if unassigned)")]
        [SerializeField] private DroneModeController modeController;
        [SerializeField] private PlayerRigRefs playerRig;

        [Header("Editor Testing")]
        [SerializeField] private bool allowEditorKey = true;

        private readonly ThroughWallHighlighter _highlighter = new ThroughWallHighlighter("_ScannerSilhouette");
        private readonly HashSet<ITaggable> _inRangeSet = new HashSet<ITaggable>();
        private readonly Dictionary<ITaggable, float> _flashEndTimes = new Dictionary<ITaggable, float>();
        private readonly List<ITaggable> _expiredFlashes = new List<ITaggable>();

        private Material _reticleMaterialInstance;
        private bool _triggerWasPressed;
        private int _pingCount;

        public float ScannerRange => scannerRange;
        public float TagConeDegrees => tagConeDegrees;
        public float TagFlashDuration => tagFlashDuration;
        public ThroughWallHighlighter Highlighter => _highlighter;
        public Material HeatSilhouetteMaterial => heatSilhouetteMaterial;
        public Material TagFlashMaterial => tagFlashMaterial;
        public MeshRenderer ReticleRenderer => reticleRenderer;
        public int PingCount => _pingCount;
        public int ActiveSilhouetteCount => _highlighter.ActiveTargetCount;

        private void Awake()
        {
            ResolveReferences();
            if (reticleRenderer != null && reticleRenderer.sharedMaterial != null)
            {
                _reticleMaterialInstance = new Material(reticleRenderer.sharedMaterial);
                reticleRenderer.sharedMaterial = _reticleMaterialInstance;
                reticleRenderer.enabled = false;
            }
        }

        private void OnEnable()
        {
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.RunEnded += HandleRunEnded;
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.RunEnded -= HandleRunEnded;
            ClearAllVisuals();
        }

        private void OnDestroy()
        {
            _highlighter.Dispose();
            if (_reticleMaterialInstance != null)
            {
                Destroy(_reticleMaterialInstance);
                _reticleMaterialInstance = null;
            }
        }

        private void Update()
        {
            if (!IsScannerActive())
            {
                _triggerWasPressed = false;
                return;
            }

            bool pressed = IsTagTriggerPressed();
            if (pressed && !_triggerWasPressed)
            {
                TryTagTarget();
            }

            _triggerWasPressed = pressed;
        }

        private void LateUpdate()
        {
            if (!IsScannerActive())
            {
                ClearAllVisuals();
                return;
            }

            ResolveReferences();
            UpdateSilhouettes();
            UpdateReticle();
        }

        /// <summary>Injects explicit references for deterministic tests or scene tools.</summary>
        public void SetReferences(DroneModeController mode, PlayerRigRefs rig)
        {
            modeController = mode;
            playerRig = rig;
        }

        /// <summary>
        /// Attempts to tag the alive enemy nearest the drone center reticle within the scanner
        /// range and 5 deg cone. Walls never block tagging. Tagging an already-tagged enemy does nothing.
        /// Returns the newly tagged ITaggable, or null if nothing was tagged.
        /// </summary>
        public ITaggable TryTagTarget()
        {
            if (!IsScannerActive())
            {
                return null;
            }

            ResolveReferences();
            ITaggable best = FindNearestTargetInCone(out float _);
            if (best == null || best.IsTagged)
            {
                return null;
            }

            best.Tag();
            _flashEndTimes[best] = Time.time + Mathf.Max(0.01f, tagFlashDuration);
            PlayPing();

            // Immediately refresh silhouette so flash takes effect on the same frame
            if (tagFlashMaterial != null)
            {
                _highlighter.SetHighlight(best, tagFlashMaterial);
            }

            return best;
        }

        /// <summary>
        /// Finds the alive enemy in GameSignals.ActiveEnemies within scannerRange and tagConeDegrees
        /// that has the smallest angular distance from the drone's center view ray.
        /// </summary>
        public ITaggable FindNearestTargetInCone(out float bestAngleDegrees)
        {
            bestAngleDegrees = float.MaxValue;
            GetViewRay(out Vector3 rayOrigin, out Vector3 rayDir);
            Vector3 rangeOrigin = GetRangeOrigin();

            ITaggable best = null;
            IReadOnlyList<IEnemyInfo> enemies = GameSignals.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                IEnemyInfo enemy = enemies[i];
                if (enemy == null || !enemy.IsAlive || enemy.Transform == null)
                {
                    continue;
                }

                if (!(enemy is ITaggable taggable))
                {
                    continue;
                }

                float dist = Vector3.Distance(rangeOrigin, enemy.Transform.position);
                if (dist > scannerRange)
                {
                    continue;
                }

                Vector3 aimPoint = GetEnemyAimPoint(enemy, taggable);
                Vector3 toEnemy = aimPoint - rayOrigin;
                if (toEnemy.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                float angle = Vector3.Angle(rayDir, toEnemy.normalized);
                if (angle <= tagConeDegrees && angle < bestAngleDegrees)
                {
                    bestAngleDegrees = angle;
                    best = taggable;
                }
            }

            return best;
        }

        public bool IsFlashing(ITaggable target)
        {
            return target != null && _flashEndTimes.TryGetValue(target, out float endTime) && Time.time < endTime;
        }

        private void UpdateSilhouettes()
        {
            PruneExpiredFlashes();
            _inRangeSet.Clear();

            Vector3 rangeOrigin = GetRangeOrigin();
            IReadOnlyList<IEnemyInfo> enemies = GameSignals.ActiveEnemies;

            for (int i = 0; i < enemies.Count; i++)
            {
                IEnemyInfo enemy = enemies[i];
                if (enemy == null || !enemy.IsAlive || enemy.Transform == null)
                {
                    continue;
                }

                if (!(enemy is ITaggable taggable))
                {
                    continue;
                }

                float dist = Vector3.Distance(rangeOrigin, enemy.Transform.position);
                if (dist <= scannerRange)
                {
                    _inRangeSet.Add(taggable);
                    Material mat = IsFlashing(taggable) && tagFlashMaterial != null
                        ? tagFlashMaterial
                        : heatSilhouetteMaterial;
                    _highlighter.SetHighlight(taggable, mat);
                }
            }

            _highlighter.ClearExcept(_inRangeSet);
        }

        private void UpdateReticle()
        {
            if (reticleRenderer == null)
            {
                return;
            }

            GetViewRay(out Vector3 rayOrigin, out Vector3 rayDir);
            reticleRenderer.enabled = true;
            Transform rt = reticleRenderer.transform;
            rt.position = rayOrigin + rayDir * reticleDistance;
            rt.rotation = Quaternion.LookRotation(rayDir, Vector3.up);
            rt.localScale = Vector3.one * reticleSize;

            if (_reticleMaterialInstance != null)
            {
                ITaggable candidate = FindNearestTargetInCone(out float _);
                bool hasUntaggedLock = candidate != null && !candidate.IsTagged;
                _reticleMaterialInstance.SetColor(ReticleColorId, hasUntaggedLock ? reticleLockColor : reticleIdleColor);
            }
        }

        private void PruneExpiredFlashes()
        {
            if (_flashEndTimes.Count == 0) return;

            _expiredFlashes.Clear();
            float now = Time.time;
            foreach (var kvp in _flashEndTimes)
            {
                if (now >= kvp.Value || (kvp.Key is Object uo && uo == null))
                {
                    _expiredFlashes.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _expiredFlashes.Count; i++)
            {
                _flashEndTimes.Remove(_expiredFlashes[i]);
            }
        }

        private void PlayPing()
        {
            _pingCount++;
            if (pingAudioSource != null && tagPingClip != null)
            {
                pingAudioSource.PlayOneShot(tagPingClip);
            }
        }

        private void ClearAllVisuals()
        {
            _highlighter.ClearAll();
            _flashEndTimes.Clear();
            if (reticleRenderer != null)
            {
                reticleRenderer.enabled = false;
            }
        }

        private bool IsScannerActive()
        {
            if (GameSignals.CurrentMode != PlayerMode.Drone)
            {
                return false;
            }

            if (modeController != null && modeController.IsTransitioning)
            {
                return false;
            }

            return true;
        }

        private void GetViewRay(out Vector3 origin, out Vector3 direction)
        {
            if (playerRig != null && playerRig.Head != null)
            {
                origin = playerRig.Head.position;
                direction = playerRig.Head.forward;
                return;
            }

            if (modeController != null && modeController.CameraPoint != null)
            {
                origin = modeController.CameraPoint.position;
                direction = modeController.CameraPoint.forward;
                return;
            }

            origin = transform.position;
            direction = transform.forward;
        }

        private Vector3 GetRangeOrigin()
        {
            if (modeController != null)
            {
                return modeController.transform.position;
            }

            return transform.position;
        }

        private static Vector3 GetEnemyAimPoint(IEnemyInfo enemy, ITaggable taggable)
        {
            IReadOnlyList<Renderer> renderers = taggable.Renderers;
            if (renderers != null && renderers.Count > 0)
            {
                bool hasBounds = false;
                Bounds combined = default;
                for (int i = 0; i < renderers.Count; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    if (!hasBounds)
                    {
                        combined = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(r.bounds);
                    }
                }

                if (hasBounds)
                {
                    return combined.center;
                }
            }

            return enemy.Transform.position + Vector3.up * 0.9f;
        }

        private bool IsTagTriggerPressed()
        {
            if (OVRInput.Get(OVRInput.RawButton.RIndexTrigger) ||
                OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > 0.5f)
            {
                return true;
            }

#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
            if (allowEditorKey && (Input.GetKey(KeyCode.F) || Input.GetMouseButton(0)))
            {
                return true;
            }
#endif
            return false;
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            if (mode != PlayerMode.Drone)
            {
                ClearAllVisuals();
            }
        }

        private void HandleRunEnded(RunResult _)
        {
            ClearAllVisuals();
        }

        private void ResolveReferences()
        {
            if (modeController == null)
            {
                modeController = GetComponentInParent<DroneModeController>();
            }

            if (playerRig == null)
            {
                playerRig = FindFirstObjectByType<PlayerRigRefs>();
            }
        }
    }
}
