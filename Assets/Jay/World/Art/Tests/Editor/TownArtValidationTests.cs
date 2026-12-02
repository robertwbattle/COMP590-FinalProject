using System;
using System.Linq;
using BlindSpot.Shared;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BlindSpot.Jay.World.Art.Tests
{
    public class TownArtValidationTests
    {
        Scene scene;
        GameObject town;
        PhysicsScene physics;
        NavMeshSurface[] otherSurfaces;
        NavMeshDataInstance nav;
        const int ArtLayer = 30;

        [SetUp]
        public void SetUp()
        {
            otherSurfaces = Object.FindObjectsByType<NavMeshSurface>().Where(s => s.enabled).ToArray();
            foreach (var surface in otherSurfaces) surface.enabled = false;
            scene = EditorSceneManager.NewPreviewScene();
            town = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/World/Prefabs/Town.prefab"), scene);
            var townSurface = town.GetComponent<NavMeshSurface>();
            townSurface.enabled = false;
            Assert.AreEqual(NavMeshCollectGeometry.PhysicsColliders, townSurface.useGeometry);
            Assert.NotNull(townSurface.navMeshData);
            nav = NavMesh.AddNavMeshData(townSurface.navMeshData);
            physics = scene.GetPhysicsScene();
        }

        [TearDown]
        public void TearDown()
        {
            if (nav.valid) nav.Remove();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            if (otherSurfaces != null) foreach (var surface in otherSurfaces) if (surface) surface.enabled = true;
        }

        [TestCase("SpawnArea_NorthCenter")]
        [TestCase("SpawnArea_NorthWest")]
        [TestCase("SpawnArea_NorthEast")]
        [TestCase("SpawnArea_WestEdge")]
        [TestCase("SpawnArea_EastEdge")]
        public void RebakedNavMesh_ProvidesCompletePathToStairTop(string spawnName)
        {
            var spawn = town.GetComponentsInChildren<Transform>().Single(t => t.name == spawnName);
            Assert.True(NavMesh.SamplePosition(spawn.position, out var start, 2f, NavMesh.AllAreas), spawnName);
            var end = town.GetComponent<TowerAnchors>().StairTop.position;
            Assert.True(NavMesh.SamplePosition(end, out var finish, 2f, NavMesh.AllAreas), "StairTop");
            var path = new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = town.GetComponent<NavMeshSurface>().agentTypeID, areaMask = NavMesh.AllAreas };
            Assert.True(NavMesh.CalculatePath(start.position, finish.position, filter, path));
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, spawnName);
            Assert.Greater(path.corners.Length, 2, "Route must include the rear stair approach.");
            Assert.That(path.corners.Last().y, Is.EqualTo(finish.position.y).Within(.2f));
        }

        [Test]
        public void PhysicsSightlines_KeepOpenRoutesVisibleAndCoveredRoutesHidden()
        {
            var eye = town.GetComponent<TowerAnchors>().Nest.position + Vector3.up * 1.6f;
            Physics.SyncTransforms();
            foreach (var p in new[] { new Vector3(0,1.2f,46), new Vector3(-25,1.2f,44), new Vector3(25,1.2f,44) })
                Assert.False(Blocked(eye, p, ~0), "Open route " + p);
            foreach (float x in new[] { -39f, 39f })
            {
                int hidden = Enumerable.Range(0,10).Count(i => Blocked(eye,new Vector3(x,1.5f,Mathf.Lerp(12f,58f,i/9f)),~0));
                Assert.GreaterOrEqual(hidden, 8, "Covered route " + x);
            }
            foreach (var spawn in town.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("SpawnArea_")))
                Assert.True(Blocked(eye,spawn.position+Vector3.up*1.5f,~0), spawn.name);
            Assert.False(Blocked(eye,town.GetComponent<TowerAnchors>().StairTop.position+Vector3.up*1.2f,~0),"Stairwell opening");
        }

        [Test]
        public void RenderedMeshes_KeepOpenSightlinesAndCoveredRoutes()
        {
            // Temporary mesh colliders on a private layer test the actual artwork, independently of gameplay boxes.
            foreach (var r in town.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled))
            {
                var filter = r.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var probe = new GameObject("VisualProbe_" + r.name) { layer = ArtLayer };
                SceneManager.MoveGameObjectToScene(probe, scene);
                probe.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                probe.transform.localScale = r.transform.lossyScale;
                probe.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
            Physics.SyncTransforms();
            var eye = town.GetComponent<TowerAnchors>().Nest.position + Vector3.up * 1.6f;
            foreach (var p in new[] { new Vector3(0,1.2f,46), new Vector3(-25,1.2f,44), new Vector3(25,1.2f,44) })
                Assert.False(Blocked(eye,p,1<<ArtLayer),"Artwork obscures open route " + p);
            Assert.False(Blocked(eye,town.GetComponent<TowerAnchors>().StairTop.position+Vector3.up*1.2f,1<<ArtLayer),"Artwork obscures stairwell");
            foreach(float x in new[]{-39f,39f})
            {
                int hidden=Enumerable.Range(0,10).Count(i=>Blocked(eye,new Vector3(x,1.5f,Mathf.Lerp(12f,58f,i/9f)),1<<ArtLayer));
                Assert.GreaterOrEqual(hidden,8,"Covered-route visual silhouette " + x);
            }
        }

        [Test]
        public void Art_IsRenderOnly_BoundedAndWithinMaterialBudget()
        {
            var art = town.transform.Find("AbandonedTownArt");
            Assert.NotNull(art);
            Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true), "Dressing must not alter navigation or bullet collision.");
            Assert.IsEmpty(art.GetComponentsInChildren<MonoBehaviour>(true), "Dressing must not add runtime work.");
            Assert.AreEqual(136,town.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(66,town.GetComponentsInChildren<PenetrableSurface>(true).Length);
            var renderers=town.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
            Assert.LessOrEqual(renderers.SelectMany(r=>r.sharedMaterials).Distinct().Count(),8);
            var bounds=town.GetComponent<MapBounds>().Bounds;
            foreach(var r in renderers)
                Assert.True(bounds.Contains(r.bounds.min)&&bounds.Contains(r.bounds.max),r.name+" exceeds MapBounds");
            var meshes=art.GetComponentsInChildren<MeshFilter>();
            Assert.LessOrEqual(meshes.Length,30,"Dressing should remain batched by area/material.");
            Assert.Less(meshes.Sum(f=>f.sharedMesh.triangles.Length/3),40000,"Art triangle budget");
            foreach(var f in meshes)Assert.AreEqual(f.sharedMesh.vertexCount,f.sharedMesh.uv2.Length,"Missing lightmap UVs: "+f.name);
        }

        bool Blocked(Vector3 from,Vector3 to,int mask)
        {
            var delta=to-from;
            return physics.Raycast(from,delta.normalized,out _,delta.magnitude,mask,QueryTriggerInteraction.Ignore);
        }
    }
}
