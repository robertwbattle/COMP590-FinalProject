using System;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.GameFlow.Tests
{
    public class RunScreensEditModeTests
    {
        private const string GameFlowPrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";

        private GameObject instance;
        private RunFlowController runFlow;
        private ScoreKeeper scoreKeeper;
        private RunScreensController screens;
        private string testPrefsKey;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            testPrefsKey = "BlindSpot.Test.RunScreens." + Guid.NewGuid().ToString("N");
            PlayerPrefs.DeleteKey(testPrefsKey);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameFlowPrefabPath);
            Assert.IsNotNull(prefab, $"Missing prefab at {GameFlowPrefabPath}");

            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            runFlow = instance.GetComponent<RunFlowController>();
            scoreKeeper = instance.GetComponentInChildren<ScoreKeeper>(true);
            screens = instance.GetComponentInChildren<RunScreensController>(true);

            Assert.IsNotNull(runFlow);
            Assert.IsNotNull(scoreKeeper);
            Assert.IsNotNull(screens);

            scoreKeeper.SetBestScorePrefsKey(testPrefsKey);
            runFlow.ResetToReady();
            runFlow.BindSignals();
            scoreKeeper.BindSignals();
            screens.BindSignals();
        }

        [TearDown]
        public void TearDown()
        {
            if (screens != null)
            {
                screens.UnbindSignals();
            }

            if (scoreKeeper != null)
            {
                scoreKeeper.UnbindSignals();
            }

            if (runFlow != null)
            {
                runFlow.UnbindSignals();
            }

            if (instance != null)
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }

            PlayerPrefs.DeleteKey(testPrefsKey);
            GameSignals.Reset();
        }

        [Test]
        public void Prefab_HasWorldSpaceCanvas_TmpFonts_AndRayPokeInteractables()
        {
            Canvas canvas = screens.GetComponentInChildren<Canvas>(true);
            Assert.IsNotNull(canvas, "RunScreens must contain a Canvas.");
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);

            Assert.IsNotNull(screens.GetComponentInChildren<RayInteractable>(true),
                "RunScreens must include Interaction SDK RayInteractable.");
            Assert.IsNotNull(screens.GetComponentInChildren<PokeInteractable>(true),
                "RunScreens must include Interaction SDK PokeInteractable.");
            Assert.IsNotNull(screens.GetComponentInChildren<PointableCanvas>(true),
                "RunScreens must include Interaction SDK PointableCanvas.");

            TMP_Text[] labels = screens.GetComponentsInChildren<TMP_Text>(true);
            Assert.GreaterOrEqual(labels.Length, 9, "Expected Start and GameOver TMP text labels.");
            foreach (TMP_Text label in labels)
            {
                Assert.IsNotNull(label.font, $"TMP_Text '{label.name}' is missing a TMP_FontAsset.");
                Assert.IsNotNull(label.font.atlasTexture, $"Font on '{label.name}' is missing its atlas texture.");
            }
        }

        [Test]
        public void StartAndRestartFlow_UpdatesVisibilityAndGameOverNumbers()
        {
            // Ready state: Start panel visible, Game-over hidden.
            Assert.IsTrue(screens.CanvasRoot.activeSelf);
            Assert.IsTrue(screens.StartPanelRoot.activeSelf);
            Assert.IsFalse(screens.GameOverPanelRoot.activeSelf);

            // Start via Start button -> Playing: both panels and canvas hidden.
            screens.StartButton.onClick.Invoke();
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);
            Assert.IsFalse(screens.CanvasRoot.activeSelf);
            Assert.IsFalse(screens.StartPanelRoot.activeSelf);
            Assert.IsFalse(screens.GameOverPanelRoot.activeSelf);

            // Score 400 points on Wave 3, then get caught.
            GameSignals.RaiseWaveStarted(3);
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true }); // 150
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, ThroughWall = true }); // 250 -> 400
            GameSignals.RaisePlayerCaught(null);

            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
            Assert.IsTrue(screens.CanvasRoot.activeSelf);
            Assert.IsFalse(screens.StartPanelRoot.activeSelf);
            Assert.IsTrue(screens.GameOverPanelRoot.activeSelf);
            Assert.AreEqual("SCORE: 400", screens.FinalScoreText.text);
            Assert.AreEqual("WAVE REACHED: 3", screens.WaveReachedText.text);
            Assert.AreEqual("BEST SCORE: 400", screens.BestScoreText.text);
            Assert.IsTrue(screens.NewBestHighlight.activeSelf, "First high score should activate NEW BEST highlight.");

            // Restart via Restart button -> Playing: both panels hidden again.
            screens.RestartButton.onClick.Invoke();
            Assert.AreEqual(RunState.Playing, GameSignals.RunState);
            Assert.IsFalse(screens.CanvasRoot.activeSelf);
            Assert.IsFalse(screens.StartPanelRoot.activeSelf);
            Assert.IsFalse(screens.GameOverPanelRoot.activeSelf);

            // Second run with lower score (100 on Wave 1) -> NOT a new best.
            GameSignals.RaiseWaveStarted(1);
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle }); // 100
            GameSignals.RaisePlayerCaught(null);

            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);
            Assert.IsTrue(screens.GameOverPanelRoot.activeSelf);
            Assert.AreEqual("SCORE: 100", screens.FinalScoreText.text);
            Assert.AreEqual("WAVE REACHED: 1", screens.WaveReachedText.text);
            Assert.AreEqual("BEST SCORE: 400", screens.BestScoreText.text);
            Assert.IsFalse(screens.NewBestHighlight.activeSelf, "Lower score should hide NEW BEST highlight.");
        }
    }
}
