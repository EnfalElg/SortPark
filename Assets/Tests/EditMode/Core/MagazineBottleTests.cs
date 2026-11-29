using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Magazine Bottle rules in Core (<see cref="Magazine"/>): one visible ball, source only, fixed hidden reserve order,
    /// the counter, exhaustion, and how Undo, Restart, win / no-moves detection and ball identity treat the reserve.
    /// </summary>
    public class MagazineBottleTests
    {
        private Board board;
        private GameSession session;

        // "mag" shows red over [blue, red, blue]; "jar" (4) holds a red, "empty" (4) and "full" (2, two greens) helpers.
        private void Make() => Make("red", "blue", "red", "blue");

        private void Make(string visible, params string[] reserve)
        {
            LevelData level = TestLevels.Level(
                TestLevels.Magazine("mag", 0.5f, 0f, visible, reserve),
                TestLevels.Bottle("jar", 4, 0.1f, 0.6f, "red"),
                TestLevels.Bottle("empty", 4, 0.5f, 0.6f),
                TestLevels.Bottle("full", 2, 0.9f, 0.6f, "green", "green"));
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.MagazineContext));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
        }

        private Bottle B(string id) => board.GetBottle(id);
        private Magazine Mag => B("mag").Magazine;
        private MoveResult Move(string from, string to) => session.Execute(B(from), B(to));
        private static string[] Colors(Bottle bottle) => Enumerable.Range(0, bottle.Count).Select(i => bottle.GetBall(i).ColorId).ToArray();
        private string[] ReserveColors() => Enumerable.Range(0, Mag.ReserveCount).Select(i => Mag.GetReserveBall(i).ColorId).ToArray();

        // ------------------------------------------------------------ representation

        [Test]
        public void Factory_BuildsTheVisibleBallOnTop_AndTheReserveInReleaseOrderBelowIt()
        {
            Make();

            Assert.IsTrue(B("mag").IsMagazine);
            Assert.AreEqual("red", Mag.VisibleBall.ColorId);
            Assert.AreSame(B("mag").Top, Mag.VisibleBall);
            CollectionAssert.AreEqual(new[] { "blue", "red", "blue" }, ReserveColors());
            Assert.AreEqual(3, Mag.ReserveCount, "The counter is the reserve, without the visible ball.");
            Assert.AreEqual(4, B("mag").Capacity, "Capacity follows from the sequence; nobody writes it.");
            Assert.AreEqual(1, Magazine.VisibleCapacity);
        }

        [Test]
        public void BallIds_FollowFileOrder_VisibleThenReserve_WithoutDuplicates()
        {
            Make();

            Assert.AreEqual(1, Mag.VisibleBall.Id);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Enumerable.Range(0, 3).Select(i => Mag.GetReserveBall(i).Id).ToArray());
            int[] all = board.Bottles.SelectMany(b => Enumerable.Range(0, b.Count).Select(i => b.GetBall(i).Id)).ToArray();
            CollectionAssert.AllItemsAreUnique(all);
            Assert.AreEqual(7, board.BallCount, "4 magazine balls + 3 others.");
        }

        [Test]
        public void SameLevel_AlwaysBuildsTheSameSequence_NoRandomization()
        {
            Make("red", "blue", "blue", "red", "green", "red");
            string[] first = ReserveColors();
            int[] firstIds = Enumerable.Range(0, Mag.ReserveCount).Select(i => Mag.GetReserveBall(i).Id).ToArray();

            for (int run = 0; run < 5; run++)
            {
                Make("red", "blue", "blue", "red", "green", "red");
                CollectionAssert.AreEqual(first, ReserveColors());
                CollectionAssert.AreEqual(firstIds, Enumerable.Range(0, Mag.ReserveCount).Select(i => Mag.GetReserveBall(i).Id).ToArray());
            }
            CollectionAssert.AreEqual(new[] { "blue", "blue", "red", "green", "red" }, first, "Exactly the JSON order.");
        }

        // ------------------------------------------------------------ one visible ball

        [Test]
        public void OnlyTheVisibleBallMoves_EvenWhenTheNextReserveBallHasTheSameColor()
        {
            Make("red", "red", "blue", "red");
            Assume.That(MovePlanner.CountTopGroup(B("mag")), Is.EqualTo(1));

            MoveResult result = Move("mag", "empty");

            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(1, result.MovedBalls.Count, "One ball per action.");
            Assert.AreEqual(1, result.Plan.GroupSize, "The red reserve ball never joins the group.");
            Assert.AreEqual(1, B("empty").Count);
            Assert.AreEqual("red", Mag.VisibleBall.ColorId, "The next red has emerged as a new, separate ball.");
            Assert.AreEqual(2, Mag.ReserveCount);
        }

        [Test]
        public void TheEmergedSameColorBall_NeedsItsOwnAction()
        {
            Make("red", "red", "blue");
            Move("mag", "jar");
            Assert.AreEqual(2, B("jar").Count);

            MoveResult second = Move("mag", "jar");

            Assert.IsTrue(second.Succeeded);
            Assert.AreEqual(1, second.MovedBalls.Count);
            Assert.AreEqual(3, B("jar").Count);
            Assert.AreEqual(2, session.History.Count, "Two separate moves.");
        }

        [Test]
        public void HiddenReserve_NeverDecidesAMove()
        {
            Make("red", "green", "green");
            // The reserve is green; only the visible red counts: it may go onto the red jar, never onto greens.
            Assert.IsTrue(session.CanSelect(B("mag")));
            Assert.AreEqual(TransferResult.Allowed, new MovePlanner(new ClassicTransferRule()).Plan(B("mag"), B("jar")).Result);
            Assert.IsFalse(Move("mag", "full").Succeeded);
            Assert.AreEqual(3, B("mag").Count, "A rejected move changes nothing.");
            CollectionAssert.AreEqual(new[] { "green", "green" }, ReserveColors());
        }

        // ------------------------------------------------------------ source only

        [Test]
        public void NothingCanEnterAMagazine_FromAnyKindOfBottle()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Magazine("mag", 0.2f, 0f, "red", "red"),
                TestLevels.Magazine("mag2", 0.8f, 0f, "red"),
                TestLevels.Bottle("normal", 4, 0.1f, 0.6f, "red"),
                TestLevels.Reader("reader", "red", 0.9f, 0.6f, "red"));
            Board b = BoardFactory.Create(level);
            var planner = new MovePlanner(BoardFactory.CreateTransferRule(level, b));

            foreach (string from in new[] { "normal", "reader", "mag2" })
            {
                MovePlan plan = planner.Plan(b.GetBottle(from), b.GetBottle("mag"));
                Assert.IsFalse(plan.IsAllowed, $"{from} -> magazine");
            }
            Assert.AreEqual(TransferResult.DestinationIsMagazine, planner.Plan(b.GetBottle("normal"), b.GetBottle("mag")).Result);
            Assert.AreEqual(TransferResult.DestinationIsMagazine, planner.Plan(b.GetBottle("mag2"), b.GetBottle("mag")).Result);
            Assert.AreEqual(TransferResult.DestinationIsMagazine, new ClassicTransferRule().Evaluate(b.GetBottle("normal"), b.GetBottle("mag")));
        }

        [Test]
        public void StructuralGuards_RefusePushesAndMovesIntoAMagazine()
        {
            Make();

            Assert.Throws<System.InvalidOperationException>(() => B("mag").Push(new Ball(99, "red")));
            Assert.Throws<System.InvalidOperationException>(() => board.MoveTopBall(B("jar"), B("mag")));
            Assert.AreEqual(4, B("mag").Count);
        }

        [Test]
        public void AnExhaustedMagazine_IsNeverAUsableEmptyBottle()
        {
            Make("red");
            Assert.IsTrue(Move("mag", "jar").Succeeded);
            Assume.That(Mag.IsExhausted);

            Assert.IsTrue(B("mag").IsEmpty);
            Assert.IsFalse(session.CanSelect(B("mag")), "Nothing to take.");
            Assert.IsFalse(Move("jar", "mag").Succeeded, "Not a destination either.");
            Assert.IsFalse(Move("empty", "mag").Succeeded);
            Assert.AreEqual(2, B("jar").Count);
        }

        // ------------------------------------------------------------ counter and exhaustion

        [Test]
        public void Counter_CountsDownAsEachReserveBallEmerges_AndTheLastBallStaysPlayableAtZero()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Magazine("mag", 0.5f, 0f, "red", "blue", "red", "blue"),
                TestLevels.Bottle("reds", 4, 0.2f, 0.6f),
                TestLevels.Bottle("blues", 4, 0.8f, 0.6f));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));

            var shown = new List<(string, int)> { (Mag.VisibleBall.ColorId, Mag.ReserveCount) };
            foreach (string to in new[] { "reds", "blues", "reds" })
            {
                Assert.IsTrue(Move("mag", to).Succeeded);
                shown.Add((Mag.VisibleBall.ColorId, Mag.ReserveCount));
            }
            CollectionAssert.AreEqual(new[] { ("red", 3), ("blue", 2), ("red", 1), ("blue", 0) }, shown);

            Assert.IsTrue(Mag.IsOnLastBall);
            Assert.IsFalse(Mag.IsExhausted, "Counter 0 with a visible ball is not exhausted.");
            Assert.IsTrue(session.CanSelect(B("mag")), "The final ball is still playable.");
            Assert.AreEqual(GameSessionState.Playing, session.State);

            Assert.IsTrue(Move("mag", "blues").Succeeded);
            Assert.IsNull(Mag.VisibleBall, "No ball emerges after the last one.");
            Assert.AreEqual(0, Mag.ReserveCount, "Never negative.");
            Assert.IsTrue(Mag.IsExhausted);
            Assert.IsFalse(session.CanSelect(B("mag")));
        }

        [Test]
        public void Magazine_NeverCompletes_EvenWhenItsWholeSequenceIsOneColor()
        {
            Make("red", "red", "red", "red");

            Assert.IsTrue(B("mag").IsFull);
            Assert.IsFalse(B("mag").IsCompleted, "A magazine is never a finished bottle.");
            Assert.IsFalse(B("mag").IsSolved);
            Assert.IsTrue(session.CanSelect(B("mag")));
        }

        // ------------------------------------------------------------ win / no moves

        [Test]
        public void TheLevelIsWonOnlyOnceEveryReserveBallIsPlayedOut()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Magazine("mag", 0.5f, 0f, "red", "red", "blue"),
                TestLevels.Bottle("reds", 3, 0.2f, 0.6f, "red"),
                TestLevels.Bottle("blues", 2, 0.8f, 0.6f, "blue"));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));

            Move("mag", "reds");
            Assert.AreEqual(GameSessionState.Playing, session.State);
            Move("mag", "reds");
            Assert.IsTrue(B("reds").IsCompleted);
            Assert.AreEqual(GameSessionState.Playing, session.State, "The blue is still in the magazine: not won.");
            Assert.IsFalse(board.IsSolved);

            MoveResult last = Move("mag", "blues");
            Assert.IsTrue(last.LevelSolved);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void NoAvailableMoves_ConsidersOnlyTheVisibleBall_AndNeverTheMagazineAsDestination()
        {
            // The visible blue fits nowhere; the reserve red would fit the red jar but is hidden: no legal move.
            LevelData level = TestLevels.Level(
                TestLevels.Magazine("mag", 0.5f, 0f, "blue", "red"),
                TestLevels.Bottle("jar", 2, 0.2f, 0.6f, "red"),
                TestLevels.Bottle("greens", 1, 0.8f, 0.6f, "green"));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));

            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State,
                "The jar's red could only go back into the magazine, which never accepts it.");
        }

        [Test]
        public void ReserveBalls_CountTowardTheLevelsColorTotals()
        {
            Make("red", "blue", "red", "blue");

            var totals = new Dictionary<string, int>();
            foreach (Bottle bottle in board.Bottles)
                for (int i = 0; i < bottle.Count; i++)
                    totals[bottle.GetBall(i).ColorId] = totals.TryGetValue(bottle.GetBall(i).ColorId, out int n) ? n + 1 : 1;

            Assert.AreEqual(3, totals["red"], "2 in the magazine (1 hidden) + 1 in the jar.");
            Assert.AreEqual(2, totals["blue"], "Both hidden in the reserve.");
            Assert.AreEqual(board.BallCount, totals.Values.Sum());
        }

        // ------------------------------------------------------------ undo and restart

        [Test]
        public void Undo_RestoresTheVisibleBall_TheReserveOrder_AndTheCounter()
        {
            Make();
            Ball visible = Mag.VisibleBall;
            int[] before = board.CreateSnapshot().GetBallIds("mag");

            Move("mag", "jar");
            Move("mag", "empty");
            Assert.AreEqual(1, Mag.ReserveCount);

            Assert.IsTrue(session.TryUndo(out List<BallRelocation> relocations));
            Assert.AreEqual(2, Mag.ReserveCount);
            Assert.AreEqual("blue", Mag.VisibleBall.ColorId);
            Assert.AreEqual(1, relocations.Count, "Only the returning ball relocates.");
            Assert.AreEqual("mag", relocations[0].ToBottleId);

            Assert.IsTrue(session.TryUndo(out _));
            Assert.AreSame(visible, Mag.VisibleBall, "Same ball instance and id back in the tube.");
            Assert.AreEqual(3, Mag.ReserveCount);
            CollectionAssert.AreEqual(before, board.CreateSnapshot().GetBallIds("mag"), "Exact ids and order.");
            CollectionAssert.AreEqual(new[] { "blue", "red", "blue" }, ReserveColors());
        }

        [Test]
        public void Undo_BringsAnExhaustedMagazineBack()
        {
            Make("red");
            Move("mag", "jar");
            Assume.That(Mag.IsExhausted);

            Assert.IsTrue(session.TryUndo(out _));

            Assert.IsFalse(Mag.IsExhausted);
            Assert.AreEqual(0, Mag.ReserveCount);
            Assert.AreEqual("red", Mag.VisibleBall.ColorId);
            Assert.IsTrue(session.CanSelect(B("mag")));
        }

        [Test]
        public void Restart_RestoresTheJsonSequence()
        {
            Make();
            BoardSnapshot initial = board.CreateSnapshot();
            Move("mag", "jar");
            Move("mag", "empty");
            Move("mag", "jar");

            session.Restart();

            Assert.IsTrue(initial.ContentEquals(board.CreateSnapshot()));
            Assert.AreEqual("red", Mag.VisibleBall.ColorId);
            Assert.AreEqual(3, Mag.ReserveCount);
            CollectionAssert.AreEqual(new[] { "blue", "red", "blue" }, ReserveColors());
            Assert.AreEqual(0, session.History.Count);
            Assert.AreEqual(7, board.BallCount, "No ball created or lost.");
        }

        [Test]
        public void ManyMovesAndUndos_NeverCreateOrLoseBalls()
        {
            Make("red", "red", "blue", "red", "blue");
            int total = board.BallCount;
            var ids = new HashSet<int>(board.Bottles.SelectMany(b => Enumerable.Range(0, b.Count).Select(i => b.GetBall(i).Id)));

            for (int round = 0; round < 3; round++)
            {
                while (session.CanSelect(B("mag")) && (Move("mag", "empty").Succeeded || Move("mag", "jar").Succeeded)) { }
                while (session.TryUndo(out _)) { }
            }

            var now = new HashSet<int>(board.Bottles.SelectMany(b => Enumerable.Range(0, b.Count).Select(i => b.GetBall(i).Id)));
            Assert.AreEqual(total, now.Count);
            Assert.IsTrue(ids.SetEquals(now));
            CollectionAssert.AreEqual(new[] { "red", "blue", "red", "blue" }, ReserveColors());
        }

        [Test]
        public void Snapshot_HoldsTheWholeSequence_BottomToTop()
        {
            Make();
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, board.CreateSnapshot().GetBallIds("mag"), "Last reserve ... next reserve, visible on top.");
        }
    }
}
