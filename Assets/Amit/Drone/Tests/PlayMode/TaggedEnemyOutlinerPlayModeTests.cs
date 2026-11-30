using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class TaggedEnemyOutlinerPlayModeTests
    {
        private const string SandboxScenePath = "Assets/Amit/Drone/Scenes/TaggedOutlineSandbox.unity";

        private Scene _loadedScene;
        private DroneModeController _mode;
        private DroneScanner _scanner;
        private TaggedEnemyOutliner _outliner;
        private PlayerRigRefs _rig;
        private TestTarget _nearTag;
        private TestTarget _nearUntagged;
        private TestTarget _far150m;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameSignals.Reset();
            var op = EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            while (!op.isDone) yield return null;
            _loadedScene = SceneManager.GetActiveScene();
            yield return null;

            _mode = Object.FindFirstObjectByType<DroneModeController>();
            _scanner = Object.FindFirstObjectByType<DroneScanner>();
            _outliner = Object.FindFirstObjectByType<TaggedEnemyOutliner>();
            _rig = Object.FindFirstObjectByType<PlayerRigRefs>();

            Assert.IsNotNull(_mode, "DroneModeController missing in TaggedOutlineSandbox.");
            Assert.IsNotNull(_scanner, "DroneScanner missing in TaggedOutlineSandbox.");
            Assert.IsNotNull(_outliner, "TaggedEnemyOutliner missing in TaggedOutlineSandbox.");
            Assert.IsNotNull(_rig, "PlayerRigRefs missing in TaggedOutlineSandbox.");

            _nearTag = FindTarget("TestTarget_BehindWall_20m_Tag");
            _nearUntagged = FindTarget("TestTarget_BehindWall_20m_Untagged");
            _far150m = FindTarget("TestTarget_BehindWall_150m");

            Assert.IsNotNull(_nearTag, "TestTarget_BehindWall_20m_Tag missing.");
            Assert.IsNotNull(_nearUntagged, "TestTarget_BehindWall_20m_Untagged missing.");
            Assert.IsNotNull(_far150m, "TestTarget_BehindWall_150m missing.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameSignals.Reset();
            Scene clean = SceneManager.CreateScene($"CleanAfterDRN05_{System.Guid.NewGuid():N}");
            SceneManager.SetActiveScene(clean);
            if (_loadedScene.IsValid() && _loadedScene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(_loadedScene);
                while (unload != null && !unload.isDone) yield return null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator TagBehindWallInDrone_ShowsOutlineInTower_AndUntaggedStaysHidden()
        {
            // Confirm untagged enemies have zero outlines in tower mode
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            Assert.AreEqual(0, _outliner.ActiveOutlineCount, "Untagged targets must never show tower outlines.");
            Assert.IsFalse(_outliner.HasOutline(_nearTag));
            Assert.IsFalse(_outliner.HasOutline(_nearUntagged));

            // Enter drone mode and tag near target through Wall_16m
            yield return SwitchToMode(PlayerMode.Drone);
            _mode.transform.position = new Vector3(-2f, 1.2f, 12f);
            AimAtTarget(_nearTag);
            yield return null;

            ITaggable tagged = _scanner.TryTagTarget();
            Assert.AreSame(_nearTag, tagged, "Scanner should tag TestTarget_BehindWall_20m_Tag through Wall_16m.");
            Assert.IsTrue(_nearTag.IsTagged);
            Assert.AreEqual(0, _outliner.ActiveOutlineCount, "Tower outlines must remain hidden while in Drone mode.");

            // Return to tower mode: tagged enemy shows distinct cyan outline, untagged stays hidden
            yield return SwitchToMode(PlayerMode.Tower);
            yield return null;

            Assert.AreEqual(1, _outliner.ActiveOutlineCount, "Exactly one tagged target should show an outline in tower mode.");
            Assert.IsTrue(_outliner.HasOutline(_nearTag), "Tagged target behind wall must show tower outline.");
            Assert.IsFalse(_outliner.HasOutline(_nearUntagged), "Untagged target behind wall must stay hidden.");

            // Verify overlay shares DRN-04 through-wall shader and uses a clearly distinct color
            Material outlineMat = _outliner.TaggedOutlineMaterial;
            Material heatMat = _scanner.HeatSilhouetteMaterial;
            Assert.IsNotNull(outlineMat);
            Assert.IsNotNull(heatMat);
            Assert.AreEqual(heatMat.shader, outlineMat.shader, "DRN-05 must reuse DRN-04's through-wall shader.");

            Color outlineCore = outlineMat.GetColor("_CoreColor");
            Color heatCore = heatMat.GetColor("_CoreColor");
            float colorDist = Vector3.Distance(
                new Vector3(outlineCore.r, outlineCore.g, outlineCore.b),
                new Vector3(heatCore.r, heatCore.g, heatCore.b));
            Assert.Greater(colorDist, 0.8f, "Tower outline color should be clearly distinct from drone heat silhouette color.");
            Assert.Greater(outlineCore.b, outlineCore.r + 0.5f, "Tower outline should be cool blue/cyan.");
            Assert.Greater(heatCore.r, heatCore.b + 0.5f, "Drone heat silhouette should be warm orange/red.");

            Assert.IsTrue(HasEnabledOutlineProxy(_nearTag), "Tagged target should have enabled _TaggedOutline proxy renderers.");
            Assert.IsFalse(HasEnabledOutlineProxy(_nearUntagged), "Untagged target must not have enabled _TaggedOutline proxy renderers.");
        }

        [UnityTest]
        public IEnumerator OutlineVisibleAt150m_AndIncludedInScopeCameraCullingMask()
        {
            // Verify the 150 m target sits ~150 m from the tower nest behind Wall_144m
            TowerAnchors anchors = Object.FindFirstObjectByType<TowerAnchors>();
            Assert.IsNotNull(anchors);
            float distFromTower = Vector3.Distance(anchors.Nest.position, _far150m.transform.position);
            Assert.GreaterOrEqual(distFromTower, 149f, "Far target should be ~150 m from the tower.");

            // Tag the 150 m target and verify tower outline activates with distance-scaled expansion
            _far150m.Tag();
            yield return null;

            Assert.IsTrue(_outliner.HasOutline(_far150m), "Tagged enemy at 150 m should be outlined in tower mode.");
            Assert.Greater(_outliner.TaggedOutlineMaterial.GetFloat("_DistanceExpand"), 0f,
                "Outline material should scale vertex expansion with distance for 150 m readability.");

            // Verify overlay proxy renderers are enabled and visible to both Main Camera and RifleScope camera culling mask
            int playerLayer = LayerMask.NameToLayer("Player");
            int scopeMask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;

            MeshRenderer[] renderers = _far150m.GetComponentsInChildren<MeshRenderer>(true);
            int enabledOutlineProxies = 0;
            foreach (MeshRenderer r in renderers)
            {
                if (!r.gameObject.name.StartsWith("_TaggedOutline")) continue;
                Assert.IsTrue(r.enabled, "150 m outline proxy MeshRenderer should be enabled.");
                int layerBit = 1 << r.gameObject.layer;
                Assert.AreNotEqual(0, scopeMask & layerBit,
                    $"Outline proxy layer {r.gameObject.layer} must be included in RifleScope camera culling mask.");
                enabledOutlineProxies++;
            }

            Assert.Greater(enabledOutlineProxies, 0, "Expected at least one enabled _TaggedOutline proxy on 150 m target.");
        }

        [UnityTest]
        public IEnumerator OutlineDisappearsImmediately_WhenTargetDies()
        {
            _nearTag.Tag();
            yield return null;
            Assert.IsTrue(_outliner.HasOutline(_nearTag), "Tagged target should be outlined before death.");

            _nearTag.TakeHit(new HitInfo
            {
                Damage = 500f,
                Point = _nearTag.transform.position,
                Direction = Vector3.forward,
                Weapon = WeaponType.Rifle,
                ThroughWall = true,
            }, HitZoneType.Body);

            // Must disappear immediately on EnemyKilled (same frame) and stay cleared on next frame
            Assert.IsFalse(_outliner.HasOutline(_nearTag), "Outline must disappear immediately when target dies.");
            Assert.IsFalse(HasEnabledOutlineProxy(_nearTag), "Overlay proxy renderers must be disabled immediately on death.");

            yield return null;
            Assert.IsFalse(_outliner.HasOutline(_nearTag), "Outline must remain hidden after target death.");
        }

        [UnityTest]
        public IEnumerator OutlinesClearOnRunEnded_AndResumeOnNextRun()
        {
            _nearTag.Tag();
            _far150m.Tag();
            yield return null;
            Assert.AreEqual(2, _outliner.ActiveOutlineCount, "Both tagged targets should be outlined.");

            GameSignals.RaiseRunEnded(new RunResult { Score = 100, WaveReached = 1 });
            Assert.AreEqual(0, _outliner.ActiveOutlineCount, "Outlines must clear immediately on RunEnded.");
            Assert.IsFalse(HasEnabledOutlineProxy(_nearTag));
            Assert.IsFalse(HasEnabledOutlineProxy(_far150m));

            // Must remain cleared on subsequent frames even if sandbox targets remain tagged
            yield return null;
            yield return null;
            Assert.AreEqual(0, _outliner.ActiveOutlineCount, "Outlines must remain cleared after RunEnded.");

            // Next run starts and tagging a new enemy shows its outline again
            GameSignals.RaiseRunStarted();
            _nearUntagged.Tag();
            yield return null;
            Assert.IsTrue(_outliner.HasOutline(_nearUntagged), "Newly tagged target in next run should show an outline.");
        }

        private IEnumerator SwitchToMode(PlayerMode targetMode)
        {
            if (GameSignals.CurrentMode == targetMode) yield break;
            _mode.ToggleMode();
            float elapsed = 0f;
            while (_mode.IsTransitioning && elapsed < 2f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(targetMode, GameSignals.CurrentMode, $"Expected mode {targetMode}.");
        }

        private void AimAtTarget(TestTarget target)
        {
            Vector3 aimPoint = target.transform.position + Vector3.up * 0.9f;
            Vector3 origin = _mode.CameraPoint != null ? _mode.CameraPoint.position : _mode.transform.position;
            Quaternion desiredLook = Quaternion.LookRotation((aimPoint - origin).normalized, Vector3.up);

            // Rotate the drone body (compensated for any active XR/simulator head pose) so
            // DroneModeController.LateUpdate aligns the player rig without head tracking overwriting it.
            Quaternion headRelToRoot = Quaternion.identity;
            if (_rig.Root != null && _rig.Head != null)
            {
                headRelToRoot = Quaternion.Inverse(_rig.Root.rotation) * _rig.Head.rotation;
            }

            _mode.transform.rotation = desiredLook * Quaternion.Inverse(headRelToRoot);
        }

        private static bool HasEnabledOutlineProxy(TestTarget target)
        {
            MeshRenderer[] renderers = target.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].gameObject.name.StartsWith("_TaggedOutline") && renderers[i].enabled)
                {
                    return true;
                }
            }

            return false;
        }

        private static TestTarget FindTarget(string targetName)
        {
            GameObject go = GameObject.Find(targetName);
            return go != null ? go.GetComponent<TestTarget>() : null;
        }
    }
}
