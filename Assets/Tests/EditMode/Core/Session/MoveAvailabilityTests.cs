using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>"Any legal transfer" uses the real rules and is not a solver: pointless or reversible moves count.</summary>
    public class MoveAvailabilityTests
    {
        private static readonly MovePlanner Planner = new MovePlanner(new ClassicTransferRule());

        private static bool HasMove(params BottleData[] bottles)
        {
            return MoveAvailability.HasAnyLegalMove(BoardFactory.Create(TestLevels.Level(bottles)), Planner);
        }

        [Test]
        public void FullBottlesWithMismatchedTops_HaveNoMove()
        {
            Assert.IsFalse(HasMove(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 2, 0.5f, 0.3f, "blue", "red"),
                TestLevels.Bottle("c", 3, 0.8f, 0.3f, "green", "red", "blue")));
        }

        [Test]
        public void MatchingTopWithSpace_IsAMove()
        {
            Assert.IsTrue(HasMove(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "green", "blue")));
        }

        [Test]
        public void MovingAMonochromeStackIntoAnEmptyBottle_CountsEvenThoughItIsPointless()
        {
            Assert.IsTrue(HasMove(
                TestLevels.Bottle("a", 4, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("b", 4, 0.8f, 0.3f)));
        }

        [Test]
        public void SpaceWithoutAMatchingTop_IsNoMove()
        {
            // "b" has room, but its top (green) matches no other top.
            Assert.IsFalse(HasMove(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red", "blue"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "blue", "green")));
        }

        [Test]
        public void CompletedBottles_AreNeitherSourceNorDestination()
        {
            // Moving red from "done" onto "a" would fit the colour and space rules, but completed bottles are locked.
            Assert.IsFalse(HasMove(
                TestLevels.Bottle("done", 2, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("a", 3, 0.5f, 0.3f, "blue", "red"),
                TestLevels.Bottle("b", 2, 0.8f, 0.3f, "green", "blue")));
        }

        [Test]
        public void SolvedBoard_HasNoMove()
        {
            Assert.IsFalse(HasMove(
                TestLevels.Bottle("a", 2, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("b", 3, 0.5f, 0.3f, "blue", "blue", "blue")));
        }
    }
}
