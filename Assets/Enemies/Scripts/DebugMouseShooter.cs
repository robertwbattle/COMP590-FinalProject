using BlindSpot.Shared;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BlindSpot.Enemies
{
    /// <summary>Click-to-shoot debug shooter for EnemySandbox so Enemy hit zones, damage, death, and tagging can be verified without the VR rifle.</summary>
    public class DebugMouseShooter : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float shotDamage = 50f;
        [SerializeField] private WeaponType weaponType = WeaponType.Rifle;
        [SerializeField] private bool throughWall;
        [SerializeField] private float maxRange = 200f;
        [SerializeField] private LayerMask hitMask = ~0;

        private string lastEvent = "LMB: Shoot | RMB: Tag | [1] 50 dmg | [2] 100 dmg | [R] Rifle | [S] Sidearm | [W] ThroughWall";

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }
        }

        private void OnEnable()
        {
            GameSignals.EnemyKilled += OnEnemyKilled;
            GameSignals.EnemyTagged += OnEnemyTagged;
        }

        private void OnDisable()
        {
            GameSignals.EnemyKilled -= OnEnemyKilled;
            GameSignals.EnemyTagged -= OnEnemyTagged;
        }

        private void Update()
        {
            HandleHotkeys();

            if (WasPrimaryClickPressed())
            {
                FireRay(isTagAction: false);
            }
            else if (WasSecondaryClickPressed())
            {
                FireRay(isTagAction: true);
            }
        }

        private void FireRay(bool isTagAction)
        {
            if (targetCamera == null)
            {
                return;
            }

            Ray ray = targetCamera.ScreenPointToRay(GetPointerPosition());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Collide))
            {
                lastEvent = "Missed.";
                return;
            }

            if (isTagAction)
            {
                ITaggable taggable = hit.collider.GetComponentInParent<ITaggable>();
                if (taggable != null)
                {
                    taggable.Tag();
                }

                return;
            }

            HitZone hitZone = hit.collider.GetComponent<HitZone>();
            if (hitZone != null && hitZone.Owner != null)
            {
                HitInfo info = new HitInfo
                {
                    Damage = shotDamage,
                    Weapon = weaponType,
                    ThroughWall = throughWall,
                    Point = hit.point,
                    Direction = ray.direction
                };

                hitZone.Owner.TakeHit(info, hitZone.Zone);
                lastEvent = $"Hit {hit.collider.name} ({hitZone.Zone}) for {shotDamage:F0} base dmg ({weaponType}, wall={throughWall})";
            }
            else
            {
                lastEvent = $"Hit non-HitZone collider: {hit.collider.name}";
            }
        }

        private void OnEnemyKilled(KillInfo info)
        {
            lastEvent = $"KILLED: weapon={info.Weapon}, head={info.Headshot}, wall={info.ThroughWall}, tagged={info.WasTagged}, flanker={info.IsFlanker}";
        }

        private void OnEnemyTagged(ITaggable target)
        {
            lastEvent = $"TAGGED: {(target as Component)?.name ?? "target"}";
        }

        private void HandleHotkeys()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame) shotDamage = 50f;
            if (kb.digit2Key.wasPressedThisFrame) shotDamage = 100f;
            if (kb.rKey.wasPressedThisFrame) weaponType = WeaponType.Rifle;
            if (kb.sKey.wasPressedThisFrame) weaponType = WeaponType.Sidearm;
            if (kb.wKey.wasPressedThisFrame) throughWall = !throughWall;
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) shotDamage = 50f;
            if (Input.GetKeyDown(KeyCode.Alpha2)) shotDamage = 100f;
            if (Input.GetKeyDown(KeyCode.R)) weaponType = WeaponType.Rifle;
            if (Input.GetKeyDown(KeyCode.S)) weaponType = WeaponType.Sidearm;
            if (Input.GetKeyDown(KeyCode.W)) throughWall = !throughWall;
#endif
        }

        private static bool WasPrimaryClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        private static bool WasSecondaryClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(1);
#endif
        }

        private static Vector2 GetPointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(12, 12, 620, 74), "Enemy Sandbox Debug Shooter");
            GUI.Label(new Rect(24, 34, 600, 22),
                $"ActiveEnemies: {GameSignals.ActiveEnemies.Count} | Damage: {shotDamage:F0} | Weapon: {weaponType} | ThroughWall: {throughWall}");
            GUI.Label(new Rect(24, 56, 600, 22), lastEvent);
        }
    }
}
