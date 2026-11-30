using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Weapons.Tests
{
    public class MountedRiflePlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string TestTargetPath = "Assets/Shared/Testing/TestTarget.prefab";

        private GameObject _root;
        private MountedRifle _rifle;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("RifleTestRoot");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            Assert.IsNotNull(prefab, "Rifle prefab missing");
            _rifle = Object.Instantiate(prefab, new Vector3(0f, 1.1f, 0f), Quaternion.identity, _root.transform)
                .GetComponent<MountedRifle>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_root);
        }

        private TestTarget SpawnTarget(Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPath);
            return Object.Instantiate(prefab, position, Quaternion.identity, _root.transform).GetComponent<TestTarget>();
        }

        private void AimAt(Vector3 point)
        {
            for (int i = 0; i < 4; i++)
            {
                var dir = _rifle.transform.InverseTransformDirection(point - _rifle.Muzzle.position);
                MountedRifle.DirectionToAim(dir, out var yaw, out var pitch);
                _rifle.SetAim(yaw, pitch);
            }
        }

        [Test]
        public void Prefab_CollidersOnPlayerLayer_HitMaskSkipsPlayerAndDrone()
        {
            int player = LayerMask.NameToLayer("Player");
            int drone = LayerMask.NameToLayer("Drone");
            foreach (var c in _rifle.GetComponentsInChildren<Collider>(true))
            {
                Assert.AreEqual(player, c.gameObject.layer, $"{c.name} must be on the Player layer");
            }

            Assert.AreEqual(0, _rifle.HitMask.value & (1 << player), "Shots must ignore Player");
            Assert.AreEqual(0, _rifle.HitMask.value & (1 << drone), "Shots must ignore Drone");
            Assert.AreNotEqual(0, _rifle.HitMask.value & (1 << LayerMask.NameToLayer("Enemy")));
            Assert.AreEqual(300f, _rifle.Range);
            Assert.Greater(Vector3.Dot(_rifle.Muzzle.forward, _rifle.Pivot.forward), 0.9999f, "Muzzle fires along the barrel");
        }

        [Test]
        public void Aim_IsClampedToArc_AndNeverPointsBehind()
        {
            _rifle.SetAim(90f, 50f);
            Assert.AreEqual(60f, _rifle.Yaw, 0.01f);
            Assert.AreEqual(10f, _rifle.Pitch, 0.01f);

            _rifle.SetAim(-170f, -80f);
            Assert.AreEqual(-60f, _rifle.Yaw, 0.01f);
            Assert.AreEqual(-30f, _rifle.Pitch, 0.01f);

            for (float yaw = -180f; yaw <= 180f; yaw += 15f)
            {
                _rifle.SetAim(yaw, 0f);
                var local = _rifle.transform.InverseTransformDirection(_rifle.Muzzle.forward);
                Assert.Greater(local.z, 0.49f, $"yaw {yaw} points behind the player");
            }
        }

        [UnityTest]
        public IEnumerator Fire_BodyAndHead_RegisterTheRightZone()
        {
            var target = SpawnTarget(new Vector3(0f, 0f, 25f));
            yield return null;

            AimAt(target.transform.position + Vector3.up * 0.8f);
            var shot = _rifle.Fire();
            Assert.IsTrue(shot.Hit);
            Assert.IsNotNull(shot.Zone);
            Assert.AreEqual(HitZoneType.Body, shot.Zone.Zone);
            Assert.IsFalse(target.IsAlive, "100 damage to the body kills a TestTarget");

            var second = SpawnTarget(new Vector3(-10f, 0f, 75f));
            yield return null;
            AimAt(second.transform.position + Vector3.up * 1.62f);
            shot = _rifle.Fire();
            Assert.IsNotNull(shot.Zone);
            Assert.AreEqual(HitZoneType.Head, shot.Zone.Zone);
            Assert.IsFalse(second.IsAlive);
        }

        [UnityTest]
        public IEnumerator Fire_Wall_PlacesImpactMarker()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(_root.transform);
            wall.transform.position = new Vector3(0f, 1.5f, 40f);
            wall.transform.localScale = new Vector3(6f, 4f, 0.3f);
            yield return new WaitForFixedUpdate();

            AimAt(wall.transform.position);
            var shot = _rifle.Fire();
            Assert.IsTrue(shot.Hit);
            Assert.AreEqual(wall.GetComponent<Collider>(), shot.Collider);
            Assert.IsNull(shot.Zone);
            Assert.AreEqual(1, _rifle.GetComponent<ImpactMarkers>().LiveCount);
        }

        [UnityTest]
        public IEnumerator Fire_IgnoresPlayerLayerAndTriggers_InFrontOfMuzzle()
        {
            var target = SpawnTarget(new Vector3(0f, 0f, 25f));
            yield return null;
            AimAt(target.transform.position + Vector3.up * 0.8f);

            var hand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hand.transform.SetParent(_root.transform);
            hand.layer = LayerMask.NameToLayer("Player");
            hand.transform.position = _rifle.Muzzle.position + _rifle.Muzzle.forward * 0.3f;
            hand.transform.localScale = Vector3.one * 0.2f;

            var trigger = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            trigger.transform.SetParent(_root.transform);
            trigger.GetComponent<Collider>().isTrigger = true;
            trigger.transform.position = _rifle.Muzzle.position + _rifle.Muzzle.forward * 0.6f;
            trigger.transform.localScale = Vector3.one * 0.2f;
            yield return new WaitForFixedUpdate();

            var shot = _rifle.Fire();
            Assert.IsNotNull(shot.Zone, $"Shot stopped at {(shot.Collider ? shot.Collider.name : "nothing")}");
            Assert.IsFalse(target.IsAlive);
        }

        [UnityTest]
        public IEnumerator TryFire_OnlyWhileGripIsHeld()
        {
            yield return null;
            Assert.IsFalse(_rifle.Grip.IsHeld);
            Assert.IsFalse(_rifle.TryFire(), "Nobody holds the grip, so the rifle must not fire");
        }

        [UnityTest]
        public IEnumerator Released_RifleStaysWhereItWasLeft()
        {
            _rifle.SetAim(23f, -7f);
            var before = _rifle.Pivot.rotation;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Assert.AreEqual(23f, _rifle.Yaw, 0.0001f);
            Assert.AreEqual(-7f, _rifle.Pitch, 0.0001f);
            Assert.Less(Quaternion.Angle(before, _rifle.Pivot.rotation), 0.0001f);
        }
    }
}
