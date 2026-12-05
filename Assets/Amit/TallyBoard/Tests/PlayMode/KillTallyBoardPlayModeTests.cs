using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.TallyBoard.Tests
{
    public class KillTallyBoardPlayModeTests
    {
        private const string PrefabPath = "Assets/Amit/TallyBoard/Prefabs/KillTallyBoard.prefab";

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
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

        private KillTallyBoard InstantiateBoard()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "KillTallyBoard.prefab must exist at " + PrefabPath);
            GameObject instance = Object.Instantiate(prefab);
            spawned.Add(instance);
            KillTallyBoard board = instance.GetComponent<KillTallyBoard>();
            Assert.IsNotNull(board, "KillTallyBoard component missing on prefab.");
            return board;
        }

        private static int CountBrightChalkPixels(Texture2D tex)
        {
            Color32[] pixels = tex.GetPixels32();
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                int luma = (pixels[i].r * 3 + pixels[i].g * 6 + pixels[i].b) / 10;
                if (luma > 130)
                {
                    count++;
                }
            }
            return count;
        }

        [UnityTest]
        public IEnumerator EnemyKilled_IncrementsMarkCount_TracksHeadshotAndSidearm_AndDrawsChalk()
        {
            KillTallyBoard board = InstantiateBoard();
            yield return null;

            Assert.AreEqual(0, board.TotalKills);
            Assert.AreEqual(0, board.DrawnMarkCount);
            Assert.IsNotNull(board.BoardTexture);

            int baseChalkPixels = CountBrightChalkPixels(board.BoardTexture);

            // Raise 7 kills (one full 5-group with diagonal + 2 strokes), mixing rifle, headshot, and sidearm
            for (int i = 0; i < 7; i++)
            {
                GameSignals.RaiseEnemyKilled(new KillInfo
                {
                    Weapon = i == 2 || i == 6 ? WeaponType.Sidearm : WeaponType.Rifle,
                    Headshot = i == 1 || i == 4,
                    Position = new Vector3(0f, 0f, 30f + i)
                });
            }

            yield return null;

            Assert.AreEqual(7, board.TotalKills, "TotalKills must match EnemyKilled events.");
            Assert.AreEqual(7, board.DrawnMarkCount, "DrawnMarkCount must match kills under the cap.");
            Assert.AreEqual(0, board.OverflowCount);
            Assert.AreEqual(2, board.HeadshotCount);
            Assert.AreEqual(2, board.SidearmCount);

            int afterChalkPixels = CountBrightChalkPixels(board.BoardTexture);
            Assert.Greater(afterChalkPixels, baseChalkPixels + 300,
                "Drawing 7 chalk marks must visibly increase chalk pixels on the board texture.");
        }

        [UnityTest]
        public IEnumerator Exceeding100Kills_CapsDrawnMarksAt100_AndUpdatesOverflowCounter()
        {
            KillTallyBoard board = InstantiateBoard();
            yield return null;

            for (int i = 0; i < 100; i++)
            {
                GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle });
            }

            Assert.AreEqual(100, board.TotalKills);
            Assert.AreEqual(100, board.DrawnMarkCount);
            Assert.AreEqual(0, board.OverflowCount);
            int pixelsAt100 = CountBrightChalkPixels(board.BoardTexture);

            for (int i = 0; i < 7; i++)
            {
                GameSignals.RaiseEnemyKilled(new KillInfo { Weapon = WeaponType.Rifle });
            }

            yield return null;

            Assert.AreEqual(107, board.TotalKills);
            Assert.AreEqual(100, board.DrawnMarkCount, "Drawn marks must cap at 100.");
            Assert.AreEqual(7, board.OverflowCount, "Overflow count must report kills above 100.");

            int pixelsAt107 = CountBrightChalkPixels(board.BoardTexture);
            Assert.Greater(pixelsAt107, pixelsAt100 + 20,
                "Overflow +7 counter must draw additional chalk pixels onto the board texture.");
        }

        [UnityTest]
        public IEnumerator RunStarted_ResetsMarkCountAndClearsBoardTexture()
        {
            KillTallyBoard board = InstantiateBoard();
            yield return null;

            int baseChalkPixels = CountBrightChalkPixels(board.BoardTexture);

            for (int i = 0; i < 12; i++)
            {
                GameSignals.RaiseEnemyKilled(new KillInfo
                {
                    Weapon = i % 3 == 0 ? WeaponType.Sidearm : WeaponType.Rifle,
                    Headshot = i % 2 == 0
                });
            }

            Assert.AreEqual(12, board.TotalKills);
            Assert.Greater(CountBrightChalkPixels(board.BoardTexture), baseChalkPixels + 400);

            GameSignals.RaiseRunStarted();
            yield return null;

            Assert.AreEqual(0, board.TotalKills, "RunStarted must reset TotalKills to 0.");
            Assert.AreEqual(0, board.DrawnMarkCount, "RunStarted must reset DrawnMarkCount to 0.");
            Assert.AreEqual(0, board.OverflowCount, "RunStarted must reset OverflowCount to 0.");
            Assert.AreEqual(0, board.HeadshotCount);
            Assert.AreEqual(0, board.SidearmCount);
            Assert.AreEqual(baseChalkPixels, CountBrightChalkPixels(board.BoardTexture),
                "RunStarted must restore the clean chalk board texture.");
        }
    }
}
