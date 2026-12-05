using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Audio.Tests
{
    public class PlayerBreathingPlayModeTests
    {
        private const string PresencePrefabPath = "Assets/Amit/Audio/Prefabs/Presence.prefab";

        private sealed class FakeEnemy : MonoBehaviour, IEnemyInfo
        {
            public bool IsAlive { get; set; } = true;
            public bool IsOnStairs { get; set; }
            public bool IsTagged { get; set; }
            public bool IsFlanker { get; set; } = true;
            public Vector3 Velocity => Vector3.zero;
            public Transform Transform => transform;
        }

        private GameObject presenceInstance;
        private PlayerBreathing breathing;
        private GameObject nestGo;
        private GameObject headGo;
        private GameObject enemyGo;
        private FakeEnemy fakeEnemy;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RunState = RunState.Playing;
            GameSignals.CurrentMode = PlayerMode.Tower;
            GameSignals.DroneDangerSeconds = 0f;

            nestGo = new GameObject("TestNest");
            nestGo.transform.position = new Vector3(0f, 8f, 0f);

            headGo = new GameObject("TestHead");
            headGo.transform.position = new Vector3(0f, 9.6f, 0f);
            headGo.transform.rotation = Quaternion.identity;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            Assert.IsNotNull(prefab, "Presence.prefab missing at " + PresencePrefabPath);

            presenceInstance = Object.Instantiate(prefab);
            breathing = presenceInstance.GetComponentInChildren<PlayerBreathing>(true);
            Assert.IsNotNull(breathing, "PlayerBreathing must be nested inside Presence.prefab.");

            breathing.NestOverride = nestGo.transform;
            breathing.HeadOverride = headGo.transform;
        }

        [TearDown]
        public void TearDown()
        {
            if (fakeEnemy != null)
            {
                GameSignals.Unregister(fakeEnemy);
            }

            if (enemyGo != null)
            {
                Object.DestroyImmediate(enemyGo);
            }

            if (presenceInstance != null)
            {
                Object.DestroyImmediate(presenceInstance);
            }

            if (headGo != null)
            {
                Object.DestroyImmediate(headGo);
            }

            if (nestGo != null)
            {
                Object.DestroyImmediate(nestGo);
            }

            GameSignals.Reset();
        }

        [UnityTest]
        public IEnumerator BreathRateAndVolume_RiseWithDroneDangerAndEnemyProximity_AndDuckOnStairs()
        {
            yield return null;

            Assert.AreEqual(0f, breathing.BreathSource.spatialBlend, 0.001f, "Breathing must be 2D head-locked.");
            Assert.IsNotNull(breathing.BreathSource.outputAudioMixerGroup);
            Assert.AreEqual("Heartbeat", breathing.BreathSource.outputAudioMixerGroup.name);
            Assert.IsNotNull(breathing.InhaleClip);
            Assert.IsNotNull(breathing.ExhaleClip);

            // Calm baseline
            for (int i = 0; i < 20; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            float calmBpm = breathing.CurrentBreathsPerMinute;
            float calmVol = breathing.CurrentVolume;
            Assert.AreEqual(breathing.CalmBreathsPerMinute, calmBpm, 0.5f, "Calm breath rate should hold at baseline.");

            // Rise with AUD-03 drone-time danger
            GameSignals.CurrentMode = PlayerMode.Drone;
            GameSignals.DroneDangerSeconds = 18f;
            for (int i = 0; i < 25; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.Greater(breathing.CurrentBreathsPerMinute, calmBpm + 8f, "Breath rate must rise with drone danger.");
            Assert.Greater(breathing.CurrentVolume, calmVol + 0.05f, "Breath volume must rise with drone danger.");

            // Return to Tower and rise with AUD-02 closest enemy distance
            GameSignals.CurrentMode = PlayerMode.Tower;
            GameSignals.DroneDangerSeconds = 0f;
            for (int i = 0; i < 30; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            enemyGo = new GameObject("FakeFlanker");
            fakeEnemy = enemyGo.AddComponent<FakeEnemy>();
            enemyGo.transform.position = nestGo.transform.position + new Vector3(0f, 0f, 8f); // Close threat (8 m)
            GameSignals.Register(fakeEnemy);

            for (int i = 0; i < 25; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            float nearBpm = breathing.CurrentBreathsPerMinute;
            float nearVol = breathing.CurrentVolume;
            Assert.Greater(nearBpm, calmBpm + 8f, "Breath rate must rise as closest enemy approaches.");
            Assert.Greater(nearVol, calmVol + 0.05f, "Breath volume must rise as closest enemy approaches.");

            // When enemy steps onto stairs, breath rate stays high while volume ducks so footsteps stay clear
            fakeEnemy.IsOnStairs = true;
            for (int i = 0; i < 25; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.IsTrue(breathing.AnyEnemyOnStairs);
            Assert.GreaterOrEqual(breathing.CurrentBreathsPerMinute, nearBpm, "Breath rate should stay high on stairs.");
            Assert.Less(breathing.CurrentVolume, nearVol * 0.65f, "Breathing must duck when enemy is on stairs.");
        }

        [UnityTest]
        public IEnumerator BreathingAndFog_StopOnRunEnded_AndResumeOnRunStarted()
        {
            yield return null;

            // Step through one full calm breath cycle to trigger inhale + exhale + fog puff
            for (int i = 0; i < 50; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.GreaterOrEqual(breathing.InhaleCount, 1);
            Assert.GreaterOrEqual(breathing.ExhaleCount, 1);
            Assert.GreaterOrEqual(breathing.FogEmitCount, 1);

            // End run -> breathing audio and fog must stop immediately
            GameSignals.RunState = RunState.GameOver;
            GameSignals.RaiseRunEnded(new RunResult { Score = 100, WaveReached = 2 });

            Assert.IsTrue(breathing.IsStoppedByRunEnd, "Breathing must mark stopped on RunEnded.");
            Assert.AreEqual(0f, breathing.CurrentVolume, 0.001f);
            Assert.IsFalse(breathing.BreathSource.isPlaying, "Breath AudioSource must stop on RunEnded.");
            Assert.AreEqual(0, breathing.BreathFogParticles.particleCount, "Breath fog must clear on RunEnded.");
            Assert.IsFalse(breathing.IsFogAllowed);

            int exhalesAfterEnd = breathing.ExhaleCount;
            for (int i = 0; i < 40; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.AreEqual(exhalesAfterEnd, breathing.ExhaleCount, "No breaths should trigger while GameOver.");

            // Restart -> resumes cleanly
            GameSignals.RunState = RunState.Playing;
            GameSignals.RaiseRunStarted();
            Assert.IsFalse(breathing.IsStoppedByRunEnd);
            Assert.IsTrue(breathing.IsFogAllowed);

            for (int i = 0; i < 50; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.Greater(breathing.ExhaleCount, exhalesAfterEnd, "Breathing should resume after RunStarted.");
        }

        [UnityTest]
        public IEnumerator BreathFog_EmitsBelowMouthInTowerMode_AndIsOffInDroneMode()
        {
            yield return null;

            ParticleSystem fog = breathing.BreathFogParticles;
            Assert.IsNotNull(fog, "BreathFogEmitter ParticleSystem must be wired on Breathing.prefab.");
            Assert.LessOrEqual(fog.main.maxParticles, 8, "Breath fog must keep particle count low.");
            Assert.Less(breathing.MouthLocalOffset.y, -0.05f, "Breath fog must spawn below the eyes/mouth.");
            Assert.GreaterOrEqual(breathing.MouthLocalOffset.z, 0.22f, "Breath fog must spawn far enough forward not to fill view.");

            // Tower mode emits on exhale
            GameSignals.CurrentMode = PlayerMode.Tower;
            for (int i = 0; i < 50; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.IsTrue(breathing.IsFogAllowed);
            Assert.GreaterOrEqual(breathing.FogEmitCount, 1, "Tower mode should emit fog puffs on exhale.");
            Assert.Greater(fog.particleCount, 0, "Tower mode should have active subtle fog particles after exhale.");

            // Switch to Drone mode -> fog clears and does not emit
            int fogCountBeforeDrone = breathing.FogEmitCount;
            GameSignals.CurrentMode = PlayerMode.Drone;
            GameSignals.RaiseModeChanged(PlayerMode.Drone);

            Assert.IsFalse(breathing.IsFogAllowed, "Breath fog must be disallowed in Drone mode.");
            Assert.AreEqual(0, fog.particleCount, "Switching to Drone mode must clear active fog particles immediately.");

            for (int i = 0; i < 60; i++)
            {
                breathing.StepBreathing(0.1f);
            }

            Assert.AreEqual(fogCountBeforeDrone, breathing.FogEmitCount, "No breath fog puffs may emit while in Drone mode.");
            Assert.AreEqual(0, fog.particleCount, "Particle count must stay 0 in Drone mode.");
        }
    }
}
