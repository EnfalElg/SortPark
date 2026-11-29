using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Uses the game's real geometry at board scale 1 (capacity-4 bottles 2.6 apart).</summary>
    public class FlightPathTests
    {
        internal const float SourceX = -1.3f, DestinationX = 1.3f;
        internal const float Mouth = 3.55f, Radius = 0.4f, Clearance = 0.25f, Arc = 0.25f;
        internal const float FirstSlotY = 0.426f, SlotStep = 0.82f;
        internal const float BaseDuration = 0.42f, ReferenceLength = 4f, EasePower = 1.7f, EntrySteepness = 0.35f;

        internal static float HoverY => Mouth + Radius + Clearance;
        internal static float ExitY => Mouth + Radius;

        /// <summary>Flight of the group ball k (0 = top, hovering) into destination slot <paramref name="slot"/>.</summary>
        internal static FlightPath Path(int k, int slot, float easePower = EasePower)
        {
            float startY = HoverY - k * SlotStep;
            float apexY = Math.Max(Math.Max(startY, ExitY), HoverY) + Arc;
            return new FlightPath(SourceX, startY, ExitY, DestinationX, HoverY, FirstSlotY + slot * SlotStep, apexY,
                                  EntrySteepness, BaseDuration, ReferenceLength, easePower);
        }

        [Test]
        public void StartsAtStartAndEndsInTheSlot()
        {
            FlightPath path = Path(1, 2);

            path.Evaluate(0f, out float x0, out float y0);
            path.Evaluate(path.Duration, out float x1, out float y1);
            path.Evaluate(path.Duration + 1f, out float x2, out float y2);

            Assert.AreEqual(SourceX, x0, 1e-4f);
            Assert.AreEqual(HoverY - SlotStep, y0, 1e-4f);
            Assert.AreEqual(DestinationX, x1, 1e-4f);
            Assert.AreEqual(FirstSlotY + 2 * SlotStep, y1, 1e-4f);
            Assert.AreEqual(x1, x2, 1e-6f, "Evaluation is clamped after arrival.");
            Assert.AreEqual(y1, y2, 1e-6f);
        }

        [Test]
        public void BallInsideTheSource_RisesStraightBeforeMovingSideways()
        {
            FlightPath path = Path(2, 0);
            for (float t = 0f; t < path.Duration; t += 0.002f)
            {
                path.Evaluate(t, out float x, out float y);
                if (y >= ExitY - 1e-3f) break;
                Assert.AreEqual(SourceX, x, 1e-4f, "No sideways motion until the ball is out of the source.");
            }
        }

        [Test]
        public void DescentIntoDestination_IsStraightDown()
        {
            FlightPath path = Path(0, 0);
            for (float t = 0f; t <= path.Duration; t += 0.002f)
            {
                path.Evaluate(t, out float x, out float y);
                if (y < Mouth) Assert.AreEqual(DestinationX, x, 1e-4f, "Inside the destination the ball moves straight down.");
            }
        }

        [Test]
        public void SpeedNeverDropsAtTheMouth_AndNeverDecreases()
        {
            FlightPath path = Path(0, 0);
            float previousSpeed = -1f;
            for (float t = 0.01f; t <= path.Duration; t += 0.005f)
            {
                float speed = path.SpeedAt(t);
                Assert.GreaterOrEqual(speed, previousSpeed - 1e-4f);
                previousSpeed = speed;
            }

            // Find when the ball passes the entry height on its way down and check it is moving fast there.
            float entryTime = TimeOfFirstDescentBelow(path, HoverY);
            Assert.Greater(path.SpeedAt(entryTime), 0.5f * path.SpeedAt(path.Duration));
        }

        [Test]
        public void MeasuredMotion_IsContinuousAcrossSegmentJoints()
        {
            FlightPath path = Path(1, 1);
            const float dt = 1f / 240f;
            float maxStep = path.SpeedAt(path.Duration) * dt * 1.25f;

            path.Evaluate(0f, out float px, out float py);
            float previousStep = 0f;
            for (float t = dt; t <= path.Duration; t += dt)
            {
                path.Evaluate(t, out float x, out float y);
                float step = Distance(px, py, x, y);
                Assert.LessOrEqual(step, maxStep, $"Position jump at t={t:0.000}.");
                if (t > 0.05f)
                    Assert.Less(Math.Abs(step - previousStep), 0.15f * maxStep + 1e-4f, $"Speed jump at t={t:0.000}.");
                previousStep = step;
                px = x;
                py = y;
            }
        }

        [Test]
        public void DirectionIsVerticalWhenEnteringTheDestination()
        {
            FlightPath path = Path(0, 0);
            float entryTime = TimeOfFirstDescentBelow(path, HoverY);
            path.Evaluate(entryTime - 0.01f, out float ax, out float ay);
            path.Evaluate(entryTime + 0.01f, out float bx, out float by);

            Assert.Less(Math.Abs(bx - ax), 0.1f * Math.Abs(by - ay), "Entry must be (almost) vertical, not a sideways swerve.");
            Assert.Less(by, ay);
        }

        [Test]
        public void Duration_ScalesWithSquareRootOfLength()
        {
            FlightPath shortPath = Path(0, 3);
            FlightPath longPath = Path(0, 0);
            Assert.Greater(longPath.Length, shortPath.Length);
            float expectedRatio = (float)Math.Sqrt(longPath.Length / shortPath.Length);
            Assert.AreEqual(expectedRatio, longPath.Duration / shortPath.Duration, 1e-3f);
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlightPath(0, 0, 1, 1, 1, 0, 2, 0.35f, 0f, 4f, 1.7f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlightPath(0, 0, 1, 1, 1, 0, 2, 0.35f, 0.4f, 4f, 0.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlightPath(0, 0, 1, 1, 1, 0, 2, -1f, 0.4f, 4f, 1.7f));
        }

        internal static float TimeOfFirstDescentBelow(FlightPath path, float height)
        {
            bool wasAbove = false;
            for (float t = 0f; t <= path.Duration; t += 0.001f)
            {
                path.Evaluate(t, out float x, out float y);
                if (y > height + 1e-3f) wasAbove = true;
                if (wasAbove && x > DestinationX - 1e-3f && y <= height) return t;
            }
            return path.Duration;
        }

        private static float Distance(float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
