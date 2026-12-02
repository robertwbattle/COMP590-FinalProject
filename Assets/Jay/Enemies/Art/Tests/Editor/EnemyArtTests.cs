using System.Linq;
using BlindSpot.Drone;
using BlindSpot.Enemies;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BlindSpot.Jay.Enemies.Art.Tests
{
    public class EnemyArtTests
    {
        Scene scene;
        GameObject enemy;
        Animator animator;
        SkinnedMeshRenderer skin;
        const string Root="Assets/Jay/Enemies/Art";
        [SetUp]
        public void SetUp()
        {
            scene=EditorSceneManager.NewPreviewScene();
            enemy=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Enemies/Prefabs/Enemy.prefab"),scene);
            animator=enemy.GetComponentInChildren<Animator>();
            skin=enemy.GetComponentInChildren<SkinnedMeshRenderer>();
        }
        [TearDown]
        public void TearDown(){if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);}
        AnimationClip Clip(string name)=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Animations/"+name+".anim");

        [Test]
        public void Humanoid_HasBoundedGeometryCompleteRigAndOneMaterial()
        {
            Assert.NotNull(animator);Assert.True(animator.avatar.isValid);Assert.False(animator.applyRootMotion);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate,animator.cullingMode,"Offscreen hit zones must animate.");
            Assert.NotNull(skin);Assert.AreEqual(1,skin.sharedMaterials.Length);Assert.True(skin.sharedMaterial.shader.isSupported);
            Assert.LessOrEqual(skin.sharedMesh.triangles.Length/3,2500);
            Assert.Greater(skin.sharedMesh.triangles.Length/3,400,"Use the humanoid mesh, not a primitive placeholder.");
            Assert.AreEqual(17,skin.bones.Length);Assert.AreEqual(skin.bones.Length,skin.sharedMesh.bindposes.Length);
            Assert.AreEqual(skin.sharedMesh.vertexCount,skin.sharedMesh.colors.Length);
            foreach(var w in skin.sharedMesh.boneWeights)
            {
                Assert.That(w.weight0+w.weight1,Is.EqualTo(1f).Within(.0001f));
                Assert.That(w.boneIndex0,Is.InRange(0,skin.bones.Length-1));
                Assert.That(w.boneIndex1,Is.InRange(0,skin.bones.Length-1));
            }
            var actor=enemy.GetComponent<EnemyController>();
            CollectionAssert.AreEquivalent(new Renderer[]{skin},actor.Renderers);
            foreach(var zone in enemy.GetComponentsInChildren<HitZone>())
            {
                Assert.AreEqual(7,zone.gameObject.layer);
                Assert.AreSame(actor,zone.Owner);
                Assert.NotNull(zone.GetComponent<Collider>());
            }
            Assert.AreEqual(1,enemy.GetComponentsInChildren<HitZone>().Count(z=>z.Zone==HitZoneType.Head));
            Assert.GreaterOrEqual(enemy.GetComponentsInChildren<HitZone>().Count(z=>z.Zone==HitZoneType.Body),5);
        }

        [TestCase(.13f,0f)]
        [TestCase(.41f,1.3f)]
        [TestCase(.77f,3.2f)]
        public void AnimatedHeadRay_HitsHeadBoneZoneAtWalkingAndStairElevations(float time,float elevation)
        {
            enemy.transform.SetPositionAndRotation(new Vector3(2,elevation,-3),Quaternion.Euler(0,29,0));
            Clip("Walk").SampleAnimation(animator.gameObject,time);
            var head=enemy.GetComponentsInChildren<HitZone>().Single(z=>z.Zone==HitZoneType.Head);
            Assert.AreEqual("Head",head.transform.parent.name);
            var sphere=head.GetComponent<SphereCollider>();
            Vector3 center=sphere.transform.TransformPoint(sphere.center);
            Physics.SyncTransforms();
            Assert.True(scene.GetPhysicsScene().Raycast(center+enemy.transform.forward*1.2f,-enemy.transform.forward,out var hit,2f,1<<7,QueryTriggerInteraction.Ignore));
            Assert.AreSame(head,hit.collider.GetComponent<HitZone>());
        }

        [Test]
        public void Walking_ChangesSkinnedPose_AndLoopsWithoutPosePop()
        {
            var a=new Mesh();var b=new Mesh();var end=new Mesh();
            try
            {
                Clip("Walk").SampleAnimation(animator.gameObject,0);skin.BakeMesh(a);
                Clip("Walk").SampleAnimation(animator.gameObject,.23f);skin.BakeMesh(b);
                Clip("Walk").SampleAnimation(animator.gameObject,1);skin.BakeMesh(end);
                Assert.Greater(a.vertices.Zip(b.vertices,(x,y)=>Vector3.Distance(x,y)).Max(),.2f);
                Assert.Less(a.vertices.Zip(end.vertices,(x,y)=>Vector3.Distance(x,y)).Max(),.001f);
                Assert.True(Clip("Walk").isLooping);Assert.True(Clip("Idle").isLooping);Assert.False(Clip("Death").isLooping);
            }
            finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(end);}
        }

        [Test]
        public void Death_LowersHeadAndHips_WithoutMovingEnemyNavigationRoot()
        {
            var position=enemy.transform.position;
            Clip("Idle").SampleAnimation(animator.gameObject,0);
            var head=skin.bones.Single(b=>b.name=="Head");float initial=head.position.y;
            Clip("Death").SampleAnimation(animator.gameObject,.9f);
            Assert.Less(head.position.y,initial-.8f);
            Assert.Less(skin.rootBone.localPosition.y,.3f);
            Assert.AreEqual(position,enemy.transform.position);
        }

        [Test]
        public void Outline_StillSupportsExistingStaticMeshTargets()
        {
            var target=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Shared/Testing/TestTarget.prefab"),scene);
            var taggable=target.GetComponent<TestTarget>();
            var highlighter=new ThroughWallHighlighter("_ENM05Static");
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/Drone/Materials/TaggedEnemyOutlineMat.mat");
            try
            {
                highlighter.SetHighlight(taggable,material);
                var proxies=target.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("_ENM05Static")).ToArray();
                Assert.AreEqual(taggable.Renderers.Count,proxies.Length);
                Assert.Greater(proxies.Length,0);
                foreach(var proxy in proxies)
                {
                    Assert.True(proxy.enabled);
                    Assert.AreSame(proxy.transform.parent.GetComponent<MeshFilter>().sharedMesh,proxy.GetComponent<MeshFilter>().sharedMesh);
                    Assert.AreSame(material,proxy.sharedMaterial);
                }
                highlighter.ClearAll();Assert.True(proxies.All(r=>!r.enabled));
            }
            finally
            {
                foreach(var r in target.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("_ENM05Static")).ToArray())Object.DestroyImmediate(r.gameObject);
                highlighter.Dispose();
            }
        }

        [Test]
        public void Outline_UsesSameAnimatedSkeleton_AndLeavesSourceMaterialUntouched()
        {
            var original=skin.sharedMaterial;
            var outline=AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/Drone/Materials/TaggedEnemyOutlineMat.mat");
            var highlighter=new ThroughWallHighlighter("_ENM05Outline");
            var a=new Mesh();var b=new Mesh();
            try
            {
                highlighter.SetHighlight(enemy.GetComponent<EnemyController>(),outline);
                var overlay=skin.transform.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r!=skin);
                Assert.True(overlay.enabled);Assert.AreSame(skin.sharedMesh,overlay.sharedMesh);
                CollectionAssert.AreEqual(skin.bones,overlay.bones);Assert.AreSame(skin.rootBone,overlay.rootBone);
                foreach(float time in new[]{.13f,.41f,.77f})
                {
                    Clip("Walk").SampleAnimation(animator.gameObject,time);
                    skin.BakeMesh(a);overlay.BakeMesh(b);
                    Assert.Less(a.vertices.Zip(b.vertices,(x,y)=>Vector3.Distance(x,y)).Max(),.001f,"Outline must deform with the model.");
                }
                Assert.AreSame(original,skin.sharedMaterial);Assert.AreSame(outline,overlay.sharedMaterial);
                highlighter.ClearAll();Assert.False(overlay.enabled);
            }
            finally
            {
                foreach(var r in skin.GetComponentsInChildren<Renderer>().Where(r=>r.name.StartsWith("_ENM05Outline")).ToArray())Object.DestroyImmediate(r.gameObject);
                highlighter.Dispose();Object.DestroyImmediate(a);Object.DestroyImmediate(b);
            }
        }
    }
}
