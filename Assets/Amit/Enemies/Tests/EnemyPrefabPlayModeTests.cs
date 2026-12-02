using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Enemies.Tests
{
    public class EnemyPrefabPlayModeTests
    {
        private const string EnemyPrefabPath = "Assets/Amit/Enemies/Prefabs/Enemy.prefab";

        private readonly List<GameObject> spawnedObjects = new List<GameObject>();
        private GameObject enemyPrefab;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
#if UNITY_EDITOR
            enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
#endif
            Assert.IsNotNull(enemyPrefab, $"Expected Enemy prefab at {EnemyPrefabPath}");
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

        private EnemyController SpawnEnemy(Vector3 position, bool isFlanker = false)
        {
            GameObject instance = Object.Instantiate(enemyPrefab, position, Quaternion.identity);
            spawnedObjects.Add(instance);
            EnemyController controller = instance.GetComponent<EnemyController>();
            Assert.IsNotNull(controller, "Enemy prefab must contain EnemyController.");
            controller.IsFlanker = isFlanker;
            return controller;
        }

        [UnityTest]
        public IEnumerator Enemy_PrefabSetup_LayerHitZonesRenderersAndContracts()
        {
            EnemyController enemy = SpawnEnemy(new Vector3(1f, 0f, 2f));
            yield return null;

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Assert.GreaterOrEqual(enemyLayer, 0, "Enemy physics layer must exist.");
            Assert.AreEqual(enemyLayer, enemy.gameObject.layer, "Enemy root must be on Enemy layer.");

            HitZone[] hitZones = enemy.GetComponentsInChildren<HitZone>(true);
            bool hasBody = false;
            bool hasHead = false;
            for (int i = 0; i < hitZones.Length; i++)
            {
                Assert.AreEqual(enemyLayer, hitZones[i].gameObject.layer, $"HitZone {hitZones[i].name} must be on Enemy layer.");
                Assert.AreSame(enemy, hitZones[i].Owner, $"HitZone {hitZones[i].name} owner must resolve to EnemyController.");
                Assert.IsNotNull(hitZones[i].GetComponent<Collider>(), $"HitZone {hitZones[i].name} must have a Collider.");
                if (hitZones[i].Zone == HitZoneType.Body) hasBody = true;
                if (hitZones[i].Zone == HitZoneType.Head) hasHead = true;
            }

            Assert.IsTrue(hasBody, "Enemy must have a Body HitZone.");
            Assert.IsTrue(hasHead, "Enemy must have a Head HitZone.");

            ITaggable taggable = enemy;
            Assert.IsNotNull(taggable.Renderers);
            Assert.GreaterOrEqual(taggable.Renderers.Count, 1, "Enemy Renderers must list the actual visual renderers.");
            CollectionAssert.AreEquivalent(enemy.GetComponentsInChildren<Renderer>(), taggable.Renderers,
                "Tagging must include every renderer on the current enemy model.");
            for (int i = 0; i < taggable.Renderers.Count; i++)
            {
                Assert.IsNotNull(taggable.Renderers[i]);
            }

            IEnemyInfo info = enemy;
            Assert.AreSame(enemy.transform, info.Transform);
            Assert.AreEqual(Vector3.zero, info.Velocity);
            Assert.IsFalse(info.IsOnStairs);
            Assert.IsTrue(info.IsAlive);
            Assert.IsFalse(taggable.IsTagged);
        }

        [UnityTest]
        public IEnumerator Enemy_BodyHit100Kills_HeadHit50Kills_BodyHit50Survives()
        {
            int killCount = 0;
            GameSignals.EnemyKilled += _ => killCount++;

            // 1. Body hit for 50 does NOT kill
            EnemyController survivor = SpawnEnemy(Vector3.zero);
            yield return null;
            survivor.TakeHit(new HitInfo { Damage = 50f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            Assert.IsTrue(survivor.IsAlive, "Body hit for 50 must not kill.");
            Assert.AreEqual(50f, survivor.CurrentHealth, 0.01f);
            Assert.AreEqual(0, killCount);

            // 2. Body hit for 100 kills
            EnemyController bodyKilled = SpawnEnemy(new Vector3(3f, 0f, 0f));
            yield return null;
            bodyKilled.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            Assert.IsFalse(bodyKilled.IsAlive, "Body hit for 100 must kill.");
            Assert.AreEqual(1, killCount);

            // 3. Head hit for 50 kills (2x headshot multiplier = 100)
            EnemyController headKilled = SpawnEnemy(new Vector3(6f, 0f, 0f));
            yield return null;
            headKilled.TakeHit(new HitInfo { Damage = 50f, Weapon = WeaponType.Rifle }, HitZoneType.Head);
            Assert.IsFalse(headKilled.IsAlive, "Head hit for 50 must kill with 2x multiplier.");
            Assert.AreEqual(2, killCount);
        }

        [UnityTest]
        public IEnumerator Enemy_EnemyKilledFiresOnceWithExactPayload_AndIgnoresPostDeathHits()
        {
            List<KillInfo> kills = new List<KillInfo>();
            GameSignals.EnemyKilled += info => kills.Add(info);

            Vector3 spawnPos = new Vector3(4.5f, 0f, -2.5f);
            EnemyController enemy = SpawnEnemy(spawnPos, isFlanker: true);
            yield return null;

            enemy.Tag();
            HitInfo lethalHit = new HitInfo
            {
                Damage = 50f,
                Weapon = WeaponType.Rifle,
                ThroughWall = true,
                Point = spawnPos + Vector3.up * 1.6f,
                Direction = Vector3.forward
            };

            enemy.TakeHit(lethalHit, HitZoneType.Head);

            // Post-death hits must be ignored
            enemy.TakeHit(lethalHit, HitZoneType.Head);
            enemy.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Sidearm }, HitZoneType.Body);

            Assert.AreEqual(1, kills.Count, "EnemyKilled must fire exactly once per death.");
            KillInfo k = kills[0];
            Assert.AreEqual(WeaponType.Rifle, k.Weapon);
            Assert.IsTrue(k.Headshot);
            Assert.IsTrue(k.ThroughWall);
            Assert.IsTrue(k.WasTagged);
            Assert.IsTrue(k.IsFlanker);
            Assert.Less(Vector3.Distance(spawnPos, k.Position), 0.01f);

            // Second case: untagged, non-flanker, sidearm body kill
            EnemyController second = SpawnEnemy(new Vector3(-2f, 0f, 1f), isFlanker: false);
            yield return null;
            second.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Sidearm, ThroughWall = false }, HitZoneType.Body);
            Assert.AreEqual(2, kills.Count);
            KillInfo k2 = kills[1];
            Assert.AreEqual(WeaponType.Sidearm, k2.Weapon);
            Assert.IsFalse(k2.Headshot);
            Assert.IsFalse(k2.ThroughWall);
            Assert.IsFalse(k2.WasTagged);
            Assert.IsFalse(k2.IsFlanker);
        }

        [UnityTest]
        public IEnumerator Enemy_TagFiresOnce_AndActiveEnemiesTracksLifecycleAndDestruction()
        {
            int spawnedEvents = 0;
            int taggedEvents = 0;
            GameSignals.EnemySpawned += _ => spawnedEvents++;
            GameSignals.EnemyTagged += _ => taggedEvents++;

            Assert.AreEqual(0, GameSignals.ActiveEnemies.Count);

            EnemyController enemy = SpawnEnemy(Vector3.zero);
            yield return null;

            Assert.AreEqual(1, spawnedEvents, "EnemySpawned must fire on spawn.");
            Assert.AreEqual(1, GameSignals.ActiveEnemies.Count, "ActiveEnemies must increment on spawn.");
            Assert.AreSame(enemy, GameSignals.ActiveEnemies[0]);

            // Tagging once fires EnemyTagged; second call does nothing
            enemy.Tag();
            enemy.Tag();
            Assert.IsTrue(enemy.IsTagged);
            Assert.AreEqual(1, taggedEvents, "EnemyTagged must fire exactly once.");

            // Kill removes from ActiveEnemies immediately and destroys after ~1 s death animation
            enemy.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            Assert.AreEqual(0, GameSignals.ActiveEnemies.Count, "ActiveEnemies must decrement immediately on death.");

            // Tagging after death on another enemy does nothing
            EnemyController second = SpawnEnemy(new Vector3(2f, 0f, 0f));
            yield return null;
            second.TakeHit(new HitInfo { Damage = 100f, Weapon = WeaponType.Rifle }, HitZoneType.Body);
            second.Tag();
            Assert.IsFalse(second.IsTagged);
            Assert.AreEqual(1, taggedEvents, "Tagging a dead enemy must not fire EnemyTagged.");

            // Wait slightly longer than 1.0 s death duration for GameObject removal
            yield return new WaitForSeconds(1.25f);
            Assert.IsTrue(enemy == null, "Enemy GameObject should be destroyed after ~1 s death animation.");
        }
    }
}
