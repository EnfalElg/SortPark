using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class BottleTests
    {
        private static Bottle Filled(int capacity, params string[] colors)
        {
            var bottle = new Bottle("b", capacity);
            for (int i = 0; i < colors.Length; i++)
                bottle.Push(new Ball(i + 1, colors[i]));
            return bottle;
        }

        [Test]
        public void Push_BeyondCapacity_Throws()
        {
            Bottle bottle = Filled(2, "red", "red");
            Assert.Throws<InvalidOperationException>(() => bottle.Push(new Ball(99, "red")));
        }

        [Test]
        public void Pop_Empty_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => new Bottle("b", 3).Pop());
        }

        [Test]
        public void Constructor_RejectsInvalidArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Bottle("b", 0));
            Assert.Throws<ArgumentException>(() => new Bottle("", 4));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(6)]
        public void IsCompleted_WhenFilledToOwnCapacityWithOneColor(int capacity)
        {
            var colors = new string[capacity];
            for (int i = 0; i < capacity; i++) colors[i] = "red";

            Bottle bottle = Filled(capacity, colors);

            Assert.IsTrue(bottle.IsCompleted);
            Assert.IsTrue(bottle.IsSolved);
        }

        [Test]
        public void IsCompleted_FalseWhenNotFull()
        {
            Bottle bottle = Filled(4, "red", "red", "red");
            Assert.IsFalse(bottle.IsCompleted);
            Assert.IsFalse(bottle.IsSolved);
        }

        [Test]
        public void IsCompleted_FalseWhenMixed()
        {
            Assert.IsFalse(Filled(2, "red", "blue").IsCompleted);
        }

        [Test]
        public void Empty_IsSolvedButNotCompleted()
        {
            var bottle = new Bottle("b", 4);
            Assert.IsFalse(bottle.IsCompleted);
            Assert.IsTrue(bottle.IsSolved);
        }

        [Test]
        public void Top_IsLastPushed()
        {
            Bottle bottle = Filled(4, "red", "blue");
            Assert.AreEqual("blue", bottle.Top.ColorId);
            Assert.AreEqual(2, bottle.Top.Id);
        }
    }
}
