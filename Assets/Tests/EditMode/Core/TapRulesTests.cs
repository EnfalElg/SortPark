using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class TapRulesTests
    {
        private Board board;
        private Bottle full, other, done, empty;
        private Predicate<Bottle> canSelect;

        [SetUp]
        public void SetUp()
        {
            board = BoardFactory.Create(TestLevels.Level(
                TestLevels.Bottle("full", 4, 0.2f, 0.3f, "blue", "red"),
                TestLevels.Bottle("other", 4, 0.4f, 0.3f, "red"),
                TestLevels.Bottle("done", 2, 0.6f, 0.3f, "blue", "blue"),
                TestLevels.Bottle("empty", 4, 0.8f, 0.3f)));
            full = board.GetBottle("full");
            other = board.GetBottle("other");
            done = board.GetBottle("done");
            empty = board.GetBottle("empty");
            canSelect = new ClassicTransferRule().CanSelect;
        }

        private TapAction Decide(Bottle selected, Bottle tapped, bool overUI = false, bool accepting = true)
        {
            return TapRules.Decide(accepting, overUI, selected, tapped, canSelect);
        }

        [Test]
        public void EmptySpace_CancelsASelection()
        {
            Assert.AreEqual(TapAction.Cancel, Decide(full, null));
        }

        [Test]
        public void EmptySpace_DoesNothingWithoutASelection()
        {
            Assert.AreEqual(TapAction.Ignore, Decide(null, null));
        }

        [Test]
        public void UiTaps_NeverAffectGameplay()
        {
            Assert.AreEqual(TapAction.Ignore, Decide(full, null, overUI: true), "A UI tap must not cancel the selection.");
            Assert.AreEqual(TapAction.Ignore, Decide(full, other, overUI: true), "A UI tap over a bottle must not move.");
            Assert.AreEqual(TapAction.Ignore, Decide(null, full, overUI: true), "A UI tap over a bottle must not select.");
        }

        [Test]
        public void TappingTheSelectedBottle_Cancels()
        {
            Assert.AreEqual(TapAction.Cancel, Decide(full, full));
        }

        [Test]
        public void TappingAnotherBottle_AttemptsAMove()
        {
            // The executor validates; invalid targets (including completed bottles) then cancel.
            Assert.AreEqual(TapAction.Move, Decide(full, other));
            Assert.AreEqual(TapAction.Move, Decide(full, done));
        }

        [Test]
        public void Selecting_RespectsTheRule()
        {
            Assert.AreEqual(TapAction.Select, Decide(null, full));
            Assert.AreEqual(TapAction.Ignore, Decide(null, empty), "Empty bottles have nothing to pick up.");
            Assert.AreEqual(TapAction.Ignore, Decide(null, done), "Completed bottles are locked.");
        }

        [Test]
        public void NothingHappensWhileInputIsLocked()
        {
            Assert.AreEqual(TapAction.Ignore, Decide(null, full, accepting: false));
            Assert.AreEqual(TapAction.Ignore, Decide(full, null, accepting: false));
            Assert.AreEqual(TapAction.Ignore, Decide(full, other, accepting: false));
        }

        [Test]
        public void MissingPredicate_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => TapRules.Decide(true, false, null, full, null));
        }
    }
}
