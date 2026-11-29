using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Pressure Button rules in Core (<see cref="PressureButton"/>, <see cref="PressureButtonRule"/>): the capacity-1 button
    /// takes any color, never completes and must be empty to win; its controlled bottle is blocked both ways while the
    /// button is empty; only committed moves (and Undo / Restart) change that.
    /// </summary>
    public class PressureButtonTests
    {
        private Board board;
        private GameSession session;
        private PressureButton pair;

        // src = [blue, red, red] (4), other = [blue] (4), empty (4); button 'btn' (holding buttonBall) controls 'ctl' (4).
        private void Make(string buttonBall, params string[] controlled)
        {
            LevelData level = TestLevels.WithPressureButtons(TestLevels.Level(
                    TestLevels.Bottle("src", 4, 0.1f, 0.7f, "blue", "red", "red"),
                    TestLevels.Bottle("other", 4, 0.5f, 0.7f, "blue"),
                    TestLevels.Bottle("empty", 4, 0.9f, 0.7f)),
                TestLevels.Pressure("pair", "btn", "ctl", 0.5f, 0f, buttonBall, controlled));
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.Context));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
            pair = board.PressureButtons[0];
        }

        private Bottle B(string id) => board.GetBottle(id);
        private MoveResult Move(string from, string to) => session.Execute(B(from), B(to));

        [Test]
        public void Factory_BuildsTheButtonAndItsControlledBottle()
        {
            Make(null, "blue", "blue");

            Assert.AreEqual(1, board.PressureButtons.Count);
            Assert.AreSame(B("btn"), pair.Button);
            Assert.AreSame(B("ctl"), pair.Controlled);
            Assert.IsTrue(B("btn").IsPressureButton);
            Assert.AreEqual(PressureButton.ButtonCapacity, B("btn").Capacity);
            Assert.IsFalse(pair.IsPressed);
        }

        [Test]
        public void Button_AcceptsAnyColor_ButOnlyOneBall()
        {
            Make(null);
            Assert.IsTrue(Move("other", "btn").Succeeded, "Blue onto the empty button.");
            Assert.IsTrue(pair.IsPressed);
            Assert.AreEqual(TransferResult.DestinationFull, new MovePlanner(BoardFactory.CreateTransferRule(TestLevels.Level(), board)).Plan(B("src"), B("btn")).Result);

            Make(null);
            MoveResult red = Move("src", "btn");
            Assert.IsTrue(red.Succeeded, "Red too: no color is required.");
            Assert.AreEqual(1, red.MovedBalls.Count, "One ball of the red pair: the button holds exactly one.");
        }

        [Test]
        public void Button_NeverCompletes_AndMustBeEmptyToWin()
        {
            Make("red");
            Assert.IsTrue(B("btn").IsFull);
            Assert.IsFalse(B("btn").IsCompleted, "One ball is not a completed bottle.");
            Assert.IsFalse(B("btn").IsSolved);
            Assert.IsTrue(session.CanSelect(B("btn")), "Still playable: never locked by completion.");
        }

        [Test]
        public void EmptyButton_BlocksTheControlledBottle_BothWays_AndForSelection()
        {
            Make(null, "blue", "red");

            Assert.IsTrue(board.IsBlockedByButton(B("ctl")));
            Assert.IsFalse(session.CanSelect(B("ctl")), "Can't pick anything up.");
            var planner = new MovePlanner(BoardFactory.CreateTransferRule(TestLevels.Level(), board));
            Assert.AreEqual(TransferResult.ButtonNotPressed, planner.Plan(B("ctl"), B("empty")).Result);
            Assert.AreEqual(TransferResult.ButtonNotPressed, planner.Plan(B("src"), B("ctl")).Result);
            Assert.IsFalse(Move("src", "ctl").Succeeded);
            Assert.AreEqual(2, B("ctl").Count);
        }

        [Test]
        public void OccupiedButton_UnlocksTheControlledBottle_WithNormalRules()
        {
            Make("blue", "blue", "red");

            Assert.IsFalse(board.IsBlockedByButton(B("ctl")));
            Assert.IsTrue(session.CanSelect(B("ctl")));
            Assert.IsTrue(Move("ctl", "src").Succeeded, "Out: red onto red.");
            Assert.IsFalse(Move("other", "src").Succeeded, "Color rules still apply elsewhere.");
            Assert.IsTrue(Move("other", "ctl").Succeeded, "In: blue onto blue.");
            Assert.AreEqual(TransferResult.ColorMismatch, new MovePlanner(BoardFactory.CreateTransferRule(TestLevels.Level(), board)).Plan(B("src"), B("ctl")).Result,
                            "Red can't go onto blue in the controlled bottle either.");
        }

        [Test]
        public void ValidIncomingMove_Presses_ValidOutgoingMove_Releases()
        {
            Make(null, "blue");
            Assert.IsTrue(Move("src", "btn").Succeeded);
            Assert.IsTrue(pair.IsPressed);
            Assert.IsTrue(session.CanSelect(B("ctl")));

            Assert.IsTrue(Move("btn", "empty").Succeeded);
            Assert.IsFalse(pair.IsPressed);
            Assert.IsFalse(session.CanSelect(B("ctl")));
        }

        [Test]
        public void RejectedMovesAndSelection_NeverRelease()
        {
            Make("red", "blue");

            Assert.IsTrue(session.CanSelect(B("btn")), "Selecting is only a question; it changes nothing.");
            Assert.IsFalse(Move("btn", "other").Succeeded, "Red can't go onto blue: rejected.");
            Assert.IsTrue(pair.IsPressed, "Still pressed after a rejected move.");
            Assert.AreEqual(0, session.History.Count);
            Assert.IsTrue(session.CanSelect(B("ctl")));
        }

        [Test]
        public void ButtonBallIntoItsOwnBottle_IsAllowed_AndThenBlocksIt()
        {
            Make("blue", "blue");

            Assert.IsTrue(Move("btn", "ctl").Succeeded, "Allowed while pressed (the rule is checked before the move).");
            Assert.AreEqual(2, B("ctl").Count);
            Assert.IsTrue(board.IsBlockedByButton(B("ctl")), "Now the button is empty.");
        }

        [Test]
        public void CompletedBottle_StaysCompleted_AndLocked_WhenTheButtonIsReleased_OrPressedAgain()
        {
            Make("red", "blue", "blue", "blue");
            Assert.IsTrue(Move("other", "ctl").Succeeded);
            Assert.IsTrue(B("ctl").IsCompleted);

            Assert.IsTrue(Move("btn", "empty").Succeeded);
            Assert.IsTrue(B("ctl").IsCompleted, "Releasing never undoes a completion.");
            Assert.IsTrue(B("ctl").IsSolved);

            Assert.IsTrue(Move("empty", "btn").Succeeded, "Pressed again.");
            Assert.IsFalse(session.CanSelect(B("ctl")), "A completed bottle stays locked by the completion rule.");
        }

        [Test]
        public void TheLevelIsWonOnlyWithTheButtonEmpty()
        {
            LevelData level = TestLevels.WithPressureButtons(TestLevels.Level(TestLevels.Bottle("reds", 2, 0.1f, 0.7f, "red")),
                TestLevels.Pressure("pair", "btn", "ctl", 0.5f, 0f, "red"));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
            Assert.AreEqual(GameSessionState.Playing, session.State, "A ball on the button is not a solved board.");

            Assert.IsTrue(session.Execute(board.GetBottle("btn"), board.GetBottle("reds")).Succeeded);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void NoAvailableMoves_TreatsABlockedBottleAsUnavailable()
        {
            // reds is completed (locked); the controlled bottle's red could go onto the empty button, but it is blocked.
            LevelData level = TestLevels.WithPressureButtons(TestLevels.Level(TestLevels.Bottle("reds", 2, 0.1f, 0.7f, "red", "red")),
                TestLevels.Pressure("pair", "btn", "ctl", 0.5f, 0f, null, "blue", "red"));
            Board b = BoardFactory.Create(level);
            var s = new GameSession(b, BoardFactory.CreateTransferRule(level, b));

            Assert.AreEqual(GameSessionState.NoAvailableMoves, s.State);
        }

        [Test]
        public void Undo_RestoresTheButtonAndTheBlock()
        {
            Make(null, "blue");
            Move("src", "btn");
            Move("btn", "empty");
            Assume.That(board.IsBlockedByButton(B("ctl")));

            Assert.IsTrue(session.TryUndo(out List<BallRelocation> back));
            Assert.IsTrue(pair.IsPressed, "The ball is back on the button.");
            Assert.AreEqual("btn", back[0].ToBottleId);
            Assert.IsFalse(board.IsBlockedByButton(B("ctl")));

            Assert.IsTrue(session.TryUndo(out _));
            Assert.IsFalse(pair.IsPressed);
            Assert.IsTrue(board.IsBlockedByButton(B("ctl")));
        }

        [Test]
        public void Restart_RestoresTheJsonState()
        {
            Make(null, "blue", "red");
            BoardSnapshot initial = board.CreateSnapshot();
            Move("src", "btn");
            Move("ctl", "src");

            session.Restart();

            Assert.IsTrue(initial.ContentEquals(board.CreateSnapshot()));
            Assert.IsFalse(pair.IsPressed);
            Assert.IsTrue(board.IsBlockedByButton(B("ctl")));
        }

        [Test]
        public void Board_RejectsInvalidLinks()
        {
            Bottle btn = Bottle.CreatePressureButton("btn"), btn2 = Bottle.CreatePressureButton("btn2");
            var ctl = new Bottle("ctl", 4);
            var stranger = new Bottle("x", 4);

            Assert.Throws<System.ArgumentException>(() => new PressureButton("p", ctl, btn), "The button must be a button bottle.");
            Assert.Throws<System.ArgumentException>(() => new Board(new List<Bottle> { btn, ctl }, null,
                new[] { new PressureButton("p", btn, stranger) }), "Both bottles must be on the board.");
            Assert.Throws<System.ArgumentException>(() => new Board(new List<Bottle> { btn, btn2, ctl }, null,
                new[] { new PressureButton("p", btn, ctl), new PressureButton("q", btn2, ctl) }), "One button per controlled bottle.");
        }
    }
}
