using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Completed bottles (full to their own capacity with one color) are locked at the model level.</summary>
    public class CompletionLockTests
    {
        private static readonly ClassicTransferRule Rule = new ClassicTransferRule();

        private static (Board board, MoveExecutor executor, MoveHistory history) Setup(params BottleData[] bottles)
        {
            Board board = BoardFactory.Create(TestLevels.Level(bottles));
            var history = new MoveHistory();
            return (board, new MoveExecutor(board, new MovePlanner(Rule), history), history);
        }

        private static string[] Repeat(string color, int count) => Enumerable.Repeat(color, count).ToArray();

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(6)]
        public void FillingAnyCapacity_CompletesAndLocksTheBottle(int capacity)
        {
            // "target" is one red short of completion; "feeder" holds the last red above a blue.
            var (board, executor, _) = Setup(
                TestLevels.Bottle("target", capacity, 0.2f, 0.3f, Repeat("red", capacity - 1)),
                TestLevels.Bottle("feeder", 4, 0.5f, 0.3f, "blue", "red"),
                TestLevels.Bottle("spare", 4, 0.8f, 0.3f, "red"));
            Bottle target = board.GetBottle("target");

            MoveResult result = executor.Execute(board.GetBottle("feeder"), target);

            Assert.IsTrue(result.Succeeded);
            Assert.IsTrue(result.CompletedDestination);
            Assert.IsTrue(target.IsCompleted);
            Assert.IsFalse(executor.CanSelect(target), "A completed bottle can't be picked up.");
            Assert.AreEqual(TransferResult.SourceCompleted, executor.Preview(target, board.GetBottle("feeder")).Result);
        }

        [Test]
        public void CompletedBottle_CannotBeASource()
        {
            var (board, executor, history) = Setup(
                TestLevels.Bottle("done", 2, 0.2f, 0.3f, "red", "red"),
                TestLevels.Bottle("empty", 4, 0.8f, 0.3f));

            MoveResult result = executor.Execute(board.GetBottle("done"), board.GetBottle("empty"));

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(TransferResult.SourceCompleted, result.Plan.Result);
            Assert.AreEqual(0, history.Count);
            Assert.AreEqual(2, board.GetBottle("done").Count);
        }

        [Test]
        public void CompletedBottle_CannotReceiveBalls()
        {
            var (board, executor, _) = Setup(
                TestLevels.Bottle("src", 4, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("done", 3, 0.8f, 0.3f, "red", "red", "red"));

            MoveResult result = executor.Execute(board.GetBottle("src"), board.GetBottle("done"));

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(TransferResult.DestinationCompleted, result.Plan.Result);
        }

        [Test]
        public void FullMixedBottle_IsNotLocked()
        {
            var (board, executor, _) = Setup(
                TestLevels.Bottle("mixed", 2, 0.2f, 0.3f, "blue", "red"),
                TestLevels.Bottle("empty", 4, 0.8f, 0.3f));

            Assert.IsFalse(board.GetBottle("mixed").IsCompleted);
            Assert.IsTrue(executor.CanSelect(board.GetBottle("mixed")));
            Assert.IsTrue(executor.Execute(board.GetBottle("mixed"), board.GetBottle("empty")).Succeeded);
        }

        [Test]
        public void EmptyBottle_CannotBeSelected()
        {
            var (board, executor, _) = Setup(TestLevels.Bottle("empty", 4, 0.5f, 0.3f));
            Assert.IsFalse(executor.CanSelect(board.GetBottle("empty")));
        }

        [Test]
        public void InitiallyCompletedBottle_IsLockedFromTheStart()
        {
            var (board, executor, _) = Setup(
                TestLevels.Bottle("done", 4, 0.2f, 0.3f, Repeat("blue", 4)),
                TestLevels.Bottle("other", 4, 0.8f, 0.3f, "blue"));

            Assert.IsTrue(board.GetBottle("done").IsCompleted);
            Assert.IsFalse(executor.CanSelect(board.GetBottle("done")));
            Assert.AreEqual(TransferResult.DestinationCompleted,
                executor.Preview(board.GetBottle("other"), board.GetBottle("done")).Result);
        }

        [Test]
        public void RestoringASnapshot_UnlocksABottleCompletedAfterIt()
        {
            var (board, executor, history) = Setup(
                TestLevels.Bottle("target", 2, 0.2f, 0.3f, "red"),
                TestLevels.Bottle("src", 4, 0.8f, 0.3f, "blue", "red"));
            Bottle target = board.GetBottle("target");

            executor.Execute(board.GetBottle("src"), target);
            Assert.IsTrue(target.IsCompleted);

            Assert.IsTrue(history.TryPop(out BoardSnapshot before));
            board.Restore(before);

            Assert.IsFalse(target.IsCompleted, "Completion is derived from contents, so restoring contents restores it.");
            Assert.IsTrue(executor.CanSelect(target));
            Assert.IsTrue(executor.Preview(board.GetBottle("src"), target).IsAllowed);
        }
    }
}
