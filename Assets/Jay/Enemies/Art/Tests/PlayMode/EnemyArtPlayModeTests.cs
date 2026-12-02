using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BlindSpot.Drone;
using BlindSpot.Enemies;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace BlindSpot.Jay.Enemies.Art.Tests
{
    public class EnemyArtPlayModeTests
    {
        readonly List<GameObject> objects=new List<GameObject>();
        GameObject prefab;
        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
#if UNITY_EDITOR
            prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Enemies/Prefabs/Enemy.prefab");
#endif
            Assert.NotNull(prefab);
        }
        [TearDown]
        public void TearDown()
        {
            foreach(var go in objects)if(go)Object.DestroyImmediate(go);
            objects.Clear();GameSignals.Reset();
        }
        EnemyController Spawn(Vector3 p)
        {
            var go=Object.Instantiate(prefab,p,Quaternion.identity);objects.Add(go);return go.GetComponent<EnemyController>();
        }

        [UnityTest]
        public IEnumerator WalkingIdleAndReenable_UseLiveAnimatorWithoutRootMotion()
        {
            var actor=Spawn(new Vector3(3,0,2));actor.GetComponent<EnemyNavigator>().enabled=false;
            var animator=actor.GetComponentInChildren<Animator>();var foot=actor.GetComponentInChildren<SkinnedMeshRenderer>().bones.Single(b=>b.name=="LeftFoot");
            Vector3 position=actor.transform.position;
            actor.SetNavigationState(Vector3.forward*1.5f,false);
            yield return new WaitForSeconds(.25f);
            Assert.True(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"));
            Vector3 footA=foot.position;
            yield return new WaitForSeconds(.19f);
            Assert.Greater(Vector3.Distance(footA,foot.position),.05f);
            Assert.That(Vector3.Distance(position,actor.transform.position),Is.LessThan(.001f),"Animation must not steer the navigation root.");
            actor.SetNavigationState(Vector3.zero,false);
            yield return new WaitForSeconds(.25f);
            Assert.True(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"));
            var hips=animator.transform.Find("Rig/Hips");float y=hips.localPosition.y;
            yield return new WaitForSeconds(.23f);
            Assert.Greater(Mathf.Abs(hips.localPosition.y-y),.001f,"Idle should breathe rather than freeze.");
            actor.gameObject.SetActive(false);actor.gameObject.SetActive(true);
            yield return null;
            Assert.True(actor.IsAlive);Assert.False(animator.GetBool("Dead"));
            Assert.True(actor.GetComponentsInChildren<Collider>().All(c=>c.enabled));
        }

        [UnityTest]
        public IEnumerator StairClimber_HeadshotFollowsAnimation_AndDiesOnceWithinOriginalLifetime()
        {
            GameObject towerPrefab=null;
#if UNITY_EDITOR
            towerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Enemies/Prefabs/MockTower.prefab");
#endif
            Assert.NotNull(towerPrefab);
            var tower=Object.Instantiate(towerPrefab);objects.Add(tower);
            var anchors=tower.GetComponent<TowerAnchors>();
            var actor=Spawn(anchors.StairBottom.position+Vector3.back*.6f);
            var nav=actor.GetComponent<EnemyNavigator>();nav.SetRoute(System.Array.Empty<Vector3>(),anchors,1.5f,1.5f);
            float deadline=Time.time+18f;
            while(actor.transform.position.y<.7f&&Time.time<deadline)yield return null;
            Assert.True(actor.IsOnStairs);Assert.Greater(actor.transform.position.y,.65f);Assert.False(nav.IsUsingFallback);
            var animator=actor.GetComponentInChildren<Animator>();Assert.True(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"));
            var head=actor.GetComponentsInChildren<HitZone>().Single(z=>z.Zone==HitZoneType.Head);
            var sphere=head.GetComponent<SphereCollider>();Vector3 center=sphere.transform.TransformPoint(sphere.center);
            Physics.SyncTransforms();
            Assert.True(Physics.Raycast(center+actor.transform.forward*1.2f,-actor.transform.forward,out var hit,2f,1<<7,QueryTriggerInteraction.Ignore));
            var zone=hit.collider.GetComponent<HitZone>();Assert.AreSame(head,zone);Assert.AreSame(actor,zone.Owner);
            int kills=0;KillInfo payload=default;
            GameSignals.EnemyKilled+=k=>{kills++;payload=k;};
            zone.Owner.TakeHit(new HitInfo{Damage=25f,Weapon=WeaponType.Rifle},zone.Zone);
            Assert.True(actor.IsAlive);Assert.That(actor.CurrentHealth,Is.EqualTo(50f).Within(.01f));
            zone.Owner.TakeHit(new HitInfo{Damage=25f,Weapon=WeaponType.Rifle},zone.Zone);
            Assert.False(actor.IsAlive);Assert.AreEqual(1,kills);Assert.True(payload.Headshot);
            Assert.False(GameSignals.ActiveEnemies.Contains(actor));Assert.True(actor.GetComponentsInChildren<Collider>().All(c=>!c.enabled));
            yield return new WaitForSeconds(.65f);
            Assert.True(animator.GetCurrentAnimatorStateInfo(0).IsName("Death"));
            Assert.Less(animator.transform.Find("Rig/Hips").localPosition.y,.6f);
            Assert.That(Quaternion.Angle(actor.transform.Find("Visuals").localRotation,Quaternion.identity),Is.LessThan(.001f),"Do not combine skeletal death with the old placeholder fall.");
            yield return new WaitForSeconds(.55f);
            Assert.True(actor==null,"Keep the original one-second enemy cleanup.");Assert.AreEqual(1,kills);
        }

        [UnityTest]
        public IEnumerator AnimatedOutline_FollowsLiveBones_AndHidesOnClear()
        {
            var actor=Spawn(Vector3.zero);actor.GetComponent<EnemyNavigator>().enabled=false;
            var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();Material material=null;
#if UNITY_EDITOR
            material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/Drone/Materials/TaggedEnemyOutlineMat.mat");
#endif
            var highlighter=new ThroughWallHighlighter("_ENM05Live");var a=new Mesh();var b=new Mesh();
            try
            {
                actor.SetNavigationState(Vector3.forward*1.5f,false);actor.Tag();highlighter.SetHighlight(actor,material);
                var overlay=skin.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r!=skin);
                foreach(float delay in new[]{.13f,.23f,.31f})
                {
                    yield return new WaitForSeconds(delay);
                    skin.BakeMesh(a);overlay.BakeMesh(b);
                    Assert.Less(a.vertices.Zip(b.vertices,(x,y)=>Vector3.Distance(x,y)).Max(),.001f);
                    Assert.True(overlay.enabled);Assert.True(actor.IsTagged);
                }
                highlighter.ClearAll();Assert.False(overlay.enabled);
            }
            finally{highlighter.Dispose();Object.DestroyImmediate(a);Object.DestroyImmediate(b);}
        }
        [UnityTest]
        public IEnumerator TaggedOutliner_TracksNewModelAcrossModeSwitchAndDeath()
        {
            GameObject outlinerPrefab=null;
#if UNITY_EDITOR
            outlinerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Drone/Prefabs/TaggedEnemyOutliner.prefab");
#endif
            Assert.NotNull(outlinerPrefab);
            var outlinerGo=Object.Instantiate(outlinerPrefab);objects.Add(outlinerGo);
            var outliner=outlinerGo.GetComponent<TaggedEnemyOutliner>();
            var actor=Spawn(Vector3.zero);actor.GetComponent<EnemyNavigator>().enabled=false;
            actor.SetNavigationState(Vector3.forward*1.5f,false);
            GameSignals.RaiseModeChanged(PlayerMode.Tower);actor.Tag();
            yield return new WaitForSeconds(.2f);
            Assert.True(outliner.HasOutline(actor));
            var skin=actor.Renderers.Single();
            var proxy=skin.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r!=skin);
            Assert.True(proxy.enabled);
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            yield return null;
            Assert.False(proxy.enabled);Assert.False(outliner.HasOutline(actor));
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            yield return null;
            Assert.True(proxy.enabled);Assert.True(outliner.HasOutline(actor));
            actor.TakeHit(new HitInfo{Damage=100f,Weapon=WeaponType.Rifle},HitZoneType.Body);
            yield return null;
            Assert.False(proxy.enabled);Assert.False(outliner.HasOutline(actor));
        }

    }
}
