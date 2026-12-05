using System;
using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Tutorial
{
    /// <summary>
    /// Ready-state practice target implementing IDamageable, ITaggable, and IEnemyInfo.
    /// Registers in GameSignals.ActiveEnemies while active in RunState.Ready so DroneScanner
    /// (DRN-04) and TaggedEnemyOutliner (DRN-05) work seamlessly, but NEVER raises EnemyKilled
    /// or EnemySpawned so practice hits grant zero score, zero wave changes, and zero flankers.
    /// </summary>
    public class PracticeTarget : MonoBehaviour, IDamageable, ITaggable, IEnemyInfo
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Practice Settings")]
        [SerializeField] private bool isHiddenBuildingTarget;
        [SerializeField] private float respawnDelaySeconds = 2.2f;
        [SerializeField] private float hitFlashSeconds = 0.22f;
        [SerializeField] private Color hitFlashColor = new Color(1.0f, 0.72f, 0.20f, 1f);
        [SerializeField] private Color taggedTintColor = new Color(1.0f, 0.32f, 0.18f, 1f);

        [Header("Visuals & Audio")]
        [SerializeField] private Renderer[] targetRenderers;
        [SerializeField] private AudioSource hitAudioSource;
        [SerializeField] private AudioClip hitClangClip;

        private Collider[] cachedColliders;
        private MaterialPropertyBlock propBlock;
        private bool isAlive;
        private bool isTagged;
        private bool isRegistered;
        private bool waitingToRespawn;
        private float respawnTimer;
        private float hitFlashTimer;
        private int hitCount;

        public event Action<PracticeTarget, HitInfo, HitZoneType> HitReceived;
        public event Action<PracticeTarget> TargetTagged;

        public bool IsHiddenBuildingTarget => isHiddenBuildingTarget;
        public Transform Transform => transform;
        public Vector3 Velocity => Vector3.zero;
        public bool IsAlive => isAlive;
        public bool IsTagged => isTagged;
        public bool IsOnStairs => false;
        public bool IsFlanker => false;
        public int HitCount => hitCount;
        public IReadOnlyList<Renderer> Renderers => targetRenderers;

        private void Awake()
        {
            CacheParts();
        }

        private void OnEnable()
        {
            CacheParts();
            ResetAndActivate();
        }

        private void OnDisable()
        {
            UnregisterAndDeactivate();
        }

        private void Update()
        {
            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= Time.deltaTime;
                if (hitFlashTimer <= 0f)
                {
                    RefreshVisualTint();
                }
            }

            if (waitingToRespawn)
            {
                respawnTimer -= Time.deltaTime;
                if (respawnTimer <= 0f)
                {
                    waitingToRespawn = false;
                    ResetAndActivate();
                }
            }
        }

        public void ResetAndActivate()
        {
            CacheParts();
            isAlive = true;
            waitingToRespawn = false;
            respawnTimer = 0f;
            hitFlashTimer = 0f;

            SetComponentsEnabled(true);
            RefreshVisualTint();

            if (!isRegistered)
            {
                isRegistered = true;
                GameSignals.Register(this);
            }
        }

        public void UnregisterAndDeactivate()
        {
            isAlive = false;
            isTagged = false;
            waitingToRespawn = false;
            respawnTimer = 0f;
            hitFlashTimer = 0f;

            if (isRegistered)
            {
                isRegistered = false;
                GameSignals.Unregister(this);
            }

            if (hitAudioSource != null)
            {
                hitAudioSource.Stop();
            }

            ClearTint();
        }

        public void TakeHit(HitInfo hit, HitZoneType zone)
        {
            if (!isAlive)
            {
                return;
            }

            hitCount++;
            hitFlashTimer = hitFlashSeconds;
            ApplyTint(hitFlashColor);

            if (hitAudioSource != null && hitClangClip != null)
            {
                hitAudioSource.pitch = zone == HitZoneType.Head ? 1.18f : 0.96f;
                hitAudioSource.PlayOneShot(hitClangClip, 0.85f);
            }

            // Knock target down briefly without raising GameSignals.EnemyKilled
            isAlive = false;
            if (isRegistered)
            {
                isRegistered = false;
                GameSignals.Unregister(this);
            }

            SetComponentsEnabled(false);
            waitingToRespawn = true;
            respawnTimer = Mathf.Max(0.25f, respawnDelaySeconds);

            HitReceived?.Invoke(this, hit, zone);
        }

        public void Tag()
        {
            if (!isAlive || isTagged)
            {
                return;
            }

            isTagged = true;
            RefreshVisualTint();
            GameSignals.RaiseEnemyTagged(this);
            TargetTagged?.Invoke(this);
        }

        private void CacheParts()
        {
            if (targetRenderers == null || targetRenderers.Length == 0)
            {
                targetRenderers = GetComponentsInChildren<Renderer>(true);
            }

            if (cachedColliders == null || cachedColliders.Length == 0)
            {
                cachedColliders = GetComponentsInChildren<Collider>(true);
            }

            if (propBlock == null)
            {
                propBlock = new MaterialPropertyBlock();
            }
        }

        private void SetComponentsEnabled(bool enabledState)
        {
            if (targetRenderers != null)
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i] != null)
                    {
                        targetRenderers[i].enabled = enabledState;
                    }
                }
            }

            if (cachedColliders != null)
            {
                for (int i = 0; i < cachedColliders.Length; i++)
                {
                    if (cachedColliders[i] != null)
                    {
                        cachedColliders[i].enabled = enabledState;
                    }
                }
            }
        }

        private void RefreshVisualTint()
        {
            if (isTagged)
            {
                ApplyTint(taggedTintColor);
            }
            else
            {
                ClearTint();
            }
        }

        private void ApplyTint(Color color)
        {
            if (targetRenderers == null || propBlock == null)
            {
                return;
            }

            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propBlock, 0);
                propBlock.SetColor(BaseColorId, color);
                propBlock.SetColor(ColorId, color);
                r.SetPropertyBlock(propBlock, 0);
            }
        }

        private void ClearTint()
        {
            if (targetRenderers == null)
            {
                return;
            }

            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null)
                {
                    targetRenderers[i].SetPropertyBlock(null, 0);
                }
            }
        }
    }
}
