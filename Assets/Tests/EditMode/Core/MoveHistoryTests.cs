using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class MoveHistoryTests
    {
        [Test]
        public void PopsNewestFirst()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            var history = new MoveHistory();
            BoardSnapshot first = board.CreateSnapshot();
            board.MoveTopBall(board.GetBottle("b1"), board.GetBottle("b3"));
            BoardSnapshot second = board.CreateSnapshot();

            history.Record(first);
            history.Record(second);

            Assert.IsTrue(history.TryPop(out BoardSnapshot popped));
            Assert.AreSame(second, popped);
            Assert.IsTrue(history.TryPop(out popped));
            Assert.AreSame(first, popped);
            Assert.AreEqual(0, history.Count);
        }

        [Test]
        public void Clear_EmptiesHistory()
        {
            var history = new MoveHistory();
            history.Record(BoardFactory.Create(TestLevels.Sample()).CreateSnapshot());
            history.Clear();
            Assert.IsFalse(history.TryPop(out _));
        }

        [Test]
        public void Record_RejectsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new MoveHistory().Record(null));
        }
    }
}
