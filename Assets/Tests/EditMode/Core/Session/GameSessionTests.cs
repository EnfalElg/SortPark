using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Session state, terminal results and their timing, restart. No move limit, no lives.</summary>
    public class GameSessionTests
    {
        private static readonly ClassicTransferRule Rule = new ClassicTransferRule();

        private static GameSession Create(params BottleData[] bottles)
        {
            return new GameSession(BoardFactory.Create(TestLevels.Level(bottles)), Rule);
        }

        private static string[] Repeat(string color, int count) => Enumerable.Repeat(color, count).ToArray();

        private static MoveResult Move(GameSession session, string from, string to)
        {
            return session.Execute(session.Board.GetBottle(from), session.Board.GetBottle(to));
        }

        private static List<GameSessionState> RecordResults(GameSession session)
        {
            var results = new List<GameSessionState>();
            session.ResultReady += results.Add;
            return results;
        }

        /// <summary>One move from winning: "a" needs the red on top of "b"; "c" is already complete.</summary>
        private static GameSession OneMoveFromWin()
        {
            return Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "red"),
                TestLevels.Bottle("c", 2, 0.8f, 0.3f, "blue", "blue"));
        }

        /// <summary>One move (b -> c) from No Available Moves: afterwards "b" has room but its new top matches nothing.</summary>
        private static GameSession OneMoveFromNoMoves()
        {
            return Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "green", "red", "blue"),
                TestLevels.Bottle("b", 3, 0.4f, 0.3f, "blue", "green", "red"),
                TestLevels.Bottle("c", 3, 0.6f, 0.3f, "blue", "red"),
                TestLevels.Bottle("d", 3, 0.8f, 0.3f, "red", "green", "blue"));
        }

        // ---------------------------------------------------------------- win

        [Test]
        public void FinalMove_WinsTheLevel()
        {
            GameSession session = OneMoveFromWin();
            Assert.AreEqual(GameSessionState.Playing, session.State);

            MoveResult result = Move(session, "b", "a");

            Assert.IsTrue(result.Succeeded);
            Assert.IsTrue(result.LevelSolved);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void EmptyHelperBottles_DoNotPreventWinning()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("b", 2, 0.4f, 0.3f, "red"),
                TestLevels.Bottle("helper1", 4, 0.6f, 0.3f),
                TestLevels.Bottle("helper2", 2, 0.8f, 0.3f));

            Move(session, "b", "a");

            Assert.IsTrue(session.Board.GetBottle("helper1").IsEmpty);
            Assert.IsTrue(session.Board.GetBottle("b").IsEmpty, "The emptied source is a helper now too.");
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void WinUsesEachBottlesOwnCapacity(int capacity)
        {
            GameSession session = Create(
                TestLevels.Bottle("target", capacity, 0.2f, 0.3f, Repeat("red", capacity - 1)),
                TestLevels.Bottle("feeder", 4, 0.5f, 0.3f, "red"),
                TestLevels.Bottle("other", 2, 0.8f, 0.3f, "blue", "blue"));

            Move(session, "feeder", "target");

            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void SingleColorBottleBelowItsCapacity_IsNotAWin()
        {
            // All reds are together, but "a" holds 3 of its capacity of 4: not completed, so not solved.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "red"),
                TestLevels.Bottle("c", 2, 0.8f, 0.3f, "blue", "blue"));

            Move(session, "b", "a");

            Assert.AreNotEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void MixedCapacities_WinWhenEveryNonEmptyBottleIsFullToItsOwnCapacity()
        {
            // Three reds fit the capacity-3 bottle exactly; the capacity-5 bottle is completed by five blues.
            GameSession session = Create(
                TestLevels.Bottle("small", 3, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("large", 5, 0.4f, 0.3f, "blue", "blue", "blue", "blue"),
                TestLevels.Bottle("mixed", 4, 0.6f, 0.3f, "blue", "red"),
                TestLevels.Bottle("helper", 4, 0.8f, 0.3f));

            Move(session, "mixed", "small");
            Assert.AreEqual(GameSessionState.Playing, session.State);
            Move(session, "mixed", "large");

            Assert.IsTrue(session.Board.GetBottle("small").IsCompleted);
            Assert.IsTrue(session.Board.GetBottle("large").IsCompleted);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        // ---------------------------------------------------------------- no available moves

        [Test]
        public void NoLegalTransfer_IsNoAvailableMoves()
        {
            GameSession session = OneMoveFromNoMoves();
            Assert.AreEqual(GameSessionState.Playing, session.State);

            Move(session, "b", "c");

            Assert.IsFalse(session.Board.IsSolved);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
        }

        [Test]
        public void OneLegalTransfer_KeepsThePlayerPlaying()
        {
            // Same shape as the dead end, but "d" ends with green: it can move onto the green top of "b".
            GameSession session = Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "green", "red", "blue"),
                TestLevels.Bottle("b", 3, 0.4f, 0.3f, "blue", "green", "red"),
                TestLevels.Bottle("c", 3, 0.6f, 0.3f, "blue", "red"),
                TestLevels.Bottle("d", 3, 0.8f, 0.3f, "red", "blue", "green"));

            Move(session, "b", "c");

            Assert.AreEqual(GameSessionState.Playing, session.State);
            Assert.IsTrue(Move(session, "d", "b").Succeeded);
        }

        [Test]
        public void ReversibleMoves_CountAsAvailable()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "blue"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "green", "blue"),
                TestLevels.Bottle("c", 2, 0.8f, 0.3f, "red", "green"));

            Assert.IsTrue(Move(session, "a", "b").Succeeded);
            Assert.AreEqual(GameSessionState.Playing, session.State, "Moving the blues straight back is legal, so this is not a dead end.");
            Assert.IsTrue(Move(session, "b", "a").Succeeded);
            Assert.AreEqual(GameSessionState.Playing, session.State);
        }

        // ---------------------------------------------------------------- no move limit

        [Test]
        public void ThereIsNoMoveLimit()
        {
            // Shuttles the two blues between "a" and "c" forever.
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "blue", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f, "red", "red"),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f));

            const int moves = 1000;
            for (int i = 0; i < moves; i++)
            {
                Assert.IsTrue(Move(session, i % 2 == 0 ? "a" : "c", i % 2 == 0 ? "c" : "a").Succeeded, $"Move {i} was rejected.");
                Assert.AreEqual(GameSessionState.Playing, session.State);
            }

            Assert.AreEqual(moves, session.History.Count);
            Assert.IsTrue(session.AcceptsInput);
        }

        // ---------------------------------------------------------------- input in terminal states

        [Test]
        public void InputIsBlockedOnceWon()
        {
            GameSession session = OneMoveFromWin();
            Move(session, "b", "a");

            AssertInputBlocked(session);
        }

        [Test]
        public void InputIsBlockedWithNoAvailableMoves()
        {
            GameSession session = OneMoveFromNoMoves();
            Move(session, "b", "c");

            AssertInputBlocked(session);
        }

        private static void AssertInputBlocked(GameSession session)
        {
            Assert.IsFalse(session.AcceptsInput);

            Bottle any = session.Board.Bottles[0];
            Assert.AreEqual(TapAction.Ignore, TapRules.Decide(session.AcceptsInput, false, null, any, _ => true));
            Assert.AreEqual(TapAction.Ignore, TapRules.Decide(session.AcceptsInput, false, any, session.Board.Bottles[1], _ => true));

            int historyBefore = session.History.Count;
            Assert.Throws<InvalidOperationException>(() => session.Execute(session.Board.Bottles[0], session.Board.Bottles[1]));
            Assert.AreEqual(historyBefore, session.History.Count);
        }

        // ---------------------------------------------------------------- result timing

        [Test]
        public void WinResult_WaitsForTheFinalLid()
        {
            GameSession session = OneMoveFromWin();
            List<GameSessionState> results = RecordResults(session);

            // The same order TransferController uses: transfer registered before the commit; the lid registered
            // before the transfer is released.
            session.BeginPresentation();                 // transfer animation
            Move(session, "b", "a");
            Assert.AreEqual(GameSessionState.Won, session.State, "The state changes on commit...");
            Assert.IsEmpty(results, "...but the result waits for the animations.");

            session.BeginPresentation();                 // final lid + spiral VFX
            session.EndPresentation();                   // last ball landed
            Assert.IsEmpty(results, "The lid is still closing.");

            session.EndPresentation();                   // lid settled
            CollectionAssert.AreEqual(new[] { GameSessionState.Won }, results);
        }

        [Test]
        public void WinResult_WaitsForEarlierLidsStillClosing()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("b", 2, 0.4f, 0.3f, "red"),
                TestLevels.Bottle("c", 2, 0.6f, 0.3f, "blue"),
                TestLevels.Bottle("d", 2, 0.8f, 0.3f, "blue"));
            List<GameSessionState> results = RecordResults(session);

            session.BeginPresentation();
            Move(session, "b", "a");                     // completes "a"
            session.BeginPresentation();                 // lid "a" (long)
            session.EndPresentation();

            session.BeginPresentation();
            Move(session, "d", "c");                     // completes "c", wins
            session.BeginPresentation();                 // lid "c"
            session.EndPresentation();

            session.EndPresentation();                   // lid "c" settles first
            Assert.IsEmpty(results);
            session.EndPresentation();                   // lid "a" settles
            CollectionAssert.AreEqual(new[] { GameSessionState.Won }, results);
        }

        [Test]
        public void NoMovesResult_WaitsForRunningAnimations()
        {
            GameSession session = OneMoveFromNoMoves();
            List<GameSessionState> results = RecordResults(session);

            session.BeginPresentation();
            Move(session, "b", "c");
            Assert.IsFalse(session.AcceptsInput);
            Assert.IsEmpty(results);

            session.EndPresentation();
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, results);
        }

        [Test]
        public void Result_IsRaisedOncePerAttempt()
        {
            GameSession session = OneMoveFromWin();
            List<GameSessionState> results = RecordResults(session);

            Move(session, "b", "a");
            session.BeginPresentation();
            session.EndPresentation();
            session.EndPresentation();                   // stray end must not go negative or re-raise
            session.ResetPresentation();

            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(session.IsPresentationIdle);
        }

        [Test]
        public void RejectedAndNonTerminalMoves_RaiseNoResult()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 3, 0.2f, 0.3f, "blue"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "green", "blue"),
                TestLevels.Bottle("c", 2, 0.8f, 0.3f, "green", "red"));
            List<GameSessionState> results = RecordResults(session);

            Assert.IsFalse(Move(session, "c", "a").Succeeded, "Colour mismatch.");
            Assert.IsTrue(Move(session, "a", "b").Succeeded);
            session.ResetPresentation();

            Assert.IsEmpty(results);
            Assert.AreEqual(GameSessionState.Playing, session.State);
        }

        [Test]
        public void LevelThatStartsSolved_PublishesWhenThePresentationIsReset()
        {
            GameSession session = Create(TestLevels.Bottle("a", 2, 0.5f, 0.3f, "red", "red"));
            List<GameSessionState> results = RecordResults(session);
            Assert.AreEqual(GameSessionState.Won, session.State);

            session.ResetPresentation();

            CollectionAssert.AreEqual(new[] { GameSessionState.Won }, results);
        }

        // ---------------------------------------------------------------- restart

        [Test]
        public void Restart_RestoresTheExactInitialBoard()
        {
            GameSession session = OneMoveFromNoMoves();
            BoardSnapshot initial = session.Board.CreateSnapshot();
            Bottle a = session.Board.GetBottle("a");
            Ball[] initialA = Enumerable.Range(0, a.Count).Select(a.GetBall).ToArray();

            Move(session, "b", "c");
            Assume.That(session.Board.CreateSnapshot().ContentEquals(initial), Is.False);

            session.Restart();

            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(initial));
            CollectionAssert.AreEqual(initialA, Enumerable.Range(0, a.Count).Select(a.GetBall).ToArray(),
                                      "The same ball instances return, so their views stay valid.");
        }

        [Test]
        public void Restart_RestoresCompletionStatesAndPlayability()
        {
            GameSession session = OneMoveFromWin();
            Bottle a = session.Board.GetBottle("a");
            Move(session, "b", "a");
            Assume.That(a.IsCompleted, Is.True);

            session.Restart();

            Assert.IsFalse(a.IsCompleted, "Completed by play, so not completed at the start.");
            Assert.IsTrue(session.Board.GetBottle("c").IsCompleted, "Completed in the level data, so still completed.");
            Assert.IsTrue(session.CanSelect(session.Board.GetBottle("b")));
            Assert.AreEqual(GameSessionState.Playing, session.State);
            Assert.IsTrue(session.AcceptsInput);
            Assert.IsTrue(Move(session, "b", "a").Succeeded, "The level can be finished again.");
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void Restart_ClearsHistory()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "blue", "blue"),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f),
                TestLevels.Bottle("c", 4, 0.8f, 0.3f, "red", "red"));
            Move(session, "a", "b");
            Move(session, "b", "a");
            Assume.That(session.History.Count, Is.EqualTo(2));

            session.Restart();

            Assert.AreEqual(0, session.History.Count);
            Assert.IsFalse(session.History.TryPop(out _));
        }

        [Test]
        public void Restart_FromATerminalState_AllowsANewResult()
        {
            GameSession session = OneMoveFromNoMoves();
            List<GameSessionState> results = RecordResults(session);

            session.BeginPresentation();
            Move(session, "b", "c");
            session.Restart();                           // mid-animation: the animation is cancelled, never ends
            session.ResetPresentation();

            Assert.IsEmpty(results, "Restarted before the dead end was presented.");
            Assert.IsTrue(session.IsPresentationIdle);

            Move(session, "b", "c");
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, results);
        }
    }
}
