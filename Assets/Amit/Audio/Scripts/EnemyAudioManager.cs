using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio
{
    /// <summary>
    /// Child prefab controller inside Presence.prefab (AUD-01).
    /// Listens to GameSignals.EnemySpawned / EnemyKilled / ActiveEnemies, assigns up to
    /// 8 Meta XR Audio HRTF-spatialized 3D voices to the closest alive enemies relative
    /// to the tower listener, drives velocity-scaled footsteps (with echoing wood creaks
    /// on stairs) audible out to ~40 m, and plays randomized short voice barks within 30 m.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyAudioManager : MonoBehaviour
    {
        public const int HardMaxVoices = 8;
        private const float NestEyeHeight = 1.6f;

        [Header("Mixer & Voice Cap")]
        [SerializeField] private AudioMixerGroup enemiesGroup;
        [SerializeField, Range(1, HardMaxVoices)] private int maxSimultaneousVoices = HardMaxVoices;
        [SerializeField] private List<EnemyAudioEmitter> voicePool = new List<EnemyAudioEmitter>();

        [Header("Footstep Clips (Ground vs Stairs)")]
        [SerializeField] private AudioClip[] groundFootstepClips;
        [SerializeField] private AudioClip[] stairFootstepClips;
        [SerializeField] private AudioClip[] stairCreakClips;

        [Header("Voice Bark Clips")]
        [SerializeField] private AudioClip[] voiceBarkClips;

        [Header("Footstep Tuning")]
        [SerializeField] private float groundStrideMeters = 1.15f;
        [SerializeField] private float stairStrideMeters = 0.72f;
        [SerializeField] private float minStepSpeed = 0.15f;
        [SerializeField, Range(0f, 1f)] private float groundFootstepVolume = 0.92f;
        [SerializeField, Range(0f, 1f)] private float stairFootstepVolume = 1.0f;
        [SerializeField, Range(0f, 1f)] private float stairCreakVolume = 0.65f;

        [Header("Voice Bark Tuning")]
        [SerializeField] private float minBarkIntervalSeconds = 5f;
        [SerializeField] private float maxBarkIntervalSeconds = 12f;
        [SerializeField] private float barkMaxDistanceMeters = 30f;
        [SerializeField, Range(0f, 1f)] private float voiceBarkVolume = 0.85f;

        [Header("3D Distance Rolloff")]
        [SerializeField] private float emitterMinDistance = 3.5f;
        [SerializeField] private float emitterMaxDistance = 48f;

        [Header("Optional Listener Override (Tests)")]
        [SerializeField] private Transform listenerOverride;

        private sealed class TrackedEnemy
        {
            public IEnemyInfo Enemy;
            public EnemyAudioEmitter Emitter;
            public float SqrDistanceToListener;
            public float StepDistanceAccum;
            public float BarkTimer;
            public int LastGroundClipIndex = -1;
            public int LastStairClipIndex = -1;
            public int LastCreakClipIndex = -1;
            public int LastBarkClipIndex = -1;
            public bool WasRegisteredInActiveList;
        }

        private readonly List<TrackedEnemy> tracked = new List<TrackedEnemy>(24);
        private readonly Dictionary<IEnemyInfo, TrackedEnemy> trackedLookup = new Dictionary<IEnemyInfo, TrackedEnemy>(24);

        private TowerAnchors cachedAnchors;
        private AudioListener cachedListener;
        private float nextListenerLookupTime;

        public AudioMixerGroup EnemiesGroup => enemiesGroup;
        public int MaxSimultaneousVoices => Mathf.Clamp(maxSimultaneousVoices, 1, HardMaxVoices);
        public IReadOnlyList<EnemyAudioEmitter> VoicePool => voicePool;
        public int TrackedEnemyCount => tracked.Count;
        public int ActiveVoiceCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < voicePool.Count; i++)
                {
                    if (voicePool[i] != null && voicePool[i].IsBound)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public AudioClip[] GroundFootstepClips => groundFootstepClips;
        public AudioClip[] StairFootstepClips => stairFootstepClips;
        public AudioClip[] StairCreakClips => stairCreakClips;
        public AudioClip[] VoiceBarkClips => voiceBarkClips;
        public float BarkMaxDistanceMeters => barkMaxDistanceMeters;
        public float MinBarkIntervalSeconds => minBarkIntervalSeconds;
        public float MaxBarkIntervalSeconds => maxBarkIntervalSeconds;
        public float EmitterMinDistance => emitterMinDistance;
        public float EmitterMaxDistance => emitterMaxDistance;

        public int TotalFootstepsPlayed { get; private set; }
        public int TotalStairStepsPlayed { get; private set; }
        public int TotalBarksPlayed { get; private set; }

        public Transform ListenerOverride
        {
            get => listenerOverride;
            set => listenerOverride = value;
        }

        private void Awake()
        {
            ResolveMixerGroup();
            EnsureVoicePoolInitialized();
        }

        private void OnEnable()
        {
            ResolveMixerGroup();
            EnsureVoicePoolInitialized();

            GameSignals.EnemySpawned += HandleEnemySpawned;
            GameSignals.EnemyKilled += HandleEnemyKilled;
            GameSignals.RunEnded += HandleRunEnded;

            SyncFromActiveEnemies();
        }

        private void OnDisable()
        {
            GameSignals.EnemySpawned -= HandleEnemySpawned;
            GameSignals.EnemyKilled -= HandleEnemyKilled;
            GameSignals.RunEnded -= HandleRunEnded;

            ReleaseAllTracked();
        }

        private void LateUpdate()
        {
            StepAudio(Time.deltaTime);
        }

        /// <summary>
        /// Advances voice selection, emitter tracking, footsteps, and voice barks by dt seconds.
        /// Exposed for deterministic PlayMode testing.
        /// </summary>
        public void StepAudio(float dt)
        {
            SyncFromActiveEnemies();
            PruneDeadOrRemovedEnemies();

            if (tracked.Count == 0)
            {
                return;
            }

            Vector3 listenerPos = ResolveTowerListenerPosition();
            for (int i = 0; i < tracked.Count; i++)
            {
                TrackedEnemy entry = tracked[i];
                Vector3 pos = entry.Enemy.Transform.position;
                entry.SqrDistanceToListener = (pos - listenerPos).sqrMagnitude;
            }

            SortTrackedByDistanceAscending();

            int cap = Mathf.Min(MaxSimultaneousVoices, voicePool.Count);
            int activeCount = Mathf.Min(tracked.Count, cap);

            // First release emitters from enemies outside the closest-N set
            for (int i = activeCount; i < tracked.Count; i++)
            {
                TrackedEnemy farEntry = tracked[i];
                if (farEntry.Emitter != null)
                {
                    farEntry.Emitter.Unbind();
                    farEntry.Emitter = null;
                }
            }

            // Bind available pooled emitters to the closest activeCount enemies
            for (int i = 0; i < activeCount; i++)
            {
                TrackedEnemy nearEntry = tracked[i];
                if (nearEntry.Emitter == null)
                {
                    EnemyAudioEmitter freeEmitter = FindFreeEmitter();
                    if (freeEmitter != null)
                    {
                        nearEntry.Emitter = freeEmitter;
                        freeEmitter.Bind(nearEntry.Enemy);
                    }
                }
            }

            if (dt <= 0f)
            {
                for (int i = 0; i < activeCount; i++)
                {
                    tracked[i].Emitter?.SyncToEnemy();
                }
                return;
            }

            float barkRangeSqr = barkMaxDistanceMeters * barkMaxDistanceMeters;

            for (int i = 0; i < activeCount; i++)
            {
                TrackedEnemy entry = tracked[i];
                EnemyAudioEmitter emitter = entry.Emitter;
                if (emitter == null)
                {
                    continue;
                }

                emitter.SyncToEnemy();
                UpdateFootsteps(entry, emitter, dt);
                UpdateVoiceBarks(entry, emitter, dt, barkRangeSqr);
            }
        }

        public bool TryGetEmitterForEnemy(IEnemyInfo enemy, out EnemyAudioEmitter emitter)
        {
            if (enemy != null && trackedLookup.TryGetValue(enemy, out TrackedEnemy entry) && entry.Emitter != null)
            {
                emitter = entry.Emitter;
                return true;
            }

            emitter = null;
            return false;
        }

        public Vector3 ResolveTowerListenerPosition()
        {
            if (listenerOverride != null)
            {
                return listenerOverride.position;
            }

            if (cachedAnchors == null && Time.unscaledTime >= nextListenerLookupTime)
            {
                cachedAnchors = FindFirstObjectByType<TowerAnchors>();
                nextListenerLookupTime = Time.unscaledTime + 0.5f;
            }

            if (cachedAnchors != null && cachedAnchors.Nest != null)
            {
                return cachedAnchors.Nest.position + Vector3.up * NestEyeHeight;
            }

            if (cachedListener == null && Time.unscaledTime >= nextListenerLookupTime)
            {
                cachedListener = FindFirstObjectByType<AudioListener>();
                nextListenerLookupTime = Time.unscaledTime + 0.5f;
            }

            if (cachedListener != null)
            {
                return cachedListener.transform.position;
            }

            return Vector3.zero;
        }

        private void HandleEnemySpawned(IEnemyInfo enemy)
        {
            TrackEnemy(enemy, fromActiveList: false);
        }

        private void HandleEnemyKilled(KillInfo _)
        {
            PruneDeadOrRemovedEnemies();
        }

        private void HandleRunEnded(RunResult _)
        {
            PruneDeadOrRemovedEnemies();
        }

        private void SyncFromActiveEnemies()
        {
            IReadOnlyList<IEnemyInfo> active = GameSignals.ActiveEnemies;
            for (int i = 0; i < active.Count; i++)
            {
                IEnemyInfo enemy = active[i];
                if (enemy == null || (enemy is UnityEngine.Object o && o == null) || !enemy.IsAlive || enemy.Transform == null)
                {
                    continue;
                }

                if (trackedLookup.TryGetValue(enemy, out TrackedEnemy existing))
                {
                    existing.WasRegisteredInActiveList = true;
                }
                else
                {
                    TrackEnemy(enemy, fromActiveList: true);
                }
            }
        }

        private void TrackEnemy(IEnemyInfo enemy, bool fromActiveList)
        {
            if (enemy == null || (enemy is UnityEngine.Object o && o == null) || !enemy.IsAlive || enemy.Transform == null)
            {
                return;
            }

            if (trackedLookup.TryGetValue(enemy, out TrackedEnemy existing))
            {
                if (fromActiveList)
                {
                    existing.WasRegisteredInActiveList = true;
                }
                return;
            }

            TrackedEnemy entry = new TrackedEnemy
            {
                Enemy = enemy,
                BarkTimer = SampleBarkInterval(),
                WasRegisteredInActiveList = fromActiveList || IsInActiveEnemies(enemy)
            };

            tracked.Add(entry);
            trackedLookup.Add(enemy, entry);
        }

        private void PruneDeadOrRemovedEnemies()
        {
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                TrackedEnemy entry = tracked[i];
                IEnemyInfo enemy = entry.Enemy;
                bool gone = enemy == null || (enemy is UnityEngine.Object o && o == null) || !enemy.IsAlive || enemy.Transform == null;
                if (!gone && entry.WasRegisteredInActiveList && !IsInActiveEnemies(enemy))
                {
                    gone = true;
                }

                if (gone)
                {
                    if (entry.Emitter != null)
                    {
                        entry.Emitter.Unbind();
                        entry.Emitter = null;
                    }

                    if (enemy != null)
                    {
                        trackedLookup.Remove(enemy);
                    }
                    tracked.RemoveAt(i);
                }
            }
        }

        private void ReleaseAllTracked()
        {
            for (int i = 0; i < tracked.Count; i++)
            {
                if (tracked[i].Emitter != null)
                {
                    tracked[i].Emitter.Unbind();
                    tracked[i].Emitter = null;
                }
            }

            tracked.Clear();
            trackedLookup.Clear();

            for (int i = 0; i < voicePool.Count; i++)
            {
                if (voicePool[i] != null && voicePool[i].IsBound)
                {
                    voicePool[i].Unbind();
                }
            }
        }

        private void UpdateFootsteps(TrackedEnemy entry, EnemyAudioEmitter emitter, float dt)
        {
            float speed = entry.Enemy.Velocity.magnitude;
            if (speed < minStepSpeed)
            {
                return;
            }

            bool onStairs = entry.Enemy.IsOnStairs;
            float stride = Mathf.Max(0.25f, onStairs ? stairStrideMeters : groundStrideMeters);
            entry.StepDistanceAccum += speed * dt;

            if (entry.StepDistanceAccum < stride)
            {
                return;
            }

            entry.StepDistanceAccum = Mathf.Min(entry.StepDistanceAccum - stride, stride * 0.5f);

            AudioClip primaryClip;
            AudioClip creakClip = null;
            float volume;

            if (onStairs)
            {
                primaryClip = PickClip(stairFootstepClips, ref entry.LastStairClipIndex)
                    ?? PickClip(groundFootstepClips, ref entry.LastGroundClipIndex);
                creakClip = PickClip(stairCreakClips, ref entry.LastCreakClipIndex);
                volume = stairFootstepVolume;
            }
            else
            {
                primaryClip = PickClip(groundFootstepClips, ref entry.LastGroundClipIndex);
                volume = groundFootstepVolume;
            }

            float pitch = Random.Range(0.92f, 1.08f);
            if (emitter.PlayFootstep(primaryClip, volume, pitch, onStairs, creakClip, stairCreakVolume))
            {
                TotalFootstepsPlayed++;
                if (onStairs)
                {
                    TotalStairStepsPlayed++;
                }
            }
        }

        private void UpdateVoiceBarks(TrackedEnemy entry, EnemyAudioEmitter emitter, float dt, float barkRangeSqr)
        {
            if (voiceBarkClips == null || voiceBarkClips.Length == 0)
            {
                return;
            }

            if (entry.SqrDistanceToListener > barkRangeSqr)
            {
                if (entry.BarkTimer < 0.5f)
                {
                    entry.BarkTimer = 0.5f;
                }
                return;
            }

            entry.BarkTimer -= dt;
            if (entry.BarkTimer > 0f)
            {
                return;
            }

            entry.BarkTimer = SampleBarkInterval();
            AudioClip barkClip = PickClip(voiceBarkClips, ref entry.LastBarkClipIndex);
            float pitch = Random.Range(0.92f, 1.08f);
            if (emitter.PlayBark(barkClip, voiceBarkVolume, pitch))
            {
                TotalBarksPlayed++;
            }
        }

        private float SampleBarkInterval()
        {
            float min = Mathf.Max(0.5f, minBarkIntervalSeconds);
            float max = Mathf.Max(min, maxBarkIntervalSeconds);
            return Random.Range(min, max);
        }

        private static AudioClip PickClip(AudioClip[] clips, ref int lastIndex)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            if (clips.Length == 1)
            {
                lastIndex = 0;
                return clips[0];
            }

            int idx = Random.Range(0, clips.Length);
            if (idx == lastIndex)
            {
                idx = (idx + 1) % clips.Length;
            }

            lastIndex = idx;
            return clips[idx];
        }

        private static bool IsInActiveEnemies(IEnemyInfo enemy)
        {
            IReadOnlyList<IEnemyInfo> active = GameSignals.ActiveEnemies;
            for (int i = 0; i < active.Count; i++)
            {
                if (ReferenceEquals(active[i], enemy))
                {
                    return true;
                }
            }
            return false;
        }

        private void SortTrackedByDistanceAscending()
        {
            // Insertion sort: zero heap allocations, fast for <= 30 enemies
            for (int i = 1; i < tracked.Count; i++)
            {
                TrackedEnemy key = tracked[i];
                int j = i - 1;
                while (j >= 0 && tracked[j].SqrDistanceToListener > key.SqrDistanceToListener)
                {
                    tracked[j + 1] = tracked[j];
                    j--;
                }
                tracked[j + 1] = key;
            }
        }

        private EnemyAudioEmitter FindFreeEmitter()
        {
            int cap = Mathf.Min(MaxSimultaneousVoices, voicePool.Count);
            for (int i = 0; i < cap; i++)
            {
                if (voicePool[i] != null && !voicePool[i].IsBound)
                {
                    return voicePool[i];
                }
            }
            return null;
        }

        private void ResolveMixerGroup()
        {
            if (enemiesGroup != null)
            {
                return;
            }

            PresenceRoot presence = GetComponentInParent<PresenceRoot>();
            if (presence != null)
            {
                enemiesGroup = presence.EnemiesGroup;
            }
        }

        private void EnsureVoicePoolInitialized()
        {
            for (int i = voicePool.Count - 1; i >= 0; i--)
            {
                if (voicePool[i] == null)
                {
                    voicePool.RemoveAt(i);
                }
            }

            if (voicePool.Count == 0)
            {
                EnemyAudioEmitter[] children = GetComponentsInChildren<EnemyAudioEmitter>(true);
                for (int i = 0; i < children.Length && voicePool.Count < HardMaxVoices; i++)
                {
                    voicePool.Add(children[i]);
                }
            }

            int targetCount = MaxSimultaneousVoices;
            while (voicePool.Count < targetCount)
            {
                GameObject go = new GameObject($"EnemyVoice_{voicePool.Count:D2}");
                go.transform.SetParent(transform, false);
                EnemyAudioEmitter emitter = go.AddComponent<EnemyAudioEmitter>();
                voicePool.Add(emitter);
            }

            for (int i = 0; i < voicePool.Count; i++)
            {
                voicePool[i].Configure(enemiesGroup, emitterMinDistance, emitterMaxDistance);
                if (!voicePool[i].IsBound)
                {
                    voicePool[i].Unbind();
                }
            }
        }
    }
}
