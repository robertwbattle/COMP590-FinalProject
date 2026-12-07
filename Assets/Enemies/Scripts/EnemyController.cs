using System;
using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Enemies
{
    /// <summary>Core enemy actor implementing IDamageable, ITaggable, and IEnemyInfo.</summary>
    public class EnemyController : MonoBehaviour, IDamageable, ITaggable, IEnemyInfo
    {
        private static bool? pendingSpawnIsFlanker;

        [Header("Health")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float headshotMultiplier = 2f;

        [Header("Death")]
        [SerializeField] private float deathDuration = 1.0f;
        [SerializeField] private float deathSinkDepth = 0.55f;
        [SerializeField] private Transform visualRoot;

        [Header("Animation (optional)")]
        [SerializeField] private Animator animator;
        private static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        private static readonly int WalkRateId = Animator.StringToHash("WalkRate");
        private static readonly int DeadId = Animator.StringToHash("Dead");

        [Header("Tagging & Visuals")]
        [SerializeField] private Renderer[] renderers;

        [Header("Enemy Info")]
        [SerializeField] private bool isFlanker;

        private Collider[] cachedColliders;
        private float currentHealth;
        private bool isAlive;
        private bool isTagged;
        private bool isRegistered;
        private bool isDying;
        private float deathElapsed;
        private Vector3 visualStartLocalPos;
        private Quaternion visualStartLocalRot;

        private Vector3 velocity;
        private bool isOnStairs;

        public event Action<EnemyController, KillInfo> Died;

        public Transform Transform => transform;
        public Vector3 Velocity => velocity;
        public bool IsAlive => isAlive;
        public bool IsTagged => isTagged;
        public bool IsOnStairs => isOnStairs;

        public bool IsFlanker
        {
            get => isFlanker;
            set => isFlanker = value;
        }

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public float HeadshotMultiplier => headshotMultiplier;
        public float DeathDuration => deathDuration;
        public IReadOnlyList<Renderer> Renderers => renderers;

        /// <summary>Sets IsFlanker for the very next EnemyController enabled during Instantiate so EnemySpawned sees the final value.</summary>
        internal static void SetNextSpawnIsFlanker(bool value)
        {
            pendingSpawnIsFlanker = value;
        }

        internal static void ClearNextSpawnIsFlanker()
        {
            pendingSpawnIsFlanker = null;
        }

        /// <summary>Allows movement components (ENM-02) to keep IEnemyInfo movement state updated.</summary>
        public void SetNavigationState(Vector3 currentVelocity, bool onStairs)
        {
            velocity = isAlive ? currentVelocity : Vector3.zero;
            isOnStairs = isAlive && onStairs;
            if (animator != null)
            {
                float speed = velocity.magnitude;
                animator.SetFloat(MoveSpeedId, speed);
                animator.SetFloat(WalkRateId, Mathf.Clamp(speed / 1.5f, 0.1f, 3f));
            }
        }

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0)
            {
                renderers = GetComponentsInChildren<Renderer>(true);
            }

            if (visualRoot == null)
            {
                Transform foundVisuals = transform.Find("Visuals");
                visualRoot = foundVisuals != null ? foundVisuals : transform;
            }

            visualStartLocalPos = visualRoot.localPosition;
            visualStartLocalRot = visualRoot.localRotation;

            cachedColliders = GetComponentsInChildren<Collider>(true);

            HitZone[] hitZones = GetComponentsInChildren<HitZone>(true);
            for (int i = 0; i < hitZones.Length; i++)
            {
                if (hitZones[i] != null && hitZones[i].Owner == null)
                {
                    hitZones[i].Owner = this;
                }
            }
        }

        private void OnEnable()
        {
            if (pendingSpawnIsFlanker.HasValue)
            {
                isFlanker = pendingSpawnIsFlanker.Value;
                pendingSpawnIsFlanker = null;
            }

            currentHealth = maxHealth;
            isAlive = true;
            isTagged = false;
            isDying = false;
            deathElapsed = 0f;
            velocity = Vector3.zero;
            isOnStairs = false;

            if (visualRoot != null)
            {
                visualRoot.localPosition = visualStartLocalPos;
                visualRoot.localRotation = visualStartLocalRot;
            }

            if (animator != null)
            {
                animator.Rebind();
                animator.SetBool(DeadId, false);
                animator.SetFloat(MoveSpeedId, 0f);
                animator.SetFloat(WalkRateId, 1f);
                animator.Update(0f);
            }

            SetCollidersEnabled(true);

            if (!isRegistered)
            {
                isRegistered = true;
                GameSignals.Register(this);
                GameSignals.RaiseEnemySpawned(this);
            }
        }

        private void OnDisable()
        {
            UnregisterIfNeeded();
            velocity = Vector3.zero;
            isOnStairs = false;
        }

        private void Update()
        {
            if (!isDying)
            {
                return;
            }

            deathElapsed += Time.deltaTime;
            float duration = Mathf.Max(0.01f, deathDuration);
            float t = Mathf.Clamp01(deathElapsed / duration);

            // An animated model owns its fall pose; keep the legacy effect for placeholder actors.
            if (visualRoot != null && animator == null)
            {
                // Fall backward over the first 45% of the death window, then sink cleanly.
                float fallT = Mathf.Clamp01(t / 0.45f);
                Quaternion fallenRot = visualStartLocalRot * Quaternion.Euler(-90f, 0f, 0f);
                visualRoot.localRotation = Quaternion.Slerp(visualStartLocalRot, fallenRot, fallT * fallT);

                float sinkT = Mathf.Clamp01((t - 0.35f) / 0.65f);
                visualRoot.localPosition = visualStartLocalPos + Vector3.down * (deathSinkDepth * sinkT);
            }

            if (deathElapsed >= duration)
            {
                isDying = false;
                Destroy(gameObject);
            }
        }

        public void TakeHit(HitInfo hit, HitZoneType zone)
        {
            if (!isAlive)
            {
                return;
            }

            float appliedDamage = zone == HitZoneType.Head
                ? hit.Damage * headshotMultiplier
                : hit.Damage;

            if (appliedDamage <= 0f)
            {
                return;
            }

            currentHealth -= appliedDamage;
            if (currentHealth <= 0f)
            {
                Die(hit, zone);
            }
        }

        public void Tag()
        {
            if (!isAlive || isTagged)
            {
                return;
            }

            isTagged = true;
            GameSignals.RaiseEnemyTagged(this);
        }

        private void Die(HitInfo hit, HitZoneType zone)
        {
            currentHealth = 0f;
            isAlive = false;
            isDying = true;
            deathElapsed = 0f;
            velocity = Vector3.zero;
            isOnStairs = false;

            if (animator != null)
            {
                animator.SetFloat(MoveSpeedId, 0f);
                animator.SetBool(DeadId, true);
            }

            SetCollidersEnabled(false);
            UnregisterIfNeeded();

            KillInfo killInfo = new KillInfo
            {
                Weapon = hit.Weapon,
                Headshot = zone == HitZoneType.Head,
                ThroughWall = hit.ThroughWall,
                WasTagged = isTagged,
                IsFlanker = isFlanker,
                Position = transform.position
            };

            GameSignals.RaiseEnemyKilled(killInfo);
            Died?.Invoke(this, killInfo);
        }

        private void UnregisterIfNeeded()
        {
            if (isRegistered)
            {
                isRegistered = false;
                GameSignals.Unregister(this);
            }
        }

        private void SetCollidersEnabled(bool enabledState)
        {
            if (cachedColliders == null)
            {
                return;
            }

            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null)
                {
                    cachedColliders[i].enabled = enabledState;
                }
            }
        }
    }
}
