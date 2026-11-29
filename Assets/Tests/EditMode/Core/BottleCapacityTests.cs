using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Capacity-specific bottle artwork in Core: body heights from the artwork's proportions (scaling with the board),
    /// the formula only for capacities without artwork, layout slots from those heights, and validation that accepts
    /// only the capacities the game has artwork for.
    /// </summary>
    public class BottleCapacityTests
    {
        private static readonly Dictionary<int, float> Heights = new Dictionary<int, float> { { 1, 1.1f }, { 2, 1.75f }, { 4, 3.04f }, { 8, 5.97f }, { 10, 7.36f } };

        private static BoardMetrics Unit(IReadOnlyDictionary<int, float> heights = null) =>
            new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f, heights);

        [Test]
        public void BodyHeight_IsTheArtworksOwnProportion_AndScalesWithTheBoard()
        {
            BoardMetrics unit = Unit(Heights);
            foreach (KeyValuePair<int, float> entry in Heights)
            {
                Assert.IsTrue(unit.HasArtworkFor(entry.Key));
                Assert.AreEqual(entry.Value * 1.166f, unit.BottleBodyHeight(entry.Key), 1e-5f, $"capacity {entry.Key}");
                BoardMetrics half = unit.Scaled(0.5f);
                Assert.AreEqual(unit.BottleBodyHeight(entry.Key) * 0.5f, half.BottleBodyHeight(entry.Key), 1e-5f, "One board scale for everything.");
                Assert.AreEqual(unit.BottleBodyHeight(entry.Key) / unit.BottleWidth, half.BottleBodyHeight(entry.Key) / half.BottleWidth, 1e-5f,
                                "Same proportions at every scale: never stretched for its capacity.");
            }
            Assert.IsFalse(unit.HasArtworkFor(3));
            Assert.AreEqual(Unit().BottleBodyHeight(3), unit.BottleBodyHeight(3), 1e-6f, "No artwork: the stacked-balls formula.");
        }

        [Test]
        public void LayoutSlots_UseTheArtworkHeights_WidthsAndBaselinesUnchanged()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("one", 1, 0.0f, 0.2f), TestLevels.Bottle("two", 2, 0.25f, 0.2f), TestLevels.Bottle("four", 4, 0.5f, 0.2f),
                TestLevels.Bottle("eight", 8, 0.75f, 0.2f), TestLevels.Bottle("ten", 10, 1f, 0.2f));
            BoardMetrics unit = Unit(Heights);
            List<LayoutSlot> slots = LayoutSlot.FromLevel(level, unit, 1.1f);
            foreach (LayoutSlot slot in slots)
            {
                int capacity = level.bottles.Single(b => b.id == slot.BottleId).capacity;
                Assert.AreEqual(unit.BottleWidth, slot.Width, 1e-6f, "Every capacity is as wide as a bottle.");
                Assert.AreEqual(Heights[capacity] * unit.BottleWidth + 1.1f, slot.Height, 1e-5f, "Artwork height plus headroom.");
                Assert.AreEqual(0.2f, slot.Y, 1e-6f, "JSON positions untouched.");
            }

            BoardFit fit = BoardFit.Compute(0f, 0f, 10f, 16f, slots, 0.15f, 0.3f, 1.25f);
            float y = float.NaN;
            foreach (LayoutSlot slot in slots)
            {
                Assert.IsTrue(fit.TryGetAnchor(slot.BottleId, out _, out float anchorY));
                if (float.IsNaN(y)) y = anchorY;
                Assert.AreEqual(y, anchorY, 1e-5f, "Same JSON y: same baseline, whatever the capacity.");
            }
        }

        [Test]
        public void Validation_AcceptsOnlyCapacitiesWithArtwork()
        {
            var capacities = new HashSet<int> { 1, 2, 4, 8, 10 };
            var context = new LevelValidationContext(TestLevels.Colors, TestLevels.MagazineContext.BottleTypes, capacities);
            foreach (int capacity in capacities)
                CollectionAssert.IsEmpty(LevelValidator.Validate(TestLevels.Level(TestLevels.Bottle("b", capacity, 0.5f, 0.5f, "red")), context), $"{capacity}");

            foreach (int capacity in new[] { 3, 5, 6, 7, 9, 12 })
            {
                List<string> errors = LevelValidator.Validate(TestLevels.Level(TestLevels.Bottle("odd", capacity, 0.5f, 0.5f)), context);
                Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
                StringAssert.Contains("'odd'", errors[0], "Names the bottle.");
                StringAssert.Contains($"capacity {capacity} is not supported", errors[0], "Names the capacity.");
                StringAssert.Contains("1, 2, 4, 8, 10", errors[0], "Lists the supported ones.");
            }

            CollectionAssert.IsEmpty(LevelValidator.Validate(TestLevels.Level(TestLevels.Bottle("b", 4, 0.2f, 0.5f, "red"),
                TestLevels.Magazine("m", 0.7f, 0.5f, "red", "blue", "red", "blue", "red")), context), "Magazine Bottles keep their own capacity.");
            Assert.IsEmpty(LevelValidator.Validate(TestLevels.Level(TestLevels.Bottle("b", 3, 0.5f, 0.5f)), TestLevels.Context),
                           "Without a capacity set (pure model checks) any capacity in range is fine.");
        }
    }
}
