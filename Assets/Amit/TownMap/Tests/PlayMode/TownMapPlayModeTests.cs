using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.TownMap.Tests
{
    public class TownMapPlayModeTests
    {
        private const string PrefabPath = "Assets/Amit/TownMap/Prefabs/TownMapTable.prefab";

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

        private TownMapProp InstantiateMapTable()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "TownMapTable.prefab must exist at " + PrefabPath);
            GameObject instance = Object.Instantiate(prefab);
            spawned.Add(instance);
            TownMapProp prop = instance.GetComponent<TownMapProp>();
            Assert.IsNotNull(prop, "TownMapProp component missing on TownMapTable.prefab.");
            return prop;
        }

        [UnityTest]
        public IEnumerator Map_GrabbedAndReleased_SnapsBackToTableAfterDelay()
        {
            TownMapProp map = InstantiateMapTable();
            yield return null;

            Assert.IsTrue(map.IsGrabbable, "Map must be grabbable in Tower mode.");
            Assert.IsTrue(map.IsAtRest, "Map must start resting on the table.");

            Vector3 restPos = map.MapRoot.position;

            // Create a simulated hand lifted toward the player's eyes
            GameObject hand = new GameObject("TestHand");
            spawned.Add(hand);
            hand.transform.position = restPos + new Vector3(-0.6f, 0.55f, 0.15f);
            hand.transform.rotation = Quaternion.Euler(0f, -25f, 0f);

            Assert.IsTrue(map.TryBeginTestHold(hand.transform), "Holding map in Tower mode must succeed.");
            yield return null;

            Assert.IsTrue(map.IsHeld);
            Assert.IsFalse(map.IsAtRest);
            Assert.Greater(Vector3.Distance(map.MapRoot.position, restPos), 0.35f,
                "Held map must move cleanly with the hand.");

            // Release the map: should wait ~1 s before returning, then snap cleanly back to table
            map.EndTestHold();
            yield return new WaitForSeconds(0.35f);
            Assert.IsFalse(map.IsHeld);
            Assert.IsTrue(map.IsWaitingToSnapBack, "Map should still be in its ~1 s post-release grace period.");

            yield return new WaitForSeconds(1.05f);
            Assert.IsTrue(map.IsAtRest, "Map must snap back cleanly to the table after ~1 s.");
            Assert.LessOrEqual(Vector3.Distance(map.MapRoot.position, restPos), 0.005f);
        }

        [UnityTest]
        public IEnumerator Map_InDroneMode_IsNotGrabbable_AndReleasesActiveHold()
        {
            TownMapProp map = InstantiateMapTable();
            yield return null;

            GrabInteractable grab = map.GetComponentInChildren<GrabInteractable>(true);
            HandGrabInteractable handGrab = map.GetComponentInChildren<HandGrabInteractable>(true);
            Assert.IsNotNull(grab);
            Assert.IsNotNull(handGrab);

            GameObject hand = new GameObject("TestHand");
            spawned.Add(hand);
            hand.transform.position = map.MapRoot.position + new Vector3(-0.5f, 0.5f, 0.2f);

            // Pick up in Tower mode
            Assert.IsTrue(map.TryBeginTestHold(hand.transform));
            yield return null;
            Assert.IsTrue(map.IsHeld);

            // Switch to Drone mode -> immediately releases hold, snaps back, and disables grabbing
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            yield return null;

            Assert.IsFalse(map.IsGrabbable, "Map must not be grabbable in Drone mode.");
            Assert.IsFalse(map.IsHeld, "Active hold must be released on entering Drone mode.");
            Assert.IsTrue(map.IsAtRest, "Map must return immediately to table in Drone mode.");
            Assert.IsFalse(grab.enabled, "GrabInteractable must be disabled in Drone mode.");
            Assert.IsFalse(handGrab.enabled, "HandGrabInteractable must be disabled in Drone mode.");
            Assert.IsFalse(map.GrabCollider.enabled, "Grab collider must be disabled in Drone mode.");
            Assert.IsFalse(map.TryBeginTestHold(hand.transform), "Attempting to grab in Drone mode must fail.");

            // Switch back to Tower mode -> grabbable again
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            yield return null;
            Assert.IsTrue(map.IsGrabbable);
            Assert.IsTrue(grab.enabled);
            Assert.IsTrue(handGrab.enabled);
            Assert.IsTrue(map.GrabCollider.enabled);
        }

        [UnityTest]
        public IEnumerator Map_RunStarted_SnapsBackToTableImmediately()
        {
            TownMapProp map = InstantiateMapTable();
            yield return null;

            GameObject hand = new GameObject("TestHand");
            spawned.Add(hand);
            hand.transform.position = map.MapRoot.position + new Vector3(-0.4f, 0.45f, 0.1f);

            Assert.IsTrue(map.TryBeginTestHold(hand.transform));
            yield return null;
            Assert.IsFalse(map.IsAtRest);

            GameSignals.RaiseRunStarted();
            yield return null;

            Assert.IsFalse(map.IsHeld);
            Assert.IsTrue(map.IsAtRest, "RunStarted must return the map cleanly to its resting pose.");
        }
    }
}
