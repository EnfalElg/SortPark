using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class BoardSnapshotTests
    {
        [Test]
        public void Restore_ReturnsToCapturedState()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            BoardSnapshot before = board.CreateSnapshot();

            board.MoveTopBall(board.GetBottle("b1"), board.GetBottle("b3"));
            board.MoveTopBall(board.GetBottle("b1"), board.GetBottle("b3"));
            Assert.IsFalse(board.CreateSnapshot().ContentEquals(before));

            board.Restore(before);

            Assert.IsTrue(board.CreateSnapshot().ContentEquals(before));
            CollectionAssert.AreEqual(new[] { 1, 2 }, before.GetBallIds("b1"));
        }

        [Test]
        public void Restore_KeepsBallAndBottleInstances()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            Bottle b1 = board.GetBottle("b1");
            Ball top = b1.Top;
            BoardSnapshot before = board.CreateSnapshot();

            board.MoveTopBall(b1, board.GetBottle("b3"));
            board.Restore(before);

            Assert.AreSame(b1, board.GetBottle("b1"));
            Assert.AreSame(top, b1.Top);
        }

        [Test]
        public void Snapshot_IsUnaffectedByLaterMoves()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            BoardSnapshot snapshot = board.CreateSnapshot();

            board.MoveTopBall(board.GetBottle("b1"), board.GetBottle("b3"));

            CollectionAssert.AreEqual(new[] { 1, 2 }, snapshot.GetBallIds("b1"));
            CollectionAssert.IsEmpty(snapshot.GetBallIds("b3"));
        }

        [Test]
        public void GetBallIds_ReturnsCopy()
        {
            BoardSnapshot snapshot = BoardFactory.Create(TestLevels.Sample()).CreateSnapshot();
            snapshot.GetBallIds("b1")[0] = 42;
            Assert.AreEqual(1, snapshot.GetBallIds("b1")[0]);
        }

        [Test]
        public void Restore_FromDifferentBoard_ThrowsAndLeavesStateUntouched()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            Board other = new Board(new List<Bottle> { new Bottle("x", 4) });
            BoardSnapshot before = board.CreateSnapshot();

            Assert.Throws<InvalidOperationException>(() => board.Restore(other.CreateSnapshot()));
            Assert.IsTrue(board.CreateSnapshot().ContentEquals(before));
        }

        [Test]
        public void RepeatedRoundTrips_AreStable()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            BoardSnapshot initial = board.CreateSnapshot();

            for (int i = 0; i < 50; i++)
            {
                board.MoveTopBall(board.GetBottle("b1"), board.GetBottle("b3"));
                board.Restore(initial);
            }

            Assert.IsTrue(board.CreateSnapshot().ContentEquals(initial));
        }
    }
}
