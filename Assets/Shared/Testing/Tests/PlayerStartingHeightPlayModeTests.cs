using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Shared.Tests
{
    public class PlayerStartingHeightPlayModeTests
    {
        private GameObject rootGo;
        private Transform head;
        private PlayerStartingHeight heightHelper;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.CurrentMode = PlayerMode.Tower;
            GameSignals.RunState = RunState.Ready;
        }

        [TearDown]
        public void TearDown()
        {
            if (rootGo != null)
            {
                Object.DestroyImmediate(rootGo);
            }

            GameSignals.Reset();
        }

        private void CreateRig(Vector3 startPos, float headLocalY, float minEyeHeight = 1.25f)
        {
            rootGo = new GameObject("TestPlayerRig");
            rootGo.transform.position = startPos;

            GameObject headGo = new GameObject("CenterEyeAnchor");
            headGo.transform.SetParent(rootGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, headLocalY, 0f);
            head = headGo.transform;

            PlayerRigRefs refs = rootGo.AddComponent<PlayerRigRefs>();
            refs.Root = rootGo.transform;
            refs.Head = head;

            heightHelper = rootGo.AddComponent<PlayerStartingHeight>();
            heightHelper.MinEyeHeightAboveRoot = minEyeHeight;
        }

        [UnityTest]
        public IEnumerator StandingPlayer_GetsNoExtraLift_AndDuckingAfterSettleIsNotFought()
        {
            CreateRig(new Vector3(0f, 15.2f, 3.95f), headLocalY: 1.60f, minEyeHeight: 1.25f);
            yield return null;

            Assert.AreEqual(15.2f, rootGo.transform.position.y, 0.001f);
            Assert.AreEqual(16.8f, head.position.y, 0.001f);
            Assert.AreEqual(0f, heightHelper.CurrentLiftY, 0.001f);

            heightHelper.ApplyStartupLift(0.6f);
            Assert.IsTrue(heightHelper.IsLocked, "Calibration must lock after tracked pose settles.");

            head.localPosition = new Vector3(0f, 1.0f, 0f);
            heightHelper.ApplyStartupLift(0.1f);
            Assert.AreEqual(15.2f, rootGo.transform.position.y, 0.001f, "Ducking after settle must not be lifted.");
            Assert.AreEqual(16.2f, head.position.y, 0.001f);
        }

        [UnityTest]
        public IEnumerator SeatedPlayer_LiftsToMinimumEyeHeight_AndDuckingAfterSettleIsNotFought()
        {
            CreateRig(new Vector3(0f, 15.2f, 3.95f), headLocalY: 1.10f, minEyeHeight: 1.25f);
            yield return null;

            Assert.AreEqual(15.35f, rootGo.transform.position.y, 0.001f);
            Assert.AreEqual(16.45f, head.position.y, 0.001f);
            Assert.AreEqual(0.15f, heightHelper.CurrentLiftY, 0.001f);

            heightHelper.ApplyStartupLift(0.6f);
            Assert.IsTrue(heightHelper.IsLocked);

            head.localPosition = new Vector3(0f, 0.70f, 0f);
            heightHelper.ApplyStartupLift(0.1f);
            Assert.AreEqual(15.35f, rootGo.transform.position.y, 0.001f, "Ducking after settle must stay at calibrated root Y.");
        }

        [UnityTest]
        public IEnumerator EyeLevelStart_LiftsImmediately_ThenDropsBackWhenLateFloorTrackingArrives()
        {
            CreateRig(new Vector3(0f, 15.2f, 3.95f), headLocalY: 0.0f, minEyeHeight: 1.25f);
            yield return null;

            Assert.AreEqual(16.45f, rootGo.transform.position.y, 0.001f);
            Assert.AreEqual(16.45f, head.position.y, 0.001f);
            Assert.IsFalse(heightHelper.IsLocked, "Zero head Y must stay unlocked so late floor tracking cannot double-lift.");

            // Late XR floor tracking arrives for a standing player.
            head.localPosition = new Vector3(0f, 1.60f, 0f);
            heightHelper.ApplyStartupLift(0.1f);
            Assert.AreEqual(15.2f, rootGo.transform.position.y, 0.001f, "Must remove eye-level lift once floor tracking arrives.");
            Assert.AreEqual(16.8f, head.position.y, 0.001f);
        }

        [UnityTest]
        public IEnumerator EyeLevelStart_LocksUpwardLiftOnRunStarted_SoDuckingIsNotFought()
        {
            CreateRig(new Vector3(0f, 15.2f, 3.95f), headLocalY: 0.0f, minEyeHeight: 1.25f);
            yield return null;

            Assert.AreEqual(16.45f, rootGo.transform.position.y, 0.001f);

            GameSignals.RaiseRunStarted();
            head.localPosition = new Vector3(0f, -0.30f, 0f);
            heightHelper.ApplyStartupLift(0.1f);

            Assert.AreEqual(16.45f, rootGo.transform.position.y, 0.001f, "Ducking after RunStarted must not push root higher.");
            Assert.AreEqual(16.15f, head.position.y, 0.001f);
        }

        [UnityTest]
        public IEnumerator DroneMode_DoesNotModifyRigHeight()
        {
            CreateRig(new Vector3(0f, 15.2f, 3.95f), headLocalY: 1.10f, minEyeHeight: 1.25f);
            yield return null;

            GameSignals.CurrentMode = PlayerMode.Drone;
            rootGo.transform.position = new Vector3(10f, 22f, 30f);
            head.localPosition = new Vector3(0f, 0.2f, 0f);
            heightHelper.ApplyStartupLift(0.1f);

            Assert.AreEqual(22f, rootGo.transform.position.y, 0.001f, "Must never alter rig position in Drone mode.");
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator PlayerRigPrefab_HasPlayerStartingHeightConfigured()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Foundation/Prefabs/PlayerRig.prefab");
            Assert.IsNotNull(prefab, "PlayerRig.prefab must exist.");

            PlayerStartingHeight component = prefab.GetComponent<PlayerStartingHeight>();
            Assert.IsNotNull(component, "PlayerRig.prefab must include PlayerStartingHeight.");
            Assert.AreEqual(1.25f, component.MinEyeHeightAboveRoot, 0.01f);
            yield return null;
        }
#endif
    }
}
