using System;
using BlindSpot.Shared;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.GameFlow.Tests
{
    public class HudEditModeTests
    {
        private const string GameFlowPrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";

        private GameObject instance;
        private RunFlowController runFlow;
        private ScoreKeeper scoreKeeper;
        private HudController hud;
        private string testPrefsKey;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            testPrefsKey = "BlindSpot.Test.Hud." + Guid.NewGuid().ToString("N");
            PlayerPrefs.DeleteKey(testPrefsKey);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameFlowPrefabPath);
            Assert.IsNotNull(prefab);

            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            runFlow = instance.GetComponent<RunFlowController>();
            scoreKeeper = instance.GetComponentInChildren<ScoreKeeper>(true);
            hud = instance.GetComponentInChildren<HudController>(true);

            Assert.IsNotNull(runFlow);
            Assert.IsNotNull(scoreKeeper);
            Assert.IsNotNull(hud);

            scoreKeeper.SetBestScorePrefsKey(testPrefsKey);
            runFlow.ResetToReady();
            runFlow.BindSignals();
            scoreKeeper.BindSignals();
            hud.BindSignals();
        }

        [TearDown]
        public void TearDown()
        {
            if (hud != null) hud.UnbindSignals();
            if (scoreKeeper != null) scoreKeeper.UnbindSignals();
            if (runFlow != null) runFlow.UnbindSignals();
            if (instance != null) UnityEngine.Object.DestroyImmediate(instance);

            PlayerPrefs.DeleteKey(testPrefsKey);
            GameSignals.Reset();
        }

        [Test]
        public void Prefab_HasWorldSpaceHud_WaveCueAudio_AndNoDangerMeter()
        {
            Canvas[] canvases = hud.GetComponentsInChildren<Canvas>(true);
            Assert.AreEqual(2, canvases.Length, "Expected ScoreWaveHud and WaveCueBanner world-space canvases.");
            foreach (Canvas canvas in canvases)
            {
                Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            }

            Assert.IsNotNull(hud.WaveCueAudioSource);
            Assert.AreEqual(0f, hud.WaveCueAudioSource.spatialBlend, 0.001f,
                "Wave cue audio should be non-spatial so it plays clearly in drone mode too.");
            Assert.IsNotNull(hud.WaveCueClip, "Wave cue AudioClip must be assigned.");

            TMP_Text[] labels = hud.GetComponentsInChildren<TMP_Text>(true);
            foreach (TMP_Text label in labels)
            {
                Assert.IsNotNull(label.font);
                StringAssert.DoesNotContain("danger", label.name.ToLowerInvariant());
                StringAssert.DoesNotContain("danger", label.text.ToLowerInvariant());
            }
        }

        [Test]
        public void Visibility_OnlyShownWhilePlayingInTowerMode()
        {
            // Ready + Tower -> hidden
            Assert.IsFalse(hud.HudVisualRoot.activeSelf);

            // Playing + Tower -> visible
            runFlow.StartRun();
            Assert.IsTrue(hud.HudVisualRoot.activeSelf);

            // Playing + Drone -> hidden
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            Assert.IsFalse(hud.HudVisualRoot.activeSelf);

            // Back to Tower -> visible
            GameSignals.RaiseModeChanged(PlayerMode.Tower);
            Assert.IsTrue(hud.HudVisualRoot.activeSelf);

            // GameOver -> hidden
            GameSignals.RaisePlayerCaught(null);
            Assert.IsFalse(hud.HudVisualRoot.activeSelf);
        }

        [Test]
        public void ScoreUpdatesImmediately_AndWaveCueFadesAndPlaysSoundInBothModes()
        {
            runFlow.StartRun();
            Assert.AreEqual("0", hud.ScoreValueText.text);

            // Immediate score update on kill
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true }); // 150
            Assert.AreEqual("150", hud.ScoreValueText.text);

            // Wave 2 cue in Tower mode
            GameSignals.RaiseWaveStarted(2);
            Assert.AreEqual("WAVE 2", hud.WaveValueText.text);
            Assert.AreEqual("WAVE 2", hud.WaveCueText.text);
            Assert.IsTrue(hud.WaveCueVisualRoot.activeSelf);
            Assert.AreEqual(1f, hud.WaveCueCanvasGroup.alpha, 0.001f);
            Assert.AreEqual(1, hud.WaveCueAudioPlayCount);

            // Hold phase -> still full alpha; fade phase -> partial alpha; after 2 s -> hidden
            hud.TickWaveCue(1.0f);
            Assert.AreEqual(1f, hud.WaveCueCanvasGroup.alpha, 0.001f);
            hud.TickWaveCue(0.6f); // 1.6 s total (halfway through 0.8 s fade)
            Assert.AreEqual(0.5f, hud.WaveCueCanvasGroup.alpha, 0.01f);
            hud.TickWaveCue(0.5f); // 2.1 s total -> done
            Assert.IsFalse(hud.WaveCueVisualRoot.activeSelf);
            Assert.IsFalse(hud.IsWaveCueActive);

            // Wave 3 in Drone mode: visuals stay hidden, audio still plays!
            GameSignals.RaiseModeChanged(PlayerMode.Drone);
            GameSignals.RaiseWaveStarted(3);
            Assert.AreEqual("WAVE 3", hud.WaveValueText.text);
            Assert.IsFalse(hud.HudVisualRoot.activeSelf);
            Assert.IsFalse(hud.WaveCueVisualRoot.activeSelf);
            Assert.AreEqual(2, hud.WaveCueAudioPlayCount, "Wave cue audio must play in drone mode too.");
        }
    }
}
