using System.Linq;
using BallSort.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>The shipped economy, Shop, Leaderboard and introduction content against the real project assets.</summary>
    public class EconomyContentTests
    {
        [Test]
        public void EconomySettings_MatchTheDesign()
        {
            var settings = Resources.Load<EconomySettings>(EconomySettings.ResourceName);
            Assert.IsNotNull(settings, "Run Tools ▸ Ball Sort ▸ Set Up Economy, Shop and Leaderboard.");
            EconomyRules rules = settings.ToRules();
            Assert.AreEqual(1000, rules.StartCoins);
            Assert.AreEqual(5, rules.MaxLives);
            Assert.AreEqual(1800, rules.LifeRefillSeconds);
            Assert.AreEqual(3, rules.StartBoosters);
            Assert.AreEqual(300, rules.BoosterPrice);
            Assert.AreEqual(LevelDifficulty.Hard, settings.Difficulty.Resolve(45));
            Assert.AreEqual(LevelDifficulty.SuperHard, settings.Difficulty.Resolve(100));
            string coinPath = AssetDatabase.GetAssetPath(settings.CoinIcon);
            Assert.IsTrue(coinPath.EndsWith("/Golden Star Coin Icon.png") &&
                          (coinPath.StartsWith("Assets/can para barı/") || coinPath.StartsWith("Assets/Sprites/LastPanels/")),
                          $"The project's coin art (now kept in Sprites/LastPanels), not {coinPath}.");
        }

        [Test]
        public void ShopOffers_UseTheReferencePacks_AndTheSuppliedArt()
        {
            var shop = AssetDatabase.LoadAssetAtPath<ShopSettings>(EconomySetup.ShopSettingsPath);
            Assert.IsNotNull(shop);
            CollectionAssert.AreEqual(new[] { 1000, 5000, 10000, 25000, 50000, 100000 }, shop.CoinPacks.Select(p => p.coins).ToArray());
            CollectionAssert.AreEquivalent(new[] { BoosterKind.Undo, BoosterKind.Shuffle, BoosterKind.ExtraBottle }, shop.BoosterOffers.Select(o => o.booster).ToArray());
            var ids = shop.CoinPacks.Select(p => p.productId).Concat(shop.BoosterOffers.Select(o => o.productId)).Concat(shop.Bundles.Select(b => b.productId)).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "Product ids are unique (ready for a real store).");
            foreach (Sprite art in new[] { shop.RowSprite, shop.PriceButton, shop.DiscountBadge, shop.CoinStack })
                StringAssert.StartsWith("Assets/Sprites/ShopAndLeaderBoard/", AssetDatabase.GetAssetPath(art));
            foreach (BoosterKind kind in new[] { BoosterKind.Undo, BoosterKind.Shuffle, BoosterKind.ExtraBottle })
                Assert.IsNotNull(shop.BoosterIcon(kind), $"{kind} uses the HUD booster art.");
        }

        [Test]
        public void Leaderboard_UsesTheSuppliedAvatarsAndFrames()
        {
            var leaderboard = AssetDatabase.LoadAssetAtPath<LeaderboardSettings>(EconomySetup.LeaderboardSettingsPath);
            Assert.IsNotNull(leaderboard);
            Assert.AreEqual(3, leaderboard.Avatars.Length);
            Assert.AreEqual(5, leaderboard.Frames.Length);
            foreach (Sprite avatar in leaderboard.Avatars)
                StringAssert.StartsWith("Assets/Sprites/ShopAndLeaderBoard/Avatarlar/", AssetDatabase.GetAssetPath(avatar));
            foreach (Sprite frame in leaderboard.Frames)
                StringAssert.StartsWith("Assets/Sprites/ShopAndLeaderBoard/", AssetDatabase.GetAssetPath(frame));
        }

        [Test]
        public void EveryIntroduction_HasACentredIllustration()
        {
            var tutorials = AssetDatabase.LoadAssetAtPath<TutorialSettings>(OnboardingSetup.TutorialPath);
            foreach (TutorialSettings.BlockerIntro intro in tutorials.BlockerIntros)
            {
                Assert.Greater(intro.visual.Count, 0, intro.id);
                Assert.IsTrue(intro.visual.All(l => l.sprite != null), intro.id);
            }
            Assert.IsNotNull(tutorials.GlowSprite);
            CollectionAssert.AreEqual(new[] { 11, 21, 31, 51, 71, 91 }, tutorials.BlockerIntros.Select(i => i.level).ToArray(), "Mapping unchanged.");
        }

        [Test]
        public void ShopAndLeaderboard_AreFullScenes_InBuildSettings()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            CollectionAssert.Contains(scenes, EconomySetup.ShopScenePath);
            CollectionAssert.Contains(scenes, EconomySetup.LeaderboardScenePath);
            Assert.AreEqual(OnboardingSetup.LoadingScenePath, scenes[0], "LoadingScene is the launch scene.");
        }
    }
}
