using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Steep hops between nearly aligned columns (<see cref="FlightPath.HopSwing"/>): a group pours as an overlapping,
    /// staggered stream instead of one ball after another, without balls passing through each other, and ordinary
    /// hops keep their exact shape. Metrics are the game's at board scale 1.
    /// </summary>
    public class FlightSwingTests
    {
        private const float Radius = 0.4f;
        private const float Step = 0.82f;           // ball diameter + spacing
        private const float BottomPadding = 0.026f;
        private const float TopPadding = 0.264f;
        private const float Hover = 0.25f;
        private const float Arc = 0.25f;
        private const float Stagger = 0.06f;
        private const float MinHopWidth = 2.1f;
        private const float RowHeight = 4.77f;      // capacity-4 footprint + headroom + spacing
        private static readonly float MinSeparation = 2f * Radius * 1.05f;

        private static float MouthY(float bottom, int capacity) => bottom + BottomPadding + capacity * Step + TopPadding;

        /// <summary>The lifted, top-first group of <paramref name="count"/> leaving one bottle for another, as BallTransferAnimator builds it.</summary>
        private static List<FlightPath> Pour(float dx, float sourceBottom, float destinationBottom, int count, float minHopWidth = MinHopWidth,
                                             int sourceCapacity = 4, int destinationCapacity = 4, int destinationBalls = 0)
        {
            float sourceMouth = MouthY(sourceBottom, sourceCapacity);
            float hover = sourceMouth + Radius + Hover;
            float exitY = sourceMouth + Radius;
            float entryY = MouthY(destinationBottom, destinationCapacity) + Radius + Hover;
            float swing = FlightPath.HopSwing(dx, entryY - Math.Max(hover, exitY), minHopWidth);

            var paths = new List<FlightPath>(count);
            for (int i = 0; i < count; i++)
            {
                float startY = hover - Step * i;
                float slotY = destinationBottom + BottomPadding + Radius + Step * (destinationBalls + i);
                float apexY = Math.Max(Math.Max(startY, exitY), entryY) + Arc;
                paths.Add(new FlightPath(0f, startY, exitY, dx, entryY, slotY, apexY, 0.35f, 0.42f, 4f, 1.7f, swing));
            }
            return paths;
        }

        private static float[] Schedule(List<FlightPath> paths) => GroupTransferSchedule.ComputeDepartures(paths, Stagger, MinSeparation);

        private static void AssertOverlappingStream(List<FlightPath> paths, string label)
        {
            float[] departures = Schedule(paths);
            for (int i = 1; i < paths.Count; i++)
            {
                Assert.AreEqual(departures[i - 1] + Stagger, departures[i], 0.011f, $"{label}: ball {i} leaves one stagger after ball {i - 1}.");
                Assert.Less(departures[i], departures[i - 1] + paths[i - 1].Duration, $"{label}: ball {i} leaves while ball {i - 1} is still flying.");
                Assert.GreaterOrEqual(GroupTransferSchedule.MinimumSeparation(paths, departures, i),
                                      GroupTransferSchedule.RequiredSeparation(paths[i], paths[i - 1], MinSeparation) - 1e-3f,
                                      $"{label}: ball {i} never passes through an earlier ball.");
            }
        }

        [Test]
        public void WithoutSwing_SameColumnUpwardPour_FliesOneBallAfterAnother()
        {
            // The defect being fixed: the hop collapses into a vertical out-and-back line, so ball 1 can only leave
            // once ball 0 has landed (and even then would cross it).
            List<FlightPath> paths = Pour(0f, 0f, RowHeight, 2, minHopWidth: 0f);
            float[] departures = Schedule(paths);

            Assert.GreaterOrEqual(departures[1], paths[0].Duration);
        }

        [TestCase(0f, 0f, RowHeight, 2, TestName = "SameColumn_Up_2")]
        [TestCase(0f, 0f, RowHeight, 4, TestName = "SameColumn_Up_4")]
        [TestCase(0f, RowHeight, 0f, 2, TestName = "SameColumn_Down_2")]
        [TestCase(0f, RowHeight, 0f, 4, TestName = "SameColumn_Down_4")]
        [TestCase(0.4f, 0f, RowHeight, 3, TestName = "NearlyAligned_Up")]
        [TestCase(-0.4f, RowHeight, 0f, 3, TestName = "NearlyAligned_Down")]
        [TestCase(1.27f, 0f, RowHeight, 4, TestName = "Diagonal_Up")]
        [TestCase(1.27f, RowHeight, 0f, 4, TestName = "Diagonal_Down")]
        [TestCase(1.27f, 0f, 0f, 4, TestName = "Horizontal_Neighbour")]
        [TestCase(3f, 0f, 0f, 3, TestName = "Horizontal_Far")]
        public void GroupFliesAsAStaggeredOverlappingStream(float dx, float sourceBottom, float destinationBottom, int count)
        {
            AssertOverlappingStream(Pour(dx, sourceBottom, destinationBottom, count), $"dx {dx}");
        }

        [Test]
        public void MixedCapacitiesAndPartlyFilledDestinations_StillOverlap()
        {
            AssertOverlappingStream(Pour(0f, 0f, RowHeight, 2, destinationCapacity: 2), "4 under 2");
            AssertOverlappingStream(Pour(0f, 0f, RowHeight, 2, sourceCapacity: 2, destinationBalls: 2), "2 under 4, onto 2 balls");
            AssertOverlappingStream(Pour(0f, 0f, 5.6f, 4, sourceCapacity: 5, destinationCapacity: 5), "5 under 5");
        }

        [Test]
        public void SameRowHops_KeepTheirExactShape()
        {
            Assert.AreEqual(0f, FlightPath.HopSwing(1.27f, 0f, MinHopWidth), "Neighbours in one row.");
            Assert.AreEqual(0f, FlightPath.HopSwing(-3f, 0f, MinHopWidth));
            Assert.AreEqual(0f, FlightPath.HopSwing(2.5f, 5f, MinHopWidth), "Wide enough already.");
            Assert.AreEqual(0f, FlightPath.HopSwing(0f, 5f, 0f), "Disabled.");
        }

        [Test]
        public void Swing_BowsAwayFromTheDestinationWhenRising_AndPastItWhenFalling()
        {
            Assert.Less(FlightPath.HopSwing(0.5f, 5f, MinHopWidth), 0f, "Rising to the right: bows left.");
            Assert.Greater(FlightPath.HopSwing(-0.5f, 5f, MinHopWidth), 0f, "Rising to the left: bows right.");
            Assert.Greater(FlightPath.HopSwing(0.5f, -5f, MinHopWidth), 0f, "Falling to the right: bows right.");
            Assert.AreEqual(-MinHopWidth, FlightPath.HopSwing(0f, 5f, MinHopWidth), 1e-5f, "Aligned columns: full width, to the left by default.");
            Assert.AreEqual(MinHopWidth, FlightPath.HopSwing(0f, 5f, MinHopWidth, alignedSide: 1f), 1e-5f, "...or to the side asked for.");
            Assert.Less(Math.Abs(FlightPath.HopSwing(0f, 1f, MinHopWidth)), MinHopWidth, "Shallow hops bow less.");
        }

        [Test]
        public void SwingingHop_KeepsVerticalJoints_AndItsEnds()
        {
            FlightPath plain = Pour(0f, 0f, RowHeight, 1, minHopWidth: 0f)[0];
            FlightPath swinging = Pour(0f, 0f, RowHeight, 1)[0];

            swinging.Evaluate(0f, out float sx, out float sy);
            plain.Evaluate(0f, out float px, out float py);
            Assert.AreEqual(px, sx, 1e-4f);
            Assert.AreEqual(py, sy, 1e-4f);
            swinging.Evaluate(swinging.Duration, out float ex, out float ey);
            plain.Evaluate(plain.Duration, out float qx, out float qy);
            Assert.AreEqual(qx, ex, 1e-4f, "Lands in the same slot.");
            Assert.AreEqual(qy, ey, 1e-4f);

            // Just after leaving and just before the drop the ball moves (almost) straight up / down.
            swinging.EvaluateAtDistance(0.02f, out float x0, out _);
            swinging.EvaluateAtDistance(swinging.Length - 1.2f, out float x1, out _); // inside the final drop
            Assert.AreEqual(0f, x0, 2e-3f, "Vertical departure.");
            Assert.AreEqual(0f, x1, 1e-4f, "Vertical drop into the destination.");

            float widest = 0f;
            for (float t = 0f; t <= swinging.Duration; t += 0.005f)
            {
                swinging.Evaluate(t, out float x, out _);
                widest = Math.Max(widest, Math.Abs(x));
            }
            Assert.AreEqual(MinHopWidth, widest, 0.05f, "Bows out by the swing at the middle of the hop.");
        }
    }
}
