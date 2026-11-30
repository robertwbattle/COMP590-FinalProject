using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class DroneScannerPlayModeTests
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        private GameObject testRoot;
        private PlayerRigRefs rigRefs;
        private TowerAnchors anchors;
        private DroneModeController modeController;
        private DroneScanner scanner;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RunState = RunState.Playing;

            testRoot = new GameObject("DroneScannerTestRoot");

            GameObject anchorsGo = new GameObject("TowerAnchors");
            anchorsGo.transform.SetParent(testRoot.transform, false);
            anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 10f, -15f));
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(0f, 1.0f, 0f));
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 0f, -15f));

            GameObject rigGo = new GameObject("MockPlayerRig");
            rigGo.transform.SetParent(testRoot.transform, false);
            rigGo.transform.position = anchors.Nest.position;
            rigRefs = rigGo.AddComponent<PlayerRigRefs>();
            rigRefs.Root = rigGo.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = Vector3.zero;
            headGo.transform.localRotation = Quaternion.identity;
            rigRefs.Head = headGo.transform;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(prefab, $"Missing Drone prefab at {DronePrefabPath}");
            GameObject droneGo = Object.Instantiate(prefab, testRoot.transform);

            modeController = droneGo.GetComponent<DroneModeController>();
            scanner = droneGo.GetComponentInChildren<DroneScanner>(true);

            Assert.IsNotNull(modeController);
            Assert.IsNotNull(scanner, "DroneScanner nested prefab must be mounted on Drone.prefab");
            Assert.IsNotNull(scanner.HeatSilhouetteMaterial);
            Assert.IsNotNull(scanner.TagFlashMaterial);
            Assert.IsNotNull(scanner.ReticleRenderer);

            modeController.FadeDurationSeconds = 0f;
            modeController.SetReferences(rigRefs, anchors);
            scanner.SetReferences(modeController, rigRefs);
        }

        [TearDown]
        public void TearDown()
        {
            if (testRoot != null)
            {
                Object.DestroyImmediate(testRoot);
            }

            GameSignals.Reset();
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private TestTarget SpawnTarget(Vector3 pos, string name = "Target")
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            Assert.IsNotNull(prefab, "TestTarget prefab missing");
            GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity, testRoot.transform);
            go.name = name;
            return go.GetComponent<TestTarget>();
        }

        private void LookAtPoint(Vector3 targetPoint)
        {
            Vector3 dir = (targetPoint - rigRefs.Head.position).normalized;
            rigRefs.Head.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        [UnityTest]
        public IEnumerator Silhouettes_ShowWithin15mThroughWalls_AndDisappearBeyond15mAndInTowerMode()
        {
            // Solid wall between drone and targets
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(testRoot.transform, false);
            wall.transform.position = new Vector3(0f, 2f, 5f);
            wall.transform.localScale = new Vector3(20f, 5f, 0.5f);

            TestTarget nearTarget = SpawnTarget(new Vector3(0f, 0f, 12f), "NearTarget_12m");
            TestTarget farTarget = SpawnTarget(new Vector3(0f, 0f, 18f), "FarTarget_18m");
            yield return null;

            // In tower mode: no scanner silhouettes and reticle hidden
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            Assert.IsFalse(scanner.Highlighter.HasActiveHighlight(nearTarget));
            Assert.IsFalse(scanner.Highlighter.HasActiveHighlight(farTarget));
            Assert.IsFalse(scanner.ReticleRenderer.enabled);

            // Switch to drone mode
            Assert.IsTrue(modeController.ToggleMode());
            yield return null;
            yield return null;

            Assert.IsTrue(scanner.ReticleRenderer.enabled, "Reticle must be visible in drone mode");
            Assert.IsTrue(scanner.Highlighter.HasActiveHighlight(nearTarget),
                "Target within 15 m behind wall must show heat silhouette in drone mode");
            Assert.AreEqual(scanner.HeatSilhouetteMaterial, scanner.Highlighter.GetActiveMaterial(nearTarget));
            Assert.IsFalse(scanner.Highlighter.HasActiveHighlight(farTarget),
                "Target beyond 15 m must NOT show scanner silhouette");

            // Move near target beyond 15 m -> silhouette disappears
            nearTarget.transform.position = new Vector3(0f, 0f, 17f);
            yield return null;
            yield return null;
            Assert.IsFalse(scanner.Highlighter.HasActiveHighlight(nearTarget),
                "Silhouette must disappear when target moves beyond 15 m");

            // Move back in range, then return to tower -> scanner silhouettes clear
            nearTarget.transform.position = new Vector3(0f, 0f, 10f);
            yield return null;
            yield return null;
            Assert.IsTrue(scanner.Highlighter.HasActiveHighlight(nearTarget));

            Assert.IsTrue(modeController.ToggleMode());
            yield return null;
            Assert.IsFalse(scanner.Highlighter.HasActiveHighlight(nearTarget),
                "Scanner silhouettes must clear when leaving drone mode");
            Assert.IsFalse(scanner.ReticleRenderer.enabled);
        }

        [UnityTest]
        public IEnumerator Trigger_TagsTargetBehindWall_RaisesEnemyTagged_PlaysPingAndFlashes()
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(testRoot.transform, false);
            wall.transform.position = new Vector3(0f, 2f, 5f);
            wall.transform.localScale = new Vector3(20f, 5f, 0.5f);

            TestTarget target = SpawnTarget(new Vector3(0f, 0f, 10f), "WallBlockedTarget");
            ITaggable eventTarget = null;
            int tagEventCount = 0;
            GameSignals.EnemyTagged += t => { eventTarget = t; tagEventCount++; };

            Assert.IsTrue(modeController.ToggleMode());
            yield return null;
            yield return null;

            LookAtPoint(target.transform.position + Vector3.up * 0.9f);
            yield return null;

            ITaggable tagged = scanner.TryTagTarget();
            Assert.AreSame(target, tagged, "Trigger should tag target behind opaque wall within 15 m and 5 deg");
            Assert.IsTrue(target.IsTagged);
            Assert.AreEqual(1, tagEventCount);
            Assert.AreSame(target, eventTarget);
            Assert.AreEqual(1, scanner.PingCount, "Tagging must trigger ping feedback");
            Assert.IsTrue(scanner.IsFlashing(target), "Tagging must start a short flash on the silhouette");
            Assert.AreEqual(scanner.TagFlashMaterial, scanner.Highlighter.GetActiveMaterial(target));

            // Tagging the same already-tagged target again does nothing (no ping, no extra event)
            ITaggable secondAttempt = scanner.TryTagTarget();
            Assert.IsNull(secondAttempt, "Already-tagged target must not re-tag");
            Assert.AreEqual(1, tagEventCount);
            Assert.AreEqual(1, scanner.PingCount, "Already-tagged target must not play ping");

            // After flash duration expires, silhouette returns to heat material
            yield return new WaitForSeconds(scanner.TagFlashDuration + 0.08f);
            Assert.IsFalse(scanner.IsFlashing(target));
            Assert.AreEqual(scanner.HeatSilhouetteMaterial, scanner.Highlighter.GetActiveMaterial(target));
        }

        [UnityTest]
        public IEnumerator TwoCloseTargets_TagsNearestToReticle()
        {
            // Place two targets within 5 deg cone at 10 m:
            // TargetA at x=0.15 (0.86 deg from +Z), TargetB at x=0.55 (3.15 deg from +Z)
            TestTarget targetA = SpawnTarget(new Vector3(0.15f, 0f, 10f), "TargetA_Closer");
            TestTarget targetB = SpawnTarget(new Vector3(0.55f, 0f, 10f), "TargetB_Further");

            Assert.IsTrue(modeController.ToggleMode());
            yield return null;
            yield return null;

            LookAtPoint(new Vector3(0f, 0.9f, 10f));
            yield return null;

            ITaggable tagged = scanner.TryTagTarget();
            Assert.AreSame(targetA, tagged, "Must tag the target nearest the reticle center");
            Assert.IsTrue(targetA.IsTagged);
            Assert.IsFalse(targetB.IsTagged);

            // Aim directly at TargetB -> now tags TargetB
            LookAtPoint(targetB.transform.position + Vector3.up * 0.9f);
            yield return null;
            ITaggable taggedSecond = scanner.TryTagTarget();
            Assert.AreSame(targetB, taggedSecond);
            Assert.IsTrue(targetB.IsTagged);
        }

        [UnityTest]
        public IEnumerator NoTargetInCone_OrOutOfRange_TriggerDoesNothing()
        {
            // Target outside 5 deg cone (~20 deg to the side at 10 m) and target outside 15 m range
            TestTarget offAngle = SpawnTarget(new Vector3(4f, 0f, 10f), "OffAngleTarget");
            TestTarget outOfRange = SpawnTarget(new Vector3(0f, 0f, 18f), "OutOfRangeTarget");

            int tagEventCount = 0;
            GameSignals.EnemyTagged += _ => tagEventCount++;

            Assert.IsTrue(modeController.ToggleMode());
            yield return null;
            yield return null;

            LookAtPoint(new Vector3(0f, 0.9f, 10f));
            yield return null;

            ITaggable result = scanner.TryTagTarget();
            Assert.IsNull(result, "Trigger must do nothing when no target is inside 5 deg cone and 15 m range");
            Assert.IsFalse(offAngle.IsTagged);
            Assert.IsFalse(outOfRange.IsTagged);
            Assert.AreEqual(0, tagEventCount);
            Assert.AreEqual(0, scanner.PingCount);
        }
    }
}
