using System;

namespace BallSort
{
    /// <summary>
    /// Continuous bottle-to-bottle trajectory of one ball, engine-free so scheduling can sample it in tests.
    ///
    /// Segments: optional straight rise out of the source (start → exit height), a cubic Bézier hop
    /// (exit → destination entry point), and a straight drop into the destination slot. Every joint is
    /// vertical, and the path is traversed by arc length with a single ease (u^power), so direction and speed
    /// are continuous: the ball never stops above the destination mouth.
    ///
    /// Swing: a hop between nearly aligned columns (e.g. bottles stacked in one column) would collapse into a
    /// vertical out-and-back line, where a group can't fly together without balls passing through each other. Such a
    /// hop bows sideways by up to <c>swing</c> (see <see cref="HopSwing"/>) with a smooth bump that has no slope at
    /// either end, so every joint stays vertical while the rising and falling legs never share a line. The swing is
    /// 0 for ordinary pours, which keep their exact shape.
    /// </summary>
    public sealed class FlightPath
    {
        private const int BezierSamples = 48;

        private readonly float startX, startY, entryX, entryY, endY;
        private readonly float p0Y, apexY, entryHandleY, swing;
        private readonly float riseLength, bezierLength, dropLength;
        private readonly float[] bezierCumulative;

        public float Length { get; }
        public float Duration { get; }
        public float EasePower { get; }

        /// <param name="exitY">Height the ball must reach before moving sideways (clears the source mouth).</param>
        /// <param name="entryX">Destination column x.</param>
        /// <param name="entryY">Height where the ball starts its straight drop into the destination.</param>
        /// <param name="endY">Destination slot height.</param>
        /// <param name="apexY">Height of the hop's rising control point; sets how high the arc climbs.</param>
        /// <param name="entrySteepness">
        /// Height of the descending control point above the entry, as a fraction of the horizontal distance.
        /// Larger values turn the ball downward earlier and more gently, so it drops into the bottle without a hook.
        /// </param>
        /// <param name="baseDuration">Duration for a path of <paramref name="referenceLength"/>; scales with sqrt(length).</param>
        /// <param name="easePower">1 = constant speed, 2 = constant acceleration from rest.</param>
        /// <param name="swing">Largest sideways bow of the hop, at its middle (see <see cref="HopSwing"/>); 0 = plain hop.</param>
        public FlightPath(float startX, float startY, float exitY, float entryX, float entryY, float endY, float apexY,
                          float entrySteepness, float baseDuration, float referenceLength, float easePower, float swing = 0f)
        {
            if (entrySteepness < 0f) throw new ArgumentOutOfRangeException(nameof(entrySteepness));
            if (baseDuration <= 0f || referenceLength <= 0f) throw new ArgumentOutOfRangeException(nameof(baseDuration));
            if (easePower < 1f) throw new ArgumentOutOfRangeException(nameof(easePower), "Ease power must be at least 1.");

            this.startX = startX;
            this.startY = startY;
            this.entryX = entryX;
            this.entryY = entryY;
            this.endY = Math.Min(endY, entryY);
            this.swing = swing;
            EasePower = easePower;

            p0Y = Math.Max(startY, exitY);
            this.apexY = Math.Max(apexY, Math.Max(p0Y, entryY));
            entryHandleY = Math.Max(this.apexY, entryY + entrySteepness * Math.Abs(entryX - startX));
            riseLength = p0Y - startY;
            dropLength = entryY - this.endY;

            bezierCumulative = new float[BezierSamples + 1];
            BezierPoint(0f, out float prevX, out float prevY);
            for (int i = 1; i <= BezierSamples; i++)
            {
                BezierPoint((float)i / BezierSamples, out float x, out float y);
                bezierCumulative[i] = bezierCumulative[i - 1] + Distance(prevX, prevY, x, y);
                prevX = x;
                prevY = y;
            }
            bezierLength = bezierCumulative[BezierSamples];

            Length = riseLength + bezierLength + dropLength;
            Duration = baseDuration * (float)Math.Sqrt(Math.Max(Length, 1e-4f) / referenceLength);
        }

        /// <summary>
        /// Sideways swing for a hop that must cover <paramref name="dx"/> horizontally and <paramref name="rise"/>
        /// vertically (entry height minus departure height). A hop narrower than <paramref name="minWidth"/> gets the
        /// missing width, scaled by how steep it is (full once it climbs or drops 2 × <paramref name="minWidth"/>), so
        /// hops between bottles of one row stay unchanged. Direction keeps the long vertical leg clear of the other
        /// column: a rising hop bows away from the destination, a falling one past it; aligned columns bow toward
        /// <paramref name="alignedSide"/> (-1 = left, 1 = right), e.g. toward the board's center.
        /// </summary>
        public static float HopSwing(float dx, float rise, float minWidth, float alignedSide = -1f)
        {
            if (minWidth <= 0f) return 0f;
            float missing = Math.Max(0f, minWidth - Math.Abs(dx));
            float steepness = Math.Min(1f, Math.Abs(rise) / (2f * minWidth));
            float amount = missing * steepness;
            if (amount <= 0f) return 0f;

            const float Aligned = 1e-4f;
            if (Math.Abs(dx) < Aligned) return alignedSide >= 0f ? amount : -amount;
            float towardDestination = Math.Sign(dx);
            return rise > 0f ? -towardDestination * amount : towardDestination * amount;
        }

        /// <summary>Position at <paramref name="time"/> seconds after departure (clamped to start / end).</summary>
        public void Evaluate(float time, out float x, out float y)
        {
            float u = Clamp01(time / Duration);
            EvaluateAtDistance(Length * (float)Math.Pow(u, EasePower), out x, out y);
        }

        /// <summary>Speed along the path at <paramref name="time"/> (world units per second).</summary>
        public float SpeedAt(float time)
        {
            float u = Clamp01(time / Duration);
            return Length * EasePower * (float)Math.Pow(u, EasePower - 1f) / Duration;
        }

        public void EvaluateAtDistance(float distance, out float x, out float y)
        {
            float s = Math.Max(0f, Math.Min(distance, Length));

            if (s <= riseLength)
            {
                x = startX;
                y = startY + s;
                return;
            }

            s -= riseLength;
            if (s <= bezierLength)
            {
                BezierPoint(BezierParameterAt(s), out x, out y);
                return;
            }

            s -= bezierLength;
            x = entryX;
            y = entryY - Math.Min(s, dropLength);
        }

        // Inverse of the cumulative length table (linear within a sample).
        private float BezierParameterAt(float s)
        {
            int low = 0, high = BezierSamples;
            while (high - low > 1)
            {
                int mid = (low + high) / 2;
                if (bezierCumulative[mid] < s) low = mid; else high = mid;
            }
            float segment = bezierCumulative[high] - bezierCumulative[low];
            float fraction = segment > 0f ? (s - bezierCumulative[low]) / segment : 0f;
            return (low + fraction) / BezierSamples;
        }

        // P0 = (startX, p0Y), P1 = (startX, apex), P2 = (entryX, entryHandle), P3 = (entryX, entryY), plus the swing
        // bump 16 t²(1 - t)²: 1 at the middle, 0 with zero slope at both ends (the joints stay vertical).
        private void BezierPoint(float t, out float x, out float y)
        {
            float u = 1f - t;
            float b0 = u * u * u, b1 = 3f * u * u * t, b2 = 3f * u * t * t, b3 = t * t * t;
            x = (b0 + b1) * startX + (b2 + b3) * entryX + swing * 16f * t * t * u * u;
            y = b0 * p0Y + b1 * apexY + b2 * entryHandleY + b3 * entryY;
        }

        private static float Distance(float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
