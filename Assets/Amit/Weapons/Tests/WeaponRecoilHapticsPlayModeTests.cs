using System;
using System.Collections;
using System.Collections.Generic;
using BlindSpot.Audio;
using BlindSpot.Haptics;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.Input;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BlindSpot.Weapons.Tests
{
    public class WeaponRecoilHapticsPlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string SidearmPrefabPath = "Assets/Amit/Weapons/Prefabs/Sidearm.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        private GameObject _root;
        private MountedRifle _rifle;
        private RifleAction _rifleAction;
        private RifleScope _rifleScope;
        private SidearmController _sidearm;
        private SidearmHolster _holster;
        private PlayerRigRefs _rig;

        private FakeInteractable _rifleGripInteractable;
        private FakeInteractable _rifleForeEndInteractable;
        private FakeInteractable _rifleBoltInteractable;
        private FakeInteractable _sidearmGripInteractable;

        private FakeHand _rightHand;
        private FakeHand _leftHand;

        private RecordingHapticsBackend _backend;
        private List<HapticPulseRecord> _pulses;
        private float _fakeClock;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            HapticsArbitrator.Reset();
            Time.timeScale = 1f;

            _fakeClock = 10f;
            _backend = new RecordingHapticsBackend();
            _pulses = new List<HapticPulseRecord>();
            HapticsArbitrator.SetBackendForTesting(_backend, () => _fakeClock);
            HapticsArbitrator.PulsePlayed += record => _pulses.Add(record);

            _root = new GameObject("WeaponRecoilHapticsTestRoot");

            GameObject rigGo = new GameObject("SyntheticRig");
            rigGo.transform.SetParent(_root.transform, false);
            _rig = rigGo.AddComponent<PlayerRigRefs>();
            _rig.Root = rigGo.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            _rig.Head = headGo.transform;

#if UNITY_EDITOR
            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            GameObject sidearmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SidearmPrefabPath);
#else
            GameObject riflePrefab = null;
            GameObject sidearmPrefab = null;
#endif
            Assert.IsNotNull(riflePrefab, $"Missing Rifle prefab at {RiflePrefabPath}");
            Assert.IsNotNull(sidearmPrefab, $"Missing Sidearm prefab at {SidearmPrefabPath}");

            GameObject rifleGo = Object.Instantiate(riflePrefab, new Vector3(0f, 1.1f, 0.5f), Quaternion.identity, _root.transform);
            _rifle = rifleGo.GetComponent<MountedRifle>();
            _rifleAction = rifleGo.GetComponent<RifleAction>();
            _rifleScope = rifleGo.GetComponentInChildren<RifleScope>(true);
            Assert.IsNotNull(_rifle);
            Assert.IsNotNull(_rifleAction);
            Assert.IsNotNull(_rifleScope);

            _rifleGripInteractable = _rifle.Grip.gameObject.AddComponent<FakeInteractable>();
            _rifle.Grip.SetInteractables(new MonoBehaviour[] { _rifleGripInteractable });

            _rifleForeEndInteractable = _rifle.ForeEnd.gameObject.AddComponent<FakeInteractable>();
            _rifle.ForeEnd.SetInteractables(new MonoBehaviour[] { _rifleForeEndInteractable });

            Assert.IsNotNull(_rifleAction.BoltHandle);
            _rifleBoltInteractable = _rifleAction.BoltHandle.gameObject.AddComponent<FakeInteractable>();
            _rifleAction.BoltHandle.SetInteractables(new MonoBehaviour[] { _rifleBoltInteractable });

            GameObject sidearmGo = Object.Instantiate(sidearmPrefab, Vector3.zero, Quaternion.identity, _root.transform);
            _sidearm = sidearmGo.GetComponent<SidearmController>();
            _holster = sidearmGo.GetComponentInChildren<SidearmHolster>(true);
            Assert.IsNotNull(_sidearm);
            Assert.IsNotNull(_holster);
            _holster.SetPlayerRig(_rig);

            _sidearmGripInteractable = _sidearm.GripHandle.gameObject.AddComponent<FakeInteractable>();
            _sidearm.GripHandle.SetInteractables(new MonoBehaviour[] { _sidearmGripInteractable });

            _rightHand = CreateFakeHand("RightHand", Handedness.Right);
            _leftHand = CreateFakeHand("LeftHand", Handedness.Left);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }

            HapticsArbitrator.Reset();
            GameSignals.Reset();
        }

        private FakeHand CreateFakeHand(string name, Handedness handedness)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            FakeHand hand = go.AddComponent<FakeHand>();
            hand.Handedness = handedness;
            return hand;
        }

        [UnityTest]
        public IEnumerator RifleShot_KicksUpAbout3Degrees_ScopeKicksWithIt_AndSettlesBackWithin0_3s()
        {
            const float startYaw = 12f;
            const float startPitch = -5f;
            _rifle.SetAim(startYaw, startPitch);

            // Grab grip at the aimed position so steady hand holds the aim without drifting
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _rifleGripInteractable.SetSelector(_rightHand);
            yield return null;
            yield return null;

            _rifleScope.AlignCameraToMuzzle();
            float restPitch = PitchDegrees(_rifle.transform.InverseTransformDirection(_rifle.Pivot.forward));
            float restScopePitch = PitchDegrees(_rifle.transform.InverseTransformDirection(_rifleScope.ScopeCamera.transform.forward));
            Assert.AreEqual(startPitch, restPitch, 0.1f, "Rifle should start at target aim pitch.");
            Assert.AreEqual(startPitch, restScopePitch, 0.15f, "Scope camera should start aligned to aim.");

            // Fire one shot and sample recoil across frames until settled
            _rifle.Fire();
            Assert.IsTrue(_rifle.IsRecoiling);

            float maxKickDelta = 0f;
            float scopeKickAtPeak = 0f;
            float waited = 0f;
            while (waited < 0.35f && _rifle.IsRecoiling)
            {
                yield return null;
                waited += Time.deltaTime;
                _rifleScope.AlignCameraToMuzzle();

                float curPitch = PitchDegrees(_rifle.transform.InverseTransformDirection(_rifle.Pivot.forward));
                float curScopePitch = PitchDegrees(_rifle.transform.InverseTransformDirection(_rifleScope.ScopeCamera.transform.forward));
                float delta = curPitch - restPitch;
                if (delta > maxKickDelta)
                {
                    maxKickDelta = delta;
                    scopeKickAtPeak = curScopePitch - restScopePitch;
                }
            }

            _rifleScope.AlignCameraToMuzzle();

            Assert.GreaterOrEqual(maxKickDelta, 2.2f, $"Rifle should kick up about 3 degrees on shot (got {maxKickDelta:F2}).");
            Assert.LessOrEqual(maxKickDelta, 3.6f, $"Rifle kick should be about 3 degrees (got {maxKickDelta:F2}).");
            Assert.AreEqual(maxKickDelta, scopeKickAtPeak, 0.15f, "Scope view must kick up with the rifle.");

            Assert.IsFalse(_rifle.IsRecoiling, "Rifle recoil must settle within ~0.3 s.");
            Assert.LessOrEqual(waited, 0.35f, "Recoil should settle cleanly within ~0.3 s.");
            float settledPitch = PitchDegrees(_rifle.transform.InverseTransformDirection(_rifle.Pivot.forward));
            float settledScopePitch = PitchDegrees(_rifle.transform.InverseTransformDirection(_rifleScope.ScopeCamera.transform.forward));
            Assert.AreEqual(startPitch, settledPitch, 0.05f, "Rifle must return cleanly to original aim pitch.");
            Assert.AreEqual(startYaw, _rifle.Yaw, 0.05f, "Rifle yaw must remain at original aim.");
            Assert.AreEqual(startPitch, settledScopePitch, 0.15f, "Scope camera must return cleanly to original aim.");
        }

        [UnityTest]
        public IEnumerator RifleShot_PulsesEveryHoldingController_OneHandOrTwoHands()
        {
            // Case 1: Right hand only on Grip -> Right only
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _rifleGripInteractable.SetSelector(_rightHand);
            _rifleForeEndInteractable.SetSelector(null);
            yield return null;

            _pulses.Clear();
            _rifle.Fire();

            Assert.AreEqual(1, _pulses.Count, "Single-hand rifle hold should pulse only that hand.");
            Assert.AreEqual(HapticHand.Right, _pulses[0].Hand);
            Assert.AreEqual(HapticPriority.WeaponRecoil, _pulses[0].Priority);
            Assert.GreaterOrEqual(_pulses[0].Amplitude, 0.8f, "Rifle shot pulse should be strong.");

            // Expire pulse
            _fakeClock += 0.5f;
            HapticsArbitrator.Tick(_fakeClock);

            // Case 2: Left hand only on Grip -> Left only
            _leftHand.transform.position = _rifle.Grip.transform.position;
            _rifleGripInteractable.SetSelector(_leftHand);
            _rifleForeEndInteractable.SetSelector(null);
            yield return null;

            _pulses.Clear();
            _rifle.Fire();

            Assert.AreEqual(1, _pulses.Count);
            Assert.AreEqual(HapticHand.Left, _pulses[0].Hand);
            Assert.AreEqual(HapticPriority.WeaponRecoil, _pulses[0].Priority);

            // Expire pulse
            _fakeClock += 0.5f;
            HapticsArbitrator.Tick(_fakeClock);

            // Case 3: Both hands holding rifle (Right on Grip + Left on ForeEnd) -> BOTH hands pulse
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _leftHand.transform.position = _rifle.ForeEnd.transform.position;
            _rifleGripInteractable.SetSelector(_rightHand);
            _rifleForeEndInteractable.SetSelector(_leftHand);
            yield return null;

            _pulses.Clear();
            _rifle.Fire();

            Assert.AreEqual(2, _pulses.Count, "Two-handed rifle hold must pulse both controllers.");
            Assert.IsTrue(_pulses.Exists(p => p.Hand == HapticHand.Left && p.Priority == HapticPriority.WeaponRecoil));
            Assert.IsTrue(_pulses.Exists(p => p.Hand == HapticHand.Right && p.Priority == HapticPriority.WeaponRecoil));
        }

        [UnityTest]
        public IEnumerator SidearmShot_KicksRecoilPivot_SettlesBack_AndPulsesHoldingHandOnly()
        {
            // Draw with Right hand
            _rightHand.transform.SetPositionAndRotation(new Vector3(0.25f, 1.4f, 0.5f), Quaternion.identity);
            _sidearmGripInteractable.SetSelector(_rightHand);
            yield return null;

            Quaternion restLocalRot = _sidearm.RecoilPivot.localRotation;
            Vector3 restLocalPos = _sidearm.RecoilPivot.localPosition;

            _pulses.Clear();
            Assert.IsTrue(_sidearm.TryFire());

            Assert.AreEqual(1, _pulses.Count, "Sidearm shot must pulse only the holding hand.");
            Assert.AreEqual(HapticHand.Right, _pulses[0].Hand);
            Assert.AreEqual(HapticPriority.WeaponRecoil, _pulses[0].Priority);
            Assert.GreaterOrEqual(_pulses[0].Amplitude, 0.55f);

            float kickAngle = Quaternion.Angle(restLocalRot, _sidearm.RecoilPivot.localRotation);
            Assert.GreaterOrEqual(kickAngle, 4f, "Sidearm RecoilPivot must visually kick upward on shot.");
            Assert.Less(_sidearm.RecoilPivot.localPosition.z, restLocalPos.z, "Sidearm RecoilPivot should kick slightly back.");

            // Wait for settle (~0.18 s)
            float waited = 0f;
            while (waited < 0.28f && _sidearm.IsRecoiling)
            {
                yield return null;
                waited += Time.deltaTime;
            }

            Assert.IsFalse(_sidearm.IsRecoiling, "Sidearm recoil must settle cleanly back to rest.");
            Assert.LessOrEqual(Quaternion.Angle(restLocalRot, _sidearm.RecoilPivot.localRotation), 0.1f);
            Assert.LessOrEqual(Vector3.Distance(restLocalPos, _sidearm.RecoilPivot.localPosition), 0.001f);

            // Switch to Left hand -> Left hand receives pulse, not Right
            _fakeClock += 0.5f;
            HapticsArbitrator.Tick(_fakeClock);

            _leftHand.transform.SetPositionAndRotation(new Vector3(-0.25f, 1.4f, 0.5f), Quaternion.identity);
            _sidearmGripInteractable.SetSelector(_leftHand);
            yield return null;

            _pulses.Clear();
            Assert.IsTrue(_sidearm.TryFire());

            Assert.AreEqual(1, _pulses.Count);
            Assert.AreEqual(HapticHand.Left, _pulses[0].Hand);
            Assert.AreEqual(HapticPriority.WeaponRecoil, _pulses[0].Priority);

            // Releasing to holster immediately clears any residual kick
            _sidearmGripInteractable.SetSelector(null);
            yield return null;
            Assert.IsFalse(_sidearm.IsRecoiling);
            Assert.LessOrEqual(Quaternion.Angle(restLocalRot, _sidearm.RecoilPivot.localRotation), 0.1f);
        }

        [UnityTest]
        public IEnumerator BoltTravel_PlaysLightTickAtBothEnds_ClearlyWeakerThanShot()
        {
            // Hold bolt handle with Right hand
            _rightHand.transform.position = _rifleAction.BoltHandle.transform.position;
            _rifleBoltInteractable.SetSelector(_rightHand);
            yield return null;

            _pulses.Clear();

            // Mid-travel produces no end tick
            _rifleAction.SetBoltTravel(0.5f);
            Assert.AreEqual(0, _pulses.Count, "Mid-travel bolt movement should not trigger an end tick.");

            // Rear end (>= 0.95) triggers tick #1
            _rifleAction.SetBoltTravel(1f);
            Assert.AreEqual(1, _pulses.Count, "Opening bolt to rear end must trigger a light tick.");
            HapticPulseRecord openTick = _pulses[0];
            Assert.AreEqual(HapticHand.Right, openTick.Hand);
            Assert.AreEqual(HapticPriority.UtilityTick, openTick.Priority);
            Assert.Greater(openTick.Amplitude, 0.05f);
            Assert.Less(openTick.Amplitude, WeaponHaptics.SidearmShotAmplitude * 0.6f, "Bolt tick must be clearly weaker than a shot.");
            Assert.Less(openTick.Amplitude, WeaponHaptics.RifleShotAmplitude * 0.5f, "Bolt tick must be clearly weaker than a rifle shot.");

            // Advance clock past tick duration and push bolt forward to closed (<= 0.01) -> tick #2
            _fakeClock += 0.1f;
            HapticsArbitrator.Tick(_fakeClock);

            _rifleAction.SetBoltTravel(0f);
            Assert.AreEqual(2, _pulses.Count, "Closing bolt to forward end must trigger a light tick.");
            HapticPulseRecord closeTick = _pulses[1];
            Assert.AreEqual(HapticHand.Right, closeTick.Hand);
            Assert.AreEqual(HapticPriority.UtilityTick, closeTick.Priority);
            Assert.Less(closeTick.Amplitude, WeaponHaptics.RifleShotAmplitude * 0.5f);
        }

        [UnityTest]
        public IEnumerator ReloadFinished_PlaysLightPulse_OnRifleAndSidearm_ClearlyWeakerThanShot()
        {
            // 1. Rifle reload
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _rifleGripInteractable.SetSelector(_rightHand);
            yield return null;

            // Fire + cycle bolt so magazine drops below capacity (4 -> 3)
            Assert.IsTrue(_rifle.TryFire());
            _rifleAction.CycleBolt();
            Assert.Less(_rifleAction.MagazineCount, _rifleAction.MagazineCapacity);

            _fakeClock += 0.5f;
            HapticsArbitrator.Tick(_fakeClock);
            _pulses.Clear();

            bool rifleReloaded = false;
            _rifleAction.ReloadCompleted += () => rifleReloaded = true;
            Assert.IsTrue(_rifleAction.StartReload());
            Assert.AreEqual(0, _pulses.Count, "Reload pulse should happen on reload completion, not start.");

            float waited = 0f;
            while (!rifleReloaded && waited < 3f)
            {
                yield return null;
                waited += Time.deltaTime;
            }

            Assert.IsTrue(rifleReloaded, "Rifle reload should complete.");
            Assert.AreEqual(1, _pulses.Count, "Rifle reload completion must trigger a light haptic pulse.");
            Assert.AreEqual(HapticHand.Right, _pulses[0].Hand);
            Assert.AreEqual(HapticPriority.UtilityTick, _pulses[0].Priority);
            Assert.Less(_pulses[0].Amplitude, WeaponHaptics.RifleShotAmplitude * 0.5f, "Reload pulse must be clearly weaker than a rifle shot.");

            // Release rifle
            _rifleGripInteractable.SetSelector(null);
            _fakeClock += 0.5f;
            HapticsArbitrator.Tick(_fakeClock);

            // 2. Sidearm reload (with Left hand)
            _leftHand.transform.SetPositionAndRotation(new Vector3(-0.25f, 1.4f, 0.5f), Quaternion.identity);
            _sidearmGripInteractable.SetSelector(_leftHand);
            yield return null;

            Assert.IsTrue(_sidearm.TryFire());
            _fakeClock += 0.5f;
            HapticsArbitrator.Tick(_fakeClock);
            _pulses.Clear();

            bool sidearmReloaded = false;
            _sidearm.ReloadCompleted += () => sidearmReloaded = true;
            Assert.IsTrue(_sidearm.StartReload());
            Assert.AreEqual(0, _pulses.Count);

            waited = 0f;
            while (!sidearmReloaded && waited < 2.5f)
            {
                yield return null;
                waited += Time.deltaTime;
            }

            Assert.IsTrue(sidearmReloaded, "Sidearm reload should complete.");
            Assert.AreEqual(1, _pulses.Count, "Sidearm reload completion must trigger a light haptic pulse.");
            Assert.AreEqual(HapticHand.Left, _pulses[0].Hand);
            Assert.AreEqual(HapticPriority.UtilityTick, _pulses[0].Priority);
            Assert.Less(_pulses[0].Amplitude, WeaponHaptics.SidearmShotAmplitude * 0.6f, "Reload pulse must be clearly weaker than a sidearm shot.");
        }

        [UnityTest]
        public IEnumerator WeaponRecoil_NotCutOffByLiveThreatHapticsWarningPulse()
        {
            // Spawn a real ThreatHaptics + nearby stair enemy so AUD-02 actively fires ThreatWarning pulses
            GameObject nestGo = new GameObject("Nest");
            nestGo.transform.SetParent(_root.transform, false);
            nestGo.transform.position = Vector3.zero;

            GameObject threatGo = new GameObject("ThreatHaptics");
            threatGo.transform.SetParent(_root.transform, false);
            ThreatHaptics threat = threatGo.AddComponent<ThreatHaptics>();
            threat.NestOverride = nestGo.transform;

#if UNITY_EDITOR
            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
#else
            GameObject targetPrefab = null;
#endif
            Assert.IsNotNull(targetPrefab);
            GameObject enemyGo = Object.Instantiate(targetPrefab, new Vector3(0f, 0f, -4f), Quaternion.identity, _root.transform);
            TestTarget enemy = enemyGo.GetComponent<TestTarget>();
            Assert.IsNotNull(enemy);
#if UNITY_EDITOR
            SerializedObject enemySo = new SerializedObject(enemy);
            enemySo.FindProperty("isOnStairs").boolValue = true;
            enemySo.ApplyModifiedPropertiesWithoutUndo();
#endif

            GameSignals.RunState = RunState.Playing;
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);

            // Hold rifle with both hands
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _leftHand.transform.position = _rifle.ForeEnd.transform.position;
            _rifleGripInteractable.SetSelector(_rightHand);
            _rifleForeEndInteractable.SetSelector(_leftHand);
            yield return null;

            _pulses.Clear();

            // Fire rifle -> WeaponRecoil starts on BOTH hands
            _rifle.Fire();
            Assert.IsTrue(HapticsArbitrator.IsRecoilActive(HapticHand.Left));
            Assert.IsTrue(HapticsArbitrator.IsRecoilActive(HapticHand.Right));
            Assert.AreEqual(WeaponHaptics.RifleShotAmplitude, _backend.LastLeftAmplitude, 0.001f);
            Assert.AreEqual(WeaponHaptics.RifleShotAmplitude, _backend.LastRightAmplitude, 0.001f);

            // Mid-recoil (halfway through 0.12 s): ThreatHaptics steps and tries to emit a ThreatWarning pulse
            Assert.IsTrue(enemy.IsAlive, "Stair threat enemy must still be alive behind the nest.");
            _fakeClock += WeaponHaptics.RifleShotDuration * 0.5f;
            threat.StepHaptics(0.3f);
            Assert.IsTrue(threat.IsWarningActive, "ThreatHaptics must be actively trying to warn during rifle recoil.");

            Assert.AreEqual(WeaponHaptics.RifleShotAmplitude, _backend.LastLeftAmplitude, 0.001f,
                "ThreatWarning must NOT overwrite or cut off active rifle recoil on Left hand.");
            Assert.AreEqual(WeaponHaptics.RifleShotAmplitude, _backend.LastRightAmplitude, 0.001f,
                "ThreatWarning must NOT overwrite or cut off active rifle recoil on Right hand.");
            Assert.IsFalse(_pulses.Exists(p => p.Priority == HapticPriority.ThreatWarning),
                "ThreatWarning pulse must be suppressed while WeaponRecoil is active on both hands.");

            // After rifle recoil finishes, test Sidearm recoil on Right hand vs ThreatHaptics
            _fakeClock += WeaponHaptics.RifleShotDuration;
            HapticsArbitrator.Tick(_fakeClock);
            Assert.IsFalse(HapticsArbitrator.IsRecoilActive(HapticHand.Both));

            _rifleGripInteractable.SetSelector(null);
            _rifleForeEndInteractable.SetSelector(null);
            _rightHand.transform.SetPositionAndRotation(new Vector3(0.25f, 1.4f, 0.5f), Quaternion.identity);
            _sidearmGripInteractable.SetSelector(_rightHand);
            yield return null;

            _pulses.Clear();
            Assert.IsTrue(_sidearm.TryFire());
            Assert.IsTrue(HapticsArbitrator.IsRecoilActive(HapticHand.Right));
            Assert.AreEqual(WeaponHaptics.SidearmShotAmplitude, _backend.LastRightAmplitude, 0.001f);

            // Mid-sidearm recoil: ThreatHaptics must NOT cut off Right hand (recoil active)
            _fakeClock += WeaponHaptics.SidearmShotDuration * 0.5f;
            threat.StepHaptics(0.3f);
            Assert.AreEqual(WeaponHaptics.SidearmShotAmplitude, _backend.LastRightAmplitude, 0.001f,
                "ThreatWarning must NOT cut off active sidearm recoil on the holding hand.");
            Assert.IsFalse(_pulses.Exists(p => p.Hand == HapticHand.Right && p.Priority == HapticPriority.ThreatWarning));

            // After sidearm recoil finishes, ThreatHaptics resumes on Right hand too
            _fakeClock += WeaponHaptics.SidearmShotDuration;
            HapticsArbitrator.Tick(_fakeClock);
            threat.StepHaptics(0.3f);
            Assert.IsTrue(_pulses.Exists(p => p.Hand == HapticHand.Right && p.Priority == HapticPriority.ThreatWarning),
                "Once sidearm recoil ends, ThreatHaptics warning pulses must resume on Right hand.");
        }

        private static float PitchDegrees(Vector3 localDir)
        {
            localDir.Normalize();
            return Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private sealed class RecordingHapticsBackend : IHapticsBackend
        {
            public float LastLeftAmplitude { get; private set; }
            public float LastRightAmplitude { get; private set; }

            public void SetVibration(HapticHand singleHand, float frequency, float amplitude)
            {
                if (singleHand == HapticHand.Left) LastLeftAmplitude = amplitude;
                else if (singleHand == HapticHand.Right) LastRightAmplitude = amplitude;
            }
        }

        private sealed class FakeInteractable : MonoBehaviour, IInteractableView
        {
            private readonly List<IInteractorView> _selecting = new List<IInteractorView>();

            public object Data => null;
            public InteractableState State => _selecting.Count > 0 ? InteractableState.Select : InteractableState.Normal;
            public int MaxInteractors { get; set; } = 1;
            public int MaxSelectingInteractors { get; set; } = 1;
            public IEnumerable<IInteractorView> InteractorViews => _selecting;
            public IEnumerable<IInteractorView> SelectingInteractorViews => _selecting;

            public event Action<InteractableStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewRemoved { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewRemoved { add { } remove { } }

            public void SetSelector(IInteractorView interactor)
            {
                _selecting.Clear();
                if (interactor != null) _selecting.Add(interactor);
            }
        }

        private sealed class FakeHand : MonoBehaviour, IInteractorView, IController
        {
            public Handedness Handedness { get; set; } = Handedness.Right;
            public ControllerButtonUsage ActiveButtons { get; set; } = ControllerButtonUsage.None;

            public object Data => null;
            public InteractorState State => InteractorState.Select;
            public bool HasCandidate => false;
            public object CandidateProperties => null;
            public bool HasInteractable => false;
            public bool HasSelectedInteractable => true;
            public int Identifier => GetHashCode();

            public event Action<InteractorStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action WhenPreprocessed { add { } remove { } }
            public event Action WhenProcessed { add { } remove { } }
            public event Action WhenPostprocessed { add { } remove { } }
            public event Action WhenUpdated { add { } remove { } }

            public bool IsConnected => true;
            public bool IsPoseValid => true;
            public bool IsPointerPoseValid => true;
            public float Scale => 1f;
            public ControllerInput ControllerInput => default;

            public bool IsButtonUsageAnyActive(ControllerButtonUsage buttonUsage) => (ActiveButtons & buttonUsage) != 0;
            public bool IsButtonUsageAllActive(ControllerButtonUsage buttonUsage) => (ActiveButtons & buttonUsage) == buttonUsage;
            public bool TryGetPose(out Pose pose) { pose = new Pose(transform.position, transform.rotation); return true; }
            public bool TryGetPointerPose(out Pose pose) { pose = new Pose(transform.position, transform.rotation); return true; }
        }
    }
}
