using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The Out of Moves panel in the real level flow (progression level 15: lives and coins apply): what each choice
    /// costs, that Continue keeps the attempt and is atomic, and that repeated taps never act twice.
    /// </summary>
    public class OutOfMovesPlayModeTests
    {
        private const float Timeout = 6f;
        private const int Level = 15;
        // One move (left -> middle) leaves no legal move: the level is lost.
        private const string StuckLevel =
            "{\"schemaVersion\":1,\"id\":\"15\",\"bottles\":[" +
            "{\"id\":\"left\",\"capacity\":2,\"position\":[0.15,0.3],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"middle\",\"capacity\":4,\"position\":[0.5,0.3],\"balls\":[{\"color\":\"red\"},{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"right\",\"capacity\":2,\"position\":[0.85,0.3],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}]}";

        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Bootstrapper => Object.FindFirstObjectByType<LevelBootstrapper>();
        private GameSessionController Controller => Object.FindFirstObjectByType<GameSessionController>();
        private NoMovesView Panel => Object.FindFirstObjectByType<NoMovesView>();
        private GameSession Session => Bootstrapper.Session;
        private PlayerEconomy Economy => BallSort.Economy.Current;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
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

        // Plays level 15 (the stuck layout) through the real flow and loses it: the Out of Moves panel is up.
        private IEnumerator LoseLevel(int coins = 1000, int lives = 5)
        {
            var entries = shipped.Catalog.Entries.Where(e => e.number != Level)
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = Level, json = new TextAsset(StuckLevel) { name = "stuck_15" } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
            new LevelProgress(store).SetCurrentLevel(Level);
            PlayerEconomy economy = Economy; // a new profile is granted its start resources here
            economy.TrySpendCoins(economy.Coins);
            economy.AddCoins(coins);
            economy.SetLives(lives);

            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
            yield return WaitUntil(() => !Bootstrapper.Controller.IsBusy, "an idle board");
            Bootstrapper.Controller.SimulateTap(Bootstrapper.BoardView.GetBottleView("left"));
            yield return null;
            yield return WaitUntil(() => !Bootstrapper.Controller.IsBusy, "the selection lift"); // taps during it are ignored
            Bootstrapper.Controller.SimulateTap(Bootstrapper.BoardView.GetBottleView("middle"));
            yield return WaitUntil(() => Panel != null && Panel.IsShown && !Panel.IsAnimating, "the Out of Moves panel");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State);
        }

        [UnityTest]
        public IEnumerator Losing_ShowsTheModalPanel_WithThePriceAndAllThreeChoices()
        {
            yield return LoseLevel();
            NoMovesView panel = Panel;
            Assert.AreEqual("900", panel.PriceText);
            Assert.IsTrue(panel.ContinueButton.interactable && panel.TryAgainButton.interactable && panel.CloseButton.interactable);
            GameHudView hud = Object.FindFirstObjectByType<GameHudView>();
            Assert.Greater(panel.transform.GetSiblingIndex(), hud.transform.GetSiblingIndex(), "Above the HUD: gameplay can't be touched.");
            Assert.IsTrue(panel.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.name == "Dim" && i.raycastTarget), "A full-screen dim catches taps.");
            Assert.IsTrue(panel.GetComponentsInChildren<UnityEngine.UI.Text>().All(t => t.font.name.StartsWith("LilitaOne")), "Lilita One.");

            panel.Show(); // a second loss report never opens a second panel
            Assert.AreEqual(1, Object.FindObjectsByType<NoMovesView>(FindObjectsSortMode.None).Length);
        }

        [UnityTest]
        public IEnumerator Continue_Charges900Once_AddsOneBottle_AndKeepsTheSameAttempt()
        {
            yield return LoseLevel(coins: 1000);
            int bottles = Session.Board.Bottles.Count;
            string[] ids = Session.Board.Bottles.Select(b => b.Id).ToArray();
            int[] counts = Session.Board.Bottles.Select(b => b.Count).ToArray();
            int history = Session.History.Count;

            for (int i = 0; i < 5; i++) Panel.ContinueButton.onClick.Invoke(); // rapid taps
            Assert.AreEqual(100, Economy.Coins, "Exactly 900 coins, once.");
            Assert.AreEqual(bottles + 1, Session.Board.Bottles.Count, "Exactly one extra bottle.");
            Assert.AreEqual(GameSessionState.Playing, Session.State, "Not restarted: the same attempt goes on.");
            Assert.AreEqual(history, Session.History.Count, "Undo history kept.");
            Assert.IsFalse(Panel.IsShown);
            Assert.AreEqual(5, Economy.Lives, "No life for continuing.");
            Assert.AreEqual(Level, new LevelProgress(store).CurrentLevel, "No progression.");
            for (int i = 0; i < ids.Length; i++)
                Assert.AreEqual(counts[i], Session.Board.GetBottle(ids[i]).Count, $"Bottle {ids[i]} keeps its balls.");

            yield return WaitUntil(() => !Bootstrapper.Controller.IsBusy, "the bottle to settle");
            Assert.IsFalse(Controller.ContinueAfterLossForCoins(), "Not lost any more: nothing more to buy.");
            Assert.AreEqual(100, Economy.Coins);
        }

        [UnityTest]
        public IEnumerator NotEnoughCoins_ChargesNothing_AddsNothing_AndKeepsThePanelOpen()
        {
            yield return LoseLevel(coins: 899);
            int bottles = Session.Board.Bottles.Count;
            Panel.ContinueButton.onClick.Invoke();
            Panel.ContinueButton.onClick.Invoke();
            Assert.AreEqual(899, Economy.Coins);
            Assert.AreEqual(bottles, Session.Board.Bottles.Count);
            Assert.IsTrue(Panel.IsShown, "The panel stays.");
            Assert.AreEqual("Not enough coins!", Panel.FeedbackText, "The player is told why.");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State);
            Assert.IsTrue(Panel.TryAgainButton.interactable, "The other choices still work.");
        }

        [UnityTest]
        public IEnumerator FailedPlacement_ChargesNothing()
        {
            yield return LoseLevel(coins: 5000);
            // The board can't take the bottle right now (an exclusive animation holds the board): the continue fails.
            System.Action release = null;
            Assert.IsTrue(Bootstrapper.Controller.TryRunExclusive(done => release = done));
            int bottles = Session.Board.Bottles.Count;
            Panel.ContinueButton.onClick.Invoke();
            Assert.AreEqual(5000, Economy.Coins, "No bottle, no charge.");
            Assert.AreEqual(bottles, Session.Board.Bottles.Count);
            Assert.IsTrue(Panel.IsShown);
            Assert.IsNotNull(Panel.FeedbackText);
            release();
        }

        [UnityTest]
        public IEnumerator TryAgain_UsesOneLife_AndRestartsTheSameLevel()
        {
            yield return LoseLevel(coins: 1000, lives: 5);
            for (int i = 0; i < 3; i++) Panel.TryAgainButton.onClick.Invoke(); // rapid taps
            Assert.AreEqual(4, Economy.Lives, "Exactly one life.");
            Assert.AreEqual(1000, Economy.Coins, "No coins either way.");
            Assert.AreEqual(GameSessionState.Playing, Session.State);
            Assert.AreEqual(0, Session.History.Count, "Back to the initial configuration.");
            Assert.AreEqual(3, Session.Board.Bottles.Count);
            Assert.AreEqual(2, Session.Board.GetBottle("left").Count, "The level's own start.");
            Assert.AreEqual(Level, Flow.LevelNumber, "The same level.");
            Assert.AreEqual(Level, new LevelProgress(store).CurrentLevel);
            Assert.IsFalse(Panel.IsShown);
            Assert.IsNull(Flow.PendingScene, "Still playing here.");
        }

        [UnityTest]
        public IEnumerator TryAgain_WithTheLastLife_ReturnsToTheMenu_InsteadOfAnAttemptWithoutLives()
        {
            LevelFlow.LoadScenes = false;
            yield return LoseLevel(lives: 1);
            Panel.TryAgainButton.onClick.Invoke();
            Panel.TryAgainButton.onClick.Invoke();
            Assert.AreEqual(0, Economy.Lives, "One life, never below zero.");
            Assert.AreEqual("MainMenu", Flow.PendingScene, "No new attempt without a life: the existing out-of-lives path.");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State, "Not restarted.");
        }

        [UnityTest]
        public IEnumerator Close_UsesOneLife_AndIrisesToTheMenu_WithoutLoadingArt()
        {
            yield return LoseLevel(coins: 1000, lives: 5);
            for (int i = 0; i < 4; i++) Panel.CloseButton.onClick.Invoke(); // rapid taps
            Assert.AreEqual(4, Economy.Lives, "Exactly one life.");
            Assert.IsTrue(SceneTransition.IsBusy, "The iris runs.");
            float t = 0f;
            while ((SceneTransition.IsBusy || SceneManager.GetActiveScene().name != "MainMenu") && t < Timeout)
            {
                Assert.IsFalse(SceneTransition.LoadingVisible, "No loading screen.");
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.AreEqual(4, Economy.Lives);
            Assert.AreEqual(1000, Economy.Coins, "No coins.");
            Assert.AreEqual(Level, new LevelProgress(store).CurrentLevel, "The level is not advanced.");
        }
    }
}
