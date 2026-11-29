using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class SpiralPathTests
    {
        private const float Tolerance = 1e-4f;
        private const float Rotations = 2f, RadiusMultiplier = 0.95f, StartHeight = 0.3f;
        private static readonly BoardMetrics Metrics = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);

        // Same mapping as BottleCompletionVFX.Configure.
        private static void Shape(BoardMetrics metrics, int capacity, out float bottom, out float top, out float radius)
        {
            bottom = metrics.BottleBottomPadding + metrics.BallDiameter * StartHeight;
            top = metrics.BottleBodyHeight(capacity);
            radius = metrics.BottleWidth * 0.5f * RadiusMultiplier;
        }

        [Test]
        public void StartsAtTheBottomFrontAndEndsAtTheMouthFront()
        {
            Shape(Metrics, 4, out float bottom, out float top, out float radius);

            SpiralPath.Evaluate(0f, bottom, top, radius, Rotations, out float x0, out float y0, out float d0);
            SpiralPath.Evaluate(1f, bottom, top, radius, Rotations, out float x1, out float y1, out float d1);

            Assert.AreEqual(0f, x0, Tolerance);
            Assert.AreEqual(bottom, y0, Tolerance);
            Assert.AreEqual(1f, d0, Tolerance, "Starts in front.");
            Assert.AreEqual(0f, x1, Tolerance);
            Assert.AreEqual(top, y1, Tolerance);
            Assert.AreEqual(1f, d1, Tolerance, "Arrives at the mouth in front, where the burst plays.");
        }

        [Test]
        public void RisesSteadilyAndStaysWithinTheRadius()
        {
            Shape(Metrics, 4, out float bottom, out float top, out float radius);
            float previousY = float.MinValue, maxX = 0f;

            for (float p = 0f; p <= 1f; p += 0.002f)
            {
                SpiralPath.Evaluate(p, bottom, top, radius, Rotations, out float x, out float y, out _);
                Assert.Greater(y, previousY - 1e-6f);
                Assert.LessOrEqual(Math.Abs(x), radius + Tolerance);
                maxX = Math.Max(maxX, Math.Abs(x));
                previousY = y;
            }
            Assert.AreEqual(radius, maxX, 0.01f, "The light reaches both sides of the bottle.");
        }

        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(3f)]
        public void PassesBehindTheBottleOncePerRotation(float rotations)
        {
            int backSegments = 0;
            bool wasBehind = false;
            for (float p = 0f; p <= 1f; p += 0.001f)
            {
                SpiralPath.Evaluate(p, 0f, 1f, 1f, rotations, out _, out _, out float depth);
                bool behind = depth < 0f;
                if (behind && !wasBehind) backSegments++;
                wasBehind = behind;
            }
            Assert.AreEqual((int)rotations, backSegments);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(6)]
        public void FollowsTheActualBottleHeight(int capacity)
        {
            Shape(Metrics, capacity, out float bottom, out float top, out float radius);
            SpiralPath.Evaluate(1f, bottom, top, radius, Rotations, out _, out float y, out _);

            Assert.AreEqual(Metrics.BottleBodyHeight(capacity), y, Tolerance);
            Assert.Less(bottom, Metrics.BottleBottomPadding + Metrics.BallDiameter, "Starts near the inner floor.");
        }

        [TestCase(0.4f)]
        [TestCase(1.25f)]
        public void ScalesUniformlyWithTheBoard(float boardScale)
        {
            Shape(Metrics, 4, out float b1, out float t1, out float r1);
            Shape(Metrics.Scaled(boardScale), 4, out float b2, out float t2, out float r2);

            for (float p = 0f; p <= 1f; p += 0.05f)
            {
                SpiralPath.Evaluate(p, b1, t1, r1, Rotations, out float x1, out float y1, out _);
                SpiralPath.Evaluate(p, b2, t2, r2, Rotations, out float x2, out float y2, out _);
                Assert.AreEqual(x1 * boardScale, x2, Tolerance);
                Assert.AreEqual(y1 * boardScale, y2, Tolerance);
            }
        }

        [Test]
        public void ProgressIsClamped()
        {
            SpiralPath.Evaluate(-1f, 0f, 2f, 1f, 2f, out float xa, out float ya, out _);
            SpiralPath.Evaluate(2f, 0f, 2f, 1f, 2f, out float xb, out float yb, out _);
            Assert.AreEqual(0f, ya, Tolerance);
            Assert.AreEqual(2f, yb, Tolerance);
            Assert.AreEqual(0f, xa, Tolerance);
            Assert.AreEqual(0f, xb, Tolerance);
        }
    }
}
