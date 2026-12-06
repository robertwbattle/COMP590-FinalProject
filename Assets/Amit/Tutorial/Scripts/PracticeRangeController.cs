using System.Collections.Generic;
using BlindSpot.Shared;
using BlindSpot.Weapons;
using UnityEngine;

namespace BlindSpot.Tutorial
{
    /// <summary>
    /// Manages Ready-state practice targets and short world-space tutorial hints (POL-04).
    /// Active while RunState == Ready; clears every target and hint immediately on RunStarted
    /// (and unregisters targets from GameSignals.ActiveEnemies). Because the normal run flow
    /// restarts directly from GameOver -> Playing without re-entering Ready, practice targets
    /// stay cleared on restarts unless RunState explicitly returns to Ready.
    /// </summary>
    public class PracticeRangeController : MonoBehaviour
    {
        [Header("Roots")]
        [SerializeField] private GameObject targetsRoot;
        [SerializeField] private GameObject hintsRoot;
        [SerializeField] private PracticeTarget[] practiceTargets;

        [Header("World-Space Step Hints (Disappear Once Done)")]
        [SerializeField] private GameObject gripRifleHint;
        [SerializeField] private GameObject workBoltHint;
        [SerializeField] private GameObject flyDroneHint;
        [SerializeField] private GameObject tagTargetHint;

        [Header("Optional References (Auto-Resolved If Unassigned)")]
        [SerializeField] private MountedRifle rifle;
        [SerializeField] private RifleAction rifleAction;

        private bool isPracticeActive;
        private bool isBound;
        private bool gripStepDone;
        private bool boltStepDone;
        private bool droneStepDone;
        private bool tagStepDone;
        private float nextResolveTime;
        private RifleAction boundRifleAction;

        public bool IsPracticeActive => isPracticeActive;
        public bool GripStepDone => gripStepDone;
        public bool BoltStepDone => boltStepDone;
        public bool DroneStepDone => droneStepDone;
        public bool TagStepDone => tagStepDone;
        public IReadOnlyList<PracticeTarget> PracticeTargets => practiceTargets;
        public GameObject GripRifleHint => gripRifleHint;
        public GameObject WorkBoltHint => workBoltHint;
        public GameObject FlyDroneHint => flyDroneHint;
        public GameObject TagTargetHint => tagTargetHint;

        private void Awake()
        {
            if (practiceTargets == null || practiceTargets.Length == 0)
            {
                practiceTargets = GetComponentsInChildren<PracticeTarget>(true);
            }
        }

        private void OnEnable()
        {
            ResolveRifleReferences();
            BindSignals();
            SyncToRunState(GameSignals.RunState);
        }

        private void OnDisable()
        {
            UnbindSignals();
            DeactivatePracticeRange();
        }

        private void Update()
        {
            if (GameSignals.RunState == RunState.Ready && !isPracticeActive)
            {
                ActivatePracticeRange();
            }
            else if (GameSignals.RunState != RunState.Ready && isPracticeActive)
            {
                DeactivatePracticeRange();
            }

            if (!isPracticeActive)
            {
                return;
            }

            if ((rifle == null || rifleAction == null) && Time.unscaledTime >= nextResolveTime)
            {
                nextResolveTime = Time.unscaledTime + 0.5f;
                ResolveRifleReferences();
                BindRifleAction();
            }

            if (!gripStepDone && rifle != null && rifle.Grip != null && rifle.ForeEnd != null)
            {
                if (rifle.Grip.IsHeld && rifle.ForeEnd.IsHeld)
                {
                    MarkGripStepDone();
                }
            }

            if (!droneStepDone && GameSignals.CurrentMode == PlayerMode.Drone)
            {
                MarkDroneStepDone();
            }
        }

        public void SetRifleReferences(MountedRifle mountedRifle, RifleAction action)
        {
            rifle = mountedRifle;
            rifleAction = action;
            BindRifleAction();
        }

        public void MarkGripStepDone()
        {
            if (gripStepDone) return;
            gripStepDone = true;
            RefreshHintVisibility();
        }

        public void MarkBoltStepDone()
        {
            if (boltStepDone) return;
            boltStepDone = true;
            RefreshHintVisibility();
        }

        public void MarkDroneStepDone()
        {
            if (droneStepDone) return;
            droneStepDone = true;
            RefreshHintVisibility();
        }

        public void MarkTagStepDone()
        {
            if (tagStepDone) return;
            tagStepDone = true;
            RefreshHintVisibility();
        }

        public void SyncToRunState(RunState state)
        {
            if (state == RunState.Ready)
            {
                ActivatePracticeRange();
            }
            else
            {
                DeactivatePracticeRange();
            }
        }

        private void ActivatePracticeRange()
        {
            isPracticeActive = true;
            gripStepDone = false;
            boltStepDone = false;
            droneStepDone = false;
            tagStepDone = false;

            if (targetsRoot != null)
            {
                targetsRoot.SetActive(true);
            }

            if (practiceTargets != null)
            {
                for (int i = 0; i < practiceTargets.Length; i++)
                {
                    PracticeTarget t = practiceTargets[i];
                    if (t != null)
                    {
                        t.gameObject.SetActive(true);
                        t.ResetAndActivate();
                    }
                }
            }

            if (hintsRoot != null)
            {
                hintsRoot.SetActive(true);
            }

            RefreshHintVisibility();
        }

        private void DeactivatePracticeRange()
        {
            isPracticeActive = false;

            if (practiceTargets != null)
            {
                for (int i = 0; i < practiceTargets.Length; i++)
                {
                    PracticeTarget t = practiceTargets[i];
                    if (t != null)
                    {
                        t.UnregisterAndDeactivate();
                        t.gameObject.SetActive(false);
                    }
                }
            }

            if (targetsRoot != null)
            {
                targetsRoot.SetActive(false);
            }

            if (hintsRoot != null)
            {
                hintsRoot.SetActive(false);
            }

            SetHintActive(gripRifleHint, false);
            SetHintActive(workBoltHint, false);
            SetHintActive(flyDroneHint, false);
            SetHintActive(tagTargetHint, false);
        }

        private void RefreshHintVisibility()
        {
            SetHintActive(gripRifleHint, isPracticeActive && !gripStepDone);
            SetHintActive(workBoltHint, isPracticeActive && !boltStepDone);
            SetHintActive(flyDroneHint, isPracticeActive && !droneStepDone);
            SetHintActive(tagTargetHint, isPracticeActive && !tagStepDone);
        }

        private static void SetHintActive(GameObject hint, bool active)
        {
            if (hint != null && hint.activeSelf != active)
            {
                hint.SetActive(active);
            }
        }

        private void BindSignals()
        {
            if (isBound)
            {
                return;
            }

            isBound = true;
            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.ModeChanged += HandleModeChanged;
            GameSignals.EnemyTagged += HandleEnemyTagged;

            if (practiceTargets != null)
            {
                for (int i = 0; i < practiceTargets.Length; i++)
                {
                    if (practiceTargets[i] != null)
                    {
                        practiceTargets[i].HitReceived += HandlePracticeHit;
                        practiceTargets[i].TargetTagged += HandlePracticeTargetTagged;
                    }
                }
            }

            BindRifleAction();
        }

        private void UnbindSignals()
        {
            if (!isBound)
            {
                return;
            }

            isBound = false;
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.ModeChanged -= HandleModeChanged;
            GameSignals.EnemyTagged -= HandleEnemyTagged;

            if (practiceTargets != null)
            {
                for (int i = 0; i < practiceTargets.Length; i++)
                {
                    if (practiceTargets[i] != null)
                    {
                        practiceTargets[i].HitReceived -= HandlePracticeHit;
                        practiceTargets[i].TargetTagged -= HandlePracticeTargetTagged;
                    }
                }
            }

            UnbindRifleAction();
        }

        private void BindRifleAction()
        {
            if (boundRifleAction == rifleAction)
            {
                return;
            }

            UnbindRifleAction();
            boundRifleAction = rifleAction;
            if (boundRifleAction != null)
            {
                boundRifleAction.BoltClosed += HandleBoltClosed;
            }
        }

        private void UnbindRifleAction()
        {
            if (boundRifleAction != null)
            {
                boundRifleAction.BoltClosed -= HandleBoltClosed;
                boundRifleAction = null;
            }
        }

        private void ResolveRifleReferences()
        {
            if (rifle == null)
            {
                rifle = FindFirstObjectByType<MountedRifle>();
            }

            if (rifleAction == null)
            {
                rifleAction = rifle != null
                    ? rifle.GetComponent<RifleAction>()
                    : FindFirstObjectByType<RifleAction>();
            }
        }

        private void HandleRunStarted()
        {
            DeactivatePracticeRange();
        }

        private void HandleModeChanged(PlayerMode mode)
        {
            if (isPracticeActive && mode == PlayerMode.Drone)
            {
                MarkDroneStepDone();
            }
        }

        private void HandleBoltClosed()
        {
            if (isPracticeActive)
            {
                MarkBoltStepDone();
            }
        }

        private void HandlePracticeHit(PracticeTarget target, HitInfo hit, HitZoneType zone)
        {
            if (isPracticeActive)
            {
                MarkGripStepDone();
            }
        }

        private void HandlePracticeTargetTagged(PracticeTarget target)
        {
            if (isPracticeActive)
            {
                MarkTagStepDone();
            }
        }

        private void HandleEnemyTagged(ITaggable tagged)
        {
            if (isPracticeActive && tagged is PracticeTarget)
            {
                MarkTagStepDone();
            }
        }
    }
}
