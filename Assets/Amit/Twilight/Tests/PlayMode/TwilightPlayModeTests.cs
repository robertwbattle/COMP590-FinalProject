using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace BlindSpot.Twilight.Tests.PlayMode
{
    public class TwilightPlayModeTests
    {
        private GameObject driverRoot;
        private TwilightLightingDriver driver;
        private Light keyLight;

        private Material prevSkybox;
        private bool prevFog;
        private FogMode prevFogMode;
        private Color prevFogColor;
        private float prevFogStart;
        private float prevFogEnd;
        private AmbientMode prevAmbientMode;
        private Color prevAmbientSky;
        private Color prevAmbientEquator;
        private Color prevAmbientGround;
        private float prevReflectionIntensity;
        private Material mockSkyboxAsset;

        [SetUp]
        public void SetUp()
        {
            prevSkybox = RenderSettings.skybox;
            prevFog = RenderSettings.fog;
            prevFogMode = RenderSettings.fogMode;
            prevFogColor = RenderSettings.fogColor;
            prevFogStart = RenderSettings.fogStartDistance;
            prevFogEnd = RenderSettings.fogEndDistance;
            prevAmbientMode = RenderSettings.ambientMode;
            prevAmbientSky = RenderSettings.ambientSkyColor;
            prevAmbientEquator = RenderSettings.ambientEquatorColor;
            prevAmbientGround = RenderSettings.ambientGroundColor;
            prevReflectionIntensity = RenderSettings.reflectionIntensity;

            Shader skyShader = Shader.Find("BlindSpot/Jay/DuskSkybox");
            if (skyShader != null)
            {
                mockSkyboxAsset = new Material(skyShader) { name = "MockDuskSkyboxAsset" };
                mockSkyboxAsset.SetColor("_ZenithColor", new Color(0.12f, 0.18f, 0.32f, 1f));
                mockSkyboxAsset.SetColor("_HorizonColor", new Color(0.66f, 0.43f, 0.36f, 1f));
                mockSkyboxAsset.SetColor("_GroundColor", new Color(0.20f, 0.17f, 0.23f, 1f));
                mockSkyboxAsset.SetColor("_SunColor", new Color(1.0f, 0.70f, 0.43f, 1f));
                mockSkyboxAsset.SetVector("_SunDirection", new Vector4(0.809f, 0.156f, 0.567f, 0f));
                RenderSettings.skybox = mockSkyboxAsset;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.53f, 0.44f, 0.47f, 1f);
            RenderSettings.fogStartDistance = 100f;
            RenderSettings.fogEndDistance = 420f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.76f, 0.92f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.64f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.31f, 0.29f, 0.36f, 1f);
            RenderSettings.reflectionIntensity = 0.45f;

            driverRoot = new GameObject("TestTwilightDriver");
            GameObject keyGo = new GameObject("TwilightEnemyKeyLight");
            keyGo.transform.SetParent(driverRoot.transform, false);
            keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.shadows = LightShadows.None;
            keyLight.intensity = 0f;
            keyLight.enabled = false;

            driver = driverRoot.AddComponent<TwilightLightingDriver>();
            driver.SetTransitionDurationForTesting(0.15f);
        }

        [TearDown]
        public void TearDown()
        {
            if (driverRoot != null)
            {
                Object.DestroyImmediate(driverRoot);
            }

            if (mockSkyboxAsset != null)
            {
                Object.DestroyImmediate(mockSkyboxAsset);
            }

            RenderSettings.skybox = prevSkybox;
            RenderSettings.fog = prevFog;
            RenderSettings.fogMode = prevFogMode;
            RenderSettings.fogColor = prevFogColor;
            RenderSettings.fogStartDistance = prevFogStart;
            RenderSettings.fogEndDistance = prevFogEnd;
            RenderSettings.ambientMode = prevAmbientMode;
            RenderSettings.ambientSkyColor = prevAmbientSky;
            RenderSettings.ambientEquatorColor = prevAmbientEquator;
            RenderSettings.ambientGroundColor = prevAmbientGround;
            RenderSettings.reflectionIntensity = prevReflectionIntensity;
        }

        [UnityTest]
        public IEnumerator Twilight_DeepensOverBreather_AndHoldsAtWave5AndBeyond()
        {
            yield return null;

            Assert.AreEqual(0f, driver.CurrentTwilight, 0.001f, "Wave 1 must start at dusk (t=0).");
            Color wave1Fog = RenderSettings.fogColor;
            Color wave1Ambient = RenderSettings.ambientSkyColor;

            // Wave 1 cleared -> smoothly transitions toward Wave 2 (t = 0.25) during breather
            GameSignals.RaiseWaveCleared(1);
            Assert.AreEqual(0.25f, driver.TargetTwilight, 0.001f);
            Assert.IsTrue(driver.IsTransitioning, "WaveCleared should animate smoothly rather than snap.");

            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(0.25f, driver.CurrentTwilight, 0.01f);
            Assert.IsFalse(driver.IsTransitioning);

            // Clearing waves 2, 3, 4 reaches deep twilight (Wave 5 = 1.0)
            GameSignals.RaiseWaveCleared(4);
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(1.0f, driver.CurrentTwilight, 0.01f);

            Color wave5Fog = RenderSettings.fogColor;
            Color wave5Ambient = RenderSettings.ambientSkyColor;
            Assert.Less(wave5Fog.grayscale, wave1Fog.grayscale, "Wave 5 fog must be darker than Wave 1 dusk.");
            Assert.Greater(wave5Fog.b / Mathf.Max(0.001f, wave5Fog.r), wave1Fog.b / Mathf.Max(0.001f, wave1Fog.r),
                "Wave 5 fog must shift cooler blue than Wave 1 dusk.");
            Assert.Less(wave5Ambient.grayscale, wave1Ambient.grayscale, "Wave 5 ambient must be darker than Wave 1 dusk.");

            // Waves 6+ hold at full twilight (1.0)
            GameSignals.RaiseWaveCleared(5);
            GameSignals.RaiseWaveStarted(6);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(1.0f, driver.CurrentTwilight, 0.001f);
            Assert.AreEqual(1.0f, driver.TargetTwilight, 0.001f);
        }

        [UnityTest]
        public IEnumerator Twilight_ResetsToWave1Dusk_OnRunStarted()
        {
            yield return null;

            Color wave1Fog = RenderSettings.fogColor;
            float wave1FogEnd = RenderSettings.fogEndDistance;

            driver.SetTwilightImmediate(1f);
            Assert.AreEqual(1f, driver.CurrentTwilight, 0.001f);
            Assert.AreNotEqual(wave1Fog, RenderSettings.fogColor);

            GameSignals.RaiseRunStarted();
            yield return null;

            Assert.AreEqual(0f, driver.CurrentTwilight, 0.001f, "RunStarted must reset twilight to 0.");
            Assert.AreEqual(0f, driver.TargetTwilight, 0.001f);
            Assert.IsFalse(driver.IsTransitioning);
            Assert.AreEqual(wave1Fog.r, RenderSettings.fogColor.r, 0.002f);
            Assert.AreEqual(wave1Fog.g, RenderSettings.fogColor.g, 0.002f);
            Assert.AreEqual(wave1Fog.b, RenderSettings.fogColor.b, 0.002f);
            Assert.AreEqual(wave1FogEnd, RenderSettings.fogEndDistance, 0.1f);
        }

        [UnityTest]
        public IEnumerator Twilight_UsesNoRealtimeShadows_AndLeavesSourceSkyboxAssetUntouched()
        {
            yield return null;

            Color originalHorizon = mockSkyboxAsset != null ? mockSkyboxAsset.GetColor("_HorizonColor") : Color.black;

            driver.SetTwilightImmediate(1f);
            yield return null;

            Assert.AreEqual(LightShadows.None, keyLight.shadows, "Twilight enemy key light must never cast realtime shadows.");

            if (mockSkyboxAsset != null)
            {
                Assert.AreNotSame(mockSkyboxAsset, RenderSettings.skybox, "Driver must animate a runtime clone, not the source asset.");
                Color afterHorizon = mockSkyboxAsset.GetColor("_HorizonColor");
                Assert.AreEqual(originalHorizon.r, afterHorizon.r, 0.0001f, "Source DuskSkybox material asset must remain untouched.");
                Assert.AreEqual(originalHorizon.g, afterHorizon.g, 0.0001f);
                Assert.AreEqual(originalHorizon.b, afterHorizon.b, 0.0001f);
            }
        }
    }
}
