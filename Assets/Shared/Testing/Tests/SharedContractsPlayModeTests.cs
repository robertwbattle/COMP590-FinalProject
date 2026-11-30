using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Shared.Tests
{
    public class SharedContractsPlayModeTests
    {
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";
        private readonly List<GameObject> spawnedObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawnedObjects.Count; i++)
            {
                if (spawnedObjects[i] != null)
                {
                    Object.DestroyImmediate(spawnedObjects[i]);
                }
            }

            spawnedObjects.Clear();
            GameSignals.Reset();
        }

        private GameObject InstantiateTestTarget(Vector3 position)
        {
#if UNITY_EDITOR
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            Assert.IsNotNull(prefab, $"Could not load {TestTargetPrefabPath}");
            GameObject instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawnedObjects.Add(instance);
            return instance;
#else
            Assert.Fail("TestTarget prefab loading requires UNITY_EDITOR.");
            return null;
#endif
        }

        [UnityTest]
        public IEnumerator TestTarget_RaycastBody50Survives_Head50KillsOnceWithRightKillInfo()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Assert.GreaterOrEqual(enemyLayer, 0, "Enemy layer must exist.");
            Assert.GreaterOrEqual(LayerMask.NameToLayer("Player"), 0, "Player layer must exist.");
            Assert.GreaterOrEqual(LayerMask.NameToLayer("Drone"), 0, "Drone layer must exist.");

            int spawnedCount = 0;
            GameSignals.EnemySpawned += _ => spawnedCount++;

            GameObject go = InstantiateTestTarget(Vector3.zero);
            TestTarget target = go.GetComponent<TestTarget>();
            Assert.IsNotNull(target);
            Assert.AreEqual(enemyLayer, go.layer);
            Assert.AreEqual(1, spawnedCount);
            Assert.AreEqual(1, GameSignals.ActiveEnemies.Count);

            yield return new WaitForFixedUpdate();

            int killCount = 0;
            KillInfo lastKill = default;
            GameSignals.EnemyKilled += info =>
            {
                killCount++;
                lastKill = info;
            };

            // Raycast body for 50 damage -> should NOT kill
            Vector3 bodyOrigin = new Vector3(0f, 0.72f, -5f);
            bool hitBody = Physics.Raycast(bodyOrigin, Vector3.forward, out RaycastHit bodyHit, 20f, 1 << enemyLayer);
            Assert.IsTrue(hitBody, "Raycast should hit TestTarget body collider on Enemy layer.");
            HitZone bodyZone = bodyHit.collider.GetComponent<HitZone>();
            Assert.IsNotNull(bodyZone);
            Assert.AreEqual(HitZoneType.Body, bodyZone.Zone);
            Assert.AreSame(target, bodyZone.Owner);

            bodyZone.Owner.TakeHit(new HitInfo
            {
                Weapon = WeaponType.Sidearm,
                Damage = 50f,
                Point = bodyHit.point,
                Direction = Vector3.forward,
                ThroughWall = false
            }, bodyZone.Zone);

            Assert.IsTrue(target.IsAlive, "Body hit for 50 should not kill a 100 HP target.");
            Assert.AreEqual(50f, target.CurrentHealth, 0.01f);
            Assert.AreEqual(0, killCount);

            // Fresh target: raycast head for 50 damage -> 50 * 2 = 100 -> kills in one shot
            GameObject headTargetGo = InstantiateTestTarget(new Vector3(5f, 0f, 0f));
            TestTarget headTarget = headTargetGo.GetComponent<TestTarget>();
            yield return new WaitForFixedUpdate();

            Vector3 headOrigin = new Vector3(5f, 1.62f, -5f);
            bool hitHead = Physics.Raycast(headOrigin, Vector3.forward, out RaycastHit headHit, 20f, 1 << enemyLayer);
            Assert.IsTrue(hitHead, "Raycast should hit TestTarget head collider on Enemy layer.");
            HitZone headZone = headHit.collider.GetComponent<HitZone>();
            Assert.IsNotNull(headZone);
            Assert.AreEqual(HitZoneType.Head, headZone.Zone);
            Assert.AreSame(headTarget, headZone.Owner);

            headZone.Owner.TakeHit(new HitInfo
            {
                Weapon = WeaponType.Rifle,
                Damage = 50f,
                Point = headHit.point,
                Direction = Vector3.forward,
                ThroughWall = true
            }, headZone.Zone);

            Assert.IsFalse(headTarget.IsAlive, "Head hit for 50 (x2 = 100) should kill target.");
            Assert.AreEqual(1, killCount, "EnemyKilled should fire once on death.");
            Assert.AreEqual(WeaponType.Rifle, lastKill.Weapon);
            Assert.IsTrue(lastKill.Headshot);
            Assert.IsTrue(lastKill.ThroughWall);
            Assert.IsFalse(lastKill.WasTagged);
            Assert.IsFalse(lastKill.IsFlanker);

            // Second hit after death does nothing
            headZone.Owner.TakeHit(new HitInfo { Weapon = WeaponType.Rifle, Damage = 100f }, HitZoneType.Head);
            Assert.AreEqual(1, killCount, "Hits after death must not re-fire EnemyKilled.");
        }

        [UnityTest]
        public IEnumerator TestTarget_TagTurnsRedAndFiresOnce()
        {
            GameObject go = InstantiateTestTarget(Vector3.zero);
            TestTarget target = go.GetComponent<TestTarget>();
            yield return null;

            int tagCount = 0;
            ITaggable taggedRef = null;
            GameSignals.EnemyTagged += t =>
            {
                tagCount++;
                taggedRef = t;
            };

            Assert.IsFalse(target.IsTagged);
            Assert.GreaterOrEqual(target.Renderers.Count, 2);

            target.Tag();
            Assert.IsTrue(target.IsTagged);
            Assert.AreEqual(1, tagCount);
            Assert.AreSame(target, taggedRef);

            foreach (Renderer r in target.Renderers)
            {
                Material mat = r.sharedMaterial;
                Color c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                Assert.Greater(c.r, 0.7f, "Tagged material should be red.");
                Assert.Less(c.g, 0.3f, "Tagged material should be red.");
                Assert.Less(c.b, 0.3f, "Tagged material should be red.");
            }

            // Second Tag() call does nothing
            target.Tag();
            Assert.AreEqual(1, tagCount, "Second Tag() call must not fire EnemyTagged again.");

            // Killing tagged target reports WasTagged = true
            KillInfo lastKill = default;
            GameSignals.EnemyKilled += info => lastKill = info;
            target.TakeHit(new HitInfo { Weapon = WeaponType.Rifle, Damage = 100f }, HitZoneType.Body);
            Assert.IsTrue(lastKill.WasTagged);
        }

        [UnityTest]
        public IEnumerator SignalsDebugger_RaisesEveryEventAndSetsEveryStateAndAutoRampsDanger()
        {
            GameObject go = new GameObject("SignalsDebuggerHost");
            spawnedObjects.Add(go);
            SignalsDebugger debugger = go.AddComponent<SignalsDebugger>();
            yield return null;

            int runStarted = 0, runEnded = 0, playerCaught = 0, waveStarted = 0, waveCleared = 0;
            int enemySpawned = 0, enemyKilled = 0, enemyTagged = 0, modeChanged = 0, dangerStageChanged = 0, scoreChanged = 0;

            GameSignals.RunStarted += () => runStarted++;
            GameSignals.RunEnded += _ => runEnded++;
            GameSignals.PlayerCaught += _ => playerCaught++;
            GameSignals.WaveStarted += _ => waveStarted++;
            GameSignals.WaveCleared += _ => waveCleared++;
            GameSignals.EnemySpawned += _ => enemySpawned++;
            GameSignals.EnemyKilled += _ => enemyKilled++;
            GameSignals.EnemyTagged += _ => enemyTagged++;
            GameSignals.ModeChanged += _ => modeChanged++;
            GameSignals.DangerStageChanged += _ => dangerStageChanged++;
            GameSignals.ScoreChanged += _ => scoreChanged++;

            debugger.SetRunState(RunState.Playing);
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);

            debugger.SetCurrentMode(PlayerMode.Drone);
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);

            debugger.SetCurrentWave(3);
            Assert.AreEqual(3, GameSignals.CurrentWave);

            debugger.SetScore(250);
            Assert.AreEqual(250, GameSignals.Score);

            debugger.SetDangerSeconds(15f);
            Assert.AreEqual(15f, GameSignals.DroneDangerSeconds, 0.01f);
            Assert.AreEqual(DangerStage.Footsteps, GameSignals.DangerStage);

            debugger.TriggerRunStarted();
            debugger.TriggerRunEnded();
            debugger.TriggerPlayerCaught();
            debugger.TriggerWaveStarted();
            debugger.TriggerWaveCleared();
            debugger.TriggerEnemySpawned();
            debugger.TriggerEnemyKilled();
            debugger.TriggerEnemyTagged();
            debugger.TriggerModeChanged();
            debugger.TriggerDangerStageChanged();
            debugger.TriggerScoreChanged();

            Assert.AreEqual(1, runStarted);
            Assert.AreEqual(1, runEnded);
            Assert.AreEqual(1, playerCaught);
            Assert.AreEqual(1, waveStarted);
            Assert.AreEqual(1, waveCleared);
            Assert.AreEqual(1, enemySpawned);
            Assert.AreEqual(1, enemyKilled);
            Assert.AreEqual(1, enemyTagged);
            Assert.GreaterOrEqual(modeChanged, 1);
            Assert.GreaterOrEqual(dangerStageChanged, 1);
            Assert.GreaterOrEqual(scoreChanged, 1);

            // Auto ramp danger 0 -> 25 -> 0
            GameSignals.Reset();
            List<DangerStage> stages = new List<DangerStage>();
            GameSignals.DangerStageChanged += s => stages.Add(s);

            for (int i = 0; i < 52; i++)
            {
                debugger.StepAutoRampDanger(1f);
            }

            CollectionAssert.Contains(stages, DangerStage.Footsteps);
            CollectionAssert.Contains(stages, DangerStage.Stairs);
            CollectionAssert.Contains(stages, DangerStage.Safe);
            Assert.Less(GameSignals.DroneDangerSeconds, 5f, "Auto ramp should loop back down to 0.");
        }

        [Test]
        public void GameSignals_ResetClearsAllSubscribersAndState_AndHasSubsystemRegistrationAttribute()
        {
            MethodInfo resetMethod = typeof(GameSignals).GetMethod(nameof(GameSignals.Reset), BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(resetMethod);
            RuntimeInitializeOnLoadMethodAttribute attr = resetMethod.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
            Assert.IsNotNull(attr, "GameSignals.Reset must have [RuntimeInitializeOnLoadMethod(SubsystemRegistration)].");
            Assert.AreEqual(RuntimeInitializeLoadType.SubsystemRegistration, attr.loadType);

            bool fired = false;
            GameSignals.RunStarted += () => fired = true;
            GameSignals.RunState = RunState.GameOver;
            GameSignals.CurrentMode = PlayerMode.Drone;
            GameSignals.DroneDangerSeconds = 18f;
            GameSignals.DangerStage = DangerStage.Footsteps;
            GameSignals.CurrentWave = 4;
            GameSignals.Score = 900;

            GameSignals.Reset();

            Assert.AreEqual(RunState.Ready, GameSignals.RunState);
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            Assert.AreEqual(0f, GameSignals.DroneDangerSeconds);
            Assert.AreEqual(DangerStage.Safe, GameSignals.DangerStage);
            Assert.AreEqual(0, GameSignals.CurrentWave);
            Assert.AreEqual(0, GameSignals.Score);
            Assert.AreEqual(0, GameSignals.ActiveEnemies.Count);

            GameSignals.RaiseRunStarted();
            Assert.IsFalse(fired, "Reset must clear stale subscribers.");
        }
    }
}
