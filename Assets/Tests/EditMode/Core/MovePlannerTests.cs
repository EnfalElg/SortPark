using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class MovePlannerTests
    {
        private static readonly MovePlanner Planner = new MovePlanner(new ClassicTransferRule());

        /// <summary>Bottles "src" and "dst" with the given contents (bottom to top).</summary>
        private static Board Make(int srcCapacity, string[] src, int dstCapacity, string[] dst)
        {
            return BoardFactory.Create(TestLevels.Level(
                TestLevels.Bottle("src", srcCapacity, 0.25f, 0.3f, src),
                TestLevels.Bottle("dst", dstCapacity, 0.75f, 0.3f, dst)));
        }

        private static MovePlan Plan(Board board, int maxBalls = int.MaxValue)
        {
            return Planner.Plan(board.GetBottle("src"), board.GetBottle("dst"), maxBalls);
        }

        [TestCase(new string[0], 0)]
        [TestCase(new[] { "red" }, 1)]
        [TestCase(new[] { "blue", "red", "red" }, 2)]
        [TestCase(new[] { "red", "red", "red", "red" }, 4)]
        [TestCase(new[] { "red", "blue", "red" }, 1)]
        [TestCase(new[] { "red", "red", "blue", "red", "red" }, 2)]
        public void CountTopGroup_StopsAtFirstDifferentColor(string[] contents, int expected)
        {
            Board board = Make(6, contents, 4, new string[0]);
            Assert.AreEqual(expected, MovePlanner.CountTopGroup(board.GetBottle("src")));
        }

        [Test]
        public void WholeGroup_MovesWhenThereIsRoom()
        {
            MovePlan plan = Plan(Make(4, new[] { "blue", "red", "red" }, 4, new string[0]));

            Assert.IsTrue(plan.IsAllowed);
            Assert.AreEqual(2, plan.GroupSize);
            Assert.AreEqual(2, plan.MoveCount);
            Assert.IsFalse(plan.IsPartial);
        }

        [Test]
        public void Group_OntoSameColor_IsAllowed()
        {
            MovePlan plan = Plan(Make(4, new[] { "blue", "red", "red" }, 4, new[] { "red" }));
            Assert.AreEqual(TransferResult.Allowed, plan.Result);
            Assert.AreEqual(2, plan.MoveCount);
        }

        [Test]
        public void Group_LargerThanFreeSpace_IsPartial()
        {
            MovePlan plan = Plan(Make(4, new[] { "red", "red", "red" }, 4, new[] { "blue", "blue", "red" }));

            Assert.IsTrue(plan.IsAllowed);
            Assert.AreEqual(3, plan.GroupSize);
            Assert.AreEqual(1, plan.MoveCount);
            Assert.IsTrue(plan.IsPartial);
        }

        [Test]
        public void PartialMove_RespectsSmallDestinationCapacity()
        {
            // Capacity 5 so the four-red source is not itself completed (completed bottles can't be sources).
            MovePlan plan = Plan(Make(5, new[] { "red", "red", "red", "red" }, 2, new string[0]));
            Assert.AreEqual(2, plan.MoveCount);
            Assert.IsTrue(plan.IsPartial);
        }

        [Test]
        public void MaxBalls_LimitsTheMove()
        {
            MovePlan plan = Plan(Make(4, new[] { "red", "red", "red" }, 4, new string[0]), maxBalls: 1);
            Assert.AreEqual(1, plan.MoveCount);
            Assert.AreEqual(3, plan.GroupSize);
        }

        [Test]
        public void ColorMismatch_IsRejected()
        {
            MovePlan plan = Plan(Make(4, new[] { "red" }, 4, new[] { "blue" }));
            Assert.AreEqual(TransferResult.ColorMismatch, plan.Result);
            Assert.IsFalse(plan.IsAllowed);
            Assert.AreEqual(0, plan.MoveCount);
        }

        [Test]
        public void FullDestination_IsRejected()
        {
            // Full but mixed, so not completed.
            MovePlan plan = Plan(Make(4, new[] { "red" }, 2, new[] { "blue", "red" }));
            Assert.AreEqual(TransferResult.DestinationFull, plan.Result);
            Assert.IsFalse(plan.IsAllowed);
        }

        [Test]
        public void EmptySource_IsRejected()
        {
            MovePlan plan = Plan(Make(4, new string[0], 4, new string[0]));
            Assert.AreEqual(TransferResult.SourceEmpty, plan.Result);
            Assert.AreEqual(0, plan.GroupSize);
        }

        [Test]
        public void SameBottle_IsRejected()
        {
            Board board = Make(4, new[] { "red" }, 4, new string[0]);
            Bottle src = board.GetBottle("src");
            Assert.AreEqual(TransferResult.SameBottle, Planner.Plan(src, src).Result);
        }

        [Test]
        public void Planning_DoesNotChangeTheBoard()
        {
            Board board = Make(4, new[] { "red", "red" }, 4, new string[0]);
            BoardSnapshot before = board.CreateSnapshot();

            Plan(board);

            Assert.IsTrue(board.CreateSnapshot().ContentEquals(before));
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Board board = Make(4, new[] { "red" }, 4, new string[0]);
            Assert.Throws<ArgumentOutOfRangeException>(() => Plan(board, maxBalls: 0));
            Assert.Throws<ArgumentNullException>(() => Planner.Plan(null, board.GetBottle("dst")));
            Assert.Throws<ArgumentNullException>(() => new MovePlanner(null));
        }
    }
}
