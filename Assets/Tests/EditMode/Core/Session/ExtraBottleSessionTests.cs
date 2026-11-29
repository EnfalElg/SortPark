using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Extra Bottle in the model: board, session state, history, undo and restart.</summary>
    public class ExtraBottleSessionTests
    {
        private static readonly ClassicTransferRule Rule = new ClassicTransferRule();

        private static GameSession Create(params BottleData[] bottles)
        {
            return new GameSession(BoardFactory.Create(TestLevels.Level(bottles)), Rule);
        }

        private static MoveResult Move(GameSession session, string from, string to)
        {
            return session.Execute(session.Board.GetBottle(from), session.Board.GetBottle(to));
        }

        /// <summary>One move (b -> c) from No Available Moves.</summary>
        private static GameSession OneMoveFromNoMoves()
        {
            return Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "green", "red", "blue"),
                TestLevels.Bottle("b", 3, 0.4f, 0.3f, "blue", "green", "red"),
                TestLevels.Bottle("c", 3, 0.6f, 0.3f, "blue", "red"),
                TestLevels.Bottle("d", 3, 0.8f, 0.3f, "red", "green", "blue"));
        }

        private static string[] BottleIds(GameSession session) => session.Board.Bottles.Select(b => b.Id).ToArray();

        // ---------------------------------------------------------------- adding

        [Test]
        public void AddingDuringPlay_AddsAnEmptyPlayableBottle_WithoutAHistoryEntry()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f, "blue", "red"),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f));
            Assume.That(session.State, Is.EqualTo(GameSessionState.Playing));
            var extra = new Bottle("extra_1", 4);

            session.AddBottle(extra);

            Assert.AreSame(extra, session.Board.GetBottle("extra_1"));
            Assert.IsTrue(extra.IsEmpty);
            Assert.AreEqual(0, session.History.Count, "A booster is not a move.");
            Assert.AreEqual(GameSessionState.Playing, session.State);
            CollectionAssert.AreEqual(new[] { extra }, session.AddedBottles);
            Assert.IsTrue(Move(session, "a", "extra_1").Succeeded, "The new bottle takes balls like any bottle.");
        }

        [Test]
        public void AddingFromNoAvailableMoves_ResumesPlay_AndALaterDeadEndIsReportedAgain()
        {
            // A dead end from the start: both bottles full, tops mismatched.
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.3f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 2, 0.7f, 0.3f, "blue", "red"));
            var results = new List<GameSessionState>();
            session.ResultReady += results.Add;
            session.ResetPresentation();
            Assume.That(session.State, Is.EqualTo(GameSessionState.NoAvailableMoves));

            Assert.IsTrue(session.CanAddBottle);
            session.AddBottle(new Bottle("extra_1", 1));         // a one-ball helper, to reach a new dead end quickly

            Assert.AreEqual(GameSessionState.Playing, session.State);
            Assert.IsTrue(session.AcceptsInput);

            Move(session, "a", "extra_1");                       // blue fills (and completes) the helper
            Move(session, "b", "a");                             // red completes "a"; "b" keeps a lone blue
            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves, GameSessionState.NoAvailableMoves }, results);
        }

        [Test]
        public void UndoStaysUnavailableUntilTheBoosterResumesPlay()
        {
            GameSession session = OneMoveFromNoMoves();
            Move(session, "b", "c");

            Assert.IsFalse(session.CanUndo);
            Assert.IsFalse(session.TryUndo(out _));

            session.AddBottle(new Bottle("extra_1", 4));
            Assert.IsTrue(session.TryUndo(out _));
        }

        [Test]
        public void NoBottleCanBeAddedOnceWon()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("b", 2, 0.8f, 0.3f, "red"));
            Move(session, "b", "a");

            Assert.IsFalse(session.CanAddBottle);
            Assert.Throws<InvalidOperationException>(() => session.AddBottle(new Bottle("extra_1", 4)));
            Assert.AreEqual(2, session.Board.Bottles.Count);
        }

        [Test]
        public void RepeatedUse_AddsEveryBottle()
        {
            GameSession session = OneMoveFromNoMoves();

            for (int i = 1; i <= 3; i++) session.AddBottle(new Bottle("extra_" + i, 4));

            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "extra_1", "extra_2", "extra_3" }, BottleIds(session));
            Assert.AreEqual(3, session.AddedBottles.Count);
        }

        [Test]
        public void Board_OnlyAcceptsNewEmptyBottles()
        {
            GameSession session = OneMoveFromNoMoves();
            var full = new Bottle("full", 2);
            full.Push(new Ball(99, "red"));

            Assert.Throws<ArgumentException>(() => session.Board.AddBottle(full));
            Assert.Throws<ArgumentException>(() => session.Board.AddBottle(new Bottle("a", 4)), "Duplicate id.");
            Assert.Throws<InvalidOperationException>(() => session.Board.RemoveBottle(session.Board.GetBottle("a")), "Holds balls.");
        }

        // ---------------------------------------------------------------- undo across the booster

        [Test]
        public void UndoingAMoveIntoTheExtraBottle_KeepsTheBottle()
        {
            GameSession session = OneMoveFromNoMoves();
            session.AddBottle(new Bottle("extra_1", 4));
            BoardSnapshot beforeMove = session.Board.CreateSnapshot();
            Move(session, "a", "extra_1");

            Assert.IsTrue(session.TryUndo(out List<BallRelocation> relocations));

            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(beforeMove));
            Assert.IsTrue(session.Board.GetBottle("extra_1").IsEmpty);
            Assert.AreEqual("extra_1", relocations.Single().FromBottleId);
            Assert.AreEqual("a", relocations.Single().ToBottleId);
        }

        [Test]
        public void UndoingMovesMadeBeforeTheBooster_LeavesTheExtraBottleEmptyInPlace()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f, "blue", "red"));
            BoardSnapshot start = session.Board.CreateSnapshot();
            Move(session, "a", "b");                             // before the booster
            session.AddBottle(new Bottle("extra_1", 4));
            Move(session, "c", "extra_1");                       // after the booster

            Assert.IsTrue(session.TryUndo(out _));
            Assert.IsTrue(session.TryUndo(out List<BallRelocation> relocations));

            Assert.AreEqual(0, session.History.Count);
            Assert.IsTrue(session.Board.GetBottle("extra_1").IsEmpty);
            CollectionAssert.Contains(BottleIds(session), "extra_1", "The booster isn't undone.");
            Assert.AreEqual(1, relocations.Count);
            foreach (string id in new[] { "a", "b", "c" })
            {
                Bottle bottle = session.Board.GetBottle(id);
                CollectionAssert.AreEqual(start.GetBallIds(id), Enumerable.Range(0, bottle.Count).Select(i => bottle.GetBall(i).Id).ToArray(), id);
            }
        }

        [Test]
        public void OlderSnapshot_EmptiesBottlesItDoesNotKnow_AndAnUnknownBottleIsRejectedSafely()
        {
            GameSession session = OneMoveFromNoMoves();
            BoardSnapshot beforeBooster = session.Board.CreateSnapshot();
            session.AddBottle(new Bottle("extra_1", 4));
            Move(session, "a", "extra_1");
            BoardSnapshot withExtra = session.Board.CreateSnapshot();

            session.Board.Restore(beforeBooster);
            Assert.IsTrue(session.Board.GetBottle("extra_1").IsEmpty);

            session.Restart();                                   // removes extra_1
            BoardSnapshot current = session.Board.CreateSnapshot();
            Assert.Throws<InvalidOperationException>(() => session.Board.Restore(withExtra));
            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(current), "A rejected snapshot changes nothing.");
        }

        // ---------------------------------------------------------------- restart

        [Test]
        public void Restart_RemovesBoosterBottles_AndRestoresTheLevel()
        {
            GameSession session = OneMoveFromNoMoves();
            BoardSnapshot initial = session.Board.CreateSnapshot();
            string[] initialIds = BottleIds(session);
            Move(session, "b", "c");
            session.AddBottle(new Bottle("extra_1", 4));
            session.AddBottle(new Bottle("extra_2", 4));
            Move(session, "a", "extra_1");
            Move(session, "d", "extra_2");

            session.Restart();

            CollectionAssert.AreEqual(initialIds, BottleIds(session));
            Assert.IsFalse(session.Board.TryGetBottle("extra_1", out _));
            Assert.IsFalse(session.Board.TryGetBottle("extra_2", out _));
            Assert.IsEmpty(session.AddedBottles);
            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.AreEqual(0, session.History.Count);
            Assert.AreEqual(GameSessionState.Playing, session.State);

            // Ids can be reused in the next attempt.
            session.AddBottle(new Bottle("extra_1", 4));
            Assert.IsTrue(session.Board.TryGetBottle("extra_1", out _));
        }

        [Test]
        public void BallAndBottleInstancesSurviveBoostersUndoAndRestart()
        {
            GameSession session = OneMoveFromNoMoves();
            Bottle[] levelBottles = session.Board.Bottles.ToArray();
            Dictionary<int, Ball> balls = levelBottles.SelectMany(b => Enumerable.Range(0, b.Count).Select(b.GetBall)).ToDictionary(b => b.Id);

            Move(session, "b", "c");
            session.AddBottle(new Bottle("extra_1", 4));
            Move(session, "a", "extra_1");
            session.TryUndo(out _);
            session.AddBottle(new Bottle("extra_2", 4));
            session.Restart();

            CollectionAssert.AreEqual(levelBottles, session.Board.Bottles, "Same bottle instances, same order.");
            foreach (KeyValuePair<int, Ball> pair in balls)
            {
                Assert.IsTrue(session.Board.TryGetBall(pair.Key, out Ball ball));
                Assert.AreSame(pair.Value, ball);
            }
            Assert.AreEqual(balls.Count, session.Board.BallCount);
        }
    }
}
