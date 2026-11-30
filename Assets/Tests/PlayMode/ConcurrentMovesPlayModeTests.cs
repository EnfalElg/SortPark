using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Concurrent moves in the real gameplay scene: independent moves overlap, a bottle never takes part in two moves at
    /// once, locks are released when a move ends or is cancelled, and Undo, boosters, win and loss wait for a settled board.
    /// Also the landing sound of a selection put back, and the faster iris.
    /// </summary>
    public class ConcurrentMovesPlayModeTests
    {
        private const float Timeout = 8f;
        private const int Number = 15;

        private static string B(string id, int capacity, float x, float y, params string[] colors) =>
            "{\"id\":\"" + id + "\",\"capacity\":" + capacity + ",\"position\":[" + x.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," +
            y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "],\"balls\":[" + string.Join(",", colors.Select(c => "{\"color\":\"" + c + "\"}")) + "]}";

        private static string Level(string extra, params string[] bottles) =>
            "{\"schemaVersion\":1,\"id\":\"15\",\"bottles\":[" + string.Join(",", bottles) + "]" + extra + "}";

        // a -> b (red) and c -> d (yellow) are independent; e and f stay out of it.
        private static readonly string Six = Level("",
            B("a", 4, 0.1f, 0.7f, "blue", "red"), B("b", 4, 0.37f, 0.7f, "red"), B("c", 4, 0.63f, 0.7f, "green", "yellow"),
            B("d", 4, 0.9f, 0.7f, "yellow"), B("e", 4, 0.3f, 0.2f, "green", "blue"), B("f", 4, 0.7f, 0.2f, "green"));

        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Bootstrapper => Object.FindFirstObjectByType<LevelBootstrapper>();
        private TransferController Transfers => Bootstrapper.Controller;
        private GameSession Session => Bootstrapper.Session;
        private NoMovesView Panel => Object.FindFirstObjectByType<NoMovesView>();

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
            if (AudioManager.Instance != null) AudioManager.Instance.SetSfxEnabled(true);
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
            entries.Add(new LevelCatalog.Entry { number = Number, json = new TextAsset(json) { name = "concurrent_15" } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
            new LevelProgress(store).SetCurrentLevel(Number);
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
            yield return WaitUntil(() => !Transfers.IsBusy, "an idle board");
        }

        private BottleView View(string id) => Bootstrapper.BoardView.GetBottleView(id);
        private Bottle Model(string id) => View(id).Bottle;
        private void Tap(string id) => Transfers.SimulateTap(id == null ? null : View(id));

        // Picks up a bottle's top group and waits for the lift (taps during a lift are ignored, as before).
        private IEnumerator Select(string id)
        {
            Tap(id);
            Assert.AreSame(View(id), Transfers.SelectedBottle, $"'{id}' picked up.");
            yield return WaitUntil(() => Transfers.SelectionAtRest, "the selection lift");
        }

        private IEnumerator StartMove(string from, string to)
        {
            yield return Select(from);
            int moves = Session.History.Count;
            Tap(to);
            Assert.AreEqual(moves + 1, Session.History.Count, $"{from} -> {to} committed.");
        }

        private IEnumerator Settle() => WaitUntil(() => !Transfers.IsBusy && Session.IsPresentationIdle, "every move to play out");

        private void AssertBallsInPlace(string when)
        {
            foreach (BottleView view in Bootstrapper.BoardView.BottleViews)
                for (int i = 0; i < view.Bottle.Count; i++)
                {
                    BallView ball = Bootstrapper.BoardView.GetBallView(view.Bottle.GetBall(i));
                    Assert.Less(Vector3.Distance(view.GetSlotPosition(i), ball.transform.position), 1e-3f,
                                $"{when}: ball {i} of '{view.Bottle.Id}' rests in its slot.");
                }
        }

        private static string Colors(Bottle bottle) => string.Join(",", Enumerable.Range(0, bottle.Count).Select(i => bottle.GetBall(i).ColorId));

        // ------------------------------------------------------------ independent moves overlap

        [UnityTest]
        public IEnumerator IndependentMoves_AnimateAtTheSameTime_AndEndInTheRightState()
        {
            yield return Load(Six);
            yield return StartMove("a", "b");
            Assert.AreEqual(1, Transfers.ActiveMoveCount);
            Assert.IsTrue(Transfers.IsReserved(Model("a")) && Transfers.IsReserved(Model("b")));
            Assert.IsTrue(Transfers.SelectionAtRest, "Input is not locked while a -> b plays out.");

            yield return StartMove("c", "d");
            Assert.AreEqual(2, Transfers.ActiveMoveCount, "c -> d started while a -> b is still playing.");
            BallView red = Bootstrapper.BoardView.GetBallView(Model("b").Top);
            BallView yellow = Bootstrapper.BoardView.GetBallView(Model("d").Top);
            bool together = false;
            for (int i = 0; i < 30 && !together; i++)
            {
                together = red.IsMoving && yellow.IsMoving;
                yield return null;
            }
            Assert.IsTrue(together, "Both moves' balls were in motion at the same time.");

            yield return Settle();
            Assert.AreEqual(0, Transfers.ActiveMoveCount);
            Assert.AreEqual(0, Transfers.ReservedBottleCount, "Every lock is released.");
            Assert.AreEqual("blue", Colors(Model("a")));
            Assert.AreEqual("red,red", Colors(Model("b")));
            Assert.AreEqual("green", Colors(Model("c")));
            Assert.AreEqual("yellow,yellow", Colors(Model("d")));
            AssertBallsInPlace("after both moves");

            // History keeps commit order: Undo takes back c -> d first, then a -> b.
            Assert.IsTrue(Transfers.TryUndo());
            yield return Settle();
            Assert.AreEqual("green,yellow", Colors(Model("c")));
            Assert.AreEqual("red,red", Colors(Model("b")), "Only the latest move was undone.");
            Assert.IsTrue(Transfers.TryUndo());
            yield return Settle();
            Assert.AreEqual("blue,red", Colors(Model("a")));
            AssertBallsInPlace("after both undos");
        }

        // ------------------------------------------------------------ a bottle is in one move at a time

        [UnityTest]
        public IEnumerator BusyBottles_CantJoinAnotherMove_UntilTheirMoveIsOver()
        {
            yield return Load(Six);
            yield return StartMove("a", "b");

            Tap("a"); // A -> C: a can't be picked up
            Assert.IsNull(Transfers.SelectedBottle, "A bottle in a move can't be selected (A -> C refused).");
            Tap("b"); // B -> D
            Assert.IsNull(Transfers.SelectedBottle, "Its destination neither (B -> D refused).");

            yield return Select("c");
            Tap("b"); // C -> B
            Assert.AreSame(View("c"), Transfers.SelectedBottle, "Pouring into a busy bottle is ignored; the selection stays (C -> B refused).");
            Tap("a"); // C -> A
            Assert.AreSame(View("c"), Transfers.SelectedBottle, "C -> A refused as well.");
            Assert.AreEqual(1, Session.History.Count, "No move was made.");
            Assert.AreEqual(1, Transfers.ActiveMoveCount);

            yield return WaitUntil(() => Transfers.ActiveMoveCount == 0, "a -> b to play out");
            Tap("c"); // put back, then a and b are free again
            yield return Settle();
            yield return StartMove("e", "a"); // blue onto blue: a is free again
            yield return Settle();
            Assert.AreEqual("blue,blue", Colors(Model("a")));
        }

        [UnityTest]
        public IEnumerator RapidRepeatedTaps_MakeOneMove()
        {
            yield return Load(Six);
            yield return Select("a");
            for (int i = 0; i < 5; i++) Tap("b");
            Assert.AreEqual(1, Session.History.Count, "One move, however many taps.");
            Assert.AreEqual(1, Transfers.ActiveMoveCount);
            for (int i = 0; i < 5; i++) Tap("a");
            Assert.IsNull(Transfers.SelectedBottle);
            yield return Settle();
            Assert.AreEqual("red,red", Colors(Model("b")));
            AssertBallsInPlace("after the taps");
        }

        [UnityTest]
        public IEnumerator Restart_DuringConcurrentMoves_CancelsThem_AndReleasesEveryLock()
        {
            yield return Load(Six);
            yield return StartMove("a", "b");
            yield return StartMove("c", "d");
            Assert.AreEqual(2, Transfers.ActiveMoveCount);

            Bootstrapper.SessionController.Restart();
            Assert.AreEqual(0, Transfers.ActiveMoveCount, "Restart cancels every move.");
            Assert.AreEqual(0, Transfers.ReservedBottleCount, "...and releases its bottles.");
            Assert.IsTrue(Session.IsPresentationIdle);
            Assert.AreEqual("blue,red", Colors(Model("a")));
            Assert.AreEqual("green,yellow", Colors(Model("c")));
            for (int i = 0; i < 60; i++) yield return null; // late tweens of the cancelled moves must change nothing
            AssertBallsInPlace("after the restart");
            Assert.AreEqual(0, Transfers.ReservedBottleCount);
            yield return StartMove("a", "b");
            yield return Settle();
            Assert.AreEqual("red,red", Colors(Model("b")), "Playable again at once.");
        }

        [UnityTest]
        public IEnumerator UndoAndBoosters_WaitForEveryMoveToPlayOut()
        {
            yield return Load(Six);
            yield return StartMove("a", "b");
            Assert.IsFalse(Transfers.CanUndo, "No Undo while a move plays out.");
            Assert.IsFalse(Transfers.TryUndo());
            Assert.IsFalse(Transfers.IsReadyForExclusive, "Boosters wait for a stable board.");
            Assert.IsFalse(Bootstrapper.Booster.CanActivate, "Extra Bottle waits.");
            Assert.IsFalse(Bootstrapper.Shuffle.CanActivate, "Shuffle waits.");
            yield return Settle();
            Assert.IsTrue(Transfers.CanUndo);
            Assert.IsTrue(Transfers.IsReadyForExclusive);
        }

        // ------------------------------------------------------------ win and loss wait for every move

        [UnityTest]
        public IEnumerator TheWin_IsShownOnlyOnceEveryConcurrentMoveHasLanded()
        {
            yield return Load(Level("", B("a", 4, 0.15f, 0.5f, "red", "red", "red"), B("b", 4, 0.38f, 0.5f, "red"),
                                    B("c", 4, 0.62f, 0.5f, "blue", "blue", "blue"), B("d", 4, 0.85f, 0.5f, "blue")));
            int movesAtResult = -1;
            Session.ResultReady += _ => movesAtResult = Transfers.ActiveMoveCount;
            yield return StartMove("b", "a");
            yield return StartMove("d", "c");
            Assert.AreEqual(GameSessionState.Won, Session.State, "Solved by the second commit.");
            Assert.AreEqual(-1, movesAtResult, "Not shown while the moves are still playing.");
            Tap("a");
            Assert.IsNull(Transfers.SelectedBottle, "No move after the level has ended.");
            yield return WaitUntil(() => movesAtResult >= 0, "the win");
            Assert.AreEqual(0, movesAtResult, "Shown once every move had played out.");
        }

        [UnityTest]
        public IEnumerator TheLoss_IsShownOnlyOnceEveryConcurrentMoveHasLanded()
        {
            // left -> middle and x -> y together leave no legal move.
            yield return Load(Level("", B("left", 2, 0.1f, 0.6f, "red", "blue"), B("middle", 4, 0.3f, 0.6f, "red", "red", "blue"),
                                    B("right", 2, 0.5f, 0.6f, "red", "blue"), B("x", 2, 0.7f, 0.6f, "yellow", "green"),
                                    B("y", 2, 0.9f, 0.6f, "green")));
            int movesAtResult = -1;
            Session.ResultReady += _ => movesAtResult = Transfers.ActiveMoveCount;
            yield return StartMove("left", "middle");
            Assert.AreEqual(GameSessionState.Playing, Session.State, "x -> y is still possible.");
            yield return StartMove("x", "y");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State);
            Assert.IsFalse(Panel.IsShown);
            yield return WaitUntil(() => Panel.IsShown, "Out of Moves");
            Assert.AreEqual(0, movesAtResult, "Detected after both moves had landed.");
        }

        // ------------------------------------------------------------ linked blockers

        [UnityTest]
        public IEnumerator APressureButtonPair_IsBusyAsOne_WhileAnIndependentMoveRunsBeside_It()
        {
            const string pair = ",\"pressureButtons\":[{\"id\":\"p\",\"position\":[0.5,0.3],\"button\":{\"id\":\"btn\",\"balls\":[]}," +
                                "\"controlledBottle\":{\"id\":\"ctl\",\"capacity\":4,\"balls\":[{\"color\":\"blue\"},{\"color\":\"blue\"},{\"color\":\"red\"}]}}]";
            yield return Load(Level(pair, B("reds", 4, 0.12f, 0.7f, "red", "red"), B("mix", 4, 0.5f, 0.7f, "blue", "blue", "red"),
                                    B("spare", 2, 0.88f, 0.7f)));
            yield return StartMove("reds", "btn"); // presses the button: its bottle becomes usable in the model at once
            Assert.IsTrue(Session.CanSelect(Model("ctl")), "The model already allows the controlled bottle...");
            Tap("ctl");
            Assert.IsNull(Transfers.SelectedBottle, "...but it waits until the press has played out.");

            yield return StartMove("mix", "spare"); // independent of the pair
            Assert.AreEqual(2, Transfers.ActiveMoveCount, "An unrelated move runs alongside.");
            yield return Settle();
            Assert.AreEqual(0, Transfers.ReservedBottleCount);
            yield return Select("ctl");
            Tap("ctl");
            yield return Settle();
            AssertBallsInPlace("after the pair played out");
        }

        // ------------------------------------------------------------ landing sound

        private int lands;
        private void CountLand(SoundEffect effect)
        {
            if (effect == SoundEffect.BallLand) lands++;
        }

        [UnityTest]
        public IEnumerator PuttingASelectionBack_PlaysTheLandingSound_WhenItLands_Once()
        {
            yield return Load(Six);
            Assume.That(AudioManager.Instance, Is.Not.Null, "The audio manager boots with the game.");
            AudioManager.Instance.SetSfxEnabled(true);
            AudioManager.EffectPlayed += CountLand;
            try
            {
                lands = 0;
                yield return Select("b");
                Tap("b"); // put back
                Assert.AreEqual(0, lands, "Not when tapping: when the ball lands.");
                yield return Settle();
                Assert.AreEqual(1, lands, "One ball back: one landing sound.");

                lands = 0;
                yield return StartMove("a", "b");
                yield return Settle();
                Assert.AreEqual(1, lands, "A normal move still plays its landing sound once per ball.");

                AudioManager.Instance.SetSfxEnabled(false);
                lands = 0;
                yield return Select("d");
                Tap("d");
                yield return Settle();
                yield return StartMove("c", "d");
                yield return Settle();
                Assert.AreEqual(0, lands, "Sound off silences both.");
            }
            finally
            {
                AudioManager.EffectPlayed -= CountLand;
            }
        }

        // ------------------------------------------------------------ iris

        [UnityTest]
        public IEnumerator TheIris_IsFaster_AndStillCoversBeforeTheSceneChanges()
        {
            var settings = Resources.Load<SceneTransitionSettings>(SceneTransitionSettings.ResourceName);
            Assert.LessOrEqual(settings.CloseDuration, 0.3f);
            Assert.LessOrEqual(settings.OpenDuration, 0.35f);

            new LevelProgress(store).SetCurrentLevel(12);
            SceneManager.LoadScene("MainMenu");
            yield return WaitUntil(() => Object.FindFirstObjectByType<MainMenuController>() != null, "the menu");

            foreach (string to in new[] { "SampleScene", "MainMenu" })
            {
                float started = Time.realtimeSinceStartup, coveredAt = -1f, loadedAt = -1f;
                bool coveredBeforeLoad = false;
                void OnCovered() => coveredAt = Time.realtimeSinceStartup;
                void OnLoaded(Scene scene, LoadSceneMode mode)
                {
                    coveredBeforeLoad = SceneTransition.IsFullyCovered;
                    loadedAt = Time.realtimeSinceStartup;
                }
                SceneTransition.Covered += OnCovered;
                SceneManager.sceneLoaded += OnLoaded;
                try
                {
                    if (to == "SampleScene") Object.FindFirstObjectByType<MainMenuController>().Play();
                    else Assert.IsTrue(SceneTransition.TryLoad("MainMenu"));
                    yield return WaitUntil(() => SceneManager.GetActiveScene().name == to && !SceneTransition.IsBusy, to);
                }
                finally
                {
                    SceneTransition.Covered -= OnCovered;
                    SceneManager.sceneLoaded -= OnLoaded;
                }
                // Loading time itself depends on the machine; the two iris phases don't.
                float closing = coveredAt - started, opening = Time.realtimeSinceStartup - loadedAt;
                Assert.IsTrue(coveredBeforeLoad, $"{to}: the new scene appears only under full cover.");
                Assert.Less(closing, 0.45f, $"{to}: closes faster than the old 0.45 s (took {closing:0.00} s, set to {settings.CloseDuration} s).");
                Assert.Less(opening, 0.45f, $"{to}: opens (two settle frames included) faster than the old 0.5 s open alone (took {opening:0.00} s, set to {settings.OpenDuration} s).");
                Assert.IsFalse(SceneTransition.LoadingVisible, "Never the launch artwork.");
            }
        }
    }
}
