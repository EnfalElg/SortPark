using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class BoardTests
    {
        [Test]
        public void Constructor_RejectsDuplicateBottleIds()
        {
            var bottles = new List<Bottle> { new Bottle("same", 4), new Bottle("same", 4) };
            Assert.Throws<ArgumentException>(() => new Board(bottles));
        }

        [Test]
        public void Constructor_RejectsDuplicateBallIds()
        {
            var a = new Bottle("a", 4);
            var b = new Bottle("b", 4);
            a.Push(new Ball(1, "red"));
            b.Push(new Ball(1, "blue"));
            Assert.Throws<ArgumentException>(() => new Board(new List<Bottle> { a, b }));
        }

        [Test]
        public void Lookups_ById()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());

            Assert.AreEqual("b2", board.GetBottle("b2").Id);
            Assert.IsFalse(board.TryGetBottle("missing", out _));
            Assert.Throws<KeyNotFoundException>(() => board.GetBottle("missing"));
            Assert.IsTrue(board.TryGetBall(3, out Ball ball));
            Assert.AreEqual("blue", ball.ColorId);
        }

        [Test]
        public void MoveTopBall_MovesExactlyOneBall()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            Bottle b1 = board.GetBottle("b1");
            Bottle b3 = board.GetBottle("b3");

            Ball moved = board.MoveTopBall(b1, b3);

            Assert.AreEqual(2, moved.Id);
            Assert.AreEqual(1, b1.Count);
            Assert.AreSame(moved, b3.Top);
        }

        [Test]
        public void IsSolved_UsesEachBottlesOwnCapacity()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("pair", 2, 0.3f, 0.3f, "red", "red"),
                TestLevels.Bottle("triple", 3, 0.6f, 0.3f, "blue", "blue", "blue"),
                TestLevels.Bottle("empty", 4, 0.9f, 0.3f));

            Assert.IsTrue(BoardFactory.Create(level).IsSolved);
        }
    }
}
