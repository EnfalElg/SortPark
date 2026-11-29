using System.IO;
using System.Linq;
using BallSort.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// Refill Lives purchase rules, difficulty colours (Play button and gameplay badge, checked on the actual pixels),
    /// and the wiring of the lives display, win panel and Refill Lives panel.
    /// </summary>
    public class WinLivesTests
    {
        private sealed class FixedClock : IEconomyClock
        {
            public long NowSeconds { get; set; } = 1800000000;
        }

        private static PlayerEconomy NewEconomy(MemoryKeyValueStore store, FixedClock clock) =>
            new PlayerEconomy(store, new EconomyRules(), clock);

        [Test]
        public void RefillLives_IsAllOrNothing_AndNeverChargesTwice()
        {
            var store = new MemoryKeyValueStore();
            var clock = new FixedClock();
            PlayerEconomy economy = NewEconomy(store, clock); // a new profile: 1000 coins, 5 lives
            Assert.AreEqual(RefillLivesResult.AlreadyFull, economy.TryRefillLives(), "Nothing to buy at full lives.");
            Assert.AreEqual(1000, economy.Coins);

            economy.SetLives(0);
            economy.TrySpendCoins(101); // 899 left
            int saves = store.SaveCount;
            Assert.AreEqual(RefillLivesResult.NotEnoughCoins, economy.TryRefillLives());
            Assert.AreEqual(899, economy.Coins, "No coins taken.");
            Assert.AreEqual(0, economy.Lives, "No lives given.");
            Assert.AreEqual(saves, store.SaveCount, "Nothing written.");

            economy.AddCoins(1);
            Assert.Greater(economy.SecondsUntilNextLife, 0);
            Assert.AreEqual(RefillLivesResult.Refilled, economy.TryRefillLives());
            Assert.AreEqual(0, economy.Coins, "Exactly 900.");
            Assert.AreEqual(5, economy.Lives);
            Assert.AreEqual(0, economy.SecondsUntilNextLife, "Full: no countdown.");
            Assert.AreEqual(RefillLivesResult.AlreadyFull, economy.TryRefillLives(), "A repeated tap buys nothing.");
            Assert.AreEqual(0, economy.Coins);

            economy.LoseLife();
            clock.NowSeconds += 30 * 60;
            Assert.AreEqual(5, economy.Lives, "Regeneration still works after a refill.");
        }

        [Test]
        public void Prices_AndRewards()
        {
            var settings = Resources.Load<EconomySettings>(EconomySettings.ResourceName);
            Assert.AreEqual(900, settings.RefillLivesPrice);
            Assert.AreEqual(900, settings.ToRules().RefillLivesPrice);
            DifficultyTable table = settings.Difficulty;
            Assert.AreEqual(50, table.RewardFor(14));
            Assert.AreEqual(150, table.RewardFor(15));
            Assert.AreEqual(250, table.RewardFor(20));
            Assert.AreEqual(50, table.RewardFor(21));
        }

        // Average colour of the sprite's visible pixels, read from the source file (the real art, whatever its name).
        private enum Hue { Green, Navy, Red }

        private static Hue HueOf(Sprite sprite)
        {
            Assert.IsNotNull(sprite);
            var tex = new Texture2D(2, 2);
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture))));
            double r = 0, g = 0, b = 0;
            foreach (Color32 c in tex.GetPixels32())
            {
                if (c.a < 200) continue;
                r += c.r;
                g += c.g;
                b += c.b;
            }
            Object.DestroyImmediate(tex);
            if (g > r && g > b) return Hue.Green;
            return b > r ? Hue.Navy : Hue.Red;
        }

        private static T FindIn<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).First();

        [Test]
        public void PlayButton_AndLevelBadge_UseGreenNavyRed_ForNormalHardSuperHard()
        {
            Scene menu = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Additive);
            try
            {
                MainMenuController controller = FindIn<MainMenuController>(menu);
                Assert.AreEqual(Hue.Green, HueOf(controller.SpriteFor(LevelDifficulty.Normal)));
                Assert.AreEqual(Hue.Navy, HueOf(controller.SpriteFor(LevelDifficulty.Hard)));
                Assert.AreEqual(Hue.Red, HueOf(controller.SpriteFor(LevelDifficulty.SuperHard)));
                Assert.AreEqual(Hue.Navy, HueOf(controller.SpriteFor(Economy.Difficulty.Resolve(15))));
                Assert.AreEqual(Hue.Red, HueOf(controller.SpriteFor(Economy.Difficulty.Resolve(20))));
                Assert.AreEqual(Hue.Green, HueOf(controller.SpriteFor(Economy.Difficulty.Resolve(21))));
            }
            finally
            {
                EditorSceneManager.CloseScene(menu, true);
            }

            Scene game = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Additive);
            try
            {
                LevelBadgeView badge = FindIn<LevelBadgeView>(game);
                Assert.AreEqual(Hue.Green, HueOf(badge.FrameFor(LevelDifficulty.Normal)));
                Assert.AreEqual(Hue.Navy, HueOf(badge.FrameFor(LevelDifficulty.Hard)));
                Assert.AreEqual(Hue.Red, HueOf(badge.FrameFor(LevelDifficulty.SuperHard)));
                Assert.IsNotNull(new SerializedObject(badge).FindProperty("flow").objectReferenceValue, "Follows the level actually played.");
                Assert.IsFalse(badge.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), "Never blocks bottles or buttons.");
                Assert.IsTrue(badge.GetComponentsInChildren<Text>(true).All(t => t.font.name.StartsWith("LilitaOne")));
                Assert.AreSame(FindIn<GameHudView>(game).transform.parent, badge.transform.parent, "On the gameplay canvas (no extra canvas).");
            }
            finally
            {
                EditorSceneManager.CloseScene(game, true);
            }
        }

        [Test]
        public void MainMenu_LivesOnTheHeart_CountdownInThePill_AndTheRefillPanelIsWired()
        {
            Scene menu = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Additive);
            try
            {
                MenuTopBar bar = FindIn<MenuTopBar>(menu);
                Text count = bar.Currency.LivesLabel;
                Assert.AreEqual("Icon", count.transform.parent.name, "The lives number sits on the heart.");
                var presenter = new SerializedObject(bar.Currency.GetComponent<EconomyBarPresenter>());
                Assert.IsFalse(presenter.FindProperty("showMaxLives").boolValue, "Just the number, not \"4/5\".");
                var timer = (Text)presenter.FindProperty("livesTimer").objectReferenceValue;
                Assert.AreEqual("Pill", timer.transform.parent.name, "The countdown is in the pill.");

                MainMenuController controller = FindIn<MainMenuController>(menu);
                var refill = (RefillLivesPanel)new SerializedObject(controller).FindProperty("refillLives").objectReferenceValue;
                Assert.IsNotNull(refill, "Play with no lives offers the refill.");
                var serialized = new SerializedObject(refill);
                foreach (string art in new[] { "panelArt", "headerArt", "closeArt", "heartArt", "buttonArt", "coinArt" })
                    Assert.IsNotNull(serialized.FindProperty(art).FindPropertyRelative("sprite").objectReferenceValue, art);
                MenuPages pages = FindIn<MenuPages>(menu);
                var keep = new SerializedObject(pages).FindProperty("keepAbovePages");
                Assert.IsTrue(Enumerable.Range(0, keep.arraySize).Any(i => keep.GetArrayElementAtIndex(i).objectReferenceValue == refill.transform),
                              "Kept above the pages.");
            }
            finally
            {
                EditorSceneManager.CloseScene(menu, true);
            }
        }
    }
}
