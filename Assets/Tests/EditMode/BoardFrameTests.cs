using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Filling the screen with one uniform magnification of the solved layout (and the Continue row rule).</summary>
    public class BoardFrameTests
    {
        private static readonly LayoutBounds Area = new LayoutBounds(-2.5f, -4f, 2.5f, 4f);

        private static List<LayoutSlot> Row(float y, params float[] xs) =>
            xs.Select((x, i) => new LayoutSlot($"b{y}_{i}", x, y, 1.166f, 3.4f)).ToList();

        [Test]
        public void Fill_IsLimitedByTheTighterDirection_AndCentresHorizontally()
        {
            var wide = new LayoutBounds(-1f, -1f, 1f, 0f); // 2 x 1: width-limited (5 / 2 = 2.5 < 8 / 1)
            BoardFrame frame = BoardFrame.Fill(wide, Area, 10f, 0.5f);
            Assert.AreEqual(2.5f, frame.Zoom, 1e-4f);
            LayoutBounds placed = frame.Apply(wide);
            Assert.AreEqual(Area.Width, placed.Width, 1e-4f, "Fills the width exactly.");
            Assert.AreEqual(0f, placed.CenterX, 1e-4f, "Centred.");
            Assert.IsTrue(placed.IsInside(Area));

            var tall = new LayoutBounds(0f, 0f, 1f, 4f); // height-limited (8 / 4 = 2 < 5 / 1)
            frame = BoardFrame.Fill(tall, Area, 10f, 0.5f);
            Assert.AreEqual(2f, frame.Zoom, 1e-4f);
            Assert.AreEqual(Area.Height, frame.Apply(tall).Height, 1e-4f, "Stops before leaving the area vertically.");
            Assert.IsTrue(frame.Apply(tall).IsInside(Area));
        }

        [Test]
        public void Fill_RespectsTheMaxZoom_AndKeepsTheVerticalPlacement()
        {
            var content = new LayoutBounds(-0.5f, 1f, 0.5f, 2f); // free space: 5 below, 2 above
            float below = BoardFrame.FreeBelow(content, Area);
            Assert.AreEqual(5f / 7f, below, 1e-4f);
            BoardFrame frame = BoardFrame.Fill(content, Area, 1.5f, below);
            Assert.AreEqual(1.5f, frame.Zoom, 1e-4f, "Capped.");
            LayoutBounds placed = frame.Apply(content);
            float freeBelow = placed.MinY - Area.MinY, freeAbove = Area.MaxY - placed.MaxY;
            Assert.AreEqual(5f / 2f, freeBelow / freeAbove, 1e-3f, "The designer's vertical bias is kept.");
        }

        [Test]
        public void WithFrame_MagnifiesTheWholeLayout_KeepingEveryRelativePosition()
        {
            List<LayoutSlot> slots = Row(0.5f, 0.35f, 0.5f, 0.65f);
            slots.AddRange(Row(0.1f, 0.42f, 0.58f));
            BoardFit fit = BoardFit.Compute(Area.MinX, Area.MinY, Area.Width, Area.Height, slots, 0.1f, 0.3f, 3f);
            BoardFrame frame = new BoardFrame(1.4f, 0.3f, -0.2f);
            BoardFit framed = fit.WithFrame(frame);

            Assert.AreEqual(fit.Scale * 1.4f, framed.Scale, 1e-5f);
            Assert.AreEqual(fit.Scale, framed.BaseScale, 1e-6f);
            foreach (LayoutSlot a in slots)
            foreach (LayoutSlot b in slots)
            {
                fit.TryGetAnchor(a.BottleId, out float ax, out float ay);
                fit.TryGetAnchor(b.BottleId, out float bx, out float by);
                framed.TryGetAnchor(a.BottleId, out float fax, out float fay);
                framed.TryGetAnchor(b.BottleId, out float fbx, out float fby);
                // Every gap grows exactly with the bottles: gap / scale is unchanged.
                Assert.AreEqual((bx - ax) / fit.Scale, (fbx - fax) / framed.Scale, 1e-4f);
                Assert.AreEqual((by - ay) / fit.Scale, (fby - fay) / framed.Scale, 1e-4f);
            }
            BoardFit twice = framed.WithFrame(frame);
            framed.TryGetAnchor("b0.5_0", out float x1, out float y1);
            twice.TryGetAnchor("b0.5_0", out float x2, out float y2);
            Assert.AreEqual(x1, x2, 1e-4f, "Framing applies to the solved layout, never compounds.");
            Assert.AreEqual(y1, y2, 1e-4f);
        }

        [Test]
        public void ReservedContent_IsTheLevelPlusOneBottleInTheChosenRowOnly()
        {
            List<LayoutSlot> slots = Row(0.8f, 0.3f, 0.5f, 0.7f);
            slots.AddRange(Row(0.2f, 0.4f, 0.6f));
            BoardFit fit = BoardFit.Compute(Area.MinX, Area.MinY, Area.Width, Area.Height, slots, 0.1f, 0.3f, 3f);
            float s = fit.BaseScale;
            Assert.IsTrue(ExtraBottlePlacement.TryPlan(slots, "extra", 1.166f, 3.4f, 0.3f, 0.02f,
                c => BoardFit.FitsAtScale(Area.Width, Area.Height, c, 0.1f, s), out ExtraBottlePlan plan));
            Assert.AreEqual(slots.Count + 1, plan.Slots.Count, "Exactly one bottle is reserved.");
            Assert.AreEqual(0.2f, plan.RowY, 1e-4f, "In the row the booster picks (fewest bottles).");
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Y > 0.5f) Assert.AreEqual(slots[i].X, plan.Slots[i].X, 1e-6f, "Other rows are not touched.");

            var level = LayoutBounds.Of(slots, BoardFit.AnchorsAtScale(Area.MinX, Area.MinY, Area.Width, Area.Height, slots, s), s);
            var reserved = LayoutBounds.Of(plan.Slots, BoardFit.AnchorsAtScale(Area.MinX, Area.MinY, Area.Width, Area.Height, plan.Slots, s), s);
            BoardFrame frame = BoardFrame.Fill(level.Union(reserved), Area, 10f, 0.5f);
            Assert.Greater(frame.Zoom, 1f, "This sparse layout grows.");
            Assert.IsTrue(frame.Apply(reserved).IsInside(Area), "The reserved bottle fits at the filled scale.");
            Assert.IsTrue(frame.Apply(level).IsInside(Area));
        }

        [Test]
        public void ContinueRows_KeepTheirSpacing_AndMayPassTheEdge()
        {
            List<LayoutSlot> slots = Row(0.5f, 0f, 0.25f, 0.5f, 0.75f, 1f);
            Assert.IsTrue(ExtraBottlePlacement.TryPlan(slots, "x", 1.166f, 3.4f, 0.3f, 0.02f, null, out ExtraBottlePlan squeezed));
            float[] xs = squeezed.Slots.Select(sl => sl.X).OrderBy(x => x).ToArray();
            Assert.AreEqual(0.2f, xs[1] - xs[0], 1e-4f, "The booster squeezes a full row into 0..1.");

            Assert.IsTrue(ExtraBottlePlacement.TryPlan(slots, "x", 1.166f, 3.4f, 0.3f, 0.02f, null, out ExtraBottlePlan kept, keepRowSpacing: true));
            xs = kept.Slots.Select(sl => sl.X).OrderBy(x => x).ToArray();
            Assert.AreEqual(0.25f, xs[1] - xs[0], 1e-4f, "Continue keeps the row's spacing...");
            Assert.AreEqual(-0.125f, xs[0], 1e-4f, "...centred, past the edges.");
            Assert.AreEqual(1.125f, xs[xs.Length - 1], 1e-4f);

            BoardFit fit = BoardFit.Compute(Area.MinX, Area.MinY, Area.Width, Area.Height, slots, 0.1f, 0.3f, 3f);
            Assert.IsFalse(BoardFit.SpacingHoldsAtScale(Area.Width, Area.Height, squeezed.Slots, 0.1f, fit.BaseScale),
                           "A squeezed full row collides at the level scale.");
            Assert.IsTrue(BoardFit.SpacingHoldsAtScale(Area.Width, Area.Height, kept.Slots, 0.1f, fit.BaseScale),
                          "The spacing-keeping row doesn't: shrinking the board is enough.");

            var content = LayoutBounds.Of(kept.Slots, BoardFit.AnchorsAtScale(Area.MinX, Area.MinY, Area.Width, Area.Height, kept.Slots, fit.BaseScale), fit.BaseScale);
            BoardFrame shrunk = BoardFrame.Fill(content, Area, 1f, 0.5f);
            Assert.Less(shrunk.Zoom, 1f);
            Assert.IsTrue(shrunk.Apply(content).IsInside(Area));
            Assert.AreEqual(Area.Width, shrunk.Apply(content).Width, 1e-3f, "Shrinks just enough.");
        }
    }
}
