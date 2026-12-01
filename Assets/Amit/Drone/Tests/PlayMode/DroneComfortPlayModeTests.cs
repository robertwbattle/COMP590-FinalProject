using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class DroneComfortPlayModeTests
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();
        private DroneComfortConfig testConfig;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            testConfig = ScriptableObject.CreateInstance<DroneComfortConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }
            spawned.Clear();

            if (testConfig != null)
            {
                Object.DestroyImmediate(testConfig);
                testConfig = null;
            }

            GameSignals.Reset();
        }

        private void SpawnDroneRig(out DroneFlightController flight, out DroneComfortVignette vignette)
        {
            GameObject rigGo = new GameObject("SyntheticRig");
            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            PlayerRigRefs rig = rigGo.AddComponent<PlayerRigRefs>();
            rig.Head = headGo.transform;
            spawned.Add(rigGo);

#if UNITY_EDITOR
            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
#else
            GameObject dronePrefab = null;
#endif
            Assert.IsNotNull(dronePrefab, $"Expected Drone.prefab at {DronePrefabPath}");
            GameObject droneGo = Object.Instantiate(dronePrefab, new Vector3(0f, 15f, 0f), Quaternion.identity);
            spawned.Add(droneGo);

            flight = droneGo.GetComponent<DroneFlightController>();
            vignette = droneGo.GetComponent<DroneComfortVignette>();
            Assert.IsNotNull(flight);
            Assert.IsNotNull(vignette);

            flight.SetReferences(rig, null);
            flight.SetComfortConfig(testConfig);
            vignette.SetReferences(rig, testConfig);
        }

        [UnityTest]
        public IEnumerator Vignette_NarrowsWhenMovingAndOpensWhenStopped_AndRespectsOffLowHigh()
        {
            SpawnDroneRig(out DroneFlightController flight, out DroneComfortVignette vignette);
            GameSignals.CurrentMode = PlayerMode.Drone;
            yield return null;

            // Default Low strength: stationary -> hidden/open
            vignette.StepVignette(0.1f);
            Assert.AreEqual(0f, vignette.CurrentIntensity, 0.001f);
            Assert.IsFalse(vignette.IsOverlayVisible, "Overlay quad should be disabled while stationary.");

            // Fly forward -> narrows cleanly at Low strength
            testConfig.vignetteStrength = DroneVignetteStrength.Low;
            for (int i = 0; i < 30; i++)
            {
                flight.StepFlight(new Vector2(0f, 1f), Vector2.zero, 0.05f);
                vignette.StepVignette(0.05f);
            }
            float lowIntensity = vignette.CurrentIntensity;
            float lowAperture = vignette.CurrentApertureRadius;
            Assert.IsTrue(vignette.IsOverlayVisible, "Overlay quad must become visible while moving.");
            Assert.Greater(lowIntensity, 0.35f, "Vignette intensity must rise during movement.");
            Assert.Less(lowAperture, 0.7f, "Vignette aperture must narrow during movement.");

            // Switch to High strength while still moving -> stronger & narrower than Low
            testConfig.vignetteStrength = DroneVignetteStrength.High;
            for (int i = 0; i < 30; i++)
            {
                flight.StepFlight(new Vector2(0f, 1f), Vector2.zero, 0.05f);
                vignette.StepVignette(0.05f);
            }
            Assert.Greater(vignette.CurrentIntensity, lowIntensity + 0.1f,
                "High vignette strength must be stronger than Low.");
            Assert.Less(vignette.CurrentApertureRadius, lowAperture - 0.05f,
                "High vignette strength must narrow aperture further than Low.");

            // Stop flying -> opens back up completely
            for (int i = 0; i < 50; i++)
            {
                flight.StepFlight(Vector2.zero, Vector2.zero, 0.05f);
                vignette.StepVignette(0.05f);
            }
            Assert.Less(vignette.CurrentIntensity, 0.05f, "Vignette must open back up once stopped.");
            Assert.Greater(vignette.CurrentApertureRadius, 0.92f);

            // Switch to Off -> strictly disabled even at full speed
            testConfig.vignetteStrength = DroneVignetteStrength.Off;
            for (int i = 0; i < 20; i++)
            {
                flight.StepFlight(new Vector2(0f, 1f), Vector2.zero, 0.05f);
                vignette.StepVignette(0.05f);
            }
            Assert.AreEqual(0f, vignette.CurrentIntensity, 0.001f);
            Assert.IsFalse(vignette.IsOverlayVisible, "Vignette must stay completely off when setting is Off.");
        }

        [UnityTest]
        public IEnumerator TurnModes_SnapAndSmoothWork_AndBothDriveComfortVignette()
        {
            SpawnDroneRig(out DroneFlightController flight, out DroneComfortVignette vignette);
            GameSignals.CurrentMode = PlayerMode.Drone;
            testConfig.vignetteStrength = DroneVignetteStrength.Low;
            yield return null;

            // 1. Snap turn mode (default): triggers 30 deg discrete snap + brief vignette pulse
            testConfig.turnMode = DroneTurnMode.Snap;
            float startYaw = flight.transform.eulerAngles.y;
            flight.StepFlight(Vector2.zero, new Vector2(1f, 0f), 0.05f);
            vignette.StepVignette(0.05f);
            float afterSnapYaw = flight.transform.eulerAngles.y;
            Assert.AreEqual(30f, Mathf.DeltaAngle(startYaw, afterSnapYaw), 0.5f,
                "Snap mode must rotate by 30 deg on right-stick X.");
            Assert.Greater(vignette.CurrentIntensity, 0.05f, "Snap turn should briefly narrow the comfort vignette.");

            // Holding stick in Snap mode does not continuously spin
            flight.StepFlight(Vector2.zero, new Vector2(1f, 0f), 0.1f);
            Assert.AreEqual(afterSnapYaw, flight.transform.eulerAngles.y, 0.5f,
                "Snap mode must wait for stick reset before snapping again.");

            // Let vignette settle back open
            for (int i = 0; i < 40; i++)
            {
                flight.StepFlight(Vector2.zero, Vector2.zero, 0.05f);
                vignette.StepVignette(0.05f);
            }
            Assert.Less(vignette.CurrentIntensity, 0.05f);

            // 2. Smooth turn mode: rotates continuously at smoothTurnDegreesPerSecond and drives vignette
            testConfig.turnMode = DroneTurnMode.Smooth;
            testConfig.smoothTurnDegreesPerSecond = 90f;
            float smoothStartYaw = flight.transform.eulerAngles.y;
            for (int i = 0; i < 10; i++)
            {
                flight.StepFlight(Vector2.zero, new Vector2(1f, 0f), 0.05f);
                vignette.StepVignette(0.05f);
            }
            float expectedDelta = 90f * 0.5f; // 45 deg over 0.5 s
            Assert.AreEqual(expectedDelta, Mathf.DeltaAngle(smoothStartYaw, flight.transform.eulerAngles.y), 1.5f,
                "Smooth turn must rotate continuously with right-stick X.");
            Assert.IsTrue(vignette.IsOverlayVisible, "Smooth turning must activate the comfort vignette.");
            Assert.Greater(vignette.CurrentIntensity, 0.25f, "Smooth turning must narrow the vignette.");

            // Switching back to Tower mode immediately hides the vignette
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            vignette.StepVignette(0.05f);
            Assert.AreEqual(0f, vignette.CurrentIntensity, 0.001f);
            Assert.IsFalse(vignette.IsOverlayVisible, "Vignette must hide immediately in Tower mode.");
        }
    }
}
