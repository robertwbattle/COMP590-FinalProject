using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace BlindSpot.Audio
{
    /// <summary>
    /// 2D player breathing audio and subtle dusk breath-fog puffs (POL-03), nested inside Presence.prefab.
    /// Steady and quiet when calm; speeds up and gets louder with AUD-03's drone-time danger and AUD-02's
    /// closest enemy threat distance. Ducks when enemies are on the stairs so footsteps remain clear,
    /// stops cleanly on RunEnded, and emits breath fog only in Tower mode (off in Drone mode).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class PlayerBreathing : MonoBehaviour
    {
        private enum BreathPhase
        {
            Inhale = 0,
            Exhale = 1
        }

        [Header("Audio")]
        [SerializeField] private AudioSource breathSource;
        [SerializeField] private AudioClip inhaleClip;
        [SerializeField] private AudioClip exhaleClip;
        [SerializeField, Range(0f, 1f)] private float calmVolume = 0.10f;
        [SerializeField, Range(0f, 1f)] private float maxDangerVolume = 0.28f;
        [SerializeField, Range(0.1f, 1f)] private float stairsDuckMultiplier = 0.38f;
        [SerializeField] private float calmPitch = 0.96f;
        [SerializeField] private float maxDangerPitch = 1.16f;

        [Header("Breath Cadence (Breaths Per Minute)")]
        [SerializeField, Min(4f)] private float calmBreathsPerMinute = 14f;
        [SerializeField, Min(8f)] private float maxBreathsPerMinute = 34f;
        [SerializeField, Range(0.25f, 0.65f)] private float inhaleCycleFraction = 0.44f;

        [Header("Danger Inputs (AUD-03 Drone Time & AUD-02 Threat Distance)")]
        [SerializeField] private float droneSilentBelowSeconds = 5f;
        [SerializeField] private float droneFullDangerSeconds = 20f;
        [SerializeField] private float threatFarDistanceMeters = 40f;
        [SerializeField] private float threatNearDistanceMeters = 4f;
        [SerializeField] private float dangerSmoothingRate = 4.5f;

        [Header("Breath Fog (Tower Mode Only)")]
        [SerializeField] private ParticleSystem breathFogParticles;
        [SerializeField] private Vector3 mouthLocalOffset = new Vector3(0f, -0.14f, 0.28f);
        [SerializeField, Range(1, 4)] private int exhalePuffCount = 2;

        [Header("Optional Overrides (Tests)")]
        [SerializeField] private Transform nestOverride;
        [SerializeField] private Transform headOverride;

        private DroneHeartbeat siblingHeartbeat;
        private ThreatHaptics siblingThreatHaptics;
        private TowerAnchors cachedAnchors;
        private PlayerRigRefs cachedRig;
        private float nextLookupTime;

        private float currentDanger;
        private float currentBreathsPerMinute;
        private float currentTargetVolume;
        private float phaseTimer;
        private BreathPhase nextPhase = BreathPhase.Inhale;
        private bool stoppedByRunEnd;
        private bool anyEnemyOnStairs;
        private float closestEnemyDistance = float.PositiveInfinity;
        private int inhaleCount;
        private int exhaleCount;
        private int fogEmitCount;

        public AudioSource BreathSource => breathSource != null ? breathSource : (breathSource = GetComponent<AudioSource>());
        public AudioClip InhaleClip => inhaleClip;
        public AudioClip ExhaleClip => exhaleClip;
        public ParticleSystem BreathFogParticles => breathFogParticles;
        public Vector3 MouthLocalOffset => mouthLocalOffset;

        public float CalmBreathsPerMinute => calmBreathsPerMinute;
        public float MaxBreathsPerMinute => maxBreathsPerMinute;
        public float CurrentDanger => currentDanger;
        public float CurrentBreathsPerMinute => currentBreathsPerMinute;
        public float CurrentVolume => currentTargetVolume;
        public bool AnyEnemyOnStairs => anyEnemyOnStairs;
        public float ClosestEnemyDistance => closestEnemyDistance;
        public bool IsStoppedByRunEnd => stoppedByRunEnd;
        public bool IsFogAllowed => !stoppedByRunEnd && GameSignals.RunState != RunState.GameOver && GameSignals.CurrentMode == PlayerMode.Tower;
        public int InhaleCount => inhaleCount;
        public int ExhaleCount => exhaleCount;
        public int FogEmitCount => fogEmitCount;

        public Transform NestOverride
        {
            get => nestOverride;
            set => nestOverride = value;
        }

        public Transform HeadOverride
        {
            get => headOverride;
            set => headOverride = value;
        }

        private void Awake()
        {
            EnsureAudioSourceConfigured();
            currentBreathsPerMinute = calmBreathsPerMinute;
        }

        private void OnEnable()
        {
            EnsureAudioSourceConfigured();
            ResolveSiblings();

            GameSignals.RunStarted += HandleRunStarted;
            GameSignals.RunEnded += HandleRunEnded;
            GameSignals.ModeChanged += HandleModeChanged;

            stoppedByRunEnd = GameSignals.RunState == RunState.GameOver;
            currentDanger = 0f;
            currentBreathsPerMinute = calmBreathsPerMinute;
            currentTargetVolume = stoppedByRunEnd ? 0f : calmVolume;
            phaseTimer = 0.05f;
            nextPhase = BreathPhase.Inhale;

            if (stoppedByRunEnd)
            {
                StopImmediately(markRunEnded: true);
            }
            else if (GameSignals.CurrentMode == PlayerMode.Drone)
            {
                ClearBreathFog();
            }
        }

        private void OnDisable()
        {
            GameSignals.RunStarted -= HandleRunStarted;
            GameSignals.RunEnded -= HandleRunEnded;
            GameSignals.ModeChanged -= HandleModeChanged;
            StopImmediately(markRunEnded: false);
        }

        private void Update()
        {
            StepBreathing(Time.deltaTime);
        }

        /// <summary>Advances breathing cadence, audio level, and Tower-only breath fog deterministically.</summary>
        public void StepBreathing(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);

            if (GameSignals.RunState == RunState.GameOver || stoppedByRunEnd)
            {
                StopImmediately(markRunEnded: true);
                return;
            }

            if (GameSignals.CurrentMode == PlayerMode.Drone)
            {
                ClearBreathFog();
            }
            else
            {
                SyncFogEmitterToHead();
            }

            float rawDanger = EvaluateTargetDanger(out float closestDist, out bool onStairs);
            closestEnemyDistance = closestDist;
            anyEnemyOnStairs = onStairs;

            if (dt > 0f && dangerSmoothingRate > 0f)
            {
                float alpha = 1f - Mathf.Exp(-dangerSmoothingRate * dt);
                currentDanger = Mathf.Lerp(currentDanger, rawDanger, alpha);
            }
            else
            {
                currentDanger = rawDanger;
            }

            currentBreathsPerMinute = Mathf.Lerp(calmBreathsPerMinute, maxBreathsPerMinute, currentDanger);

            float baseVol = Mathf.Lerp(calmVolume, maxDangerVolume, currentDanger);
            float duckFactor = anyEnemyOnStairs ? stairsDuckMultiplier : 1f;
            currentTargetVolume = baseVol * duckFactor;

            AudioSource src = BreathSource;
            if (src != null)
            {
                src.volume = currentTargetVolume;
            }

            phaseTimer -= dt;
            if (phaseTimer <= 0f)
            {
                float cycleSeconds = 60f / Mathf.Max(4f, currentBreathsPerMinute);
                if (nextPhase == BreathPhase.Inhale)
                {
                    TriggerInhale();
                    nextPhase = BreathPhase.Exhale;
                    phaseTimer = Mathf.Max(0.15f, cycleSeconds * inhaleCycleFraction);
                }
                else
                {
                    TriggerExhale();
                    nextPhase = BreathPhase.Inhale;
                    phaseTimer = Mathf.Max(0.15f, cycleSeconds * (1f - inhaleCycleFraction));
                }
            }
        }

        private void TriggerInhale()
        {
            inhaleCount++;
            PlayBreathClip(inhaleClip, 0.85f);
        }

        private void TriggerExhale()
        {
            exhaleCount++;
            PlayBreathClip(exhaleClip, 1.0f);

            if (IsFogAllowed)
            {
                EmitBreathFogPuff();
            }
        }

        private void PlayBreathClip(AudioClip clip, float relativeGain)
        {
            AudioSource src = BreathSource;
            if (src == null || clip == null)
            {
                return;
            }

            src.volume = currentTargetVolume;
            src.pitch = Mathf.Lerp(calmPitch, maxDangerPitch, currentDanger);
            src.PlayOneShot(clip, relativeGain);
        }

        private void EmitBreathFogPuff()
        {
            if (breathFogParticles == null)
            {
                return;
            }

            SyncFogEmitterToHead();
            breathFogParticles.Emit(Mathf.Clamp(exhalePuffCount, 1, 4));
            fogEmitCount++;
        }

        private void ClearBreathFog()
        {
            if (breathFogParticles == null)
            {
                return;
            }

            if (breathFogParticles.isPlaying || breathFogParticles.particleCount > 0)
            {
                breathFogParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void SyncFogEmitterToHead()
        {
            if (breathFogParticles == null)
            {
                return;
            }

            Transform head = ResolveHeadTransform();
            if (head == null)
            {
                return;
            }

            Transform fogTf = breathFogParticles.transform;
            fogTf.position = head.TransformPoint(mouthLocalOffset);
            fogTf.rotation = head.rotation;
        }

        private float EvaluateTargetDanger(out float closestDist, out bool onStairs)
        {
            float droneDanger = EvaluateDroneDanger();
            float threatDanger = EvaluateThreatDanger(out closestDist, out onStairs);
            return Mathf.Clamp01(Mathf.Max(droneDanger, threatDanger));
        }

        private float EvaluateDroneDanger()
        {
            float signalDanger = GameSignals.CurrentMode == PlayerMode.Drone
                ? DroneHeartbeat.EvaluateNormalizedIntensity(
                    GameSignals.DroneDangerSeconds,
                    droneSilentBelowSeconds,
                    droneFullDangerSeconds)
                : 0f;

            float heartbeatIntensity = siblingHeartbeat != null ? siblingHeartbeat.CurrentNormalizedVolume : 0f;
            return Mathf.Clamp01(Mathf.Max(signalDanger, heartbeatIntensity));
        }

        private float EvaluateThreatDanger(out float closestDist, out bool onStairs)
        {
            closestDist = float.PositiveInfinity;
            onStairs = false;

            if (GameSignals.RunState != RunState.Playing)
            {
                return 0f;
            }

            if (siblingThreatHaptics != null && siblingThreatHaptics.isActiveAndEnabled && siblingThreatHaptics.IsWarningActive)
            {
                closestDist = siblingThreatHaptics.ClosestEnemyDistance;
                onStairs = siblingThreatHaptics.AnyEnemyOnStairs;
            }
            else
            {
                Vector3 nestPos = ResolveNestPosition();
                IReadOnlyList<IEnemyInfo> enemies = GameSignals.ActiveEnemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    IEnemyInfo enemy = enemies[i];
                    if (enemy == null || !enemy.IsAlive)
                    {
                        continue;
                    }

                    if (enemy.IsOnStairs)
                    {
                        onStairs = true;
                    }

                    Transform tf = enemy.Transform;
                    if (tf == null)
                    {
                        continue;
                    }

                    float dist = Vector3.Distance(nestPos, tf.position);
                    if (dist < closestDist)
                    {
                        closestDist = dist;
                    }
                }
            }

            if (onStairs)
            {
                return 1f;
            }

            if (float.IsInfinity(closestDist) || closestDist >= threatFarDistanceMeters)
            {
                return 0f;
            }

            float span = Mathf.Max(0.1f, threatFarDistanceMeters - threatNearDistanceMeters);
            return Mathf.Clamp01(1f - (closestDist - threatNearDistanceMeters) / span);
        }

        private void HandleRunStarted()
        {
            stoppedByRunEnd = false;
            currentDanger = 0f;
            currentBreathsPerMinute = calmBreathsPerMinute;
            currentTargetVolume = calmVolume;
            anyEnemyOnStairs = false;
            closestEnemyDistance = float.PositiveInfinity;
            phaseTimer = 0.05f;
            nextPhase = BreathPhase.Inhale;
            ClearBreathFog();
        }

        private void HandleRunEnded(RunResult _)
        {
            StopImmediately(markRunEnded: true);
        }

        private void HandleModeChanged(PlayerMode newMode)
        {
            if (newMode == PlayerMode.Drone)
            {
                ClearBreathFog();
            }
        }

        private void StopImmediately(bool markRunEnded)
        {
            if (markRunEnded)
            {
                stoppedByRunEnd = true;
            }

            currentTargetVolume = 0f;
            AudioSource src = BreathSource;
            if (src != null)
            {
                src.Stop();
                src.volume = 0f;
            }

            ClearBreathFog();
        }

        private void EnsureAudioSourceConfigured()
        {
            AudioSource src = BreathSource;
            if (src == null)
            {
                return;
            }

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f; // 2D head-locked so it reads as the player's own breath
            src.dopplerLevel = 0f;
            src.priority = 128;

            if (src.outputAudioMixerGroup == null)
            {
                PresenceRoot presence = GetComponentInParent<PresenceRoot>();
                if (presence != null)
                {
                    AudioMixerGroup grp = presence.GetGroup("Heartbeat");
                    if (grp != null)
                    {
                        src.outputAudioMixerGroup = grp;
                    }
                }
            }
        }

        private void ResolveSiblings()
        {
            PresenceRoot presence = GetComponentInParent<PresenceRoot>();
            if (presence != null)
            {
                if (siblingHeartbeat == null)
                {
                    siblingHeartbeat = presence.GetComponentInChildren<DroneHeartbeat>(true);
                }

                if (siblingThreatHaptics == null)
                {
                    siblingThreatHaptics = presence.GetComponentInChildren<ThreatHaptics>(true);
                }
            }
        }

        private Vector3 ResolveNestPosition()
        {
            if (nestOverride != null)
            {
                return nestOverride.position;
            }

            if (cachedAnchors == null && Time.unscaledTime >= nextLookupTime)
            {
                nextLookupTime = Time.unscaledTime + 1f;
                cachedAnchors = FindFirstObjectByType<TowerAnchors>();
            }

            if (cachedAnchors != null && cachedAnchors.Nest != null)
            {
                return cachedAnchors.Nest.position;
            }

            return Vector3.zero;
        }

        private Transform ResolveHeadTransform()
        {
            if (headOverride != null)
            {
                return headOverride;
            }

            if (cachedRig == null && Time.unscaledTime >= nextLookupTime)
            {
                nextLookupTime = Time.unscaledTime + 1f;
                cachedRig = FindFirstObjectByType<PlayerRigRefs>();
            }

            if (cachedRig != null && cachedRig.Head != null)
            {
                return cachedRig.Head;
            }

            Camera cam = Camera.main;
            return cam != null ? cam.transform : null;
        }
    }
}
