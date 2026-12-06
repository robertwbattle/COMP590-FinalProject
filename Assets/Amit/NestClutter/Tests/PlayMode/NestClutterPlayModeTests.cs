using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.NestClutter.Tests
{
    public class NestClutterPlayModeTests
    {
        private const string PrefabPath = "Assets/Amit/NestClutter/Prefabs/NestClutter.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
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

        private NestClutterController InstantiateClutterWithFloor()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TestNestFloor";
            floor.transform.position = new Vector3(0f, 14.75f, 0f);
            floor.transform.localScale = new Vector3(10.6f, 0.5f, 10.6f);
            spawned.Add(floor);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "NestClutter.prefab must exist at " + PrefabPath);
            GameObject instance = Object.Instantiate(prefab);
            spawned.Add(instance);

            NestClutterController controller = instance.GetComponent<NestClutterController>();
            Assert.IsNotNull(controller);
            return controller;
        }

        [UnityTest]
        public IEnumerator Clutter_HasStaticBigItems_GrabbableSmallItems_AndZeroRealtimeLights()
        {
            NestClutterController clutter = InstantiateClutterWithFloor();
            yield return null;

            Assert.AreEqual(3, clutter.GrabbableItems.Count, "Expected radio, tin, and lantern as grabbable items.");
            Assert.AreEqual(3, clutter.StaticItems.Count, "Expected static ammo crate, side crate, and sandbags.");

            Light[] lights = clutter.GetComponentsInChildren<Light>(true);
            Assert.AreEqual(0, lights.Length, "Lantern and clutter must not add any realtime Light.");

            foreach (GameObject staticObj in clutter.StaticItems)
            {
                Assert.IsNull(staticObj.GetComponent<Rigidbody>(), staticObj.name + " must be static (no Rigidbody).");
            }

            foreach (GrabbableClutterItem item in clutter.GrabbableItems)
            {
                Assert.IsTrue(item.IsGrabbable, item.name + " must be grabbable in Tower mode.");
                Assert.IsNotNull(item.GetComponentInChildren<GrabInteractable>(true));
                Assert.IsNotNull(item.GetComponentInChildren<HandGrabInteractable>(true));
                Assert.IsNotNull(item.ImpactAudioSource);
                Assert.IsNotNull(item.ImpactAudioSource.outputAudioMixerGroup, item.name + " audio must be routed to mixer group.");
                Assert.IsNotNull(item.ImpactClip);
            }
        }

        [UnityTest]
        public IEnumerator Clutter_DroppedItemPlaysImpactSound_AndRespawnsIfDroppedOffTowerOrOutOfReach()
        {
            NestClutterController clutter = InstantiateClutterWithFloor();
            yield return new WaitForFixedUpdate();

            GrabbableClutterItem tin = clutter.GrabbableItems[1];
            Vector3 startPos = tin.StartWorldPosition;

            // Grab and drop onto the nest floor from 0.9 m up -> triggers collision impact sound
            GameObject hand = new GameObject("TestHand");
            spawned.Add(hand);
            hand.transform.position = new Vector3(-1.0f, 15.9f, 3.0f);

            Assert.IsTrue(tin.TryBeginTestHold(hand.transform));
            yield return null;
            Assert.IsTrue(tin.IsHeld);

            tin.EndTestHold(Vector3.down * 1.5f);
            float timeout = 2.0f;
            while (tin.ImpactSoundCount == 0 && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            Assert.GreaterOrEqual(tin.ImpactSoundCount, 1, "Dropping tin onto the floor must play an impact sound.");
            Assert.GreaterOrEqual(tin.LastImpactPitch, 0.85f);
            Assert.LessOrEqual(tin.LastImpactPitch, 1.17f);

            // Simulate tossing the item off the tower -> must respawn cleanly at start pose
            int respawnsBefore = tin.RespawnCount;
            tin.transform.position = new Vector3(0f, 12.0f, 8.0f);
            yield return null;

            Assert.Greater(tin.RespawnCount, respawnsBefore, "Item fallen off tower must respawn.");
            Assert.IsTrue(tin.IsAtStartPose, "Respawned item must return to its start spot.");
            Assert.LessOrEqual(Vector3.Distance(tin.transform.position, startPos), 0.03f);

            // Simulate tossing horizontally out of reach -> must also respawn
            int respawnsBeforeFar = tin.RespawnCount;
            tin.transform.position = new Vector3(10.0f, 15.5f, 3.8f);
            yield return null;
            Assert.Greater(tin.RespawnCount, respawnsBeforeFar, "Item out of reach must respawn.");
            Assert.IsTrue(tin.IsAtStartPose);
        }

        [UnityTest]
        public IEnumerator Clutter_RunStarted_ResetsAllGrabbableItemsToStartPose()
        {
            NestClutterController clutter = InstantiateClutterWithFloor();
            yield return null;

            for (int i = 0; i < clutter.GrabbableItems.Count; i++)
            {
                GrabbableClutterItem item = clutter.GrabbableItems[i];
                item.transform.position = item.StartWorldPosition + new Vector3(0.45f, 0.25f, 0.35f);
                Assert.IsFalse(item.IsAtStartPose);
            }

            GameSignals.RaiseRunStarted();
            yield return null;

            for (int i = 0; i < clutter.GrabbableItems.Count; i++)
            {
                Assert.IsTrue(clutter.GrabbableItems[i].IsAtStartPose,
                    clutter.GrabbableItems[i].name + " must reset to its start pose on RunStarted.");
            }
        }
    }
}
