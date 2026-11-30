using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlindSpot.GameFlow.Tests
{
    public class ScoringEditModeTests
    {
        private const string PrefabPath = "Assets/Amit/GameFlow/Prefabs/GameFlow.prefab";
        private const string ScoreTablePath = "Assets/Amit/GameFlow/Config/ScoreTable.asset";
        private const string TestPrefsKey = "BlindSpot.Tests.BestScore.GFL02";

        private GameObject instance;
        private RunFlowController runFlow;
        private ScoreKeeper scoreKeeper;
        private ScoreTable scoreTable;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            PlayerPrefs.DeleteKey(TestPrefsKey);

            scoreTable = AssetDatabase.LoadAssetAtPath<ScoreTable>(ScoreTablePath);
            Assert.IsNotNull(scoreTable, $"Expected ScoreTable asset at {ScoreTablePath}");

            SpawnFreshGameFlow();
        }

        [TearDown]
        public void TearDown()
        {
            DestroyCurrentGameFlow();
            PlayerPrefs.DeleteKey(TestPrefsKey);
            GameSignals.Reset();
        }

        private void SpawnFreshGameFlow()
        {
            DestroyCurrentGameFlow();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"Expected GameFlow prefab at {PrefabPath}");

            instance = Object.Instantiate(prefab);
            runFlow = instance.GetComponent<RunFlowController>();
            scoreKeeper = instance.GetComponentInChildren<ScoreKeeper>();

            Assert.IsNotNull(runFlow, "GameFlow prefab must contain RunFlowController.");
            Assert.IsNotNull(scoreKeeper, "GameFlow prefab must contain ScoreKeeper child.");
            Assert.IsNotNull(scoreKeeper.ScoreTable, "ScoreKeeper on GameFlow prefab must reference ScoreTable asset.");

            scoreKeeper.SetBestScorePrefsKey(TestPrefsKey);
            runFlow.ResetToReady();
            runFlow.BindSignals();
            scoreKeeper.BindSignals();
        }

        private void DestroyCurrentGameFlow()
        {
            if (scoreKeeper != null)
            {
                scoreKeeper.UnbindSignals();
                scoreKeeper = null;
            }

            if (runFlow != null)
            {
                runFlow.UnbindSignals();
                runFlow = null;
            }

            if (instance != null)
            {
                Object.DestroyImmediate(instance);
                instance = null;
            }
        }

        [Test]
        public void ScoreTable_AllSixKillCombinations_MatchDesignValues()
        {
            Assert.AreEqual(100, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Rifle, Headshot = false, ThroughWall = false }));
            Assert.AreEqual(150, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = false }));
            Assert.AreEqual(250, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Rifle, Headshot = false, ThroughWall = true }));
            Assert.AreEqual(300, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = true }));
            Assert.AreEqual(75, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Sidearm, Headshot = false, ThroughWall = false }));
            Assert.AreEqual(75, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Sidearm, Headshot = true, ThroughWall = false }));
            Assert.AreEqual(75, scoreTable.Evaluate(new KillInfo { Weapon = WeaponType.Sidearm, Headshot = true, ThroughWall = true }));
        }

        [Test]
        public void ScoreKeeper_ScoresAllSixKillTypesWhilePlaying_AndRaisesScoreChanged()
        {
            List<int> reportedScores = new List<int>();
            GameSignals.ScoreChanged += s => reportedScores.Add(s);

            runFlow.StartRun();
            Assert.AreEqual(0, GameSignals.Score);

            // 100
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle });
            Assert.AreEqual(100, GameSignals.Score);

            // +150 = 250
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true });
            Assert.AreEqual(250, GameSignals.Score);

            // +250 = 500
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, ThroughWall = true });
            Assert.AreEqual(500, GameSignals.Score);

            // +300 = 800
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = true });
            Assert.AreEqual(800, GameSignals.Score);

            // +75 = 875
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Sidearm });
            Assert.AreEqual(875, GameSignals.Score);

            // +75 = 950 (sidearm headshot gets no rifle bonus)
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Sidearm, Headshot = true });
            Assert.AreEqual(950, GameSignals.Score);

            Assert.AreEqual(950, scoreKeeper.CurrentScore);
            CollectionAssert.AreEqual(new[] { 0, 100, 250, 500, 800, 875, 950 }, reportedScores);
        }

        [Test]
        public void ScoreKeeper_IgnoresKillsOutsidePlaying()
        {
            int scoreChangedCalls = 0;
            GameSignals.ScoreChanged += _ => scoreChangedCalls++;

            // Ready state
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = true });
            Assert.AreEqual(0, GameSignals.Score);
            Assert.AreEqual(0, scoreChangedCalls);

            // Playing -> score 100 -> GameOver
            runFlow.StartRun();
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle });
            Assert.AreEqual(100, GameSignals.Score);
            int callsBeforeGameOver = scoreChangedCalls;

            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(RunState.GameOver, GameSignals.RunState);

            // GameOver state: further kills must not score
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = true });
            Assert.AreEqual(100, GameSignals.Score);
            Assert.AreEqual(callsBeforeGameOver, scoreChangedCalls);
        }

        [Test]
        public void ScoreKeeper_ResetsOnNewRun_AndPersistsBestScoreAcrossRelaunch()
        {
            // Run 1: score 300 -> beats initial 0 -> new best!
            runFlow.StartRun();
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = true });
            Assert.AreEqual(300, GameSignals.Score);

            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(300, scoreKeeper.BestScore);
            Assert.IsTrue(scoreKeeper.IsNewBest, "First positive run should set IsNewBest.");

            // Run 2: restarts at 0, scores 150 -> does NOT beat 300
            runFlow.StartRun();
            Assert.AreEqual(0, GameSignals.Score, "Score must reset to 0 on RunStarted.");
            Assert.AreEqual(0, scoreKeeper.CurrentScore);
            Assert.IsFalse(scoreKeeper.IsNewBest);

            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true });
            GameSignals.RaisePlayerCaught(null);
            Assert.AreEqual(300, scoreKeeper.BestScore);
            Assert.IsFalse(scoreKeeper.IsNewBest, "Lower score must not set IsNewBest.");

            // Simulate app quit and relaunch by destroying and creating a fresh GameFlow instance
            GameSignals.Reset();
            SpawnFreshGameFlow();

            Assert.AreEqual(300, scoreKeeper.BestScore, "Best score must survive quitting and relaunching via PlayerPrefs.");

            // Run 3: beats 300 with 400 -> sets new best
            runFlow.StartRun();
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle, Headshot = true, ThroughWall = true }); // 300
            GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle }); // 400
            GameSignals.RaisePlayerCaught(null);

            Assert.AreEqual(400, scoreKeeper.BestScore);
            Assert.IsTrue(scoreKeeper.IsNewBest);
            Assert.AreEqual(400, PlayerPrefs.GetInt(TestPrefsKey, 0));
        }
    }
}
