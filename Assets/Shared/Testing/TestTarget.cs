using System.Collections.Generic;
using UnityEngine;

namespace BlindSpot.Shared
{
    /// <summary>Test double implementing IDamageable, ITaggable, and IEnemyInfo; used by Weapons, Drone, and Audio tracks before Enemy exists.</summary>
    public class TestTarget : MonoBehaviour, IDamageable, ITaggable, IEnemyInfo
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Health")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float headshotMultiplier = 2f;
        [SerializeField] private float respawnDelay = 3f;
        [SerializeField] private bool respawnOnDeath = true;

        [Header("Tag Visuals")]
        [SerializeField] private Material taggedMaterial;
        [SerializeField] private Color taggedFallbackColor = Color.red;
        [SerializeField] private Renderer[] renderers;

        [Header("Patrol (Optional)")]
        [SerializeField] private bool enablePatrol;
        [SerializeField] private float patrolDistance = 4f;
        [SerializeField] private float patrolSpeed = 1.5f;
        [SerializeField] private Vector3 patrolAxis = Vector3.right;

        [Header("Enemy Info Flags")]
        [SerializeField] private bool isOnStairs;
        [SerializeField] private bool isFlanker;

        private Collider[] cachedColliders;
        private Material[] originalBaseMaterials;
        private MaterialPropertyBlock fallbackPropertyBlock;

        private float currentHealth;
        private bool isAlive;
        private bool isTagged;
        private bool waitingToRespawn;
        private float respawnTimer;

        private Vector3 originPosition;
        private float patrolOffset;
        private float patrolDirection = 1f;
        private Vector3 velocity;

        public Transform Transform => transform;
        public Vector3 Velocity => velocity;
        public bool IsAlive => isAlive;
        public bool IsTagged => isTagged;
        public bool IsOnStairs => isOnStairs;
        public bool IsFlanker => isFlanker;
        public float CurrentHealth => currentHealth;
        public IReadOnlyList<Renderer> Renderers => renderers;

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0)
            {
                renderers = GetComponentsInChildren<Renderer>(true);
            }

            originalBaseMaterials = new Material[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalBaseMaterials[i] = renderers[i] != null ? renderers[i].sharedMaterial : null;
            }

            cachedColliders = GetComponentsInChildren<Collider>(true);
            originPosition = transform.position;
        }

        private void OnEnable()
        {
            originPosition = transform.position;
            patrolOffset = 0f;
            patrolDirection = 1f;
            SpawnInternal();
        }

        private void OnDisable()
        {
            waitingToRespawn = false;
            velocity = Vector3.zero;
            GameSignals.Unregister(this);
        }

        private void Update()
        {
            if (waitingToRespawn)
            {
                velocity = Vector3.zero;
                respawnTimer -= Time.deltaTime;
                if (respawnTimer <= 0f)
                {
                    waitingToRespawn = false;
                    transform.position = originPosition;
                    patrolOffset = 0f;
                    patrolDirection = 1f;
                    SpawnInternal();
                }

                return;
            }

            if (!isAlive || !enablePatrol || patrolDistance <= 0f || patrolSpeed <= 0f)
            {
                velocity = Vector3.zero;
                return;
            }

            Vector3 axis = patrolAxis.sqrMagnitude > 0.0001f ? patrolAxis.normalized : Vector3.right;
            float halfDistance = patrolDistance * 0.5f;
            float step = patrolSpeed * Time.deltaTime * patrolDirection;
            patrolOffset += step;

            if (patrolOffset >= halfDistance)
            {
                patrolOffset = halfDistance;
                patrolDirection = -1f;
            }
            else if (patrolOffset <= -halfDistance)
            {
                patrolOffset = -halfDistance;
                patrolDirection = 1f;
            }

            Vector3 previousPosition = transform.position;
            Vector3 nextPosition = originPosition + axis * patrolOffset;
            transform.position = nextPosition;
            velocity = Time.deltaTime > 0f ? (nextPosition - previousPosition) / Time.deltaTime : Vector3.zero;
        }

        public void TakeHit(HitInfo hit, HitZoneType zone)
        {
            if (!isAlive)
            {
                return;
            }

            float appliedDamage = zone == HitZoneType.Head ? hit.Damage * headshotMultiplier : hit.Damage;
            Debug.Log($"[TestTarget] {name} hit on {zone} for {appliedDamage:F1} damage (base {hit.Damage:F1}, weapon {hit.Weapon}).");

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
            ApplyTaggedVisuals(true);
            GameSignals.RaiseEnemyTagged(this);
        }

        private void SpawnInternal()
        {
            currentHealth = maxHealth;
            isAlive = true;
            isTagged = false;
            waitingToRespawn = false;
            velocity = Vector3.zero;

            ApplyTaggedVisuals(false);
            SetActiveComponents(true);

            GameSignals.Register(this);
            GameSignals.RaiseEnemySpawned(this);
        }

        private void Die(HitInfo hit, HitZoneType zone)
        {
            currentHealth = 0f;
            isAlive = false;
            velocity = Vector3.zero;

            KillInfo killInfo = new KillInfo
            {
                Weapon = hit.Weapon,
                Headshot = zone == HitZoneType.Head,
                ThroughWall = hit.ThroughWall,
                WasTagged = isTagged,
                IsFlanker = isFlanker,
                Position = transform.position
            };

            GameSignals.Unregister(this);
            GameSignals.RaiseEnemyKilled(killInfo);

            SetActiveComponents(false);

            if (respawnOnDeath && respawnDelay >= 0f)
            {
                waitingToRespawn = true;
                respawnTimer = respawnDelay;
            }
        }

        private void SetActiveComponents(bool active)
        {
            if (renderers != null)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        renderers[i].enabled = active;
                    }
                }
            }

            if (cachedColliders != null)
            {
                for (int i = 0; i < cachedColliders.Length; i++)
                {
                    if (cachedColliders[i] != null)
                    {
                        cachedColliders[i].enabled = active;
                    }
                }
            }
        }

        private void ApplyTaggedVisuals(bool tagged)
        {
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                if (taggedMaterial != null)
                {
                    Material[] mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 0)
                    {
                        mats[0] = tagged ? taggedMaterial : originalBaseMaterials[i];
                        r.sharedMaterials = mats;
                    }
                }
                else
                {
                    if (fallbackPropertyBlock == null)
                    {
                        fallbackPropertyBlock = new MaterialPropertyBlock();
                    }

                    if (tagged)
                    {
                        r.GetPropertyBlock(fallbackPropertyBlock, 0);
                        fallbackPropertyBlock.SetColor(BaseColorId, taggedFallbackColor);
                        fallbackPropertyBlock.SetColor(ColorId, taggedFallbackColor);
                        r.SetPropertyBlock(fallbackPropertyBlock, 0);
                    }
                    else
                    {
                        r.SetPropertyBlock(null, 0);
                    }
                }
            }
        }
    }
}
