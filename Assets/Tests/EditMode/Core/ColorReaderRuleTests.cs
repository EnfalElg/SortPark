using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// The Color Reader restriction (<see cref="ColorReaderRule"/>): an extra check on top of the classic rules,
    /// applied to the incoming group's color, through the normal planner / executor / session pipeline.
    /// </summary>
    public class ColorReaderRuleTests
    {
        private Board board;
        private ColorReaderRule rule;
        private MovePlanner planner;

        /// <summary>"src" (capacity 4) and a red-reading "reader" with the given contents, plus an empty normal "normal".</summary>
        private void Make(string[] src, string[] reader)
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("src", 4, 0.2f, 0.3f, src),
                TestLevels.Reader("reader", "red", 0.5f, 0.3f, reader),
                TestLevels.Bottle("normal", 4, 0.8f, 0.3f));
            board = BoardFactory.Create(level);
            rule = BoardFactory.CreateTransferRule(level);
            planner = new MovePlanner(rule);
        }

        private MovePlan Plan(string from, string to) => planner.Plan(board.GetBottle(from), board.GetBottle(to));

        [Test]
        public void MatchingColor_IsAccepted_WithTheWholeGroup()
        {
            Make(new[] { "blue", "red", "red" }, new string[0]);

            MovePlan plan = Plan("src", "reader");

            Assert.IsTrue(plan.IsAllowed);
            Assert.AreEqual(2, plan.MoveCount, "Normal group pouring: the whole top group.");
        }

        [Test]
        public void MatchingColor_IsLimitedByFreeSpace_LikeAnyBottle()
        {
            Make(new[] { "red", "red", "red" }, new[] { "red", "red" });

            MovePlan plan = Plan("src", "reader");

            Assert.IsTrue(plan.IsPartial);
            Assert.AreEqual(2, plan.MoveCount);
        }

        [Test]
        public void WrongColor_IsRejected_EvenIntoAnEmptyReader()
        {
            Make(new[] { "red", "blue" }, new string[0]);

            Assert.AreEqual(TransferResult.ColorReaderMismatch, Plan("src", "reader").Result);
            Assert.IsFalse(Plan("src", "reader").IsAllowed);
        }

        [Test]
        public void FullReader_RejectsEvenTheRequiredColor()
        {
            Make(new[] { "red" }, new[] { "blue", "red", "red", "red" });

            Assert.AreEqual(TransferResult.DestinationFull, Plan("src", "reader").Result);
        }

        [Test]
        public void CompletedReader_RejectsEvenTheRequiredColor()
        {
            Make(new[] { "red" }, new[] { "red", "red", "red", "red" });

            Assert.AreEqual(TransferResult.DestinationCompleted, Plan("src", "reader").Result);
        }

        [Test]
        public void ExistingStackingRule_StillApplies()
        {
            // The level put a blue ball in the reader; red may not land on blue, required color or not.
            Make(new[] { "red" }, new[] { "blue" });

            Assert.AreEqual(TransferResult.ColorMismatch, Plan("src", "reader").Result);
        }

        [Test]
        public void NormalBottles_AreUnaffected()
        {
            Make(new[] { "red", "blue" }, new string[0]);

            Assert.IsTrue(Plan("src", "normal").IsAllowed, "Blue into a normal bottle.");
        }

        [Test]
        public void Reader_IsNeverASource_EvenWithItsRequiredColorOnTop()
        {
            Make(new string[0], new[] { "red", "red" });
            Bottle reader = board.GetBottle("reader");

            Assert.IsFalse(rule.CanSelect(reader), "Can't be picked up.");
            Assert.IsFalse(planner.CanSelect(reader));
            Assert.AreEqual(TransferResult.SourceIsColorReader, Plan("reader", "src").Result, "Into a normal bottle.");
            Assert.AreEqual(TransferResult.SourceIsColorReader, Plan("reader", "normal").Result, "Into an empty bottle.");
            Assert.AreEqual(TransferResult.SameBottle, Plan("reader", "reader").Result);
        }

        [Test]
        public void Reader_CantPourIntoAnotherReader()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Reader("a", "red", 0.2f, 0.3f, "red"),
                TestLevels.Reader("b", "red", 0.8f, 0.3f));
            Board readers = BoardFactory.Create(level);
            var readerPlanner = new MovePlanner(BoardFactory.CreateTransferRule(level));

            Assert.AreEqual(TransferResult.SourceIsColorReader,
                            readerPlanner.Plan(readers.GetBottle("a"), readers.GetBottle("b")).Result);
        }

        [Test]
        public void Session_RefusesMovesOutOfAReader()
        {
            Make(new[] { "blue" }, new[] { "red" }); // src -> normal keeps the session playing
            var session = new GameSession(board, rule);

            Assert.IsFalse(session.CanSelect(board.GetBottle("reader")));
            MoveResult result = session.Execute(board.GetBottle("reader"), board.GetBottle("normal"));

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(1, board.GetBottle("reader").Count);
            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void NoAvailableMoves_NeverCountsAReaderAsASource()
        {
            // The reader's reds could go to the empty bottle classically; the blue bottle is completed (locked).
            LevelData level = TestLevels.Level(
                TestLevels.Reader("reader", "red", 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("done", 2, 0.5f, 0.3f, "blue", "blue"),
                TestLevels.Bottle("empty", 1, 0.8f, 0.3f));

            var session = new GameSession(BoardFactory.Create(level), BoardFactory.CreateTransferRule(level));
            var classic = new GameSession(BoardFactory.Create(level), new ClassicTransferRule());

            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            Assert.AreEqual(GameSessionState.Playing, classic.State, "Without the reader rule the reds could leave.");
        }

        [Test]
        public void Undo_TakesBallsBackOutOfAReader_ExactlyAsBefore()
        {
            Make(new[] { "blue", "red", "red" }, new[] { "red" });
            var session = new GameSession(board, rule);
            BoardSnapshot before = board.CreateSnapshot();

            Assert.IsTrue(session.Execute(board.GetBottle("src"), board.GetBottle("reader")).Succeeded);
            Assert.AreEqual(3, board.GetBottle("reader").Count);
            Assert.IsTrue(session.CanUndo, "Undo stays available after balls entered a reader.");

            Assert.IsTrue(session.TryUndo(out var relocations));

            Assert.AreEqual(2, relocations.Count);
            Assert.IsTrue(relocations.TrueForAll(r => r.FromBottleId == "reader" && r.ToBottleId == "src"));
            Assert.AreEqual(1, board.GetBottle("reader").Count);
            Assert.AreEqual(3, board.GetBottle("src").Count);
            Assert.IsTrue(board.CreateSnapshot().ContentEquals(before), "Exactly the previous board.");
            Assert.IsFalse(session.CanSelect(board.GetBottle("reader")), "Still input only afterwards.");
        }

        [Test]
        public void CompletingAReader_CompletesIt_AndWinsTheLevel()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("src", 4, 0.2f, 0.3f, "red", "red"),
                TestLevels.Reader("reader", "red", 0.8f, 0.3f, "red", "red"));
            Board readerBoard = BoardFactory.Create(level);
            var session = new GameSession(readerBoard, BoardFactory.CreateTransferRule(level));

            MoveResult result = session.Execute(readerBoard.GetBottle("src"), readerBoard.GetBottle("reader"));

            Assert.IsTrue(result.CompletedDestination);
            Assert.IsTrue(readerBoard.GetBottle("reader").IsCompleted);
            Assert.AreEqual(GameSessionState.Won, session.State);
            Assert.IsFalse(session.CanUndo, "Undo is never offered once won (unchanged rule).");
        }

        [Test]
        public void HiddenMysteryBall_IsNeverAccepted()
        {
            var reader = new ColorReader("reader", "red");

            Assert.IsTrue(reader.Accepts(new Ball(1, "red")));
            Assert.IsFalse(reader.Accepts(new Ball(2, "red", isMystery: true)), "A hidden ball shows no color.");
            Assert.IsFalse(reader.Accepts(new Ball(3, "blue")));
            Assert.IsFalse(reader.Accepts(null));
        }

        [Test]
        public void Session_RejectsAWrongColorMove_WithoutRecordingIt()
        {
            Make(new[] { "red", "blue" }, new string[0]);
            var session = new GameSession(board, rule);

            MoveResult result = session.Execute(board.GetBottle("src"), board.GetBottle("reader"));

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(TransferResult.ColorReaderMismatch, result.Plan.Result);
            Assert.AreEqual(0, board.GetBottle("reader").Count);
            Assert.AreEqual(2, board.GetBottle("src").Count);
            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void NoAvailableMoves_CountsTheReaderRestriction()
        {
            // The only free space is a red reader, and every top ball is blue.
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 2, 0.5f, 0.3f, "red", "blue"),
                TestLevels.Reader("reader", "red", 0.8f, 0.3f));

            var session = new GameSession(BoardFactory.Create(level), BoardFactory.CreateTransferRule(level));
            var classic = new GameSession(BoardFactory.Create(level), new ClassicTransferRule());

            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
            Assert.AreEqual(GameSessionState.Playing, classic.State, "Without the reader rule blue could go there.");
        }

        [Test]
        public void Rule_FindsReadersByBottle()
        {
            var red = new ColorReader("r", "red");
            var blue = new ColorReader("b", "blue");
            var readers = new ColorReaderRule(new ClassicTransferRule(), new List<ColorReader> { red, blue });

            Assert.IsTrue(readers.TryGetReader(new Bottle("b", 4), out ColorReader found));
            Assert.AreSame(blue, found);
            Assert.IsFalse(readers.TryGetReader(new Bottle("other", 4), out _));
            Assert.Throws<System.ArgumentException>(() =>
                new ColorReaderRule(new ClassicTransferRule(), new[] { red, new ColorReader("r", "blue") }));
        }
    }
}
