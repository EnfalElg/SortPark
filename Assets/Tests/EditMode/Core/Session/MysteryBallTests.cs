using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Mystery Ball rules in the model: hidden state, reveal on exposure, groups, completion, undo, restart.</summary>
    public class MysteryBallTests
    {
        private static readonly ClassicTransferRule Rule = new ClassicTransferRule();

        private static GameSession Create(params BottleData[] bottles) => new GameSession(BoardFactory.Create(TestLevels.Level(bottles)), Rule);

        private static MoveResult Move(GameSession session, string from, string to) =>
            session.Execute(session.Board.GetBottle(from), session.Board.GetBottle(to));

        private static Ball BallAt(GameSession session, string bottle, int slot) => session.Board.GetBottle(bottle).GetBall(slot);

        /// <summary>left = [blue, ?red, red, red]; right = [red, ?blue, ?blue, blue] (stacked); two empty helpers.</summary>
        private static GameSession MysteryLevel() => Create(
            TestLevels.Bottle("left", 4, 0.125f, 0.3f, "blue", "?red", "red", "red"),
            TestLevels.Bottle("right", 4, 0.375f, 0.3f, "red", "?blue", "?blue", "blue"),
            TestLevels.Bottle("helper_a", 4, 0.625f, 0.3f),
            TestLevels.Bottle("helper_b", 4, 0.875f, 0.3f));

        // ---------------------------------------------------------------- hidden state

        [Test]
        public void PredeterminedColor_NeverChanges()
        {
            GameSession session = MysteryLevel();
            Ball mystery = BallAt(session, "left", 1);
            Assume.That(mystery.IsHidden, Is.True);

            Assert.AreEqual("red", mystery.ColorId);
            Move(session, "left", "helper_a");
            Assert.IsFalse(mystery.IsHidden);
            Assert.AreEqual("red", mystery.ColorId);
            session.TryUndo(out _);
            Assert.IsTrue(mystery.IsHidden);
            Assert.AreEqual("red", mystery.ColorId);
        }

        [Test]
        public void HiddenTopBall_CannotBeSelectedOrTransferred()
        {
            // Not reachable from a validated level (accessible tops are revealed); the rules still refuse it.
            Board board = BoardFactory.Create(TestLevels.Level(
                TestLevels.Bottle("a", 4, 0.3f, 0.3f, "blue", "?red"),
                TestLevels.Bottle("b", 4, 0.7f, 0.3f)));
            var planner = new MovePlanner(Rule);
            var executor = new MoveExecutor(board, planner, new MoveHistory());
            Bottle a = board.GetBottle("a");

            Assert.IsFalse(planner.CanSelect(a));
            MoveResult result = executor.Execute(a, board.GetBottle("b"));
            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(TransferResult.SourceHidden, result.Plan.Result);
            Assert.AreEqual(2, a.Count);
        }

        [Test]
        public void HiddenBall_InterruptsSameColorGroups_EvenWhenItsRealColorMatches()
        {
            GameSession session = MysteryLevel();

            Assert.AreEqual(2, MovePlanner.CountTopGroup(session.Board.GetBottle("left")), "The hidden red stops the red group.");
            Assert.AreEqual(1, MovePlanner.CountTopGroup(session.Board.GetBottle("right")));
            Assert.IsFalse(BallAt(session, "left", 1).HasSameColor(BallAt(session, "left", 2)));
        }

        [Test]
        public void SessionStart_RevealsAMysteryBallThatIsAlreadyOnTop()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 4, 0.3f, 0.3f, "blue", "?red"),
                TestLevels.Bottle("b", 4, 0.7f, 0.3f));

            Assert.IsFalse(BallAt(session, "a", 1).IsHidden, "Safety net for unvalidated data.");
            Assert.IsTrue(BallAt(session, "a", 1).IsMystery);
        }

        // ---------------------------------------------------------------- reveal

        [Test]
        public void ExposingMove_RevealsTheNewTop_WithoutAnExtraMove_AndItDoesNotJoin()
        {
            GameSession session = MysteryLevel();
            Ball mystery = BallAt(session, "left", 1);

            MoveResult result = Move(session, "left", "helper_a");

            Assert.AreEqual(2, result.MovedBalls.Count, "Only the two revealed reds above it move.");
            CollectionAssert.AreEqual(new[] { mystery }, result.RevealedBalls);
            Assert.IsFalse(mystery.IsHidden);
            Assert.AreSame(mystery, session.Board.GetBottle("left").Top, "It stays where it was.");
            Assert.AreEqual(2, session.Board.GetBottle("helper_a").Count);
            Assert.AreEqual(1, session.History.Count, "The reveal is part of the move, not a move of its own.");
        }

        [Test]
        public void RevealedBall_FollowsNormalRulesAfterwards()
        {
            GameSession session = MysteryLevel();
            Move(session, "left", "helper_a");

            Assert.IsTrue(session.CanSelect(session.Board.GetBottle("left")));
            Assert.AreEqual(1, MovePlanner.CountTopGroup(session.Board.GetBottle("left")));
            Assert.IsFalse(Move(session, "left", "right").Succeeded, "Red onto blue is still a color mismatch.");
            Assert.IsTrue(Move(session, "left", "helper_a").Succeeded, "Red onto red.");
            Assert.AreEqual(3, session.Board.GetBottle("helper_a").Count);
        }

        [Test]
        public void StackedMysteryBalls_RevealOneAtATime()
        {
            GameSession session = MysteryLevel();
            Ball lower = BallAt(session, "right", 1);
            Ball upper = BallAt(session, "right", 2);

            MoveResult first = Move(session, "right", "helper_b");
            CollectionAssert.AreEqual(new[] { upper }, first.RevealedBalls);
            Assert.IsTrue(lower.IsHidden, "A Mystery Ball under another ball stays hidden.");

            MoveResult second = Move(session, "right", "helper_b");
            Assert.AreEqual(1, second.MovedBalls.Count, "The hidden blue below doesn't join the revealed one.");
            CollectionAssert.AreEqual(new[] { lower }, second.RevealedBalls);
            Assert.IsFalse(lower.IsHidden);
        }

        [Test]
        public void MovesThatExposeNothing_RevealNothing()
        {
            GameSession session = MysteryLevel();
            Move(session, "left", "helper_a");

            MoveResult result = Move(session, "helper_a", "helper_b");
            Assert.IsEmpty(result.RevealedBalls);
        }

        // ---------------------------------------------------------------- undo / restart / snapshots

        [Test]
        public void Undo_HidesTheBallAgain()
        {
            GameSession session = MysteryLevel();
            BoardSnapshot start = session.Board.CreateSnapshot();
            Move(session, "right", "helper_b");
            Move(session, "right", "helper_b");

            Assert.IsTrue(session.TryUndo(out _));
            Assert.IsTrue(BallAt(session, "right", 1).IsHidden);
            Assert.IsFalse(BallAt(session, "right", 2).IsHidden);

            Assert.IsTrue(session.TryUndo(out _));
            Assert.IsTrue(BallAt(session, "right", 2).IsHidden);
            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(start));
        }

        [Test]
        public void Restart_RestoresTheInitialHiddenStates()
        {
            GameSession session = MysteryLevel();
            Ball[] mysteries = session.Board.Bottles.SelectMany(b => Enumerable.Range(0, b.Count).Select(b.GetBall)).Where(b => b.IsMystery).ToArray();
            Move(session, "left", "helper_a");
            Move(session, "right", "helper_b");
            Move(session, "right", "helper_b");
            Assume.That(mysteries.Count(b => !b.IsHidden), Is.EqualTo(3));

            session.Restart();

            Assert.IsTrue(mysteries.All(b => b.IsHidden));
            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void Snapshots_CaptureTheHiddenState()
        {
            GameSession session = MysteryLevel();
            BoardSnapshot hidden = session.Board.CreateSnapshot();
            Ball mystery = BallAt(session, "left", 1);
            Move(session, "left", "helper_a");
            Move(session, "helper_a", "left");                    // same ball order as at the start, but revealed

            BoardSnapshot revealed = session.Board.CreateSnapshot();
            CollectionAssert.AreEqual(hidden.GetBallIds("left"), revealed.GetBallIds("left"));
            Assert.IsFalse(revealed.ContentEquals(hidden), "Same order, different reveal state.");
            Assert.IsTrue(hidden.IsHidden(mystery.Id));
            Assert.IsFalse(revealed.IsHidden(mystery.Id));

            session.Board.Restore(hidden);
            Assert.IsTrue(mystery.IsHidden);
        }

        // ---------------------------------------------------------------- completion and results

        [Test]
        public void FullBottleWithAHiddenBall_IsNotCompleted_UntilRevealed()
        {
            GameSession session = Create(
                TestLevels.Bottle("target", 4, 0.3f, 0.3f, "?red", "red", "red", "red"),
                TestLevels.Bottle("helper", 4, 0.7f, 0.3f));
            Bottle target = session.Board.GetBottle("target");

            Assert.IsTrue(target.IsFull);
            Assert.IsFalse(target.IsCompleted, "A hidden ball never completes a bottle.");
            Assert.IsFalse(session.Board.IsSolved);
            Assert.AreEqual(GameSessionState.Playing, session.State, "Still selectable: the reds can move off.");

            Move(session, "target", "helper");                      // reveals the red at the bottom
            MoveResult back = Move(session, "helper", "target");

            Assert.IsTrue(back.CompletedDestination);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void DeadEndWithHiddenBalls_IsNoAvailableMoves_NotAWin()
        {
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.3f, 0.3f, "?red", "blue"),
                TestLevels.Bottle("b", 2, 0.7f, 0.3f, "?blue", "red"));

            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            Assert.IsFalse(session.Board.IsSolved);
        }

        [Test]
        public void ResultWaitsForTheRevealAnimation()
        {
            // Moving the blue off completes "b" and reveals the red in "a": a dead end, reported only after the reveal.
            GameSession session = Create(
                TestLevels.Bottle("a", 2, 0.3f, 0.3f, "?red", "blue"),
                TestLevels.Bottle("b", 2, 0.7f, 0.3f, "blue"));
            var results = new List<GameSessionState>();
            session.ResultReady += results.Add;

            session.BeginPresentation();                            // transfer (TransferController order)
            MoveResult move = Move(session, "a", "b");
            Assert.AreEqual(1, move.RevealedBalls.Count);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            session.BeginPresentation();                            // reveal starts when the transfer lands
            session.EndPresentation();
            Assert.IsEmpty(results, "Still revealing.");

            session.EndPresentation();                              // reveal done
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, results);
        }

        // ---------------------------------------------------------------- validation

        [Test]
        public void Validator_RejectsAMysteryBallOnTop_AndAcceptsItBelow()
        {
            List<string> onTop = LevelValidator.Validate(TestLevels.Level(
                TestLevels.Bottle("a", 4, 0.5f, 0.3f, "blue", "?red")), TestLevels.Context);
            List<string> below = LevelValidator.Validate(TestLevels.Level(
                TestLevels.Bottle("a", 4, 0.5f, 0.3f, "?red", "blue")), TestLevels.Context);

            Assert.AreEqual(1, onTop.Count);
            StringAssert.Contains("Mystery Ball", onTop[0]);
            CollectionAssert.IsEmpty(below);
        }

        [Test]
        public void Validator_RejectsAMysteryBallWithAnUnknownOrMissingColor()
        {
            var level = TestLevels.Level(TestLevels.Bottle("a", 4, 0.5f, 0.3f, "?purple", "blue"));
            level.bottles[0].balls = level.bottles[0].balls.Append(new BallData { color = "", mystery = true }).Prepend(new BallData { color = "red" }).ToArray();

            List<string> errors = LevelValidator.Validate(level, TestLevels.Context);

            Assert.IsTrue(errors.Any(e => e.Contains("unknown color 'purple'")));
            Assert.IsTrue(errors.Any(e => e.Contains("color is required")));
        }
    }
}
