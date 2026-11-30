using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.Drone.Tests
{
    public class DroneComfortEditModeTests
    {
        private const string ConfigPath = "Assets/Amit/Drone/Config/DroneComfortConfig.asset";
        private const string MaterialPath = "Assets/Amit/Drone/Materials/Mat_DroneComfortVignette.mat";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";

        [Test]
        public void DroneComfortConfig_HasExpectedDefaults_LowVignetteAndSnapTurn()
        {
            DroneComfortConfig cfg = AssetDatabase.LoadAssetAtPath<DroneComfortConfig>(ConfigPath);
            Assert.IsNotNull(cfg, $"Expected DroneComfortConfig at {ConfigPath}");
            Assert.AreEqual(DroneVignetteStrength.Low, cfg.vignetteStrength, "Default vignette strength must be Low.");
            Assert.AreEqual(DroneTurnMode.Snap, cfg.turnMode, "Default turn mode must be Snap.");
            Assert.Greater(cfg.highMaxIntensity, cfg.lowMaxIntensity, "High strength must exceed Low strength.");
            Assert.Less(cfg.highMinApertureRadius, cfg.lowMinApertureRadius,
                "High strength must narrow aperture more tightly than Low strength.");
        }

        [Test]
        public void DronePrefab_HasComfortVignetteAndComfortConfigWiredWithoutPostProcessing()
        {
            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(dronePrefab, $"Expected Drone.prefab at {DronePrefabPath}");

            DroneFlightController flight = dronePrefab.GetComponent<DroneFlightController>();
            DroneComfortVignette vignette = dronePrefab.GetComponent<DroneComfortVignette>();
            Assert.IsNotNull(flight);
            Assert.IsNotNull(vignette, "Drone.prefab must include DroneComfortVignette.");

            DroneComfortConfig cfg = AssetDatabase.LoadAssetAtPath<DroneComfortConfig>(ConfigPath);
            Assert.AreEqual(cfg, flight.ComfortConfig, "DroneFlightController must reference DroneComfortConfig.");
            Assert.AreEqual(cfg, vignette.Config, "DroneComfortVignette must reference the same DroneComfortConfig.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(mat, $"Expected vignette overlay material at {MaterialPath}");
            Assert.AreEqual("BlindSpot/DroneComfortVignette", mat.shader.name);
        }
    }
}
