using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>Economy in the real scenes: booster badges and purchases, lives, rewards, menus, Shop, Leaderboard, navigation.</summary>
    public class EconomyPlayModeTests
    {
        private const float Timeout = 8f;
        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Level => Object.FindFirstObjectByType<LevelBootstrapper>();
        private PlayerEconomy Economy => BallSort.Economy.Current;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests();
            DeveloperLevelOverride.Clear();
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
            shipped = asset;
#endif
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            float t = 0f;
            while (SceneTransition.IsBusy && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
            LevelFlow.LoadScenes = true;
            OutOfLivesPopup.Current?.Close();
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string what, float timeout = Timeout)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        private IEnumerator LoadGame()
        {
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && (Flow.IsReady || Flow.LevelMissing), "the level entrance");
        }

        private IEnumerator WaitWhileBusy()
        {
            yield return null;
            yield return WaitUntil(() => !Level.Controller.IsBusy, "animations");
        }

        private void Tap(string id) => Level.Controller.SimulateTap(Level.BoardView.GetBottleView(id));

        private void UseLevels(Dictionary<int, string> json)
        {
            var entries = shipped.Catalog.Entries.Where(e => !json.ContainsKey(e.number))
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            foreach (KeyValuePair<int, string> pair in json)
                entries.Add(new LevelCatalog.Entry { number = pair.Key, json = new TextAsset(pair.Value) { name = "test_" + pair.Key } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
        }

        private static string OneMove(int id) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":4,\"position\":[0.3,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"red\"},{\"color\":\"red\"}]}," +
            "{\"id\":\"b\",\"capacity\":4,\"position\":[0.7,0.5],\"balls\":[{\"color\":\"red\"}]}]}";

        // a -> c keeps the level playable (b and c both blue), so the move can be undone.
        private static string Playable(int id) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":4,\"position\":[0.2,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"b\",\"capacity\":4,\"position\":[0.5,0.5],\"balls\":[{\"color\":\"blue\"}]}," +
            "{\"id\":\"c\",\"capacity\":4,\"position\":[0.8,0.5],\"balls\":[]}]}";

        // a -> c leaves no legal move: a [red], b [green], c [blue] (full).
        private static string StuckAfterOneMove(int id) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":2,\"position\":[0.2,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"b\",\"capacity\":2,\"position\":[0.5,0.5],\"balls\":[{\"color\":\"green\"}]}," +
            "{\"id\":\"c\",\"capacity\":1,\"position\":[0.8,0.5],\"balls\":[]}]}";

        // ------------------------------------------------------------ boosters

        [UnityTest]
        public IEnumerator BoosterBadges_ShowTheQuantity_ThenTheCoinPrice()
        {
            new LevelProgress(store).SetCurrentLevel(10);
            yield return LoadGame();
            var hud = Object.FindFirstObjectByType<GameHudView>();
            Assert.IsTrue(hud.BadgeShowsCount(BoosterKind.Undo));
            Assert.AreEqual("3", hud.BadgeText(BoosterKind.Undo));
            Assert.IsFalse(hud.BadgeShowsPrice(BoosterKind.Undo));

            while (Economy.TryConsumeBooster(BoosterKind.Shuffle)) { }
            yield return null;
            Assert.IsFalse(hud.BadgeShowsCount(BoosterKind.Shuffle), "No quantity at zero.");
            Assert.IsTrue(hud.BadgeShowsPrice(BoosterKind.Shuffle));
            Assert.AreEqual("300", hud.BadgeText(BoosterKind.Shuffle));
            Assert.AreEqual(Selectable(hud, BoosterKind.Shuffle), Color.white, "The booster art keeps its colours.");
        }

        private static Color Selectable(GameHudView hud, BoosterKind kind) => hud.BoosterButton(kind).targetGraphic.canvasRenderer.GetColor();

        [UnityTest]
        public IEnumerator Undo_IsFreeWhenNothingToUndo_UsesInventory_ThenCoins_AndRefusesWithoutFunds()
        {
            UseLevels(new Dictionary<int, string> { { 10, Playable(10) } });
            new LevelProgress(store).SetCurrentLevel(10);
            yield return LoadGame();
            GameSessionController controller = Level.SessionController;
            BottleView a = Level.BoardView.GetBottleView("a"), c = Level.BoardView.GetBottleView("c");

            controller.Undo(); // nothing to undo
            Assert.AreEqual(3, Economy.BoosterCount(BoosterKind.Undo), "No move to undo: nothing charged.");

            Tap("a");
            yield return WaitWhileBusy();
            Tap("c");
            yield return WaitWhileBusy();
            controller.Undo();
            yield return WaitWhileBusy();
            Assert.AreEqual(2, Economy.BoosterCount(BoosterKind.Undo), "One undo from the inventory.");
            Assert.AreEqual(2, a.Bottle.Count, "The undo happened.");

            while (Economy.TryConsumeBooster(BoosterKind.Undo)) { }
            Tap("a");
            yield return WaitWhileBusy();
            Tap("c");
            yield return WaitWhileBusy();
            controller.Undo();
            yield return WaitWhileBusy();
            Assert.AreEqual(700, Economy.Coins, "Inventory empty: one undo costs exactly 300 coins.");
            Assert.AreEqual(2, a.Bottle.Count);

            Tap("a");
            yield return WaitWhileBusy();
            Tap("c");
            yield return WaitWhileBusy();
            Economy.TrySpendCoins(Economy.Coins - 100);
            controller.Undo();
            yield return WaitWhileBusy();
            Assert.AreEqual(100, Economy.Coins, "Not enough coins: nothing charged.");
            Assert.AreEqual(1, c.Bottle.Count, "...and no undo.");
        }

        // ------------------------------------------------------------ lives

        [UnityTest]
        public IEnumerator RestartAfterALoss_UsesOneLife_OtherRestartsAreFree()
        {
            UseLevels(new Dictionary<int, string> { { 10, StuckAfterOneMove(10) } });
            new LevelProgress(store).SetCurrentLevel(10);
            yield return LoadGame();
            GameSessionController controller = Level.SessionController;

            controller.Restart(); // while playing
            yield return null;
            Assert.AreEqual(5, Economy.Lives, "Restarting a level in progress is free.");

            Tap("a");
            yield return WaitWhileBusy();
            Tap("c");
            yield return WaitUntil(() => Level.Session.State == GameSessionState.NoAvailableMoves && Level.Session.IsPresentationIdle, "the loss");
            yield return null;
            Assert.AreEqual(5, Economy.Lives, "Reaching No Available Moves alone costs nothing yet.");
            controller.Restart();
            yield return null;
            Assert.AreEqual(4, Economy.Lives, "Restarting after the loss uses exactly one life.");
            controller.Restart();
            yield return null;
            Assert.AreEqual(4, Economy.Lives, "...and only once.");
        }

        [UnityTest]
        public IEnumerator LosingTheLastLife_ReturnsToTheMenu()
        {
            LevelFlow.LoadScenes = false;
            UseLevels(new Dictionary<int, string> { { 10, StuckAfterOneMove(10) } });
            new LevelProgress(store).SetCurrentLevel(10);
            Economy.SetLives(1);
            yield return LoadGame();
            Tap("a");
            yield return WaitWhileBusy();
            Tap("c");
            yield return WaitUntil(() => Level.Session.State == GameSessionState.NoAvailableMoves && Level.Session.IsPresentationIdle, "the loss");
            yield return null;
            Level.SessionController.Restart();
            Assert.AreEqual(0, Economy.Lives);
            Assert.AreEqual("MainMenu", Flow.PendingScene, "No life left: back to the menu instead of restarting.");
        }

        [UnityTest]
        public IEnumerator OnboardingLevels_NeverCostLives()
        {
            UseLevels(new Dictionary<int, string> { { 5, StuckAfterOneMove(5) } });
            new LevelProgress(store).SetCurrentLevel(5);
            yield return LoadGame();
            Tap("a");
            yield return WaitWhileBusy();
            Tap("c");
            yield return WaitUntil(() => Level.Session.State == GameSessionState.NoAvailableMoves && Level.Session.IsPresentationIdle, "the loss");
            yield return null;
            Level.SessionController.Restart();
            yield return null;
            Assert.AreEqual(5, Economy.Lives);
        }

        // ------------------------------------------------------------ rewards

        [UnityTest]
        public IEnumerator Winning_PaysTheFirstClearReward_ByDifficulty()
        {
            foreach ((int level, int reward) in new[] { (14, 50), (15, 150), (20, 250) })
            {
                UseLevels(new Dictionary<int, string> { { level, OneMove(level) } });
                new LevelProgress(store).SetCurrentLevel(level);
                int before = Economy.Coins;
                yield return LoadGame();
                Tap("a");
                yield return WaitWhileBusy();
                Tap("b");
                yield return WaitUntil(() => Level.Session.State == GameSessionState.Won && Level.Session.IsPresentationIdle, $"L{level} win");
                yield return null;
                Assert.AreEqual(before + reward, Economy.Coins, $"Level {level}");
                Assert.AreEqual(5, Economy.Lives, "Winning never costs a life.");
            }
        }

        [UnityTest]
        public IEnumerator DeveloperTests_NeverChangeTheRealEconomy()
        {
            UseLevels(new Dictionary<int, string> { { 10, Playable(10) } });
            DeveloperLevelOverride.Level = 10;
            try
            {
                yield return LoadGame();
                Assert.IsTrue(Flow.IsDeveloperLevel);
                Tap("a");
                yield return WaitWhileBusy();
                Tap("c");
                yield return WaitWhileBusy();
                Level.SessionController.Undo();
                yield return WaitWhileBusy();
            }
            finally
            {
                DeveloperLevelOverride.Clear();
            }
            var real = new PlayerEconomy(store, new EconomyRules(), new SystemEconomyClock());
            Assert.AreEqual(3, real.BoosterCount(BoosterKind.Undo), "The test session's undo was not saved.");
            Assert.AreEqual(5, real.Lives);
        }

        // ------------------------------------------------------------ menus

        [UnityTest]
        public IEnumerator MainMenu_ShowsCoinsAndLives_WithTheCountdown()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            var bar = Object.FindFirstObjectByType<CurrencyBarView>();
            var presenter = bar.GetComponent<EconomyBarPresenter>();
            Assert.IsNotNull(presenter, "The Main Menu has the coin and lives bar.");
            Assert.AreEqual("1,000", bar.CoinsLabel.text);
            Assert.AreEqual("5", bar.LivesLabel.text, "The count on the heart.");
            Assert.AreEqual("Full", presenter.TimerText, "The pill shows the time to the next life.");

            Economy.LoseLife();
            Economy.AddCoins(250);
            yield return null;
            Assert.AreEqual("1,250", bar.CoinsLabel.text, "Updates automatically.");
            Assert.AreEqual("4", bar.LivesLabel.text);
            StringAssert.IsMatch(@"^(30:00|29:5\d)$", presenter.TimerText);
        }

        [UnityTest]
        public IEnumerator NoLives_BlocksANormalLevel_AndOffersTheRefill()
        {
            new LevelProgress(store).SetCurrentLevel(10);
            Economy.SetLives(0);
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<MainMenuController>().Play();
            yield return null;
            var refill = Object.FindFirstObjectByType<RefillLivesPanel>();
            Assert.IsTrue(refill != null && refill.IsOpen, "The Refill Lives panel opens.");
            Assert.IsFalse(SceneTransition.IsBusy, "The level does not start.");
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
        }

        // Shop and Leaderboard are tab pages of the Main Menu scene.
        private static IEnumerator OpenPage(MenuNavigation.Section section)
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<MenuPages>().Show(section, animate: false);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Shop_DummyPurchases_GrantNothing()
        {
            yield return OpenPage(MenuNavigation.Section.Shop);
            var shop = Object.FindFirstObjectByType<ShopScreen>();
            Assert.IsNotNull(shop);
            Assert.GreaterOrEqual(shop.BuyButtons.Count, 6 + 3 + 2);
            foreach (var button in shop.BuyButtons) button.onClick.Invoke();
            Assert.AreEqual(1000, Economy.Coins, "No coins from a placeholder purchase.");
            Assert.AreEqual(3, Economy.BoosterCount(BoosterKind.Undo), "No boosters either.");
            Assert.AreEqual("Coming Soon!", shop.ToastText);
        }

        [UnityTest]
        public IEnumerator Leaderboard_IsRankedByLevel_Stable_AndShowsThePlayer()
        {
            new LevelProgress(store).SetCurrentLevel(12);
            yield return OpenPage(MenuNavigation.Section.Leaderboard);
            var board = Object.FindFirstObjectByType<LeaderboardScreen>();
            Assert.IsNotNull(board);
            List<LeaderboardEntry> rows = board.Entries.ToList();
            for (int i = 1; i < rows.Count; i++) Assert.Greater(rows[i - 1].Level, rows[i].Level);
            Assert.AreEqual(12, board.Player.Level, "The player's real level.");
            Assert.AreEqual(rows.Count, board.RowCount);
            string firstGlobal = rows[0].Name;

            board.Show(LeaderboardScreen.Tab.Turkey);
            Assert.AreNotEqual(firstGlobal, board.Entries[0].Name, "Turkey has its own list.");
            board.Show(LeaderboardScreen.Tab.Global);
            Assert.AreEqual(firstGlobal, board.Entries[0].Name, "Stable: nothing reshuffles.");
            Assert.AreEqual(12, new LevelProgress(store).CurrentLevel, "The save is never changed.");
        }

        // ------------------------------------------------------------ introductions

        [UnityTest]
        public IEnumerator Introductions_UseTheCentredIllustration()
        {
            new LevelProgress(store).SetCurrentLevel(21);
            yield return LoadGame();
            TutorialOverlayView overlay = Flow.Director?.Overlay;
            yield return WaitUntil(() => overlay != null && overlay.IsShowingIntro, "the Curtain introduction");
            Assert.IsTrue(overlay.IsShowingIllustration, "A large centred illustration, not a spotlight on the board.");
            Assert.AreEqual(2, overlay.IllustrationLayerCount);
            Assert.AreEqual(0, overlay.Dimmer.Holes.Count, "The whole level stays dimmed.");
            Assert.IsTrue(overlay.BlocksInput);
            overlay.Dismiss(force: true);
            Assert.IsTrue(new TutorialProgress(store).IsIntroSeen("curtain"));
        }
    }
}
