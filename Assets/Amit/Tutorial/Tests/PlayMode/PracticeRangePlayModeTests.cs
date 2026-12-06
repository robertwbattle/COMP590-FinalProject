using System.Collections;
using System.Collections.Generic;
using BlindSpot.Drone;
using BlindSpot.Enemies;
using BlindSpot.GameFlow;
using BlindSpot.Shared;
using BlindSpot.Weapons;
using NUnit.Framework;
using Oculus.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace BlindSpot.Tutorial.Tests
{
    public class PracticeRangePlayModeTests
    {
        private const string PracticeRangePrefabPath = "Assets/Amit/Tutorial/Prefabs/PracticeRange.prefab";
        private const string GameFlowPrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RunState = RunState.Ready;
            GameSignals.CurrentMode = PlayerMode.Tower;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }

            spawned.Clear();
            GameSignals.Reset();
        }

        private GameObject Track(GameObject go)
        {
            if (go != null) spawned.Add(go);
            return go;
        }

        [UnityTest]
        public IEnumerator PracticeHits_GiveNoScore_NoWaveChange_NoFlankers_AndNoDanger()
        {
            GameObject esGo = Track(new GameObject("EventSystem"));
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<PointableCanvasModule>();

            GameObject gameFlowGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GameFlowPrefabPath)));
            ScoreKeeper scoreKeeper = gameFlowGo.GetComponentInChildren<ScoreKeeper>(true);
            Assert.IsNotNull(scoreKeeper);

            GameObject dangerGo = Track(new GameObject("DangerMeter"));
            DroneDangerMeter dangerMeter = dangerGo.AddComponent<DroneDangerMeter>();

            GameObject dirGo = Track(new GameObject("Director"));
            dirGo.AddComponent<EnemyDirector>();
            FlankerSpawner flankerSpawner = dirGo.AddComponent<FlankerSpawner>();

            GameObject rangeGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PracticeRangePrefabPath)));
            PracticeRangeController range = rangeGo.GetComponent<PracticeRangeController>();
            Assert.IsNotNull(range);

            yield return null;

            Assert.AreEqual(RunState.Ready, GameSignals.RunState);
            Assert.IsTrue(range.IsPracticeActive);
            Assert.GreaterOrEqual(range.PracticeTargets.Count, 4);

            int enemyKilledSignals = 0;
            void OnKill(KillInfo _) => enemyKilledSignals++;
            GameSignals.EnemyKilled += OnKill;
            try
            {
                // Hit every street practice target
                for (int i = 0; i < range.PracticeTargets.Count; i++)
                {
                    PracticeTarget target = range.PracticeTargets[i];
                    if (target.IsHiddenBuildingTarget) continue;
                    target.TakeHit(new HitInfo
                    {
                        Damage = 100f,
                        Weapon = WeaponType.Rifle,
                        Point = target.transform.position,
                        ThroughWall = false
                    }, HitZoneType.Head);

                    Assert.AreEqual(1, target.HitCount, "Practice target must register the hit.");
                }

                // Fly drone during Ready -> DRN-07 danger meter must stay 0 and ENM-04 must spawn 0 flankers
                GameSignals.CurrentMode = PlayerMode.Drone;
                dangerMeter.Tick(15f);
                GameSignals.RaiseDangerStageChanged(DangerStage.Footsteps);

                Assert.AreEqual(0, enemyKilledSignals, "Practice hits must never raise EnemyKilled.");
                Assert.AreEqual(0, GameSignals.Score, "Practice hits must grant zero score.");
                Assert.AreEqual(0, scoreKeeper.CurrentScore);
                Assert.AreEqual(0, GameSignals.CurrentWave, "Practice hits must never change wave.");
                Assert.AreEqual(0f, GameSignals.DroneDangerSeconds, 0.001f, "Ready state must not fill danger meter.");
                Assert.AreEqual(0, flankerSpawner.SpawnedFlankerCount, "Ready state must not spawn flankers.");
            }
            finally
            {
                GameSignals.EnemyKilled -= OnKill;
            }
        }

        [UnityTest]
        public IEnumerator RunStarted_ClearsEveryPracticeTargetAndHint_AndUnregistersFromActiveEnemies()
        {
            GameObject rangeGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PracticeRangePrefabPath)));
            PracticeRangeController range = rangeGo.GetComponent<PracticeRangeController>();
            Assert.IsNotNull(range);

            yield return null;

            Assert.IsTrue(range.IsPracticeActive);
            Assert.AreEqual(4, GameSignals.ActiveEnemies.Count, "All 4 practice targets should be scannable while Ready.");
            Assert.IsTrue(range.GripRifleHint.activeSelf);
            Assert.IsTrue(range.WorkBoltHint.activeSelf);
            Assert.IsTrue(range.FlyDroneHint.activeSelf);
            Assert.IsTrue(range.TagTargetHint.activeSelf);

            // Start the run
            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            yield return null;

            Assert.IsFalse(range.IsPracticeActive, "Practice range must deactivate on RunStarted.");
            Assert.AreEqual(0, GameSignals.ActiveEnemies.Count, "All practice targets must unregister on RunStarted.");
            Assert.IsFalse(range.GripRifleHint.activeSelf);
            Assert.IsFalse(range.WorkBoltHint.activeSelf);
            Assert.IsFalse(range.FlyDroneHint.activeSelf);
            Assert.IsFalse(range.TagTargetHint.activeSelf);

            for (int i = 0; i < range.PracticeTargets.Count; i++)
            {
                Assert.IsFalse(range.PracticeTargets[i].gameObject.activeSelf, "Every practice target must be hidden on RunStarted.");
            }
        }

        [UnityTest]
        public IEnumerator HiddenPracticeTarget_CanBeScannedAndTaggedByDrone_OutlinedInTower_AndClearsHints()
        {
            // Minimal PlayerRig
            GameObject rigGo = Track(new GameObject("TestPlayerRig"));
            rigGo.transform.position = new Vector3(0f, 15f, 3.8f);
            PlayerRigRefs rig = rigGo.AddComponent<PlayerRigRefs>();
            rig.Root = rigGo.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            headGo.AddComponent<Camera>().tag = "MainCamera";
            headGo.AddComponent<AudioListener>();
            rig.Head = headGo.transform;

            GameObject anchorsGo = Track(new GameObject("TowerAnchors"));
            TowerAnchors anchors = anchorsGo.AddComponent<TowerAnchors>();
            GameObject launchGo = new GameObject("DroneLaunch");
            launchGo.transform.SetParent(anchorsGo.transform, false);
            launchGo.transform.position = new Vector3(2.4f, 16.6f, 3.8f);
            anchors.DroneLaunch = launchGo.transform;

            GameObject rifleGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath), new Vector3(0f, 15.9f, 4.7f), Quaternion.identity));
            MountedRifle rifle = rifleGo.GetComponent<MountedRifle>();
            RifleAction rifleAction = rifleGo.GetComponent<RifleAction>();

            GameObject droneGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath)));
            DroneModeController droneMode = droneGo.GetComponent<DroneModeController>();
            DroneScanner scanner = droneGo.GetComponentInChildren<DroneScanner>(true);
            TaggedEnemyOutliner outliner = droneGo.GetComponentInChildren<TaggedEnemyOutliner>(true);
            droneMode.SetReferences(rig, anchors);

            GameObject rangeGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PracticeRangePrefabPath)));
            PracticeRangeController range = rangeGo.GetComponent<PracticeRangeController>();
            range.SetRifleReferences(rifle, rifleAction);

            yield return null;

            // Find the hidden building target
            PracticeTarget hiddenTarget = null;
            for (int i = 0; i < range.PracticeTargets.Count; i++)
            {
                if (range.PracticeTargets[i].IsHiddenBuildingTarget)
                {
                    hiddenTarget = range.PracticeTargets[i];
                    break;
                }
            }

            Assert.IsNotNull(hiddenTarget, "PracticeRange must contain a hidden building target.");

            // Place a wall between drone and hidden target to prove through-wall scanning works
            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = hiddenTarget.transform.position + new Vector3(-3f, 2f, 0f);
            wall.transform.localScale = new Vector3(0.4f, 6f, 10f);

            // Step 1 & 2: Grip & Bolt hints clear when completed
            range.MarkGripStepDone();
            Assert.IsFalse(range.GripRifleHint.activeSelf, "Grip hint should hide once gripped.");

            rifleAction.CycleBolt();
            Assert.IsTrue(range.BoltStepDone);
            Assert.IsFalse(range.WorkBoltHint.activeSelf, "Bolt hint should hide once bolt is worked.");

            // Step 3: Enter Drone mode -> FlyDrone hint clears
            droneMode.SwitchModeImmediate(PlayerMode.Drone);
            yield return null;
            Assert.IsTrue(range.DroneStepDone);
            Assert.IsFalse(range.FlyDroneHint.activeSelf, "Drone hint should hide once Drone mode is entered.");

            // Position drone within 8 m of hidden target (behind the wall), let mode controller sync rig, then aim Head straight at target
            scanner.SetReferences(droneMode, rig);
            Vector3 targetChest = hiddenTarget.transform.position + new Vector3(0f, 1.0f, 0f);
            Vector3 dronePos = hiddenTarget.transform.position + new Vector3(-7f, 1.6f, 0f);
            droneGo.transform.position = dronePos;
            droneGo.transform.rotation = Quaternion.LookRotation((targetChest - dronePos).normalized, Vector3.up);
            yield return null;
            rig.Head.rotation = Quaternion.LookRotation((targetChest - rig.Head.position).normalized, Vector3.up);
            yield return null;

            Assert.GreaterOrEqual(scanner.ActiveSilhouetteCount, 1, "DroneScanner must detect hidden target silhouette through wall.");

            // Step 4: Tag hidden target -> Tag hint clears
            ITaggable tagged = scanner.TryTagTarget();
            Assert.AreSame(hiddenTarget, tagged, "DroneScanner must tag the hidden practice target.");
            Assert.IsTrue(hiddenTarget.IsTagged);
            Assert.IsTrue(range.TagStepDone);
            Assert.IsFalse(range.TagTargetHint.activeSelf, "Tag hint should hide once target is tagged.");

            // Return to Tower -> TaggedEnemyOutliner shows outline on the tagged hidden target
            droneMode.SwitchModeImmediate(PlayerMode.Tower);
            yield return null;
            Assert.IsTrue(outliner.HasOutline(hiddenTarget), "Hidden target must be outlined from Tower after tagging.");
        }
    }
}
