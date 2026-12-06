using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Individual pooled brass shell casing ejected from the rifle bolt.
    /// Bounces on the nest floor with metallic clinks, then freezes physics once at rest
    /// so resting floor casings cost zero physics overhead and never block grabbing.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class ShellCasing : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        [Header("Clink & Rest Thresholds")]
        [SerializeField] private float minClinkSpeed = 0.35f;
        [SerializeField] private float minClinkIntervalSeconds = 0.05f;
        [SerializeField] private int maxClinksPerCasing = 4;
        [SerializeField] private float restLinearSpeed = 0.12f;
        [SerializeField] private float restAngularSpeed = 0.35f;
        [SerializeField] private float restHoldSeconds = 0.22f;
        [SerializeField] private float maxSimulationSeconds = 4.0f;
        [SerializeField] private float fallDespawnDepth = 14.0f;

        private Rigidbody rb;
        private Collider casingCollider;
        private ShellCasingPool pool;

        private bool isAtRest;
        private bool hasCollided;
        private int clinkCount;
        private float lastClinkTime;
        private float ageSeconds;
        private float lowSpeedTimer;
        private float launchOriginY;
        private ChamberState ejectedState;

        public Rigidbody Body => rb != null ? rb : (rb = GetComponent<Rigidbody>());
        public Collider CasingCollider => casingCollider != null ? casingCollider : (casingCollider = GetComponent<Collider>());
        public bool IsAtRest => isAtRest;
        public bool HasCollided => hasCollided;
        public int ClinkCount => clinkCount;
        public ChamberState EjectedState => ejectedState;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            casingCollider = GetComponent<Collider>();
            gameObject.layer = IgnoreRaycastLayer;
        }

        public void Launch(
            ShellCasingPool ownerPool,
            Vector3 position,
            Quaternion rotation,
            Vector3 linearVelocity,
            Vector3 angularVelocity,
            ChamberState chamberState)
        {
            pool = ownerPool;
            ejectedState = chamberState;
            gameObject.layer = IgnoreRaycastLayer;

            if (rb == null) rb = GetComponent<Rigidbody>();
            if (casingCollider == null) casingCollider = GetComponent<Collider>();

            isAtRest = false;
            hasCollided = false;
            clinkCount = 0;
            lastClinkTime = -10f;
            ageSeconds = 0f;
            lowSpeedTimer = 0f;
            launchOriginY = position.y;

            gameObject.SetActive(true);
            transform.SetPositionAndRotation(position, rotation);

            if (casingCollider != null)
            {
                casingCollider.enabled = true;
            }

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.detectCollisions = true;
                rb.useGravity = true;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.linearVelocity = linearVelocity;
                rb.angularVelocity = angularVelocity;
                rb.WakeUp();
            }
        }

        public void FreezeAtRest()
        {
            if (isAtRest)
            {
                return;
            }

            isAtRest = true;

            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                rb.isKinematic = true;
                rb.detectCollisions = false;
                rb.Sleep();
            }

            if (casingCollider != null)
            {
                casingCollider.enabled = false;
            }
        }

        public void DeactivateToPool()
        {
            FreezeAtRest();
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void FixedUpdate()
        {
            if (isAtRest || rb == null)
            {
                return;
            }

            ageSeconds += Time.fixedDeltaTime;

            if (transform.position.y < launchOriginY - fallDespawnDepth)
            {
                FreezeAtRest();
                return;
            }

            if (rb.IsSleeping())
            {
                FreezeAtRest();
                return;
            }

            float linSqr = restLinearSpeed * restLinearSpeed;
            float angSqr = restAngularSpeed * restAngularSpeed;
            if (hasCollided && rb.linearVelocity.sqrMagnitude <= linSqr && rb.angularVelocity.sqrMagnitude <= angSqr)
            {
                lowSpeedTimer += Time.fixedDeltaTime;
                if (lowSpeedTimer >= restHoldSeconds)
                {
                    FreezeAtRest();
                    return;
                }
            }
            else
            {
                lowSpeedTimer = 0f;
            }

            if (ageSeconds >= maxSimulationSeconds)
            {
                FreezeAtRest();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isAtRest)
            {
                return;
            }

            hasCollided = true;
            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < minClinkSpeed || clinkCount >= maxClinksPerCasing)
            {
                return;
            }

            if (Time.time - lastClinkTime < minClinkIntervalSeconds)
            {
                return;
            }

            clinkCount++;
            lastClinkTime = Time.time;

            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            if (pool != null)
            {
                pool.PlayClinkAt(point, impactSpeed);
            }
        }
    }
}
