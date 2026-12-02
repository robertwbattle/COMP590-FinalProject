using System;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BlindSpot.Jay.World.Tests
{
    /// <summary>Actual town colliders and the shared TestTarget in an isolated PhysX scene.</summary>
    public class ThinSurfaceRaycastTests
    {
        Scene scene;
        GameObject town;
        PhysicsScene physics;
        readonly RaycastHit[] hits = new RaycastHit[64];

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            physics = scene.GetPhysicsScene();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/World/Prefabs/Town.prefab");
            town = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        }

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        [TestCase(-39f)]
        [TestCase(39f)]
        public void NestShot_ReachesTestTargetThroughOneWoodWallOnEachCoveredRoute(float x)
        {
            var target = SpawnTarget(new Vector3(x, 0f, 44f));
            var origin = town.GetComponent<TowerAnchors>().Nest.position + Vector3.up * 1.6f;
            var hit = FirstSolidHit(origin, target.transform.position + Vector3.up * 1.2f, out int woodHits);
            Assert.AreEqual(1, woodHits, "The demonstration spot must need exactly one wood penetration.");
            Assert.AreEqual(target, hit.GetComponentInParent<TestTarget>(), "A solid obstacle blocked the covered-route shot.");
        }

        [TestCase("WoodFence_W1")]
        [TestCase("WoodFence_E1")]
        [TestCase("WoodFence_CenterL")]
        [TestCase("WoodFence_CenterR")]
        public void FenceShot_ReachesTestTargetThroughMarkedWood(string fenceName)
        {
            var fence = Array.Find(town.GetComponentsInChildren<Collider>(), c => c.name == fenceName);
            Assert.IsNotNull(fence);
            var center = fence.bounds.center;
            var target = SpawnTarget(new Vector3(center.x, 0f, center.z + 3f));
            var hit = FirstSolidHit(center + Vector3.back * 3f,
                target.transform.position + Vector3.up * 1.2f, out int woodHits);
            Assert.AreEqual(1, woodHits);
            Assert.AreEqual(target, hit.GetComponentInParent<TestTarget>());
        }

        [Test]
        public void NestShot_StopsAtStoneParapetEvenWithWoodAndTargetBehindIt()
        {
            var target = SpawnTarget(new Vector3(-39f, 0f, 20f));
            var origin = town.GetComponent<TowerAnchors>().Nest.position + Vector3.up * 1.6f;
            var hit = FirstSolidHit(origin, target.transform.position + Vector3.up * 1.2f, out int woodHits);
            Assert.AreEqual("Parapet_Front", hit.name);
            Assert.AreEqual(0, woodHits);
            Assert.IsNull(hit.GetComponent<PenetrableSurface>(), "Stone must never inherit a penetration marker.");
            Assert.IsNull(hit.GetComponentInParent<TestTarget>());
        }

        TestTarget SpawnTarget(Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Shared/Testing/TestTarget.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.position = position;
            return instance.GetComponent<TestTarget>();
        }

        // Test-only traversal: validates WLD-02 markers; production shot logic belongs to WPN-04.
        Collider FirstSolidHit(Vector3 origin, Vector3 aim, out int woodHits)
        {
            Physics.SyncTransforms();
            var delta = aim - origin;
            int count = physics.Raycast(origin, delta.normalized, hits, delta.magnitude + 1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, count, Comparer.Instance);
            woodHits = 0;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.GetComponent<PenetrableSurface>()) { woodHits++; continue; }
                return hits[i].collider;
            }
            Assert.Fail("The test ray did not hit any solid collider or target.");
            return null;
        }

        sealed class Comparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly Comparer Instance = new Comparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
