using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class LayoutSlotTests
    {
        private static readonly BoardMetrics Metrics = new BoardMetrics(1f, 0.8f, 0.04f, 1.15f, 0.12f, 0.45f);

        [Test]
        public void FromLevel_UsesIdsPositionsAndCapacityHeights()
        {
            List<LayoutSlot> slots = LayoutSlot.FromLevel(TestLevels.Sample(), Metrics, headroom: 1f);

            Assert.AreEqual(3, slots.Count);
            Assert.AreEqual("b1", slots[0].BottleId);
            Assert.AreEqual(0.25f, slots[0].X, 1e-6f);
            Assert.AreEqual(0.3f, slots[0].Y, 1e-6f);
            Assert.AreEqual(Metrics.BottleWidth, slots[0].Width, 1e-6f);
            Assert.AreEqual(Metrics.BottleBodyHeight(4) + 1f, slots[0].Height, 1e-5f);
            Assert.AreEqual(Metrics.BottleBodyHeight(2) + 1f, slots[1].Height, 1e-5f);
        }

        [Test]
        public void BottleBodyHeight_GrowsWithCapacityAndScale()
        {
            Assert.AreEqual(0.12f + 4 * 0.8f + 3 * 0.04f + 0.45f, Metrics.BottleBodyHeight(4), 1e-5f);
            Assert.Greater(Metrics.BottleBodyHeight(5), Metrics.BottleBodyHeight(4));
            Assert.AreEqual(Metrics.BottleBodyHeight(4) * 0.5f, Metrics.Scaled(0.5f).BottleBodyHeight(4), 1e-5f);
        }
    }
}
