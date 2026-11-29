using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Loss detection through the real gameplay scene: Out of Moves appears when no legal move is left, never while one
    /// remains, and a Shuffle selection opened and cancelled in the panel's short delay doesn't swallow the loss.
    /// </summary>
    public class LossDetectionPlayModeTests
    {
        private const float Timeout = 8f;
        private const int Number = 15;

        // One move (left -> middle) leaves no legal move.
        private const string StuckLevel =
            "{\"schemaVersion\":1,\"id\":\"15\",\"bottles\":[" +
            "{\"id\":\"left\",\"capacity\":2,\"position\":[0.15,0.3],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"middle\",\"capacity\":4,\"position\":[0.5,0.3],\"balls\":[{\"color\":\"red\"},{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"right\",\"capacity\":2,\"position\":[0.85,0.3],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}]}";

        // Two lone reds that can go back and forth forever (the level can never be won: two reds can never fill a bottle of four).
        private const string ReversibleLevel =
            "{\"schemaVersion\":1,\"id\":\"15\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":4,\"position\":[0.1,0.3],\"balls\":[{\"color\":\"red\"}]}," +
            "{\"id\":\"b\",\"capacity\":4,\"position\":[0.37,0.3],\"balls\":[{\"color\":\"red\"}]}," +
            "{\"id\":\"c\",\"capacity\":2,\"position\":[0.63,0.3],\"balls\":[{\"color\":\"green\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"d\",\"capacity\":2,\"position\":[0.9,0.3],\"balls\":[{\"color\":\"blue\"},{\"color\":\"green\"}]}]}";

        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Level => Object.FindFirstObjectByType<LevelBootstrapper>();
        private NoMovesView Panel => Object.FindFirstObjectByType<NoMovesView>();
        private GameSession Session => Level.Session;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            BallSort.Economy.ClockOverrideForTests = new ManualEconomyClock();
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
            BallSort.Economy.ClockOverrideForTests = null;
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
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

        private IEnumerator Load(string json)
        {
            var entries = shipped.Catalog.Entries.Where(e => e.number != Number)
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = Number, json = new TextAsset(json) { name = "loss_15" } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
            new LevelProgress(store).SetCurrentLevel(Number);
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
            yield return WaitUntil(() => !Level.Controller.IsBusy, "an idle board");
        }

        private IEnumerator Move(string from, string to)
        {
            Level.Controller.SimulateTap(Level.BoardView.GetBottleView(from));
            yield return null;
            yield return WaitUntil(() => !Level.Controller.IsBusy, "the selection lift");
            Level.Controller.SimulateTap(Level.BoardView.GetBottleView(to));
        }

        [UnityTest]
        public IEnumerator NoLegalMoveLeft_ShowsOutOfMoves_OnlyAfterTheLastPourHasLanded()
        {
            yield return Load(StuckLevel);
            yield return Move("left", "middle");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State, "Known as soon as the move is committed...");
            Assert.IsFalse(Panel.IsShown, "...but not shown while the balls are still flying.");
            yield return WaitUntil(() => Panel.IsShown, "the Out of Moves panel");
            Assert.IsTrue(Session.IsPresentationIdle, "Shown once everything has landed.");
        }

        [UnityTest]
        public IEnumerator LegalMovesRemaining_NeverShowOutOfMoves_EvenWhenOnlyRepeatingMoves()
        {
            yield return Load(ReversibleLevel);
            for (int i = 0; i < 6; i++)
            {
                yield return Move(i % 2 == 0 ? "a" : "b", i % 2 == 0 ? "b" : "a");
                yield return WaitUntil(() => !Level.Controller.IsBusy && Session.IsPresentationIdle, $"move {i}");
                Assert.AreEqual(GameSessionState.Playing, Session.State);
                Assert.IsFalse(Panel.IsShown, $"No Out of Moves after move {i}.");
            }
            float t = 0f;
            while (t < 1f)
            {
                Assert.IsFalse(Panel.IsShown);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(6, Session.History.Count, "Every move was legal and played.");
        }

        // Regression: Shuffle pressed in the short delay before the panel, then pressed again to back out, used to leave a
        // lost level with no panel (the session reports a result only once per state change).
        [UnityTest]
        public IEnumerator ShuffleOpenedAndCancelled_BeforeThePanel_StillShowsOutOfMoves()
        {
            yield return Load(StuckLevel);
            GameSessionController controller = Level.SessionController;
            yield return Move("left", "middle");
            yield return WaitUntil(() => Session.State == GameSessionState.NoAvailableMoves && Session.IsPresentationIdle, "the loss");
            Assert.IsFalse(Panel.IsShown, "Still in the panel's delay.");

            controller.Shuffle();
            Assert.IsTrue(Level.Shuffle.IsSelecting, "Shuffle selection opened from the lost board.");
            yield return null;
            controller.Shuffle(); // backs out: nothing shuffled
            Assert.IsFalse(Level.Shuffle.IsSelecting);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State, "Still lost.");
            yield return WaitUntil(() => Panel.IsShown, "the Out of Moves panel after backing out of Shuffle");
        }

        [UnityTest]
        public IEnumerator Continue_AfterTheLoss_ResumesPlay_AndTheNextDeadEndShowsThePanelAgain()
        {
            yield return Load(StuckLevel);
            BallSort.Economy.Current.AddCoins(5000);
            yield return Move("left", "middle");
            yield return WaitUntil(() => Panel.IsShown && !Panel.IsAnimating, "the Out of Moves panel");
            Panel.ContinueButton.onClick.Invoke();
            Assert.AreEqual(GameSessionState.Playing, Session.State, "Continue: the extra bottle is a move.");
            yield return WaitUntil(() => !Panel.IsShown && !Level.Booster.IsAnimating && !Level.Controller.IsBusy, "the extra bottle");

            Bottle extra = Session.AddedBottles.Single();
            int loops = 0;
            while (Session.State == GameSessionState.Playing && loops++ < 10)
            {
                // Fill the new bottle from any bottle that can pour into it, until no move is left.
                Bottle source = Session.Board.Bottles.FirstOrDefault(b => b != extra && Session.CanSelect(b) && Session.Preview(b, extra).IsAllowed);
                if (source == null) break;
                yield return Move(source.Id, extra.Id);
                yield return WaitUntil(() => !Level.Controller.IsBusy && Session.IsPresentationIdle, "the pour");
            }
            if (Session.State == GameSessionState.NoAvailableMoves)
                yield return WaitUntil(() => Panel.IsShown, "Out of Moves again for the new dead end");
            else
                Assert.IsFalse(Panel.IsShown, "Moves remain: no panel.");
        }
    }
}
