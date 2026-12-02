using System;
using System.Collections.Generic;
using System.Linq;
using BlindSpot.Shared;
using BlindSpot.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BlindSpot.Jay.Weapons.Tests
{
    public class RiflePenetrationTests
    {
        Scene scene;
        MountedRifle rifle;
        readonly List<TestTarget> targets = new List<TestTarget>();
        KillInfo? lastKill;
        int kills;
        Action<KillInfo> killed;
        const string Wood = "Assets/Jay/Weapons/Prefabs/TestWoodPanel.prefab";
        const string Stone = "Assets/Jay/Weapons/Prefabs/TestStonePanel.prefab";

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            rifle = Spawn("Assets/Amit/Weapons/Prefabs/Rifle.prefab").GetComponent<MountedRifle>();
            rifle.transform.position = new Vector3(0f, 1.1f, 0f);
            Silence(rifle);
            lastKill = null;
            kills = 0;
            killed = info => { lastKill = info; kills++; };
            GameSignals.EnemyKilled += killed;
        }

        [TearDown]
        public void TearDown()
        {
            GameSignals.EnemyKilled -= killed;
            foreach (var target in targets)
                if (target) Lifecycle(target, "OnDisable");
            targets.Clear();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(1, true)]
        public void Rifle_KillsThroughUpToTwoWoodWalls_AndReportsWallBang(int walls, bool tagged)
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            if (tagged) target.Tag();
            for (int i = 0; i < walls; i++) Wall(Wood, 10f + i * 3f);
            var shot = Shoot(target);
            Assert.AreSame(target, shot.Zone.Owner);
            Assert.IsFalse(target.IsAlive);
            Assert.AreEqual(1, kills);
            Assert.IsTrue(lastKill.Value.ThroughWall);
            Assert.AreEqual(tagged, lastKill.Value.WasTagged);
            Assert.AreEqual(WeaponType.Rifle, lastKill.Value.Weapon);
            Assert.AreEqual(2 * walls, rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [Test]
        public void Rifle_StopsAtThirdWoodWall()
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            Wall(Wood, 8f); Wall(Wood, 11f); var third = Wall(Wood, 14f);
            var shot = Shoot(target);
            Assert.AreSame(third.GetComponent<Collider>(), shot.Collider);
            Assert.IsNull(shot.Zone);
            Assert.IsTrue(target.IsAlive);
            Assert.AreEqual(0, kills);
            Assert.AreEqual(5, rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Rifle_StopsAtStone_WithOrWithoutEarlierWood(bool woodFirst)
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            if (woodFirst) Wall(Wood, 8f);
            var stone = Wall(Stone, 12f);
            var shot = Shoot(target);
            Assert.AreSame(stone.GetComponent<Collider>(), shot.Collider);
            Assert.IsTrue(target.IsAlive);
            Assert.AreEqual(0, kills);
            Assert.AreEqual(woodFirst ? 3 : 1, rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [Test]
        public void Rifle_OpenShot_ReportsNoWallBang()
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            Assert.IsNotNull(Shoot(target).Zone);
            Assert.IsFalse(target.IsAlive);
            Assert.IsFalse(lastKill.Value.ThroughWall);
            Assert.AreEqual(0, rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [Test]
        public void Rifle_EntryAndExitMarkers_AreOnOppositeFacesOfRotatedWood()
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            var wall = Wall(Wood, 10f);
            wall.transform.rotation = Quaternion.Euler(0f, 32f, 0f);
            Shoot(target);
            var markers = rifle.transform.Cast<Transform>().Where(t => t.name == "ImpactMarker").ToArray();
            Assert.AreEqual(2, markers.Length);
            var local = markers.Select(t => wall.transform.InverseTransformPoint(t.position)).OrderBy(p => p.z).ToArray();
            Assert.Less(local[0].z, -0.5f);
            Assert.Greater(local[1].z, 0.5f);
            Assert.AreEqual(-0.5f, local[0].z, 0.025f);
            Assert.AreEqual(0.5f, local[1].z, 0.025f);
        }

        [Test]
        public void Rifle_CloseTogetherWoodColliders_StillCountAsTwoSurfaces()
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            Wall(Wood, 10f); Wall(Wood, 10.31f);
            Assert.IsNotNull(Shoot(target).Zone);
            Assert.IsTrue(lastKill.Value.ThroughWall);
            Assert.AreEqual(4, rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [Test]
        public void Rifle_IgnoresPlayerDroneAndTriggerColliders()
        {
            var target = Target(new Vector3(0f, 0f, 25f));
            Wall(Wood, 10f);
            Wall(Stone, 5f).layer = LayerMask.NameToLayer("Player");
            Wall(Stone, 6f).layer = LayerMask.NameToLayer("Drone");
            Wall(Stone, 7f).GetComponent<Collider>().isTrigger = true;
            Assert.IsNotNull(Shoot(target).Zone);
            Assert.IsTrue(lastKill.Value.ThroughWall);
        }

        [Test]
        public void Rifle_MoreHitsThanInitialBuffer_StillStopsAtNearestSolid()
        {
            var target = Target(new Vector3(0f, 0f, 60f));
            GameObject first = null;
            for (int i = 0; i < 40; i++)
            {
                var wall = Wall(Stone, 5f + i);
                if (i == 0) first = wall;
            }
            Assert.AreSame(first.GetComponent<Collider>(), Shoot(target).Collider);
            Assert.IsTrue(target.IsAlive);
            Assert.AreEqual(0, kills);
        }

        [Test]
        public void Rifle_TargetBeyondRange_IsNotHit()
        {
            var target = Target(new Vector3(0f, 0f, 350f));
            Wall(Wood, 10f);
            Assert.IsNull(Shoot(target).Zone);
            Assert.IsTrue(target.IsAlive);
            Assert.AreEqual(0, kills);
            Assert.AreEqual(2, rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [Test]
        public void Sidearm_StopsAtMarkedWood()
        {
            // The unchanged sidearm queries the default physics scene. Place this one control
            // far from the user's open scene in a temporary additive Editor scene.
            var control = SceneManager.GetActiveScene();
            var controlRoot = new GameObject("SidearmControl");
            TestTarget controlTarget = null;
            try
            {
                var offset = new Vector3(10000f, 0f, 0f);
                var pistol = ((GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Weapons/Prefabs/Sidearm.prefab"), control)).GetComponent<SidearmController>();
                pistol.transform.SetParent(controlRoot.transform, false);
                pistol.transform.position = offset;
                pistol.Muzzle.SetPositionAndRotation(offset + Vector3.up * 1.2f, Quaternion.identity);
                Silence(pistol);
                var targetObject = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Shared/Testing/TestTarget.prefab"), control);
                targetObject.transform.SetParent(controlRoot.transform, false);
                targetObject.transform.position = offset + Vector3.forward * 15f;
                var target = targetObject.GetComponent<TestTarget>();
                controlTarget = target;
                Initialize(target);
                var wall = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Wood), control);
                wall.transform.SetParent(controlRoot.transform, false);
                wall.transform.position = offset + new Vector3(0f, 1.2f, 7f);
                wall.transform.localScale = new Vector3(6f, 4f, 0.3f);
                Physics.SyncTransforms();
                Assert.AreSame(wall.GetComponent<Collider>(), pistol.Fire().Collider);
                Assert.IsTrue(target.IsAlive);
                Assert.AreEqual(0, kills);
            }
            finally
            {
                if (controlTarget) Lifecycle(controlTarget, "OnDisable");
                Object.DestroyImmediate(controlRoot);
            }
        }

        TestTarget Target(Vector3 position)
        {
            var target = Spawn("Assets/Shared/Testing/TestTarget.prefab").GetComponent<TestTarget>();
            target.transform.position = position;
            Initialize(target);
            targets.Add(target);
            return target;
        }

        static void Initialize(TestTarget target)
        {
            // EditMode does not invoke runtime lifecycle methods; exercise the real shared
            // target and kill payload rather than replacing damage handling with a mock.
            Lifecycle(target, "Awake");
            Lifecycle(target, "OnEnable");
        }

        static void Lifecycle(TestTarget target, string method)
        {
            typeof(TestTarget).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(target, null);
        }

        ShotResult Shoot(TestTarget target)
        {
            var point = target.transform.position + Vector3.up * 0.8f;
            for (int i = 0; i < 4; i++)
            {
                var direction = rifle.transform.InverseTransformDirection(point - rifle.Muzzle.position);
                MountedRifle.DirectionToAim(direction, out var yaw, out var pitch);
                rifle.SetAim(yaw, pitch);
            }
            Physics.SyncTransforms();
            return rifle.Fire();
        }

        GameObject Wall(string prefabPath, float z)
        {
            var wall = Spawn(prefabPath);
            wall.transform.position = new Vector3(0f, 1.2f, z);
            wall.transform.localScale = new Vector3(6f, 4f, 0.3f);
            return wall;
        }

        GameObject Spawn(string path) => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);

        static void Silence(MonoBehaviour weapon)
        {
            var serialized = new SerializedObject(weapon);
            var audio = serialized.FindProperty("_shotAudio");
            if (audio != null) audio.objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
