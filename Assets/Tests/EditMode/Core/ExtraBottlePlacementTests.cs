using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Runtime row layout for the Extra Bottle booster, solved by the existing BoardFit.</summary>
    public class ExtraBottlePlacementTests
    {
        // Same sizes as the default BoardLayoutSettings.
        private const float Width = 1.166f, Headroom = 1.1f, Gap = 0.15f;
        private const float DefaultSpacing = 0.3f, RowTolerance = 0.02f;
        private const float AreaWidth = 9f, AreaHeight = 14f, MinScale = 0.3f, MaxScale = 1.25f;
        private const float Eps = 1e-4f;
        private static readonly BoardMetrics Unit = new BoardMetrics(1f, 0.8f, 0.02f, Width, 0.026f, 0.264f);

        private static float FootprintHeight(int capacity) => Unit.BottleBodyHeight(capacity) + Headroom;

        private static LayoutSlot Slot(string id, float x, float y, int capacity = 4) => new LayoutSlot(id, x, y, Width, FootprintHeight(capacity));

        private static ExtraBottlePlan Add(IReadOnlyList<LayoutSlot> slots, string id = "extra_1")
        {
            return ExtraBottlePlacement.Plan(slots, id, Width, FootprintHeight(4), DefaultSpacing, RowTolerance);
        }

        private static BoardFit Fit(IReadOnlyList<LayoutSlot> slots, float areaWidth = AreaWidth, float areaHeight = AreaHeight,
                                    float minScale = MinScale)
        {
            return BoardFit.Compute(0f, 0f, areaWidth, areaHeight, slots, Gap, minScale, MaxScale);
        }

        private static LayoutSlot Find(ExtraBottlePlan plan, string id) => plan.Slots.Single(s => s.BottleId == id);

        /// <summary>Same criterion as BoardFit: every pair keeps the gap horizontally or vertically, in world units.</summary>
        private static void AssertNoOverlap(IReadOnlyList<LayoutSlot> slots, BoardFit fit)
        {
            float s = fit.Scale;
            for (int i = 0; i < slots.Count; i++)
            {
                for (int j = i + 1; j < slots.Count; j++)
                {
                    LayoutSlot a = slots[i], b = slots[j];
                    Assert.IsTrue(fit.TryGetAnchor(a.BottleId, out float ax, out float ay));
                    Assert.IsTrue(fit.TryGetAnchor(b.BottleId, out float bx, out float by));
                    bool horizontal = Math.Abs(ax - bx) >= ((a.Width + b.Width) * 0.5f + Gap) * s - Eps;
                    LayoutSlot lower = ay <= by ? a : b;
                    bool vertical = Math.Abs(ay - by) >= (lower.Height + Gap) * s - Eps;
                    Assert.IsTrue(horizontal || vertical, $"'{a.BottleId}' and '{b.BottleId}' overlap at scale {s:0.###}.");
                }
            }
        }

        private static List<LayoutSlot> TwoRows() => new List<LayoutSlot>
        {
            Slot("top_left", 0.2f, 0.55f, 4), Slot("top_middle", 0.5f, 0.55f, 3), Slot("top_right", 0.8f, 0.55f, 5),
            Slot("bottom_left", 0.33f, 0.1f, 2), Slot("bottom_right", 0.67f, 0.1f, 2)
        };

        // ---------------------------------------------------------------- row choice

        [Test]
        public void NewBottleJoinsTheRowWithTheFewestBottles()
        {
            ExtraBottlePlan plan = Add(TwoRows());

            Assert.AreEqual(0.1f, plan.RowY, Eps);
            CollectionAssert.AreEqual(new[] { "bottom_left", "bottom_right", "extra_1" }, plan.RowBottleIds);
            Assert.AreEqual(0.1f, Find(plan, "extra_1").Y, Eps, "The row keeps its baseline.");
        }

        [Test]
        public void EqualRows_TheUppermostRowWins()
        {
            var slots = new List<LayoutSlot>
            {
                Slot("low_a", 0.3f, 0.2f), Slot("low_b", 0.7f, 0.2f),
                Slot("high_a", 0.3f, 0.7f), Slot("high_b", 0.7f, 0.7f)
            };

            ExtraBottlePlan plan = Add(slots);

            Assert.AreEqual(0.7f, plan.RowY, Eps);
            CollectionAssert.AreEqual(new[] { "high_a", "high_b", "extra_1" }, plan.RowBottleIds);
            Assert.AreEqual(plan.RowBottleIds, Add(slots).RowBottleIds, "Deterministic.");
        }

        [Test]
        public void BottlesWithinTheTolerance_FormOneRow()
        {
            var slots = new List<LayoutSlot>
            {
                Slot("a", 0.2f, 0.55f), Slot("b", 0.5f, 0.56f), Slot("c", 0.8f, 0.545f),
                Slot("d", 0.5f, 0.1f)
            };

            ExtraBottlePlan plan = Add(slots);

            CollectionAssert.AreEqual(new[] { "d", "extra_1" }, plan.RowBottleIds, "a, b, c are one row of three.");
        }

        // ---------------------------------------------------------------- row layout

        [Test]
        public void RowKeepsItsOrderAndIsEvenlyRespaced_AroundItsCentre()
        {
            var slots = new List<LayoutSlot>
            {
                Slot("c", 0.7f, 0.5f), Slot("a", 0.3f, 0.5f), Slot("b", 0.5f, 0.5f),
                Slot("x1", 0.1f, 0.0f), Slot("x2", 0.4f, 0.0f), Slot("x3", 0.7f, 0.0f), Slot("x4", 0.95f, 0.0f)
            };

            ExtraBottlePlan plan = Add(slots);

            CollectionAssert.AreEqual(new[] { "a", "b", "c", "extra_1" }, plan.RowBottleIds, "Left-to-right order kept, new bottle on the right.");
            float[] xs = plan.RowBottleIds.Select(id => Find(plan, id).X).ToArray();
            Assert.That(xs, Is.EqualTo(new[] { 0.2f, 0.4f, 0.6f, 0.8f }).Within(Eps), "Same spacing, centred where the row was.");
            Assert.AreEqual(0.5f, (xs[0] + xs[3]) * 0.5f, Eps);
        }

        [Test]
        public void EvenRow_EachBottleMovesOnlyHalfASpacing()
        {
            ExtraBottlePlan plan = Add(TwoRows());

            Assert.AreEqual(0.33f - 0.17f, Find(plan, "bottom_left").X, Eps);
            Assert.AreEqual(0.67f - 0.17f, Find(plan, "bottom_right").X, Eps);
            Assert.AreEqual(0.84f, Find(plan, "extra_1").X, Eps);
        }

        [Test]
        public void RowNearTheEdge_IsShiftedBackInside()
        {
            var slots = new List<LayoutSlot> { Slot("a", 0.6f, 0.5f), Slot("b", 0.9f, 0.5f), Slot("other", 0.5f, 0.0f), Slot("other2", 0.2f, 0f), Slot("other3", 0.8f, 0f) };

            ExtraBottlePlan plan = Add(slots);

            Assert.That(plan.RowBottleIds.Select(id => Find(plan, id).X).ToArray(), Is.EqualTo(new[] { 0.4f, 0.7f, 1.0f }).Within(Eps));
        }

        [Test]
        public void FullWidthRow_SpreadsOverTheWholeRange()
        {
            var slots = new List<LayoutSlot>
            {
                Slot("a", 0f, 0.5f), Slot("b", 0.5f, 0.5f), Slot("c", 1f, 0.5f),
                Slot("o1", 0.1f, 0f), Slot("o2", 0.4f, 0f), Slot("o3", 0.7f, 0f), Slot("o4", 0.9f, 0f)
            };

            ExtraBottlePlan plan = Add(slots);

            Assert.That(plan.RowBottleIds.Select(id => Find(plan, id).X).ToArray(),
                        Is.EqualTo(new[] { 0f, 1f / 3f, 2f / 3f, 1f }).Within(Eps));
        }

        [Test]
        public void SingleBottleRow_UsesTheOtherRowsSpacing()
        {
            var slots = new List<LayoutSlot>
            {
                Slot("t1", 0.2f, 0.6f), Slot("t2", 0.5f, 0.6f), Slot("t3", 0.8f, 0.6f),
                Slot("lone", 0.5f, 0.1f)
            };

            ExtraBottlePlan plan = Add(slots);

            Assert.AreEqual(0.35f, Find(plan, "lone").X, Eps);
            Assert.AreEqual(0.65f, Find(plan, "extra_1").X, Eps);
        }

        [Test]
        public void OnlyBottle_UsesTheDefaultSpacing()
        {
            ExtraBottlePlan plan = Add(new List<LayoutSlot> { Slot("only", 0.5f, 0.3f) });

            Assert.AreEqual(0.5f - DefaultSpacing / 2f, Find(plan, "only").X, Eps);
            Assert.AreEqual(0.5f + DefaultSpacing / 2f, Find(plan, "extra_1").X, Eps);
        }

        [Test]
        public void OtherRowsKeepTheirSlotsExactly()
        {
            List<LayoutSlot> before = TwoRows();

            ExtraBottlePlan plan = Add(before);

            foreach (LayoutSlot slot in before.Where(s => s.Y > 0.5f))
            {
                LayoutSlot after = Find(plan, slot.BottleId);
                Assert.AreEqual((slot.X, slot.Y, slot.Width, slot.Height), (after.X, after.Y, after.Width, after.Height), slot.BottleId);
            }
        }

        [Test]
        public void ExistingCapacitiesAreKept_AndTheNewBottleHasItsOwnFootprint()
        {
            List<LayoutSlot> before = TwoRows();

            ExtraBottlePlan plan = Add(before);

            foreach (LayoutSlot slot in before)
                Assert.AreEqual(slot.Height, Find(plan, slot.BottleId).Height, slot.BottleId);
            Assert.AreEqual(FootprintHeight(4), Find(plan, "extra_1").Height);
            Assert.AreEqual(before.Count + 1, plan.Slots.Count);
            Assert.AreEqual("extra_1", plan.Slots.Last().BottleId);
        }

        [Test]
        public void RejectsADuplicateId()
        {
            Assert.Throws<ArgumentException>(() => Add(TwoRows(), "top_left"));
        }

        // ---------------------------------------------------------------- BoardFit on the result

        [Test]
        public void FitAfterInsertion_IsOneSharedScaleWithoutOverlaps()
        {
            ExtraBottlePlan plan = Add(TwoRows());

            BoardFit fit = Fit(plan.Slots);

            foreach (LayoutSlot slot in plan.Slots) Assert.IsTrue(fit.TryGetAnchor(slot.BottleId, out _, out _), slot.BottleId);
            Assert.Greater(fit.Scale, 0f);
            Assert.IsFalse(fit.HasUnavoidableOverlaps);
            AssertNoOverlap(plan.Slots, fit);
        }

        [Test]
        public void LongBottleBelowAnotherRow_StaysClear()
        {
            // A tall bottle in the low row reaches up towards the upper row: the new upper-row bottle must not land on it.
            var slots = new List<LayoutSlot>
            {
                Slot("tall", 0.75f, 0.0f, 9), Slot("low", 0.25f, 0.0f, 2), Slot("low2", 0.5f, 0.0f, 2),
                Slot("up_a", 0.35f, 0.45f, 3), Slot("up_b", 0.6f, 0.45f, 3)
            };
            BoardFit before = Fit(slots);

            ExtraBottlePlan plan = Add(slots);
            BoardFit after = Fit(plan.Slots);

            Assert.AreEqual(0.45f, plan.RowY, Eps, "The upper row has fewer bottles.");
            AssertNoOverlap(plan.Slots, after);
            Assert.LessOrEqual(after.Scale, before.Scale + Eps);
        }

        [Test]
        public void DenseRow_NeedsASmallerScale_AndReportsReadability()
        {
            // One full-width row: its spacing sets the scale, and a seventh bottle tightens it.
            var slots = new List<LayoutSlot>();
            for (int i = 0; i < 6; i++) slots.Add(Slot("b" + i, i / 5f, 0.2f, 6));
            BoardFit before = Fit(slots, 7f, 12f, minScale: 0.8f);
            Assume.That(before.IsBelowMinScale, Is.False);

            ExtraBottlePlan plan = Add(slots);
            BoardFit after = Fit(plan.Slots, 7f, 12f, minScale: 0.8f);

            Assert.Less(after.Scale, before.Scale, "One more bottle in a full row needs a smaller shared scale.");
            Assert.IsTrue(after.IsBelowMinScale);
            Assert.IsTrue(after.Warnings.Any(w => w.Contains("readability")));
            AssertNoOverlap(plan.Slots, after);
        }

        [Test]
        public void AnchorsAtScale_MatchTheFit_AndTheOldLayoutStaysClearWhenShrunk()
        {
            List<LayoutSlot> slots = TwoRows();
            BoardFit before = Fit(slots);
            var atFitScale = BoardFit.AnchorsAtScale(0f, 0f, AreaWidth, AreaHeight, slots, before.Scale);
            foreach (LayoutSlot slot in slots)
            {
                before.TryGetAnchor(slot.BottleId, out float x, out float y);
                Assert.AreEqual(x, atFitScale[slot.BottleId].x, Eps);
                Assert.AreEqual(y, atFitScale[slot.BottleId].y, Eps);
            }

            // The shrink phase of the insertion animation: the old arrangement at every smaller scale is overlap-free.
            float after = Fit(Add(slots).Slots).Scale;
            for (int k = 0; k <= 10; k++)
            {
                float scale = before.Scale + (after - before.Scale) * k / 10f;
                var anchors = BoardFit.AnchorsAtScale(0f, 0f, AreaWidth, AreaHeight, slots, scale);
                for (int i = 0; i < slots.Count; i++)
                {
                    for (int j = i + 1; j < slots.Count; j++)
                    {
                        var a = anchors[slots[i].BottleId];
                        var c = anchors[slots[j].BottleId];
                        float bodyA = (slots[i].Height - Headroom) * scale, bodyC = (slots[j].Height - Headroom) * scale;
                        Assert.IsFalse(LayoutTransition.Overlaps(a.x, a.y, Width * scale, bodyA, c.x, c.y, Width * scale, bodyC),
                                       $"{slots[i].BottleId} / {slots[j].BottleId} overlap at scale {scale:0.###}");
                    }
                }
            }
        }

        [Test]
        public void RepeatedUse_KeepsEveryRowOrderedAndOverlapFree()
        {
            List<LayoutSlot> slots = TwoRows();
            var placedInto = new List<float>();

            for (int n = 1; n <= 4; n++)
            {
                ExtraBottlePlan plan = Add(slots, "extra_" + n);
                placedInto.Add(plan.RowY);
                slots = plan.Slots;

                float[] xs = plan.RowBottleIds.Select(id => slots.Single(s => s.BottleId == id).X).ToArray();
                for (int k = 1; k < xs.Length; k++) Assert.Greater(xs[k], xs[k - 1], "Order kept after each insertion.");
                AssertNoOverlap(slots, Fit(slots));
            }

            // 3 + 2 -> bottom (3/3) -> tie: top (4/3) -> bottom (4/4) -> tie: top.
            Assert.That(placedInto.ToArray(), Is.EqualTo(new[] { 0.1f, 0.55f, 0.1f, 0.55f }).Within(Eps));
            Assert.AreEqual(9, slots.Count);
        }

        // ---------------------------------------------------------------- fixed scale (the booster's rule)

        /// <summary>The booster's planning: the preferred row whose result still fits at the given board scale.</summary>
        private static bool TryAddAtScale(IReadOnlyList<LayoutSlot> slots, float scale, float areaWidth, float areaHeight,
                                          string id, out ExtraBottlePlan plan)
        {
            return ExtraBottlePlacement.TryPlan(slots, id, Width, FootprintHeight(4), DefaultSpacing, RowTolerance,
                candidate => BoardFit.FitsAtScale(areaWidth, areaHeight, candidate, Gap, scale), out plan);
        }

        /// <summary>
        /// At a fixed scale, in world units: every footprint inside the area and every pair keeping the gap
        /// horizontally or vertically (the BoardFit criterion).
        /// </summary>
        private static void AssertClearAtScale(IReadOnlyList<LayoutSlot> slots, float scale, float areaWidth, float areaHeight)
        {
            var anchors = BoardFit.AnchorsAtScale(0f, 0f, areaWidth, areaHeight, slots, scale);
            foreach (LayoutSlot slot in slots)
            {
                var a = anchors[slot.BottleId];
                Assert.GreaterOrEqual(a.x - slot.Width * scale * 0.5f, -Eps, $"'{slot.BottleId}' leaves the area on the left.");
                Assert.LessOrEqual(a.x + slot.Width * scale * 0.5f, areaWidth + Eps, $"'{slot.BottleId}' leaves the area on the right.");
                Assert.GreaterOrEqual(a.y, -Eps, $"'{slot.BottleId}' leaves the area at the bottom.");
                Assert.LessOrEqual(a.y + slot.Height * scale, areaHeight + Eps, $"'{slot.BottleId}' leaves the area at the top.");
            }
            for (int i = 0; i < slots.Count; i++)
            {
                for (int j = i + 1; j < slots.Count; j++)
                {
                    LayoutSlot a = slots[i], b = slots[j];
                    var pa = anchors[a.BottleId];
                    var pb = anchors[b.BottleId];
                    bool horizontal = Math.Abs(pa.x - pb.x) >= ((a.Width + b.Width) * 0.5f + Gap) * scale - Eps;
                    LayoutSlot lower = pa.y <= pb.y ? a : b;
                    bool vertical = Math.Abs(pa.y - pb.y) >= (lower.Height + Gap) * scale - Eps;
                    Assert.IsTrue(horizontal || vertical, $"'{a.BottleId}' and '{b.BottleId}' overlap at scale {scale:0.###}.");
                }
            }
        }

        private static int RowCount(IReadOnlyList<LayoutSlot> slots, float y) => slots.Count(s => Math.Abs(s.Y - y) <= RowTolerance);

        // Top row of five over the full width, bottom row of three; at 7 x 20 the top row's spacing sets the scale,
        // so a row holds at most five bottles at that scale.
        private const float NarrowWidth = 7f, TallHeight = 20f;

        private static List<LayoutSlot> FivePlusThree()
        {
            var slots = new List<LayoutSlot>();
            for (int k = 0; k < 5; k++) slots.Add(Slot("top_" + k, k / 4f, 0.55f));
            for (int k = 0; k < 3; k++) slots.Add(Slot("bottom_" + k, 0.25f + k / 4f, 0.1f));
            return slots;
        }

        [Test]
        public void FivePlusThree_TakesExactlyTwoMore_AtTheSameScale()
        {
            List<LayoutSlot> slots = FivePlusThree();
            float scale = Fit(slots, NarrowWidth, TallHeight).Scale;
            var sixInARow = Enumerable.Range(0, 6).Select(k => Slot("t" + k, k / 5f, 0.55f)).ToList();
            Assume.That(BoardFit.FitsAtScale(NarrowWidth, TallHeight, sixInARow, Gap, scale), Is.False, "Five per row is the limit here.");

            Assert.IsTrue(TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_1", out ExtraBottlePlan first));
            slots = first.Slots;
            Assert.AreEqual((5, 4), (RowCount(slots, 0.55f), RowCount(slots, 0.1f)));
            AssertClearAtScale(slots, scale, NarrowWidth, TallHeight);

            Assert.IsTrue(TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_2", out ExtraBottlePlan second));
            slots = second.Slots;
            Assert.AreEqual((5, 5), (RowCount(slots, 0.55f), RowCount(slots, 0.1f)));
            AssertClearAtScale(slots, scale, NarrowWidth, TallHeight);

            Assert.IsFalse(TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_3", out ExtraBottlePlan third), "Both rows are full.");
            Assert.IsNull(third);
            Assert.AreEqual(10, slots.Count);
        }

        [Test]
        public void FullLayout_IsRejected_AndTheSlotsAreUntouched()
        {
            var slots = new List<LayoutSlot>();
            for (int k = 0; k < 5; k++)
            {
                slots.Add(Slot("top_" + k, k / 4f, 0.55f));
                slots.Add(Slot("bottom_" + k, k / 4f, 0.1f));
            }
            float scale = Fit(slots, NarrowWidth, TallHeight).Scale;
            var before = slots.ToList();

            Assert.IsFalse(TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_1", out ExtraBottlePlan plan));

            Assert.IsNull(plan);
            CollectionAssert.AreEqual(before, slots);
        }

        [Test]
        public void FixedScale_AddedBottleHasTheSameFootprint_AndTheScaleStillFitsEveryStep()
        {
            List<LayoutSlot> slots = FivePlusThree();
            float scale = Fit(slots, NarrowWidth, TallHeight).Scale;

            for (int n = 1; TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_" + n, out ExtraBottlePlan plan); n++)
            {
                slots = plan.Slots;
                LayoutSlot added = Find(plan, "extra_" + n);
                Assert.AreEqual(Width, added.Width, "Same bottle width as the others.");
                Assert.AreEqual(FootprintHeight(4), added.Height);
                Assert.IsTrue(BoardFit.FitsAtScale(NarrowWidth, TallHeight, slots, Gap, scale), "The level scale is kept.");
                Assert.GreaterOrEqual(Fit(slots, NarrowWidth, TallHeight).Scale, scale - Eps, "No smaller scale is needed.");
                AssertClearAtScale(slots, scale, NarrowWidth, TallHeight);
            }
        }

        [Test]
        public void PreferredRowWithoutRoom_FallsBackToAnotherRow()
        {
            // The upper row has fewer bottles, but respacing it would put a bottle over the tall one at x = 0.
            var slots = new List<LayoutSlot>
            {
                Slot("tall", 0f, 0f, 12), Slot("short_a", 0.5f, 0f, 2), Slot("short_b", 1f, 0f, 2),
                Slot("up_a", 0.3f, 0.6f), Slot("up_b", 0.7f, 0.6f)
            };
            float scale = BoardFit.Compute(0f, 0f, NarrowWidth, TallHeight, slots, Gap, MinScale, 1f).Scale;
            Assume.That(BoardFit.FitsAtScale(NarrowWidth, TallHeight, Add(slots).Slots, Gap, scale), Is.False, "The upper row is blocked.");

            Assert.IsTrue(TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_1", out ExtraBottlePlan plan));

            Assert.AreEqual(0f, plan.RowY, Eps, "The other row takes it.");
            CollectionAssert.AreEqual(new[] { "tall", "short_a", "short_b", "extra_1" }, plan.RowBottleIds);
            AssertClearAtScale(plan.Slots, scale, NarrowWidth, TallHeight);
        }

        [Test]
        public void PreferredRowWithRoom_IsStillChosen()
        {
            List<LayoutSlot> slots = FivePlusThree();
            float scale = Fit(slots, NarrowWidth, TallHeight).Scale;

            Assert.IsTrue(TryAddAtScale(slots, scale, NarrowWidth, TallHeight, "extra_1", out ExtraBottlePlan plan));

            Assert.AreEqual(0.1f, plan.RowY, Eps, "The less crowded row.");
            Assert.AreEqual(Add(slots).RowBottleIds, plan.RowBottleIds, "Same choice as without the fit check.");
        }

        [TestCase(6f, 1.25f)]
        [TestCase(9f, 1.25f)]
        [TestCase(9f, 0.8f)]
        [TestCase(12f, 1f)]
        [TestCase(16f, 0.6f)]
        public void RowCapacity_FollowsTheAreaAndScale(float areaWidth, float maxScale)
        {
            var slots = new List<LayoutSlot> { Slot("a", 0.3f, 0.4f), Slot("b", 0.7f, 0.4f) };
            float scale = BoardFit.Compute(0f, 0f, areaWidth, TallHeight, slots, Gap, Math.Min(MinScale, maxScale), maxScale).Scale;
            // World geometry: n bottles spread edge to edge need (n - 1) gaps of a bottle width plus the spacing.
            int expected = (int)Math.Floor((areaWidth - Width * scale) / ((Width + Gap) * scale)) + 1;

            for (int n = 1; TryAddAtScale(slots, scale, areaWidth, TallHeight, "extra_" + n, out ExtraBottlePlan plan); n++)
            {
                slots = plan.Slots;
                AssertClearAtScale(slots, scale, areaWidth, TallHeight);
            }

            Assert.AreEqual(expected, slots.Count, $"Row capacity at scale {scale:0.###} in a {areaWidth} wide area.");
        }
    }
}
