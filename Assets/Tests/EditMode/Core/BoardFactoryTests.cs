using NUnit.Framework;

namespace BallSort.Tests
{
    public class BoardFactoryTests
    {
        [Test]
        public void Create_KeepsBottleOrderIdsAndCapacities()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());

            Assert.AreEqual(3, board.Bottles.Count);
            Assert.AreEqual("b1", board.Bottles[0].Id);
            Assert.AreEqual(4, board.Bottles[0].Capacity);
            Assert.AreEqual(2, board.Bottles[1].Capacity);
            Assert.AreEqual(3, board.Bottles[2].Capacity);
        }

        [Test]
        public void Create_AssignsSequentialBallIdsBottomToTop()
        {
            Board board = BoardFactory.Create(TestLevels.Sample());
            Bottle b1 = board.GetBottle("b1");

            Assert.AreEqual(3, board.BallCount);
            Assert.AreEqual(1, b1.GetBall(0).Id);
            Assert.AreEqual("red", b1.GetBall(0).ColorId);
            Assert.AreEqual(2, b1.GetBall(1).Id);
            Assert.AreEqual(3, board.GetBottle("b2").GetBall(0).Id);
        }

        [Test]
        public void Create_IsDeterministic()
        {
            BoardSnapshot a = BoardFactory.Create(TestLevels.Sample()).CreateSnapshot();
            BoardSnapshot b = BoardFactory.Create(TestLevels.Sample()).CreateSnapshot();
            Assert.IsTrue(a.ContentEquals(b));
        }
    }
}
