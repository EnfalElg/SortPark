using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class BoardFitTests
    {
        private const float Tolerance = 1e-3f;
        private const float Gap = 0.15f;
        private const float MinScale = 0.3f;
        private const float MaxScale = 1.25f;
        private const float Headroom = 1.1f;

        // Gameplay areas (world units) for common portrait screens with the default margins.
        private static readonly Area Phone = new Area(-2.5875f, -4.4f, 5.175f, 8.4f);      // 9:16
        private static readonly Area TallPhone = new Area(-2.123f, -4.4f, 4.246f, 8.4f);   // 9:19.5
        private static readonly Area Tablet = new Area(-3.45f, -4.4f, 6.9f, 8.4f);         // 3:4

        private static readonly BoardMetrics Metrics = new BoardMetrics(1f, 0.8f, 0.04f, 1.15f, 0.12f, 0.45f);

        private readonly struct Area
        {
            public readonly float X, Y, Width, Height;
            public Area(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
        }

        private static LayoutSlot Slot(string id, float x, float y, int capacity = 4)
        {
            return new LayoutSlot(id, x, y, Metrics.BottleWidth, Metrics.BottleBodyHeight(capacity) + Headroom);
        }

        /// <summary>count bottles evenly from x = 0.1 to 0.9 (a single bottle sits at 0.5).</summary>
        private static List<LayoutSlot> Row(string prefix, int count, float y, int capacity = 4)
        {
            var slots = new List<LayoutSlot>(count);
            for (int i = 0; i < count; i++)
            {
                float x = count == 1 ? 0.5f : 0.1f + 0.8f * i / (count - 1);
                slots.Add(Slot($"{prefix}{i}", x, y, capacity));
            }
            return slots;
        }

        private static BoardFit Fit(Area area, IReadOnlyList<LayoutSlot> slots)
        {
            return BoardFit.Compute(area.X, area.Y, area.Width, area.Height, slots, Gap, MinScale, MaxScale);
        }

        private static void Footprint(BoardFit fit, LayoutSlot slot, out float left, out float right, out float bottom, out float top)
        {
            Assert.IsTrue(fit.TryGetAnchor(slot.BottleId, out float x, out float y));
            left = x - slot.Width * fit.Scale * 0.5f;
            right = x + slot.Width * fit.Scale * 0.5f;
            bottom = y;
            top = y + slot.Height * fit.Scale;
        }

        /// <summary>Valid layout and no warnings.</summary>
        private static void AssertCleanLayout(BoardFit fit, Area area, IReadOnlyList<LayoutSlot> slots)
        {
            CollectionAssert.IsEmpty(fit.Warnings);
            AssertValidLayout(fit, area, slots);
        }

        /// <summary>Every footprint is fully inside the area and every pair keeps the minimum spacing.</summary>
        private static void AssertValidLayout(BoardFit fit, Area area, IReadOnlyList<LayoutSlot> slots)
        {
            float gap = Gap * fit.Scale - Tolerance;

            for (int i = 0; i < slots.Count; i++)
            {
                Footprint(fit, slots[i], out float l, out float r, out float b, out float t);
                Assert.GreaterOrEqual(l, area.X - Tolerance, $"'{slots[i].BottleId}' crosses the left edge");
                Assert.LessOrEqual(r, area.X + area.Width + Tolerance, $"'{slots[i].BottleId}' crosses the right edge");
                Assert.GreaterOrEqual(b, area.Y - Tolerance, $"'{slots[i].BottleId}' crosses the bottom edge");
                Assert.LessOrEqual(t, area.Y + area.Height + Tolerance, $"'{slots[i].BottleId}' crosses the top edge");

                for (int j = i + 1; j < slots.Count; j++)
                {
                    Footprint(fit, slots[j], out float l2, out float r2, out float b2, out float t2);
                    bool separatedX = l2 - r >= gap || l - r2 >= gap;
                    bool separatedY = b2 - t >= gap || b - t2 >= gap;
                    Assert.IsTrue(separatedX || separatedY, $"'{slots[i].BottleId}' and '{slots[j].BottleId}' are closer than the minimum spacing");
                }
            }
        }

        [Test]
        public void FewerBottlesInARow_AppearLarger()
        {
            List<LayoutSlot> three = Row("b", 3, 0.3f);
            List<LayoutSlot> six = Row("b", 6, 0.3f);
            List<LayoutSlot> ten = Row("b", 10, 0.3f);

            BoardFit fitThree = Fit(Phone, three);
            BoardFit fitSix = Fit(Phone, six);
            BoardFit fitTen = Fit(Phone, ten);

            Assert.Greater(fitThree.Scale, fitSix.Scale);
            Assert.Greater(fitSix.Scale, fitTen.Scale);
            AssertCleanLayout(fitThree, Phone, three);
            AssertCleanLayout(fitSix, Phone, six);
        }

        [Test]
        public void TenEvenlyDistributedBottles_ShrinkToFitWithoutOverlap()
        {
            List<LayoutSlot> ten = Row("b", 10, 0.3f);
            BoardFit fit = Fit(Phone, ten);

            Assert.Greater(fit.Scale, MinScale);
            AssertCleanLayout(fit, Phone, ten);
        }

        [Test]
        public void TwoBottlesAtOppositeEnds_StayAtTheEdges()
        {
            var slots = new List<LayoutSlot> { Slot("left", 0f, 0.3f), Slot("right", 1f, 0.3f) };
            BoardFit fit = Fit(Phone, slots);

            Footprint(fit, slots[0], out float left, out _, out _, out _);
            Footprint(fit, slots[1], out _, out float right, out _, out _);

            Assert.AreEqual(MaxScale, fit.Scale, Tolerance);
            Assert.AreEqual(Phone.X, left, Tolerance);
            Assert.AreEqual(Phone.X + Phone.Width, right, Tolerance);
            AssertCleanLayout(fit, Phone, slots);
        }

        [Test]
        public void Positions_AreAnchoredNotRecentered()
        {
            var slots = new List<LayoutSlot> { Slot("only", 0.1f, 0.2f) };
            BoardFit fit = Fit(Phone, slots);

            Assert.IsTrue(fit.TryGetAnchor("only", out float x, out _));
            float centerX = Phone.X + Phone.Width * 0.5f;
            Assert.Less(x, centerX - 1f, "A lone bottle at x = 0.1 must stay near the left side.");
        }

        [Test]
        public void RowsWithDifferentCounts_ShareOneScale()
        {
            var slots = new List<LayoutSlot>();
            slots.AddRange(Row("top", 2, 1f));
            slots.AddRange(Row("bottom", 8, 0f));

            BoardFit fit = Fit(Phone, slots);
            BoardFit denseRowAlone = Fit(Phone, Row("bottom", 8, 0f));

            Assert.LessOrEqual(fit.Scale, denseRowAlone.Scale + Tolerance, "The sparse row must not get a larger scale.");
            AssertCleanLayout(fit, Phone, slots);

            // Bottles in the same row share a base line; bottles in different rows don't move horizontally.
            fit.TryGetAnchor("top0", out float topLeftX, out float topY0);
            fit.TryGetAnchor("top1", out float topRightX, out float topY1);
            Assert.AreEqual(topY0, topY1, Tolerance);
            Assert.Less(topLeftX, Phone.X + Phone.Width * 0.5f);
            Assert.Greater(topRightX, Phone.X + Phone.Width * 0.5f);
        }

        [Test]
        public void MixedCapacities_ShareBaseLineAndStayVisible()
        {
            var slots = new List<LayoutSlot> { Slot("short", 0.2f, 1f, 2), Slot("mid", 0.5f, 1f, 4), Slot("tall", 0.8f, 1f, 6) };
            BoardFit fit = Fit(Phone, slots);

            AssertCleanLayout(fit, Phone, slots);
            fit.TryGetAnchor("short", out _, out float shortY);
            fit.TryGetAnchor("tall", out _, out float tallY);
            Assert.AreEqual(shortY, tallY, Tolerance);

            Footprint(fit, slots[2], out _, out _, out _, out float tallTop);
            Assert.AreEqual(Phone.Y + Phone.Height, tallTop, Tolerance, "At y = 1 the tallest bottle touches the top edge.");
        }

        [Test]
        public void DifferentAspectRatios_PreserveNormalizedMeaning()
        {
            List<LayoutSlot> slots = Row("b", 5, 0.4f);
            float previousScale = float.MaxValue;

            foreach (Area area in new[] { Tablet, Phone, TallPhone })
            {
                BoardFit fit = Fit(area, slots);
                AssertCleanLayout(fit, area, slots);
                Assert.LessOrEqual(fit.Scale, previousScale + Tolerance, "Narrower areas must not use a larger scale.");
                previousScale = fit.Scale;

                float width = Metrics.BottleWidth * fit.Scale;
                foreach (LayoutSlot slot in slots)
                {
                    fit.TryGetAnchor(slot.BottleId, out float x, out _);
                    float normalized = (x - area.X - width * 0.5f) / (area.Width - width);
                    Assert.AreEqual(slot.X, normalized, Tolerance);
                }
            }
        }

        [Test]
        public void CloseRows_AreFineWhenHorizontallySeparated()
        {
            var slots = new List<LayoutSlot> { Slot("a", 0f, 0f), Slot("b", 1f, 0.05f) };
            BoardFit fit = Fit(Phone, slots);
            AssertCleanLayout(fit, Phone, slots);
        }

        [Test]
        public void IdenticalPositions_AreReportedAsUnavoidableOverlap()
        {
            var slots = new List<LayoutSlot> { Slot("a", 0.5f, 0.5f), Slot("b", 0.5f, 0.5f) };
            BoardFit fit = Fit(Phone, slots);

            Assert.IsTrue(fit.HasUnavoidableOverlaps);
            Assert.AreEqual(1, fit.Warnings.Count, string.Join("\n", fit.Warnings));
            StringAssert.Contains("'a' and 'b' share the same position", fit.Warnings[0]);
        }

        [Test]
        public void IdenticalPair_DoesNotShrinkTheRestOfTheBoard()
        {
            var withDuplicate = new List<LayoutSlot> { Slot("a", 0.2f, 0.3f), Slot("a2", 0.2f, 0.3f), Slot("b", 0.8f, 0.3f) };
            var withoutDuplicate = new List<LayoutSlot> { Slot("a", 0.2f, 0.3f), Slot("b", 0.8f, 0.3f) };

            BoardFit fit = Fit(Phone, withDuplicate);

            Assert.Greater(fit.Scale, 0f);
            Assert.AreEqual(Fit(Phone, withoutDuplicate).Scale, fit.Scale, Tolerance);
            Assert.IsTrue(fit.HasUnavoidableOverlaps);
        }

        [Test]
        public void ExcessivelyDenseRow_ShrinksBelowMinimumWithoutOverlap()
        {
            var slots = new List<LayoutSlot>();
            for (int i = 0; i < 20; i++)
                slots.Add(Slot($"b{i}", i / 19f, 0.3f));

            BoardFit fit = Fit(TallPhone, slots);

            Assert.Less(fit.Scale, MinScale);
            Assert.AreEqual(fit.SpacingLimit, fit.Scale, Tolerance);
            Assert.IsTrue(fit.IsBelowMinScale);
            Assert.IsFalse(fit.HasUnavoidableOverlaps);
            Assert.AreEqual(1, fit.Warnings.Count, string.Join("\n", fit.Warnings));
            StringAssert.Contains("readability threshold", fit.Warnings[0]);
            AssertValidLayout(fit, TallPhone, slots);
        }

        [Test]
        public void TenBottlesOnTallPhone_FitWithoutOverlapEvenBelowMinimum()
        {
            List<LayoutSlot> ten = Row("b", 10, 0.3f);
            BoardFit fit = Fit(TallPhone, ten);

            Assert.IsFalse(fit.HasUnavoidableOverlaps);
            AssertValidLayout(fit, TallPhone, ten);
        }

        [Test]
        public void SparseLayout_IsClampedToMaxScale()
        {
            BoardFit fit = Fit(Tablet, new List<LayoutSlot> { Slot("only", 0.5f, 0.5f) });
            Assert.AreEqual(MaxScale, fit.Scale, Tolerance);
        }

        [Test]
        public void InvalidInput_Throws()
        {
            var slots = new List<LayoutSlot> { Slot("a", 0.5f, 0.5f) };
            Assert.Throws<ArgumentOutOfRangeException>(() => BoardFit.Compute(0f, 0f, 0f, 8f, slots, Gap, MinScale, MaxScale));
            Assert.Throws<ArgumentException>(() => BoardFit.Compute(0f, 0f, 5f, 8f, new List<LayoutSlot>(), Gap, MinScale, MaxScale));
            Assert.Throws<ArgumentOutOfRangeException>(() => BoardFit.Compute(0f, 0f, 5f, 8f, slots, Gap, 1f, 0.5f));
            Assert.Throws<ArgumentException>(() => BoardFit.Compute(0f, 0f, 5f, 8f,
                new List<LayoutSlot> { Slot("dup", 0.2f, 0.5f), Slot("dup", 0.8f, 0.5f) }, Gap, MinScale, MaxScale));
        }
    }
}
