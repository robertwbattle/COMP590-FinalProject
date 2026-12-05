using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class DroneFeedEffectsPlayModeTests
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RunState = RunState.Playing;
            GameSignals.CurrentMode = PlayerMode.Tower;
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

        private DroneFeedEffects SpawnRigBoundsAndDrone(out MapBounds bounds, out Transform droneTransform)
        {
            GameObject rigGo = new GameObject("TestRig");
            spawned.Add(rigGo);
            PlayerRigRefs rig = rigGo.AddComponent<PlayerRigRefs>();

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            headGo.AddComponent<AudioListener>();

            rig.Root = rigGo.transform;
            rig.Head = headGo.transform;

            GameObject boundsGo = new GameObject("MapBounds");
            spawned.Add(boundsGo);
            bounds = boundsGo.AddComponent<MapBounds>();
            bounds.Bounds = new Bounds(new Vector3(0f, 25f, 0f), new Vector3(160f, 50f, 160f));

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(dronePrefab, $"Expected Drone.prefab at {DronePrefabPath}");

            GameObject droneGo = Object.Instantiate(dronePrefab, new Vector3(0f, 12f, 0f), Quaternion.identity);
            spawned.Add(droneGo);
            droneTransform = droneGo.transform;

            DroneFeedEffects feed = droneGo.GetComponent<DroneFeedEffects>();
            Assert.IsNotNull(feed, "Drone instance must have DroneFeedEffects.");
            feed.SetReferences(rig, bounds);
            return feed;
        }

        [UnityTest]
        public IEnumerator TowerMode_OverlayDisabledAndDroneSoundSilent_DroneModeEnablesBothWithSwitchBurst()
        {
            DroneFeedEffects feed = SpawnRigBoundsAndDrone(out _, out _);
            yield return null;

            // In Tower mode: no overlay and no drone audio
            feed.StepEffects(0.05f);
            Assert.IsFalse(feed.IsOverlayVisible, "Feed overlay must be disabled in Tower mode.");
            Assert.IsFalse(feed.IsDroneAudioPlaying, "Drone sound must not play in Tower mode.");
            Assert.AreEqual(0f, feed.MotorWindSource.volume, 0.001f);

            // Switch to Drone mode -> immediate static burst + overlay enabled + 2D motor/wind sound plays
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            feed.StepEffects(0.01f);

            Assert.IsTrue(feed.IsOverlayVisible, "Feed overlay must be visible in Drone mode.");
            Assert.Greater(feed.CurrentStaticIntensity, 0.5f, "Mode switch into Drone must trigger a static burst.");
            Assert.IsTrue(feed.IsDroneAudioPlaying, "Drone motor/wind sound must play in Drone mode.");
            Assert.Greater(feed.MotorWindSource.volume, 0.1f);
            Assert.AreEqual(0f, feed.MotorWindSource.spatialBlend, 0.001f);

            // After burst settles (> enterSwitchBurstDuration), static returns to subtle base level
            for (int i = 0; i < 12; i++)
            {
                feed.StepEffects(0.05f);
            }

            Assert.IsTrue(feed.IsOverlayVisible, "Feed overlay must remain visible during Drone flight.");
            Assert.AreEqual(feed.BaseStaticIntensity, feed.CurrentStaticIntensity, 0.01f,
                "Static must settle back to light base static in open interior.");
            Assert.IsTrue(feed.IsDroneAudioPlaying);

            // Switch back to Tower -> drone sound stops immediately; brief exit static burst then overlay hides
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            feed.StepEffects(0.01f);

            Assert.IsFalse(feed.IsDroneAudioPlaying, "Drone sound must stop immediately when returning to Tower.");
            Assert.AreEqual(0f, feed.MotorWindSource.volume, 0.001f);
            Assert.Greater(feed.CurrentSwitchBurst, 0.5f, "Returning to Tower should fire a brief exit static burst.");
            Assert.IsTrue(feed.IsOverlayVisible, "Exit static burst should render briefly on switch back.");

            // After exit burst completes -> overlay completely disabled
            for (int i = 0; i < 10; i++)
            {
                feed.StepEffects(0.05f);
            }

            Assert.IsFalse(feed.IsOverlayVisible, "Overlay must turn completely off after exit static burst finishes.");
            Assert.AreEqual(0f, feed.CurrentStaticIntensity, 0.001f);
        }

        [UnityTest]
        public IEnumerator NearMapBoundsEdge_RampsStaticBurst_AndClearsWhenReturningToInterior()
        {
            DroneFeedEffects feed = SpawnRigBoundsAndDrone(out _, out Transform droneTransform);
            yield return null;

            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            // Settle initial mode-switch burst
            for (int i = 0; i < 12; i++)
            {
                feed.StepEffects(0.05f);
            }

            float interiorStatic = feed.CurrentStaticIntensity;
            Assert.AreEqual(0f, feed.CurrentEdgeProximity, 0.001f);

            // Move drone to 1.5 m from the +X MapBounds edge (x = 78.5 inside [-80, 80])
            droneTransform.position = new Vector3(78.5f, 12f, 0f);
            feed.StepEffects(0.05f);

            Assert.Greater(feed.CurrentEdgeProximity, 0.8f);
            Assert.Greater(feed.CurrentStaticIntensity, interiorStatic + 0.4f,
                "Approaching MapBounds edge must raise static strongly above base feed static.");
            Assert.Greater(feed.StaticBurstSource.volume, 0.05f,
                "Radio static audio should become audible near MapBounds edge.");

            // Move back to safe town center
            droneTransform.position = new Vector3(0f, 12f, 0f);
            feed.StepEffects(0.05f);

            Assert.AreEqual(0f, feed.CurrentEdgeProximity, 0.001f);
            Assert.AreEqual(feed.BaseStaticIntensity, feed.CurrentStaticIntensity, 0.01f);
        }

        [UnityTest]
        public IEnumerator RunEnded_DisablesFeedOverlayAndDroneAudioImmediately()
        {
            DroneFeedEffects feed = SpawnRigBoundsAndDrone(out _, out _);
            yield return null;

            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            feed.StepEffects(0.05f);
            Assert.IsTrue(feed.IsOverlayVisible);
            Assert.IsTrue(feed.IsDroneAudioPlaying);

            GameSignals.RunState = RunState.GameOver;
            GameSignals.RaiseRunEnded(default);

            Assert.IsFalse(feed.IsOverlayVisible, "Feed overlay must disable immediately on RunEnded.");
            Assert.IsFalse(feed.IsDroneAudioPlaying, "Drone audio must stop immediately on RunEnded.");
        }
    }
}
