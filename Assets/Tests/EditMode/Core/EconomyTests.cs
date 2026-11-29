using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Coins, lives (real-time regeneration), boosters, rewards and the demo leaderboard, engine-free.</summary>
    public class EconomyTests
    {
        private const int HalfHour = 30 * 60;
        private MemoryKeyValueStore store;
        private ManualEconomyClock clock;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            clock = new ManualEconomyClock();
        }

        private PlayerEconomy Economy() => new PlayerEconomy(store, new EconomyRules(), clock);

        // ------------------------------------------------------------ new player

        [Test]
        public void NewPlayer_Gets1000Coins_5Lives_And3OfEachBooster()
        {
            PlayerEconomy economy = Economy();
            Assert.AreEqual(1000, economy.Coins);
            Assert.AreEqual(5, economy.Lives);
            Assert.AreEqual(3, economy.BoosterCount(BoosterKind.Undo));
            Assert.AreEqual(3, economy.BoosterCount(BoosterKind.Shuffle));
            Assert.AreEqual(3, economy.BoosterCount(BoosterKind.ExtraBottle));
        }

        [Test]
        public void StartingResources_AreGrantedOnlyOnce()
        {
            PlayerEconomy economy = Economy();
            economy.TrySpendCoins(900);
            economy.TryConsumeBooster(BoosterKind.Undo);
            economy.LoseLife();

            PlayerEconomy relaunched = Economy(); // app restart, scene reload, ...
            Assert.AreEqual(100, relaunched.Coins);
            Assert.AreEqual(2, relaunched.BoosterCount(BoosterKind.Undo));
            Assert.AreEqual(4, relaunched.Lives);
        }

        [Test]
        public void ExistingBalances_AreKept_WhenTheProfileIsFirstInitialized()
        {
            store.SetInt(PlayerEconomy.CoinsKey, 4321);
            store.SetInt(PlayerEconomy.BoosterKey(BoosterKind.Shuffle), 7);
            PlayerEconomy economy = Economy();
            Assert.AreEqual(4321, economy.Coins, "Migration never overwrites an existing balance.");
            Assert.AreEqual(7, economy.BoosterCount(BoosterKind.Shuffle));
            Assert.AreEqual(3, economy.BoosterCount(BoosterKind.Undo), "Missing values get the starting amount.");
        }

        [Test]
        public void TutorialAndProgressResets_DoNotTouchTheEconomy()
        {
            Economy().TrySpendCoins(500);
            new TutorialProgress(store).ResetIntros(new[] { "curtain" });
            new LevelProgress(store).ResetToFirstLevel();
            Assert.AreEqual(500, Economy().Coins);
        }

        // ------------------------------------------------------------ rewards

        [Test]
        public void Difficulty_FollowsTheConfiguredLevels()
        {
            DifficultyTable table = DifficultyTable.Default;
            foreach (int level in new[] { 15, 25, 35, 45, 55, 65, 75, 85, 95 }) Assert.AreEqual(LevelDifficulty.Hard, table.Resolve(level), $"L{level}");
            foreach (int level in new[] { 20, 30, 40, 50, 60, 70, 80, 90, 100 }) Assert.AreEqual(LevelDifficulty.SuperHard, table.Resolve(level), $"L{level}");
            foreach (int level in new[] { 1, 5, 10, 11, 14, 16, 21, 105, 110 }) Assert.AreEqual(LevelDifficulty.Normal, table.Resolve(level), $"L{level}");
        }

        [Test]
        public void FirstClearRewards_Are50_150_250()
        {
            PlayerEconomy economy = Economy();
            Assert.AreEqual(50, economy.GrantLevelReward(14));
            Assert.AreEqual(150, economy.GrantLevelReward(15));
            Assert.AreEqual(250, economy.GrantLevelReward(20));
            Assert.AreEqual(1000 + 50 + 150 + 250, economy.Coins);
        }

        [Test]
        public void RepeatedWinCallbacks_AndReplays_NeverPayTwice()
        {
            PlayerEconomy economy = Economy();
            economy.GrantLevelReward(10);
            Assert.AreEqual(0, economy.GrantLevelReward(10), "Duplicate callback.");
            Assert.AreEqual(0, Economy().GrantLevelReward(10), "After a restart of the app.");
            Assert.AreEqual(0, economy.GrantLevelReward(7), "Replaying an earlier level.");
            Assert.AreEqual(1050, economy.Coins);
        }

        // ------------------------------------------------------------ lives

        [Test]
        public void Losing_UsesExactlyOneLife_AndNeverGoesNegative()
        {
            PlayerEconomy economy = Economy();
            Assert.IsTrue(economy.LoseLife());
            Assert.AreEqual(4, economy.Lives);
            for (int i = 0; i < 10; i++) economy.LoseLife();
            Assert.AreEqual(0, economy.Lives);
            Assert.IsFalse(economy.LoseLife());
        }

        [Test]
        public void Lives_RegenerateOneEvery30Minutes_UpToFive()
        {
            PlayerEconomy economy = Economy();
            economy.SetLives(2);
            Assert.AreEqual(HalfHour, economy.SecondsUntilNextLife);
            clock.Advance(HalfHour);
            Assert.AreEqual(3, economy.Lives);
            clock.Advance(HalfHour);
            Assert.AreEqual(4, economy.Lives);
            clock.Advance(HalfHour);
            Assert.AreEqual(5, economy.Lives);
            clock.Advance(HalfHour * 10);
            Assert.AreEqual(5, economy.Lives, "Never above the maximum.");
            Assert.AreEqual(0, economy.SecondsUntilNextLife, "Full: no countdown.");
        }

        [Test]
        public void OfflineTime_IsCountedOnLaunch()
        {
            Economy().SetLives(1);
            clock.Advance(HalfHour * 2 + 600); // app closed for 70 minutes
            PlayerEconomy relaunched = Economy();
            Assert.AreEqual(3, relaunched.Lives);
            Assert.AreEqual(HalfHour - 600, relaunched.SecondsUntilNextLife, "The partial 10 minutes are kept.");
        }

        [Test]
        public void LosingDuringRegeneration_KeepsTheProgressTowardTheNextLife()
        {
            PlayerEconomy economy = Economy();
            economy.LoseLife();          // 4, countdown starts
            clock.Advance(20 * 60);
            economy.LoseLife();          // 3, the 20 minutes already earned still count
            Assert.AreEqual(10 * 60, economy.SecondsUntilNextLife);
            clock.Advance(10 * 60);
            Assert.AreEqual(4, economy.Lives);
        }

        [Test]
        public void ClockGoingBackwards_NeverGivesFreeLives()
        {
            PlayerEconomy economy = Economy();
            economy.SetLives(1);
            clock.Advance(-HalfHour * 4);
            Assert.AreEqual(1, economy.Lives);
        }

        // ------------------------------------------------------------ boosters

        [Test]
        public void Boosters_UseTheInventoryFirst_ThenCost300Coins()
        {
            PlayerEconomy economy = Economy();
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(BoosterUseResult.UsedFromInventory, economy.TryUseBooster(BoosterKind.Undo, () => true));
            Assert.AreEqual(1000, economy.Coins);
            Assert.AreEqual(BoosterUseResult.Purchased, economy.TryUseBooster(BoosterKind.Undo, () => true));
            Assert.AreEqual(700, economy.Coins, "Exactly 300 coins.");
            Assert.AreEqual(0, economy.BoosterCount(BoosterKind.Undo));
        }

        [Test]
        public void NotEnoughCoins_ActivatesNothing_AndChargesNothing()
        {
            PlayerEconomy economy = Economy();
            while (economy.TryConsumeBooster(BoosterKind.Shuffle)) { }
            economy.TrySpendCoins(economy.Coins - 299);
            bool activated = false;
            Assert.AreEqual(BoosterUseResult.NotEnoughCoins, economy.TryUseBooster(BoosterKind.Shuffle, () => activated = true));
            Assert.IsFalse(activated, "The booster never runs without payment.");
            Assert.AreEqual(299, economy.Coins);
            Assert.IsFalse(economy.CanUseBooster(BoosterKind.Shuffle));
        }

        [Test]
        public void FailedActivation_ChargesNothing()
        {
            PlayerEconomy economy = Economy();
            Assert.AreEqual(BoosterUseResult.NotActivated, economy.TryUseBooster(BoosterKind.Undo, () => false), "e.g. nothing to undo");
            Assert.AreEqual(3, economy.BoosterCount(BoosterKind.Undo));
            while (economy.TryConsumeBooster(BoosterKind.ExtraBottle)) { }
            Assert.AreEqual(BoosterUseResult.NotActivated, economy.TryUseBooster(BoosterKind.ExtraBottle, () => false), "e.g. no room");
            Assert.AreEqual(1000, economy.Coins);
        }

        [Test]
        public void Balances_NeverGoNegative()
        {
            PlayerEconomy economy = Economy();
            Assert.IsFalse(economy.TrySpendCoins(1001));
            Assert.IsFalse(economy.TrySpendCoins(-5));
            Assert.AreEqual(1000, economy.Coins);
            for (int i = 0; i < 5; i++) economy.TryConsumeBooster(BoosterKind.Undo);
            Assert.AreEqual(0, economy.BoosterCount(BoosterKind.Undo));
        }

        [Test]
        public void ChangesAreAnnounced()
        {
            int calls = 0;
            void Count() => calls++;
            PlayerEconomy.Changed += Count;
            try
            {
                PlayerEconomy economy = Economy();
                economy.AddCoins(5);
                economy.LoseLife();
                economy.TryUseBooster(BoosterKind.Undo, () => true);
            }
            finally
            {
                PlayerEconomy.Changed -= Count;
            }
            Assert.GreaterOrEqual(calls, 3);
        }

        // ------------------------------------------------------------ leaderboard

        [Test]
        public void Leaderboard_IsSortedByLevel_Stable_AndUsesValidArtIndices()
        {
            List<LeaderboardEntry> a = LeaderboardGenerator.Generate(7, 40, 1860, 3, 5, LeaderboardGenerator.GlobalFirst, LeaderboardGenerator.GlobalSecond);
            List<LeaderboardEntry> b = LeaderboardGenerator.Generate(7, 40, 1860, 3, 5, LeaderboardGenerator.GlobalFirst, LeaderboardGenerator.GlobalSecond);
            Assert.AreEqual(40, a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(i + 1, a[i].Rank);
                if (i > 0) Assert.Greater(a[i - 1].Level, a[i].Level, "Rank 1 has the highest level.");
                Assert.That(a[i].AvatarIndex, Is.InRange(0, 2));
                Assert.That(a[i].FrameIndex, Is.InRange(0, 4));
                Assert.AreEqual(a[i].Name, b[i].Name, "Same seed, same data.");
                Assert.AreEqual(a[i].Level, b[i].Level);
            }
            Assert.AreEqual(a.Count, a.Select(e => e.Name).Distinct().Count(), "Names are unique.");
            List<LeaderboardEntry> turkey = LeaderboardGenerator.Generate(8, 40, 1240, 3, 5, LeaderboardGenerator.TurkeyFirst, LeaderboardGenerator.TurkeySecond);
            Assert.AreNotEqual(a[0].Name, turkey[0].Name, "A different dataset per tab.");
        }

        [Test]
        public void PlayerRow_UsesTheRealLevel_WithASimulatedRank()
        {
            List<LeaderboardEntry> rows = LeaderboardGenerator.Generate(7, 40, 1860, 3, 5, LeaderboardGenerator.GlobalFirst, LeaderboardGenerator.GlobalSecond);
            LeaderboardEntry low = LeaderboardGenerator.PlayerEntry(rows, "You", 12, 0, 0);
            Assert.IsTrue(low.IsPlayer);
            Assert.AreEqual(12, low.Level);
            Assert.AreEqual("100+", low.RankLabel);
            LeaderboardEntry high = LeaderboardGenerator.PlayerEntry(rows, "You", rows[2].Level + 1, 0, 0);
            Assert.AreEqual(3, high.Rank, "Placed by level among the listed players.");
        }
    }
}
