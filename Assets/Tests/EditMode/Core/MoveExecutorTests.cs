using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class MoveExecutorTests
    {
        private Board board;
        private MoveHistory history;
        private MoveExecutor executor;

        /// <summary>Sets up "a" (capacity 4), "b" (capacity 4) and "c" (capacity 2) with the given contents.</summary>
        private void Setup(string[] a, string[] b, string[] c)
        {
            board = BoardFactory.Create(TestLevels.Level(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, a),
                TestLevels.Bottle("b", 4, 0.5f, 0.3f, b),
                TestLevels.Bottle("c", 2, 0.8f, 0.3f, c)));
            history = new MoveHistory();
            executor = new MoveExecutor(board, new MovePlanner(new ClassicTransferRule()), history);
        }

        private MoveResult Move(string from, string to, int maxBalls = int.MaxValue)
        {
            return executor.Execute(board.GetBottle(from), board.GetBottle(to), maxBalls);
        }

        private int[] Ids(string bottleId) => board.CreateSnapshot().GetBallIds(bottleId);

        [Test]
        public void GroupMove_MovesAllConsecutiveSameColorBalls()
        {
            Setup(new[] { "blue", "red", "red" }, new string[0], new string[0]);   // ids: blue 1, red 2, red 3

            MoveResult result = Move("a", "b");

            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(2, result.MovedBalls.Count);
            CollectionAssert.AreEqual(new[] { 1 }, Ids("a"));
            CollectionAssert.AreEqual(new[] { 3, 2 }, Ids("b"), "The source's top ball moves first and lands lowest.");
            Assert.AreEqual(3, result.MovedBalls[0].Id);
            Assert.AreEqual(0, result.FirstDestinationSlot);
            Assert.AreEqual(0, result.RemainingGroupSize);
        }

        [Test]
        public void GroupMove_StopsAtDifferentColor()
        {
            Setup(new[] { "red", "blue", "red", "red" }, new string[0], new string[0]);

            MoveResult result = Move("a", "b");

            Assert.AreEqual(2, result.MovedBalls.Count);
            Assert.AreEqual("blue", board.GetBottle("a").Top.ColorId);
        }

        [Test]
        public void PartialMove_LeavesTheRestOfTheGroupInTheSource()
        {
            Setup(new[] { "red", "red", "red" }, new[] { "blue", "blue", "red" }, new string[0]);

            MoveResult result = Move("a", "b");

            Assert.IsTrue(result.Succeeded);
            Assert.IsTrue(result.Plan.IsPartial);
            Assert.AreEqual(1, result.MovedBalls.Count);
            Assert.AreEqual(3, result.FirstDestinationSlot);
            Assert.AreEqual(2, result.RemainingGroupSize);
            Assert.AreEqual(2, board.GetBottle("a").Count);
            Assert.IsTrue(board.GetBottle("b").IsFull);
        }

        [Test]
        public void PartialMove_SourceTopIsTheNextBallOfTheGroup()
        {
            Setup(new[] { "blue", "red", "red", "red" }, new[] { "red", "red", "red" }, new string[0]);   // ids 1..4

            MoveResult result = Move("a", "b");

            Assert.IsTrue(result.Plan.IsPartial);
            CollectionAssert.AreEqual(new[] { 4 }, new[] { result.MovedBalls[0].Id });
            Bottle source = board.GetBottle("a");
            Assert.AreEqual(3, source.Top.Id, "The ball left behind is the group ball directly below the moved one.");
            Assert.AreEqual("red", source.Top.ColorId);
        }

        [Test]
        public void GroupMove_DestinationSlotsMatchMovedOrder()
        {
            Setup(new[] { "red", "red", "red" }, new[] { "red" }, new string[0]);   // a: 1,2,3  b: 4

            MoveResult result = Move("a", "b");

            Bottle destination = board.GetBottle("b");
            for (int i = 0; i < result.MovedBalls.Count; i++)
                Assert.AreSame(result.MovedBalls[i], destination.GetBall(result.FirstDestinationSlot + i));
        }

        [Test]
        public void PartialMove_IntoSmallBottle_UsesItsOwnCapacity()
        {
            Setup(new[] { "red", "red", "red" }, new string[0], new string[0]);

            MoveResult result = Move("a", "c");

            Assert.AreEqual(2, result.MovedBalls.Count);
            Assert.IsTrue(result.CompletedDestination, "A capacity-2 bottle completes with 2 matching balls.");
            Assert.AreEqual(1, board.GetBottle("a").Count);
        }

        [Test]
        public void MaxBalls_OneMovesOnlyTheTopBall()
        {
            Setup(new[] { "red", "red", "red" }, new string[0], new string[0]);

            MoveResult result = Move("a", "b", maxBalls: 1);

            Assert.AreEqual(1, result.MovedBalls.Count);
            Assert.AreEqual(2, result.RemainingGroupSize);
        }

        [Test]
        public void RejectedMove_ChangesNothingAndRecordsNothing()
        {
            Setup(new[] { "red" }, new[] { "blue" }, new string[0]);
            BoardSnapshot before = board.CreateSnapshot();

            MoveResult result = Move("a", "b");

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(TransferResult.ColorMismatch, result.Plan.Result);
            CollectionAssert.IsEmpty(result.MovedBalls);
            Assert.IsNull(result.SnapshotBefore);
            Assert.AreEqual(0, history.Count);
            Assert.IsTrue(board.CreateSnapshot().ContentEquals(before));
        }

        [Test]
        public void SuccessfulMove_RecordsTheStateBeforeIt()
        {
            Setup(new[] { "blue", "red" }, new string[0], new string[0]);
            BoardSnapshot before = board.CreateSnapshot();

            MoveResult result = Move("a", "b");

            Assert.AreEqual(1, history.Count);
            Assert.IsTrue(result.SnapshotBefore.ContentEquals(before));
        }

        [Test]
        public void RestoringHistory_UndoesMovesInReverseOrder()
        {
            Setup(new[] { "blue", "red", "red" }, new[] { "blue" }, new string[0]);
            BoardSnapshot initial = board.CreateSnapshot();

            Move("a", "c");                  // two reds into c
            BoardSnapshot afterFirst = board.CreateSnapshot();
            Move("a", "b");                  // blue onto blue
            Assert.AreEqual(2, history.Count);

            Assert.IsTrue(history.TryPop(out BoardSnapshot snapshot));
            board.Restore(snapshot);
            Assert.IsTrue(board.CreateSnapshot().ContentEquals(afterFirst));

            Assert.IsTrue(history.TryPop(out snapshot));
            board.Restore(snapshot);
            Assert.IsTrue(board.CreateSnapshot().ContentEquals(initial));

            Assert.IsFalse(history.TryPop(out _));
        }

        [Test]
        public void LevelSolved_IsReportedByTheFinalMove()
        {
            Setup(new[] { "blue" }, new[] { "blue", "blue", "blue" }, new[] { "red", "red" });

            MoveResult result = Move("a", "b");

            Assert.IsTrue(result.CompletedDestination);
            Assert.IsTrue(result.LevelSolved);
        }

        [Test]
        public void MoveIntoEmptyBottle_StartsAtSlotZero()
        {
            Setup(new[] { "red" }, new string[0], new string[0]);
            Assert.AreEqual(0, Move("a", "b").FirstDestinationSlot);
        }

        [Test]
        public void BallsAreNeverLostOrDuplicated()
        {
            Setup(new[] { "red", "blue", "blue" }, new[] { "blue", "red" }, new[] { "red" });
            int total = board.BallCount;

            Move("a", "b");
            Move("b", "c");
            Move("a", "b");

            int counted = 0;
            var seen = new HashSet<int>();
            foreach (Bottle bottle in board.Bottles)
            {
                for (int i = 0; i < bottle.Count; i++)
                {
                    Assert.IsTrue(seen.Add(bottle.GetBall(i).Id));
                    counted++;
                }
            }
            Assert.AreEqual(total, counted);
        }

        [Test]
        public void BottlesFromAnotherBoard_AreRejected()
        {
            Setup(new[] { "red" }, new string[0], new string[0]);
            Board other = BoardFactory.Create(TestLevels.Sample());

            Assert.Throws<ArgumentException>(() => executor.Execute(other.GetBottle("b1"), board.GetBottle("b")));
        }

        [Test]
        public void Preview_MatchesExecuteWithoutCommitting()
        {
            Setup(new[] { "red", "red" }, new[] { "red" }, new string[0]);
            BoardSnapshot before = board.CreateSnapshot();

            MovePlan preview = executor.Preview(board.GetBottle("a"), board.GetBottle("b"));
            Assert.IsTrue(board.CreateSnapshot().ContentEquals(before));
            Assert.AreEqual(0, history.Count);

            MoveResult result = Move("a", "b");
            Assert.AreEqual(preview.MoveCount, result.MovedBalls.Count);
        }
    }
}
