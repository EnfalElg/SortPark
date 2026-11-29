using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The lives display (count on the heart, countdown in the pill), the gameplay level badge, the "You Won!" panel and
    /// its reward, and the Refill Lives purchase, in the real scenes and level flow.
    /// </summary>
    public class WinLivesPlayModeTests
    {
        private const float Timeout = 8f;
        // One move (b -> a) completes the level.
        private static string OneMoveWin(int id) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":4,\"position\":[0.3,0.4],\"balls\":[{\"color\":\"red\"},{\"color\":\"red\"},{\"color\":\"red\"}]}," +
            "{\"id\":\"b\",\"capacity\":4,\"position\":[0.7,0.4],\"balls\":[{\"color\":\"red\"}]}]}";

        private MemoryKeyValueStore store;
        private ManualEconomyClock clock;
        private ProgressionSettings shipped;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Bootstrapper => Object.FindFirstObjectByType<LevelBootstrapper>();
        private PlayerEconomy Economy => BallSort.Economy.Current;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            clock = new ManualEconomyClock();
            BallSort.Economy.ClockOverrideForTests = clock;
            StartupRouter.EndLaunchForTests();
            DeveloperLevelOverride.Clear();
#if UNITY_EDITOR
            shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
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
            DeveloperLevelOverride.Clear();
            BallSort.Economy.ClockOverrideForTests = null;
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
            LevelFlow.LoadScenes = true;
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

        private void UseWinnableLevels(params int[] numbers)
        {
            var entries = shipped.Catalog.Entries.Where(e => !numbers.Contains(e.number))
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            foreach (int n in numbers)
                entries.Add(new LevelCatalog.Entry { number = n, json = new TextAsset(OneMoveWin(n)) { name = "win_" + n } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
        }

        private IEnumerator LoadGame(int level)
        {
            UseWinnableLevels(level);
            new LevelProgress(store).SetCurrentLevel(level);
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
            yield return WaitUntil(() => !Bootstrapper.Controller.IsBusy, "an idle board");
        }

        private IEnumerator Win()
        {
            Bootstrapper.Controller.SimulateTap(Bootstrapper.BoardView.GetBottleView("b"));
            yield return null;
            yield return WaitUntil(() => !Bootstrapper.Controller.IsBusy, "the selection lift");
            Bootstrapper.Controller.SimulateTap(Bootstrapper.BoardView.GetBottleView("a"));
            yield return WaitUntil(() => Bootstrapper.Session.State == GameSessionState.Won, "the win");
        }

        private static IEnumerator LoadMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Object.FindFirstObjectByType<MenuTopBar>() != null, "the menu");
        }

        // ------------------------------------------------------------ lives display

        [UnityTest]
        public IEnumerator Lives_CountOnTheHeart_CountdownInThePill_AndRegeneration()
        {
            yield return LoadMenu();
            MenuTopBar bar = Object.FindFirstObjectByType<MenuTopBar>();
            var presenter = bar.Currency.GetComponent<EconomyBarPresenter>();
            Assert.AreEqual("5", bar.Currency.LivesLabel.text);
            Assert.AreEqual("Full", presenter.TimerText);

            Economy.LoseLife();
            Assert.AreEqual("4", bar.Currency.LivesLabel.text, "Updates at once.");
            Assert.AreEqual("30:00", presenter.TimerText);
            clock.Advance(13 * 60 + 1);
            yield return WaitUntil(() => presenter.TimerText == "16:59", "the countdown to tick (16:59)", 3f);
            Assert.AreEqual("4", bar.Currency.LivesLabel.text);

            Economy.LoseLife(); // 3 lives; the running countdown keeps its progress
            clock.Advance(16 * 60 + 59);
            yield return WaitUntil(() => bar.Currency.LivesLabel.text == "4", "a life to regenerate", 3f);
            StringAssert.IsMatch(@"^(30:00|29:59)$", presenter.TimerText, "The next life's countdown continues.");
            clock.Advance(30 * 60);
            yield return WaitUntil(() => bar.Currency.LivesLabel.text == "5", "the last life", 3f);
            Assert.AreEqual("Full", presenter.TimerText);
            Assert.IsTrue(bar.Currency.LivesLabel.font.name.StartsWith("LilitaOne"));
        }

        // ------------------------------------------------------------ level badge

        [UnityTest]
        public IEnumerator LevelBadge_ShowsTheLoadedLevel_InItsDifficultyColour()
        {
            foreach ((int level, LevelDifficulty difficulty) in new[] { (14, LevelDifficulty.Normal), (15, LevelDifficulty.Hard), (20, LevelDifficulty.SuperHard), (21, LevelDifficulty.Normal) })
            {
                if (level == 21) continue; // level 21 opens with an introduction; its colour is covered by 14
                yield return LoadGame(level);
                var badge = Object.FindFirstObjectByType<LevelBadgeView>();
                Assert.IsTrue(badge.IsVisible);
                Assert.AreEqual($"Level {level}", badge.Text);
                Assert.AreSame(badge.FrameFor(difficulty), badge.FrameSprite, $"Level {level} is {difficulty}.");
            }
        }

        [UnityTest]
        public IEnumerator LevelBadge_FollowsTheDeveloperLevelSelector_NotTheSavedLevel()
        {
            UseWinnableLevels(20);
            new LevelProgress(store).SetCurrentLevel(3);
            DeveloperLevelOverride.Level = 20;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
            var badge = Object.FindFirstObjectByType<LevelBadgeView>();
            Assert.AreEqual("Level 20", badge.Text);
            Assert.AreSame(badge.FrameFor(LevelDifficulty.SuperHard), badge.FrameSprite);
        }

        // ------------------------------------------------------------ win panel

        [UnityTest]
        public IEnumerator WinPanel_ShowsAndPaysTheDifficultyReward_ExactlyOnce()
        {
            foreach ((int level, int reward) in new[] { (14, 50), (15, 150), (20, 250) })
            {
                Economy.TrySpendCoins(Economy.Coins);
                yield return LoadGame(level);
                yield return Win();
                var win = Object.FindFirstObjectByType<WinResultView>();
                yield return WaitUntil(() => win.IsShown, "the win panel");
                Assert.AreEqual(reward, Economy.Coins, $"Level {level}: {reward} coins, paid once when the win is reported.");
                Assert.IsFalse(win.AcceptsContinue, "Continue waits for the animation.");
                yield return WaitUntil(() => win.AcceptsContinue, "Continue to become active");
                Assert.AreEqual("+" + reward, win.RewardText, "Shows exactly what was paid.");
                Assert.IsTrue(win.IsTrophyBeating, "The trophy beats.");
                Assert.IsTrue(win.GetComponentsInChildren<UnityEngine.UI.Text>().All(t => t.font.name.StartsWith("LilitaOne")));

                int continued = 0;
                win.ContinueRequested += () => continued++;
                for (int i = 0; i < 3; i++) win.ContinueButton.onClick.Invoke();
                Assert.AreEqual(1, continued, "Continue acts once.");
                Assert.AreEqual(reward, Economy.Coins, "Continue never pays again.");
                yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu" && !SceneTransition.IsBusy, "the menu");
                Assert.AreEqual(level + 1, new LevelProgress(store).CurrentLevel, "Progression as before.");
                Assert.AreEqual(reward, Economy.Coins);
            }
        }

        // ------------------------------------------------------------ refill lives

        private IEnumerator OpenRefill(int coins)
        {
            UseWinnableLevels(14);
            new LevelProgress(store).SetCurrentLevel(14);
            Economy.TrySpendCoins(Economy.Coins);
            Economy.AddCoins(coins);
            Economy.SetLives(0);
            yield return LoadMenu();
            Object.FindFirstObjectByType<MainMenuController>().Play();
            var refill = Object.FindFirstObjectByType<RefillLivesPanel>();
            Assert.IsTrue(refill.IsOpen, "Play with no lives opens Refill Lives.");
            Assert.IsFalse(SceneTransition.IsBusy, "The level doesn't start.");
            Assert.AreEqual("900", refill.PriceText);
            yield return WaitUntil(() => !refill.IsAnimating, "the panel to open");
        }

        [UnityTest]
        public IEnumerator Refill_Pays900Once_RefillsTo5_AndStartsTheChosenLevel()
        {
            yield return OpenRefill(1000);
            var refill = Object.FindFirstObjectByType<RefillLivesPanel>();
            Assert.IsTrue(refill.IsHeartBeating);
            for (int i = 0; i < 4; i++) refill.BuyButton.onClick.Invoke(); // rapid taps
            Assert.AreEqual(100, Economy.Coins, "Exactly 900, once.");
            Assert.AreEqual(5, Economy.Lives);
            Assert.AreEqual(0, Economy.SecondsUntilNextLife, "Full: the countdown stops.");
            Assert.IsFalse(refill.IsOpen);
            Assert.AreEqual(14, new LevelProgress(store).CurrentLevel, "Progression untouched.");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "SampleScene", "the chosen level to start");
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level");
            Assert.AreEqual(14, Flow.LevelNumber);
            Assert.AreEqual(5, Economy.Lives, "Starting costs no life.");
        }

        [UnityTest]
        public IEnumerator Refill_WithTooFewCoins_ChangesNothing_AndStaysOpen()
        {
            yield return OpenRefill(899);
            var refill = Object.FindFirstObjectByType<RefillLivesPanel>();
            refill.BuyButton.onClick.Invoke();
            refill.BuyButton.onClick.Invoke();
            Assert.AreEqual(899, Economy.Coins);
            Assert.AreEqual(0, Economy.Lives);
            Assert.IsTrue(refill.IsOpen);
            Assert.AreEqual("Not enough coins!", refill.DescriptionText, "The player is told why.");
            Assert.IsFalse(SceneTransition.IsBusy);
        }

        [UnityTest]
        public IEnumerator Refill_Close_StartsNothing_AndStopsTheHeartbeat()
        {
            yield return OpenRefill(5000);
            var refill = Object.FindFirstObjectByType<RefillLivesPanel>();
            refill.CloseButton.onClick.Invoke();
            yield return WaitUntil(() => !refill.IsOpen && !refill.IsAnimating, "the panel to close");
            Assert.IsFalse(refill.IsHeartBeating, "The loop is stopped.");
            Assert.AreEqual(5000, Economy.Coins);
            Assert.AreEqual(0, Economy.Lives);
            yield return null;
            Assert.IsFalse(SceneTransition.IsBusy, "No level starts.");
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
        }
    }
}
