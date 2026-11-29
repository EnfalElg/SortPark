using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Loss detection end to end on the model: levels parsed from JSON, the board and the full rule chain built exactly as
    /// the game builds them (<see cref="BoardFactory"/>), played through <see cref="GameSession"/>. "Lost" means no legal
    /// move is left on an unsolved board; it is not a solver, so a board with only pointless moves left is still playing.
    /// </summary>
    public class LossDetectionTests
    {
        // ------------------------------------------------------------ helpers

        private static string Balls(params string[] colors) =>
            "[" + string.Join(",", colors.Select(c => c.StartsWith("{") ? c : "{\"color\":\"" + c + "\"}")) + "]";

        private static string B(string id, int capacity, params string[] colors) =>
            "{\"id\":\"" + id + "\",\"capacity\":" + capacity + ",\"position\":[0.5,0.5],\"balls\":" + Balls(colors) + "}";

        private static string Hidden(string color) => "{\"color\":\"" + color + "\",\"mystery\":true}";

        private sealed class Game
        {
            public GameSession Session;
            public readonly List<GameSessionState> Results = new List<GameSessionState>();
            public Bottle this[string id] => Session.Board.Bottles.Single(b => b.Id == id);

            // A move as the game plays it: the animation is registered first and ends after the commit.
            public MoveResult Move(string from, string to)
            {
                Session.BeginPresentation();
                MoveResult result = Session.Execute(this[from], this[to]);
                Session.EndPresentation();
                return result;
            }
        }

        private static Game Play(string bottles, string extra = "")
        {
            string json = "{\"schemaVersion\":1,\"id\":\"loss\",\"bottles\":[" + bottles + "]" + extra + "}";
            Assert.IsTrue(LevelJsonLoader.TryParse(json, out LevelData level, out string error), error);
            Board board = BoardFactory.Create(level);
            var game = new Game { Session = new GameSession(board, BoardFactory.CreateTransferRule(level, board)) };
            game.Session.ResultReady += game.Results.Add;
            game.Session.ResetPresentation(); // as the controller does once the level is shown
            return game;
        }

        // ------------------------------------------------------------ A. no valid moves

        [Test]
        public void A_NoLegalMove_OnAnUnsolvedBoard_IsALoss_ReportedOnce()
        {
            Game game = Play(B("a", 2, "red", "blue") + "," + B("b", 2, "blue", "red"));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State);
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, game.Results);
            game.Session.ResetPresentation();
            game.Session.EndPresentation();
            Assert.AreEqual(1, game.Results.Count, "One report per attempt (the panel opens once).");
            Assert.IsFalse(game.Session.AcceptsInput);
        }

        [Test]
        public void A_TheMoveThatLeavesNoMove_IsALoss()
        {
            // left -> middle, then nothing fits anywhere (the Out of Moves PlayMode level).
            Game game = Play(B("left", 2, "red", "blue") + "," + B("middle", 4, "red", "red", "blue") + "," + B("right", 2, "red", "blue"));
            Assert.AreEqual(GameSessionState.Playing, game.Session.State);
            Assert.IsTrue(game.Move("left", "middle").Succeeded);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State);
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, game.Results);
        }

        // ------------------------------------------------------------ B. valid moves left

        [Test]
        public void B_OneLegalMove_IsNotALoss()
        {
            Game game = Play(B("a", 2, "red", "blue") + "," + B("b", 3, "green", "blue"));
            Assert.AreEqual(GameSessionState.Playing, game.Session.State);
            CollectionAssert.IsEmpty(game.Results);
        }

        [Test]
        public void G_RepeatedReversibleMoves_AreNeverALoss_EvenWhenTheLevelCanNoLongerBeWon()
        {
            // Only two reds exist, so no capacity-3 bottle can ever be completed: the level can't be won, but the reds can
            // go back and forth forever. A legal move exists, so this is not a loss (detecting it would need a solver).
            Game game = Play(B("a", 3, "red") + "," + B("b", 3, "red") + "," + B("c", 2, "green", "blue") + "," + B("d", 2, "blue", "green"));
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(game.Move(i % 2 == 0 ? "a" : "b", i % 2 == 0 ? "b" : "a").Succeeded, $"move {i}");
                Assert.AreEqual(GameSessionState.Playing, game.Session.State, $"move {i}");
            }
            CollectionAssert.IsEmpty(game.Results, "Repeating moves never ends the level.");
        }

        // ------------------------------------------------------------ C. winning takes priority

        [Test]
        public void C_ASolvedBoard_IsAWin_NotALoss_ThoughNoMoveIsLeft()
        {
            Game game = Play(B("a", 2, "red", "red") + "," + B("b", 2, "blue", "blue") + "," + B("c", 3));
            Assert.AreEqual(GameSessionState.Won, game.Session.State);
            CollectionAssert.AreEqual(new[] { GameSessionState.Won }, game.Results);
        }

        [Test]
        public void C_TheFinalMove_Wins()
        {
            Game game = Play(B("a", 2, "red") + "," + B("b", 2, "red") + "," + B("c", 2, "blue", "blue"));
            Assert.IsTrue(game.Move("a", "b").Succeeded);
            Assert.AreEqual(GameSessionState.Won, game.Session.State);
            CollectionAssert.AreEqual(new[] { GameSessionState.Won }, game.Results);
        }

        // ------------------------------------------------------------ D. blockers follow their real rules

        [Test]
        public void D_LockedCabinet_ItsRoomCantBeUsed_SoTheBoardIsLost()
        {
            string full = B("a", 2, "red", "blue") + "," + B("b", 2, "blue", "red");
            const string cabinet = ",\"cabinets\":[{\"id\":\"cab\",\"lockVariant\":\"red\",\"position\":[0.5,0.0]," +
                                   "\"bottles\":[{\"id\":\"inside\",\"capacity\":4,\"balls\":[]}]}]";
            Game locked = Play(full, cabinet);
            Assert.IsTrue(locked.Session.Board.IsLocked(locked["inside"]));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, locked.Session.State, "The only room is in a locked cabinet.");
            Assert.AreEqual(GameSessionState.Playing, Play(full + "," + B("inside", 4)).Session.State, "The same room outside a cabinet is a move.");
        }

        [Test]
        public void D_LockedCabinet_TheMoveThatFreesItsKey_OpensItBeforeTheCheck()
        {
            // Moving the red off the key exposes it: the key is used and the cabinet opens as part of that move, so its
            // bottle is already usable when the move is evaluated.
            string key = "{\"type\":\"keyBall\",\"keyVariant\":\"red\",\"targetCabinetId\":\"cab\"}";
            Game game = Play(B("k", 2, key, "red") + "," + B("x", 2, "red") + "," + B("y", 2, "green", "blue"),
                             ",\"cabinets\":[{\"id\":\"cab\",\"lockVariant\":\"red\",\"position\":[0.5,0.0]," +
                             "\"bottles\":[{\"id\":\"inside\",\"capacity\":4,\"balls\":[{\"color\":\"blue\"}]}]}]");
            Assert.IsTrue(game.Move("k", "x").Succeeded);
            Assert.IsFalse(game.Session.Board.IsLocked(game["inside"]), "The key opened the cabinet.");
            Assert.AreEqual(GameSessionState.Playing, game.Session.State, "y -> inside (blue on blue) is now a move.");
        }

        [Test]
        public void D_Curtain_ACoveredBottle_IsNoMove_UntilItsColourIsCompleted()
        {
            string full = B("a", 2, "red", "blue") + "," + B("b", 2, "blue", "red");
            string curtain = "{\"id\":\"c\",\"type\":\"curtainBottle\",\"curtainColor\":\"green\",\"capacity\":4,\"position\":[0.5,0.1],\"balls\":[]}";
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Play(full + "," + curtain).Session.State, "Covered: nothing may enter it.");
            Game open = Play(full + "," + curtain + "," + B("g", 4, "green", "green", "green", "green"));
            Assert.IsFalse(open.Session.Board.IsCovered(open["c"]), "A completed green opens the green curtain at the start.");
            Assert.AreEqual(GameSessionState.Playing, open.Session.State);
        }

        [Test]
        public void D_ColorReader_OnlyItsColourGoesIn_AndItIsNeverASource()
        {
            string full = B("a", 2, "red", "blue") + "," + B("b", 2, "blue", "red");
            string Reader(string color, params string[] balls) =>
                "{\"id\":\"r\",\"type\":\"colorReader\",\"requiredColor\":\"" + color + "\",\"capacity\":4,\"position\":[0.5,0.1],\"balls\":" + Balls(balls) + "}";
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Play(full + "," + Reader("green")).Session.State, "No top is green.");
            Assert.AreEqual(GameSessionState.Playing, Play(full + "," + Reader("blue")).Session.State, "Blue tops may go in.");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Play(Reader("red", "red", "red") + "," + B("e", 4)).Session.State,
                            "Its reds can't be taken out, even into an empty bottle.");
        }

        [Test]
        public void D_MagazineBottle_IsSourceOnly_AndMustBeEmptiedToWin()
        {
            string full = B("a", 2, "red", "blue") + "," + B("b", 2, "blue", "red");
            const string magazine = "{\"id\":\"m\",\"type\":\"magazineBottle\",\"position\":[0.5,0.0],\"visibleBall\":\"red\",\"reserveBalls\":[\"blue\"]}";
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Play(full + "," + magazine).Session.State, "Nothing can go into a magazine.");
            Assert.AreEqual(GameSessionState.Playing, Play(full + "," + magazine + "," + B("e", 2)).Session.State, "Its ball can come out.");
            Game done = Play(B("r", 2, "red", "red") + "," + magazine);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, done.Session.State, "Not won while the magazine still holds balls.");
        }

        [Test]
        public void D_PressureButton_TheControlledBottleOnlyCountsWhilePressed_AndTheButtonMustBeEmptyToWin()
        {
            string Pair(string buttonBalls, params string[] controlled) =>
                ",\"pressureButtons\":[{\"id\":\"p\",\"position\":[0.5,0.3],\"button\":{\"id\":\"btn\",\"balls\":" + buttonBalls + "}," +
                "\"controlledBottle\":{\"id\":\"ctl\",\"capacity\":4,\"balls\":" + Balls(controlled) + "}}]";
            Game released = Play(B("e", 2), Pair("[]", "red", "blue"));
            Assert.IsTrue(released.Session.Board.IsBlockedByButton(released["ctl"]));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, released.Session.State, "Its balls can't leave while the button is up.");
            Game pressed = Play(B("e", 2), Pair(Balls("green"), "red", "blue"));
            Assert.AreEqual(GameSessionState.Playing, pressed.Session.State, "Pressed: its top can move.");
            Game stuck = Play(B("a", 2, "red", "blue") + "," + B("b", 2, "blue", "red"), Pair(Balls("green"), "green", "green", "green", "green"));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, stuck.Session.State, "A ball left on the button is not a win.");
        }

        [Test]
        public void D_MysteryBall_TheBallAMoveReveals_IsWhatTheNextCheckSees()
        {
            // Under the red is a hidden blue: after the red leaves, the blue shows, and nothing takes a blue.
            Game lost = Play(B("a", 2, Hidden("blue"), "red") + "," + B("b", 4, "red", "red", "red"));
            Assert.AreEqual(GameSessionState.Playing, lost.Session.State);
            Assert.IsTrue(lost.Move("a", "b").Succeeded);
            Assert.IsFalse(lost["a"].Top.IsHidden, "Revealed by the move.");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, lost.Session.State);

            Game playing = Play(B("a", 2, Hidden("blue"), "red") + "," + B("b", 4, "red", "red", "red") + "," + B("c", 2, "blue"));
            Assert.IsTrue(playing.Move("a", "b").Succeeded);
            Assert.AreEqual(GameSessionState.Playing, playing.Session.State, "The revealed blue can join c.");
        }

        // ------------------------------------------------------------ E. animations

        [Test]
        public void E_TheLossIsReportedOnlyAfterEveryAnimationOfTheLastMove()
        {
            Game game = Play(B("left", 2, "red", "blue") + "," + B("middle", 4, "red", "red", "blue") + "," + B("right", 2, "red", "blue"));
            game.Session.BeginPresentation(); // the pour
            Assert.IsTrue(game.Session.Execute(game["left"], game["middle"]).Succeeded);
            game.Session.BeginPresentation(); // e.g. a lid or a reveal started by the move
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State, "Known at once...");
            CollectionAssert.IsEmpty(game.Results, "...but not shown during the pour.");
            game.Session.EndPresentation();
            CollectionAssert.IsEmpty(game.Results, "Still one animation running.");
            game.Session.EndPresentation();
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves }, game.Results, "Shown once everything has landed.");
        }

        [Test]
        public void E_ALegalMoveInProgress_NeverReportsAResult()
        {
            Game game = Play(B("a", 3, "red") + "," + B("b", 3, "red") + "," + B("c", 2, "green", "blue"));
            game.Session.BeginPresentation();
            Assert.IsTrue(game.Session.Execute(game["a"], game["b"]).Succeeded);
            game.Session.EndPresentation();
            CollectionAssert.IsEmpty(game.Results);
        }

        // ------------------------------------------------------------ F. undo, extra bottle, shuffle, restart

        [Test]
        public void F_Undo_IsUnavailableOnceLost_AndChangesNothing()
        {
            Game game = Play(B("left", 2, "red", "blue") + "," + B("middle", 4, "red", "red", "blue") + "," + B("right", 2, "red", "blue"));
            game.Move("left", "middle");
            Assert.IsFalse(game.Session.CanUndo);
            Assert.IsFalse(game.Session.TryUndo(out _));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State);
            Assert.AreEqual(1, game.Results.Count);
        }

        [Test]
        public void F_ExtraBottle_ResumesALostLevel_AndALaterDeadEndIsReportedAgain()
        {
            Game game = Play(B("a", 2, "red", "blue") + "," + B("b", 2, "red", "blue"));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State);
            game.Session.BeginPresentation();
            game.Session.AddBottle(new Bottle("extra", 1));
            game.Session.EndPresentation();
            Assert.AreEqual(GameSessionState.Playing, game.Session.State, "Continue: the new bottle is a move.");
            Assert.IsTrue(game.Move("a", "extra").Succeeded);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State, "Full again: lost again.");
            CollectionAssert.AreEqual(new[] { GameSessionState.NoAvailableMoves, GameSessionState.NoAvailableMoves }, game.Results);
        }

        [Test]
        public void F_Shuffle_FromALoss_ReEvaluates_AndReportsAgainIfStillLost()
        {
            Game game = Play(B("a", 2, "red", "blue") + "," + B("b", 2, "green", "red"));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State);
            Assert.IsTrue(game.Session.CanShuffle);
            game.Session.BeginPresentation();
            Assert.IsTrue(game.Session.Shuffle(game["a"], new System.Random(1)).Succeeded); // a: blue, red -> top red
            game.Session.EndPresentation();
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State, "Both bottles are full: still no move.");
            Assert.AreEqual(2, game.Results.Count, "The loss is presented again after the shuffle.");
        }

        [Test]
        public void F_Restart_FromALoss_PlaysAgain_AndTheNextLossIsReported()
        {
            Game game = Play(B("left", 2, "red", "blue") + "," + B("middle", 4, "red", "red", "blue") + "," + B("right", 2, "red", "blue"));
            game.Move("left", "middle");
            game.Session.Restart();
            game.Session.ResetPresentation();
            Assert.AreEqual(GameSessionState.Playing, game.Session.State);
            game.Move("right", "middle");
            Assert.AreEqual(GameSessionState.NoAvailableMoves, game.Session.State);
            Assert.AreEqual(2, game.Results.Count);
        }
    }
}
