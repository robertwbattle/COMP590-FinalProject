using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// Pools brass shell casings ejected by RifleAction, caps active floor casings (default 20)
    /// by recycling the oldest, routes pitch-varied bounce clinks to the Weapons mixer group,
    /// and clears all floor casings on GameSignals.RunStarted.
    /// </summary>
    public class ShellCasingPool : MonoBehaviour
    {
        [Header("Pooling")]
        [SerializeField] private ShellCasing casingPrefab;
        [SerializeField] private int maxFloorCasings = 20;

        [Header("Ejection Kinematics")]
        [SerializeField] private float ejectRightSpeedMin = 1.35f;
        [SerializeField] private float ejectRightSpeedMax = 1.85f;
        [SerializeField] private float ejectUpSpeedMin = 0.95f;
        [SerializeField] private float ejectUpSpeedMax = 1.35f;
        [SerializeField] private float ejectBackSpeedMin = 0.15f;
        [SerializeField] private float ejectBackSpeedMax = 0.45f;
        [SerializeField] private float spinSpeedMin = 12f;
        [SerializeField] private float spinSpeedMax = 22f;

        [Header("Clink Audio (Weapons Group)")]
        [SerializeField] private AudioMixerGroup weaponsMixerGroup;
        [SerializeField] private AudioClip clinkClip;
        [SerializeField] private int clinkVoiceCount = 3;
        [SerializeField] private float minClinkPitch = 0.88f;
        [SerializeField] private float maxClinkPitch = 1.18f;
        [SerializeField] private float minClinkVolume = 0.28f;
        [SerializeField] private float maxClinkVolume = 0.72f;

        private readonly List<ShellCasing> activeCasings = new List<ShellCasing>();
        private readonly Stack<ShellCasing> inactivePool = new Stack<ShellCasing>();
        private readonly List<AudioSource> clinkVoices = new List<AudioSource>();

        private Transform poolContainer;
        private Transform audioContainer;
        private Collider[] rifleColliders;
        private int nextClinkVoiceIndex;
        private bool isBound;

        public int MaxFloorCasings => Mathf.Max(1, maxFloorCasings);
        public int ActiveCasingCount
        {
            get
            {
                PruneDestroyedEntries();
                return activeCasings.Count;
            }
        }

        public IReadOnlyList<ShellCasing> ActiveCasings
        {
            get
            {
                PruneDestroyedEntries();
                return activeCasings;
            }
        }

        public int TotalInstantiatedCount
        {
            get
            {
                PruneDestroyedEntries();
                return activeCasings.Count + inactivePool.Count;
            }
        }

        public int TotalEjectedCount { get; private set; }
        public int SpentEjectedCount { get; private set; }
        public int RecycledCount { get; private set; }
        public int TotalClinksPlayed { get; private set; }
        public float LastClinkPitch { get; private set; }
        public AudioMixerGroup WeaponsMixerGroup => weaponsMixerGroup;
        public AudioClip ClinkClip => clinkClip;

        private void Awake()
        {
            CacheRifleColliders();
        }

        private void OnEnable()
        {
            if (!isBound)
            {
                isBound = true;
                GameSignals.RunStarted += HandleRunStarted;
            }
        }

        private void OnDisable()
        {
            if (isBound)
            {
                isBound = false;
                GameSignals.RunStarted -= HandleRunStarted;
            }
        }

        private void OnDestroy()
        {
            if (poolContainer != null)
            {
                Destroy(poolContainer.gameObject);
                poolContainer = null;
            }

            if (audioContainer != null)
            {
                Destroy(audioContainer.gameObject);
                audioContainer = null;
            }

            activeCasings.Clear();
            inactivePool.Clear();
            clinkVoices.Clear();
        }

        /// <summary>Ejects one pooled brass casing from the given ejection port.</summary>
        public ShellCasing Eject(Transform ejectionPort, ChamberState chamberState)
        {
            if (casingPrefab == null || ejectionPort == null)
            {
                return null;
            }

            EnsureContainers();
            PruneDestroyedEntries();

            int cap = MaxFloorCasings;
            ShellCasing casing = null;

            if (activeCasings.Count >= cap)
            {
                casing = activeCasings[0];
                activeCasings.RemoveAt(0);
                RecycledCount++;
            }
            else if (inactivePool.Count > 0)
            {
                casing = inactivePool.Pop();
            }
            else
            {
                casing = Instantiate(casingPrefab, poolContainer);
                IgnoreRifleCollisions(casing);
            }

            if (casing == null)
            {
                casing = Instantiate(casingPrefab, poolContainer);
                IgnoreRifleCollisions(casing);
            }

            casing.gameObject.name = chamberState == ChamberState.Spent ? "SpentCase" : "LiveRound";

            Vector3 velocity =
                ejectionPort.right * Random.Range(ejectRightSpeedMin, ejectRightSpeedMax)
                + ejectionPort.up * Random.Range(ejectUpSpeedMin, ejectUpSpeedMax)
                - ejectionPort.forward * Random.Range(ejectBackSpeedMin, ejectBackSpeedMax);

            Vector3 spinAxis = Random.onUnitSphere;
            if (spinAxis.sqrMagnitude < 0.001f)
            {
                spinAxis = Vector3.right;
            }

            Vector3 angularVelocity = spinAxis * Random.Range(spinSpeedMin, spinSpeedMax);

            casing.Launch(
                this,
                ejectionPort.position,
                ejectionPort.rotation,
                velocity,
                angularVelocity,
                chamberState);

            activeCasings.Add(casing);
            TotalEjectedCount++;
            if (chamberState == ChamberState.Spent)
            {
                SpentEjectedCount++;
            }

            return casing;
        }

        /// <summary>Plays a pitch-varied metallic clink at the bounce contact point routed to the Weapons mixer group.</summary>
        public void PlayClinkAt(Vector3 worldPosition, float impactSpeed)
        {
            if (clinkClip == null)
            {
                return;
            }

            EnsureClinkVoices();
            if (clinkVoices.Count == 0)
            {
                return;
            }

            AudioSource voice = clinkVoices[nextClinkVoiceIndex];
            nextClinkVoiceIndex = (nextClinkVoiceIndex + 1) % clinkVoices.Count;
            if (voice == null)
            {
                return;
            }

            voice.transform.position = worldPosition;
            float pitch = Random.Range(minClinkPitch, maxClinkPitch);
            float t = Mathf.InverseLerp(0.35f, 3.2f, impactSpeed);
            float volume = Mathf.Lerp(minClinkVolume, maxClinkVolume, t);

            voice.pitch = pitch;
            voice.PlayOneShot(clinkClip, volume);

            LastClinkPitch = pitch;
            TotalClinksPlayed++;
        }

        /// <summary>Deactivates and returns all active floor casings to the pool.</summary>
        public void ClearAllCasings()
        {
            PruneDestroyedEntries();

            for (int i = 0; i < activeCasings.Count; i++)
            {
                ShellCasing casing = activeCasings[i];
                if (casing != null)
                {
                    casing.DeactivateToPool();
                    inactivePool.Push(casing);
                }
            }

            activeCasings.Clear();

            for (int i = 0; i < clinkVoices.Count; i++)
            {
                if (clinkVoices[i] != null)
                {
                    clinkVoices[i].Stop();
                }
            }
        }

        private void HandleRunStarted()
        {
            ClearAllCasings();
        }

        private void EnsureContainers()
        {
            if (poolContainer == null)
            {
                GameObject go = new GameObject("RifleShellCasingsPool");
                poolContainer = go.transform;
            }
        }

        private void EnsureClinkVoices()
        {
            if (clinkVoices.Count > 0)
            {
                return;
            }

            if (audioContainer == null)
            {
                GameObject go = new GameObject("RifleShellClinkVoices");
                audioContainer = go.transform;
            }

            int count = Mathf.Clamp(clinkVoiceCount, 1, 6);
            for (int i = 0; i < count; i++)
            {
                GameObject voiceGo = new GameObject("CasingClinkVoice_" + i);
                voiceGo.transform.SetParent(audioContainer, false);

                AudioSource src = voiceGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 0.4f;
                src.maxDistance = 6.5f;
                src.dopplerLevel = 0f;
                src.priority = 160;
                if (weaponsMixerGroup != null)
                {
                    src.outputAudioMixerGroup = weaponsMixerGroup;
                }

                clinkVoices.Add(src);
            }
        }

        private void CacheRifleColliders()
        {
            rifleColliders = GetComponentsInChildren<Collider>(true);
        }

        private void IgnoreRifleCollisions(ShellCasing casing)
        {
            if (casing == null || casing.CasingCollider == null)
            {
                return;
            }

            if (rifleColliders == null || rifleColliders.Length == 0)
            {
                CacheRifleColliders();
            }

            if (rifleColliders == null)
            {
                return;
            }

            Collider casingCol = casing.CasingCollider;
            for (int i = 0; i < rifleColliders.Length; i++)
            {
                Collider rifleCol = rifleColliders[i];
                if (rifleCol != null && rifleCol != casingCol)
                {
                    Physics.IgnoreCollision(casingCol, rifleCol, true);
                }
            }
        }

        private void PruneDestroyedEntries()
        {
            for (int i = activeCasings.Count - 1; i >= 0; i--)
            {
                if (activeCasings[i] == null)
                {
                    activeCasings.RemoveAt(i);
                }
            }

            if (inactivePool.Count > 0)
            {
                bool hasNull = false;
                foreach (ShellCasing item in inactivePool)
                {
                    if (item == null)
                    {
                        hasNull = true;
                        break;
                    }
                }

                if (hasNull)
                {
                    List<ShellCasing> live = new List<ShellCasing>(inactivePool.Count);
                    while (inactivePool.Count > 0)
                    {
                        ShellCasing item = inactivePool.Pop();
                        if (item != null)
                        {
                            live.Add(item);
                        }
                    }

                    for (int i = live.Count - 1; i >= 0; i--)
                    {
                        inactivePool.Push(live[i]);
                    }
                }
            }
        }
    }
}
