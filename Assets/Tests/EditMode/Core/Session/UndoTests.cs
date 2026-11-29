using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Free, unlimited undo built on the snapshot history.</summary>
    public class UndoTests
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

        private static List<BallRelocation> Undo(GameSession session)
        {
            Assert.IsTrue(session.TryUndo(out List<BallRelocation> relocations), "Undo was refused.");
            return relocations;
        }

        private static int[] Ids(GameSession session, string bottleId)
        {
            Bottle bottle = session.Board.GetBottle(bottleId);
            return Enumerable.Range(0, bottle.Count).Select(i => bottle.GetBall(i).Id).ToArray();
        }

        private static void AssertRelocation(BallRelocation r, int ballId, string from, int fromSlot, string to, int toSlot)
        {
            Assert.AreEqual((ballId, from, fromSlot, to, toSlot), (r.BallId, r.FromBottleId, r.FromSlot, r.ToBottleId, r.ToSlot), r.ToString());
        }

        // ---------------------------------------------------------------- move kinds

        [Test]
        public void UndoSingleBallTransfer_RestoresBoardAndDescribesTheReturn()
        {
            // a = [red#1, blue#2], b = [blue#3]; the empty spare keeps the session playing after the move.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f, "blue"),
                TestLevels.Bottle("spare", 4, 0.8f, 0.3f));
            BoardSnapshot initial = session.Board.CreateSnapshot();
            Move(session, "a", "b");

            List<BallRelocation> relocations = Undo(session);

            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.AreEqual(1, relocations.Count);
            AssertRelocation(relocations[0], 2, "b", 1, "a", 1);
        }

        [Test]
        public void UndoFullGroupTransfer_ReturnsTheGroupInItsOriginalOrder()
        {
            // a = [green#1, red#2, red#3, red#4], b = [red#5]: the three reds move together.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "green", "red", "red", "red"),
                TestLevels.Bottle("b", 5, 0.5f, 0.3f, "red"),
                TestLevels.Bottle("spare", 4, 0.8f, 0.3f));
            Move(session, "a", "b");
            CollectionAssert.AreEqual(new[] { 5, 4, 3, 2 }, Ids(session, "b"), "Precondition: the top ball moved first.");

            List<BallRelocation> relocations = Undo(session);

            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Ids(session, "a"), "Exact original order.");
            CollectionAssert.AreEqual(new[] { 5 }, Ids(session, "b"));
            // Top-first out of "b" into consecutive slots of "a": the animation keeps the order.
            Assert.AreEqual(3, relocations.Count);
            AssertRelocation(relocations[0], 2, "b", 3, "a", 1);
            AssertRelocation(relocations[1], 3, "b", 2, "a", 2);
            AssertRelocation(relocations[2], 4, "b", 1, "a", 3);
        }

        [Test]
        public void UndoPartialTransfer_OnlyTheMovedBallsReturn()
        {
            // Three reds on top of "a", but "b" only has room for one.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "green", "red", "red", "red"),
                TestLevels.Bottle("b", 3, 0.8f, 0.3f, "blue", "red"));
            BoardSnapshot initial = session.Board.CreateSnapshot();
            MoveResult move = Move(session, "a", "b");
            Assume.That(move.Plan.IsPartial, Is.True);

            List<BallRelocation> relocations = Undo(session);

            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.AreEqual(1, relocations.Count, "Balls that stayed behind don't move.");
            AssertRelocation(relocations[0], 4, "b", 2, "a", 3);
        }

        [Test]
        public void UndoACompletingMove_MakesTheBottleIncompleteAndSelectableAgain()
        {
            GameSession session = Create(
                TestLevels.Bottle("target", 3, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("feeder", 4, 0.5f, 0.3f, "blue", "red"),
                TestLevels.Bottle("spare", 4, 0.8f, 0.3f));
            Bottle target = session.Board.GetBottle("target");
            Move(session, "feeder", "target");
            Assume.That(target.IsCompleted, Is.True);
            Assume.That(session.CanSelect(target), Is.False);

            Undo(session);

            Assert.IsFalse(target.IsCompleted);
            Assert.IsTrue(session.CanSelect(target));
            Assert.IsTrue(Move(session, "target", "spare").Succeeded, "The bottle can be played from again.");
        }

        [Test]
        public void UndoKeepsBottlesCompletedEarlier()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("b", 2, 0.4f, 0.3f, "red"),
                TestLevels.Bottle("c", 3, 0.6f, 0.3f, "blue"),
                TestLevels.Bottle("d", 3, 0.8f, 0.3f));
            Move(session, "b", "a");                    // completes "a"
            Move(session, "c", "d");

            Undo(session);

            Assert.IsTrue(session.Board.GetBottle("a").IsCompleted);
        }

        // ---------------------------------------------------------------- history

        [Test]
        public void ConsecutiveUndos_WalkBackToTheStart_AndEmptyTheHistory()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f, "blue", "red"),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f));
            var states = new List<BoardSnapshot> { session.Board.CreateSnapshot() };
            foreach ((string from, string to) in new[] { ("a", "c"), ("b", "a"), ("c", "b"), ("a", "c") })
            {
                Assert.IsTrue(Move(session, from, to).Succeeded);
                states.Add(session.Board.CreateSnapshot());
            }

            for (int i = states.Count - 2; i >= 0; i--)
            {
                Undo(session);
                Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(states[i]), $"State {i} not restored.");
                Assert.AreEqual(i, session.History.Count);
            }

            Assert.IsFalse(session.CanUndo);
            Assert.IsFalse(session.TryUndo(out _));
            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(states[0]));
        }

        [Test]
        public void UndoIsUnlimited()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "blue", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f, "red", "red"),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f));

            for (int i = 0; i < 300; i++)
            {
                Move(session, i % 2 == 0 ? "a" : "c", i % 2 == 0 ? "c" : "a");
                Undo(session);
                Move(session, i % 2 == 0 ? "a" : "c", i % 2 == 0 ? "c" : "a");
            }
            for (int i = 0; i < 300; i++) Undo(session);

            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void Undo_IsNotRecordedAsAMove()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f));
            Move(session, "a", "b");
            Move(session, "a", "c");
            int before = session.History.Count;

            Undo(session);

            Assert.AreEqual(before - 1, session.History.Count, "Undo only removes the undone entry.");
        }

        [Test]
        public void RejectedMoves_NeverEnterHistory()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "red"),
                TestLevels.Bottle("done", 2, 0.7f, 0.3f, "green", "green"),
                TestLevels.Bottle("empty", 2, 0.9f, 0.3f));

            Assert.IsFalse(Move(session, "a", "b").Succeeded, "Colour mismatch.");
            Assert.IsFalse(Move(session, "a", "a").Succeeded, "Same bottle.");
            Assert.IsFalse(Move(session, "done", "b").Succeeded, "Completed source.");
            Assert.IsFalse(Move(session, "b", "a").Succeeded, "Full destination.");

            Assert.AreEqual(0, session.History.Count);
            Assert.IsFalse(session.CanUndo);
        }

        [Test]
        public void CancellingASelection_DoesNotTouchTheSession()
        {
            // A cancel is a tap decision only (TapRules); it never reaches the session, so nothing is recorded.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.8f, 0.3f));
            Bottle a = session.Board.GetBottle("a");

            Assert.AreEqual(TapAction.Cancel, TapRules.Decide(session.AcceptsInput, false, a, a, session.CanSelect));
            Assert.AreEqual(TapAction.Cancel, TapRules.Decide(session.AcceptsInput, false, a, null, session.CanSelect));
            Assert.AreEqual(0, session.History.Count);
        }

        // ---------------------------------------------------------------- session states

        [Test]
        public void UndoIsUnavailableFromNoAvailableMoves()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "green", "red", "blue"),
                TestLevels.Bottle("b", 3, 0.4f, 0.3f, "blue", "green", "red"),
                TestLevels.Bottle("c", 3, 0.6f, 0.3f, "blue", "red"),
                TestLevels.Bottle("d", 3, 0.8f, 0.3f, "red", "green", "blue"));
            var results = new List<GameSessionState>();
            session.ResultReady += results.Add;
            Move(session, "b", "c");
            Assume.That(session.State, Is.EqualTo(GameSessionState.NoAvailableMoves));

            Assert.IsFalse(session.CanUndo, "The way out of a dead end is Extra Bottle or restart, not undo.");
            Assert.IsFalse(session.TryUndo(out _));
            Assert.AreEqual(1, session.History.Count, "History untouched.");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, results);
        }

        [Test]
        public void NoUndoOnceWon()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("b", 2, 0.8f, 0.3f, "red"));
            Move(session, "b", "a");
            Assume.That(session.State, Is.EqualTo(GameSessionState.Won));

            Assert.IsFalse(session.CanUndo);
            Assert.IsFalse(session.TryUndo(out _));
            Assert.AreEqual(1, session.History.Count);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void UndoWaitsForItsAnimationBeforeAnyResult()
        {
            // Undo can't produce a terminal state from a legal history, but the gate still applies: register first.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f),
                TestLevels.Bottle("spare", 4, 0.8f, 0.3f));
            Move(session, "a", "b");

            session.BeginPresentation();
            Undo(session);
            Assert.IsFalse(session.IsPresentationIdle);
            session.EndPresentation();
            Assert.IsTrue(session.IsPresentationIdle);
        }

        [Test]
        public void Restart_ClearsUndoHistory()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "blue", "blue"),
                TestLevels.Bottle("b", 4, 0.8f, 0.3f));
            Move(session, "a", "b");
            Move(session, "b", "a");

            session.Restart();

            Assert.IsFalse(session.CanUndo);
            Assert.IsFalse(session.TryUndo(out _));
        }

        [Test]
        public void NewSession_StartsWithEmptyUndoHistory()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.8f, 0.3f));

            Assert.AreEqual(0, session.History.Count);
            Assert.IsFalse(session.CanUndo);
        }

        // ---------------------------------------------------------------- relocation diff

        [Test]
        public void FindRelocations_IgnoresBallsThatDidNotMove()
        {
            Board board = BoardFactory.Create(TestLevels.Level(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.8f, 0.3f, "green")));
            BoardSnapshot snapshot = board.CreateSnapshot();

            Assert.IsEmpty(BoardSnapshot.FindRelocations(snapshot, board.CreateSnapshot()));
        }
    }
}
