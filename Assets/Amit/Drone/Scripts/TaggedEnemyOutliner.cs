using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Tower-mode through-wall outlines for tagged enemies (DRN-05).
    /// Reuses ThroughWallHighlighter and BlindSpot/ThroughWallSilhouette from DRN-04 with a
    /// distinct cool-cyan material scaled for 150 m readability on both the main camera and
    /// the rifle scope camera.
    /// </summary>
    public class TaggedEnemyOutliner : MonoBehaviour
    {
        [Header("Visuals")]
        [SerializeField] private Material taggedOutlineMaterial;

        [Header("References (auto-resolved if unassigned)")]
        [SerializeField] private DroneModeController modeController;

        private readonly ThroughWallHighlighter _highlighter = new ThroughWallHighlighter("_TaggedOutline");
        private readonly HashSet<ITaggable> _activeTaggedSet = new HashSet<ITaggable>();
        private readonly HashSet<ITaggable> _clearedAfterRunEnd = new HashSet<ITaggable>();

        public ThroughWallHighlighter Highlighter => _highlighter;
        public Material TaggedOutlineMaterial => taggedOutlineMaterial;
        public int ActiveOutlineCount => _highlighter.ActiveTargetCount;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.EnemyTagged += HandleEnemyTagged;
            GameSignals.EnemyKilled += HandleEnemyKilled;
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
            RefreshOutlines();
        }

        private void OnDisable()
        {
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.EnemyTagged -= HandleEnemyTagged;
            GameSignals.EnemyKilled -= HandleEnemyKilled;
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
            _highlighter.ClearAll();
        }

        private void OnDestroy()
        {
            _highlighter.Dispose();
        }

        private void LateUpdate()
        {
            RefreshOutlines();
        }

        /// <summary>Injects explicit references for deterministic tests or scene tools.</summary>
        public void SetReferences(DroneModeController mode, Material outlineMaterial = null)
        {
            modeController = mode;
            if (outlineMaterial != null)
            {
                taggedOutlineMaterial = outlineMaterial;
            }
        }

        /// <summary>Returns true if target currently has an active through-wall tower outline.</summary>
        public bool HasOutline(ITaggable target)
        {
            return _highlighter.HasActiveHighlight(target);
        }

        /// <summary>Synchronizes tower-mode outlines against GameSignals.ActiveEnemies.</summary>
        public void RefreshOutlines()
        {
            if (!IsOutlinerActive() || taggedOutlineMaterial == null)
            {
                _highlighter.ClearAll();
                return;
            }

            _activeTaggedSet.Clear();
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

                if (!taggable.IsTagged)
                {
                    _clearedAfterRunEnd.Remove(taggable);
                    continue;
                }

                if (_clearedAfterRunEnd.Contains(taggable))
                {
                    continue;
                }

                _activeTaggedSet.Add(taggable);
                _highlighter.SetHighlight(taggable, taggedOutlineMaterial);
            }

            _highlighter.ClearExcept(_activeTaggedSet);
        }

        private bool IsOutlinerActive()
        {
            return GameSignals.CurrentMode == PlayerMode.Tower;
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            if (mode != PlayerMode.Tower)
            {
                _highlighter.ClearAll();
            }
            else
            {
                RefreshOutlines();
            }
        }

        private void HandleEnemyTagged(ITaggable target)
        {
            if (target == null)
            {
                return;
            }

            _clearedAfterRunEnd.Remove(target);
            if (IsOutlinerActive() && taggedOutlineMaterial != null)
            {
                if (!(target is IEnemyInfo info) || info.IsAlive)
                {
                    _highlighter.SetHighlight(target, taggedOutlineMaterial);
                }
            }
        }

        private void HandleEnemyKilled(KillInfo _)
        {
            RefreshOutlines();
        }

        private void HandleRunStarted()
        {
            _clearedAfterRunEnd.Clear();
            RefreshOutlines();
        }

        private void HandleRunEnded(RunResult _)
        {
            IReadOnlyList<IEnemyInfo> enemies = GameSignals.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] is ITaggable taggable && taggable.IsTagged)
                {
                    _clearedAfterRunEnd.Add(taggable);
                }
            }

            _highlighter.ClearAll();
        }

        private void ResolveReferences()
        {
            if (modeController == null)
            {
                modeController = GetComponentInParent<DroneModeController>();
            }
        }
    }
}
