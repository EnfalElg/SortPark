using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Shuffle Booster rules in Core (<see cref="BottleShuffler"/>, <see cref="GameSession.Shuffle"/>): balls are only ever
    /// reordered inside the one picked bottle, its color sequence always changes, only bottles whose look can change and
    /// whose mechanics allow it can be picked, and the history is cleared (Undo never crosses a shuffle).
    /// </summary>
    public class ShuffleTests
    {
        private static string[] Colors(Bottle bottle) => Enumerable.Range(0, bottle.Count).Select(i => bottle.GetBall(i).ColorId).ToArray();
        private static Ball[] Balls(Bottle bottle) => Enumerable.Range(0, bottle.Count).Select(bottle.GetBall).ToArray();

        // ------------------------------------------------------------------ algorithm

        [Test]
        public void CreateOrder_AlwaysChangesTheColorSequence_AndKeepsEveryBall()
        {
            var sequences = new[]
            {
                new[] { "red", "blue" }, new[] { "red", "red", "blue" }, new[] { "red", "blue", "red", "yellow" },
                new[] { "red", "red", "red", "blue" }, new[] { "blue", "red", "red", "red" }, new[] { "red", "blue", "red", "blue" }
            };
            foreach (string[] colors in sequences)
            {
                for (int seed = 0; seed < 300; seed++)
                {
                    int[] order = BottleShuffler.CreateOrder(colors, new System.Random(seed));
                    CollectionAssert.AreEquivalent(Enumerable.Range(0, colors.Length).ToArray(), order, "A permutation of the bottle's own balls.");
                    string[] result = order.Select(i => colors[i]).ToArray();
                    CollectionAssert.AreNotEqual(colors, result, $"[{string.Join(",", colors)}] seed {seed}: visibly different.");
                }
            }
        }

        [Test]
        public void CreateOrder_IsRandomized_NotAlwaysTheSameSwap()
        {
            string[] colors = { "red", "blue", "red", "yellow" };
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 200; seed++)
                seen.Add(string.Join(",", BottleShuffler.CreateOrder(colors, new System.Random(seed)).Select(i => colors[i])));
            Assert.GreaterOrEqual(seen.Count, 8, "Many different results (11 different color orders exist).");
        }

        [Test]
        public void CanChange_NeedsTwoBallsOfTwoColors()
        {
            Assert.IsFalse(BottleShuffler.CanChange(new string[0]));
            Assert.IsFalse(BottleShuffler.CanChange(new[] { "red" }));
            Assert.IsFalse(BottleShuffler.CanChange(new[] { "red", "red", "red" }), "Identical colors trading places is no shuffle.");
            Assert.IsTrue(BottleShuffler.CanChange(new[] { "red", "red", "blue" }));
            Assert.Throws<System.ArgumentException>(() => BottleShuffler.CreateOrder(new[] { "red", "red" }, new System.Random(1)));
        }

        // ------------------------------------------------------------------ session

        private Board board;
        private GameSession session;

        private void Make(LevelData level)
        {
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
        }

        private Bottle B(string id) => board.GetBottle(id);

        // Every kind of bottle: only mixA and mixB may change.
        private void MakeEverything()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("mixA", 4, 0.1f, 0.8f, "red", "blue", "red", "green"),
                TestLevels.Bottle("mixB", 3, 0.2f, 0.8f, "blue", "red"),
                TestLevels.Bottle("single", 4, 0.3f, 0.8f, "red", "red", "red"),
                TestLevels.Bottle("one", 4, 0.4f, 0.8f, "blue"),
                TestLevels.Bottle("empty", 4, 0.5f, 0.8f),
                TestLevels.Bottle("done", 4, 0.6f, 0.8f, "green", "green", "green", "green"),
                TestLevels.Bottle("mystery", 4, 0.7f, 0.8f, "?red", "blue"),
                TestLevels.Bottle("key", 4, 0.8f, 0.8f, "red", "key:red@cab", "blue"),
                TestLevels.Curtain("covered", "yellow", 0.9f, 0.8f, "red", "blue"),
                TestLevels.Reader("reader", "red", 0.1f, 0.3f, "red", "blue"),
                TestLevels.Magazine("magazine", 0.3f, 0.3f, "red", "blue", "red"));
            level.cabinets = new[] { TestLevels.Cabinet("cab", "red", 0.6f, 0.3f, TestLevels.Bottle("locked", 4, 0f, 0f, "red", "blue")) };
            Make(TestLevels.WithPressureButtons(level, TestLevels.Pressure("pair", "btn", "ctl", 0.9f, 0.3f, "red", "blue", "red")));
        }

        [Test]
        public void OnlyBottlesWhoseLookCanChange_AndWhoseMechanicsAllowIt_AreCandidates()
        {
            MakeEverything();
            CollectionAssert.AreEqual(new[] { "mixA", "mixB" }, session.ShuffleCandidates().Select(b => b.Id).ToArray(),
                "Single-color, one-ball, empty, completed, hidden Mystery, Key Ball, covered, locked, Color Reader, Magazine, " +
                "button and button-controlled bottles are all left out.");
        }

        [Test]
        public void Shuffle_ReordersInsideThePickedBottleOnly_AndChangesIt()
        {
            foreach (string picked in new[] { "mixA", "mixB" })
            {
                MakeEverything();
                Dictionary<string, Ball[]> before = board.Bottles.ToDictionary(b => b.Id, Balls);
                Dictionary<string, int> capacity = board.Bottles.ToDictionary(b => b.Id, b => b.Capacity);

                ShuffleResult result = session.Shuffle(B(picked), new System.Random(7));

                Assert.IsTrue(result.Succeeded);
                CollectionAssert.AreEqual(new[] { picked }, result.Bottles.Select(s => s.Bottle.Id).ToArray(), "Only the picked bottle.");
                foreach (Bottle bottle in board.Bottles)
                {
                    Ball[] now = Balls(bottle);
                    CollectionAssert.AreEquivalent(before[bottle.Id], now, $"{bottle.Id}: the very same balls, none from another bottle.");
                    Assert.AreEqual(capacity[bottle.Id], bottle.Capacity);
                    string[] oldColors = before[bottle.Id].Select(b => b.ColorId).ToArray();
                    if (bottle.Id == picked) CollectionAssert.AreNotEqual(oldColors, Colors(bottle), $"{bottle.Id} visibly changed.");
                    else CollectionAssert.AreEqual(before[bottle.Id], now, $"{bottle.Id} untouched, even if eligible.");
                }
                Assert.IsTrue(B("mystery").GetBall(0).IsHidden, "Mystery Balls stay hidden.");
                Assert.IsTrue(B("done").IsCompleted, "Completed bottles stay completed.");
                Assert.IsTrue(board.IsCovered(B("covered")) && board.IsLocked(B("locked")), "Mechanic states are untouched.");
            }
        }

        [Test]
        public void PickingAnIneligibleBottle_ChangesNothing()
        {
            MakeEverything();
            Dictionary<string, Ball[]> before = board.Bottles.ToDictionary(b => b.Id, Balls);
            foreach (string id in new[] { "single", "one", "empty", "done", "mystery", "key", "covered", "reader", "magazine", "locked", "btn", "ctl" })
                Assert.IsFalse(session.Shuffle(B(id), new System.Random(1)).Succeeded, id);
            foreach (Bottle bottle in board.Bottles) CollectionAssert.AreEqual(before[bottle.Id], Balls(bottle), bottle.Id);
        }

        [Test]
        public void WithNothingToChange_NothingHappens()
        {
            Make(TestLevels.Level(
                TestLevels.Bottle("single", 4, 0.2f, 0.7f, "red", "red"),
                TestLevels.Bottle("one", 4, 0.5f, 0.7f, "blue"),
                TestLevels.Bottle("empty", 4, 0.8f, 0.7f)));
            Assert.IsTrue(session.Execute(B("one"), B("empty")).Succeeded);
            Assert.IsFalse(session.CanShuffle);
            ShuffleResult result = session.Shuffle(B("empty"), new System.Random(1));
            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(1, session.History.Count, "Nothing changed, the history is kept.");
        }

        [Test]
        public void Shuffle_ClearsTheHistory_AndRestartRestoresTheLevel()
        {
            Make(TestLevels.Level(
                TestLevels.Bottle("a", 4, 0.2f, 0.7f, "red", "blue", "green"),
                TestLevels.Bottle("b", 4, 0.5f, 0.7f, "blue", "red"),
                TestLevels.Bottle("c", 4, 0.7f, 0.7f),
                TestLevels.Bottle("d", 4, 0.9f, 0.7f)));
            Ball[] a = Balls(B("a")), b = Balls(B("b"));
            Assert.IsTrue(session.Execute(B("b"), B("c")).Succeeded);
            Assert.IsTrue(session.CanUndo);

            Assert.IsTrue(session.Shuffle(B("a"), new System.Random(3)).Succeeded);
            Assert.IsFalse(session.CanUndo, "Undo never steps back across a shuffle.");
            Assert.AreEqual(GameSessionState.Playing, session.State, "State re-evaluated.");

            session.Restart();
            CollectionAssert.AreEqual(a, Balls(B("a")), "The level's own order is back.");
            CollectionAssert.AreEqual(b, Balls(B("b")));
        }

        [Test]
        public void Shuffle_ReEvaluatesNoAvailableMoves()
        {
            // a = [r, b] (full), b = [r] (2): blue can't go onto red, nothing fits a: no move. The only different order of a
            // is [b, r], which puts red on top: a -> b becomes legal.
            Make(TestLevels.Level(
                TestLevels.Bottle("a", 2, 0.3f, 0.7f, "red", "blue"),
                TestLevels.Bottle("b", 2, 0.7f, 0.7f, "red")));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            Assert.IsTrue(session.Shuffle(B("a"), new System.Random(5)).Succeeded);
            CollectionAssert.AreEqual(new[] { "blue", "red" }, Colors(B("a")));
            Assert.AreEqual(GameSessionState.Playing, session.State, "Re-evaluated after the shuffle.");
        }
    }
}
