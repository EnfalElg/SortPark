using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Timing rules for multi-ball transfers, kept engine-free so they can be unit-tested.
    /// </summary>
    public static class GroupTransferSchedule
    {
        private const float SampleStep = 1f / 120f;
        private const float SearchStep = 0.005f;

        /// <summary>
        /// Departure time of each ball (ball 0 departs at 0). Every following ball departs at the earliest time,
        /// at least <paramref name="minStagger"/> after the previous one, at which its whole flight keeps at least
        /// <see cref="RequiredSeparation"/> from every earlier ball, including balls that have already landed.
        /// Balls overlap in time freely; nobody waits for a landing unless the paths require it.
        /// </summary>
        public static float[] ComputeDepartures(IReadOnlyList<FlightPath> paths, float minStagger, float minSeparation)
        {
            if (paths == null) throw new ArgumentNullException(nameof(paths));
            if (minStagger < 0f || minSeparation < 0f) throw new ArgumentOutOfRangeException(nameof(minStagger), "Values must not be negative.");

            var departures = new float[paths.Count];
            for (int i = 1; i < departures.Length; i++)
            {
                float delay = departures[i - 1] + minStagger;
                float giveUp = departures[i - 1] + paths[i - 1].Duration + paths[i].Duration;
                while (delay < giveUp && !IsClear(paths, departures, i, delay, minSeparation))
                    delay += SearchStep;
                departures[i] = delay;
            }
            return departures;
        }

        /// <summary>
        /// Distance two balls must keep: <paramref name="minSeparation"/>, relaxed to how close they legitimately
        /// sit at the start (lifted column) and at the end (adjacent slots). Mid-flight they may never come closer.
        /// </summary>
        public static float RequiredSeparation(FlightPath a, FlightPath b, float minSeparation)
        {
            a.Evaluate(0f, out float ax0, out float ay0);
            b.Evaluate(0f, out float bx0, out float by0);
            a.Evaluate(a.Duration, out float ax1, out float ay1);
            b.Evaluate(b.Duration, out float bx1, out float by1);
            return Math.Min(minSeparation, Math.Min(Distance(ax0, ay0, bx0, by0), Distance(ax1, ay1, bx1, by1)));
        }

        /// <summary>Smallest center distance between ball <paramref name="index"/> and any earlier ball over its flight.</summary>
        public static float MinimumSeparation(IReadOnlyList<FlightPath> paths, IReadOnlyList<float> departures, int index)
        {
            float min = float.PositiveInfinity;
            float start = departures[index];
            float end = start + paths[index].Duration;
            for (float t = start; ; t += SampleStep)
            {
                float time = Math.Min(t, end);
                paths[index].Evaluate(time - start, out float x, out float y);
                for (int j = 0; j < index; j++)
                {
                    paths[j].Evaluate(time - departures[j], out float jx, out float jy);
                    min = Math.Min(min, Distance(x, y, jx, jy));
                }
                if (time >= end) break;
            }
            return min;
        }

        /// <summary>
        /// First time (≥ <paramref name="departure"/>) at which a ball flying <paramref name="path"/> is at least
        /// <paramref name="clearance"/> away from the point (<paramref name="x"/>, <paramref name="y"/>).
        /// </summary>
        public static float FirstClearTime(FlightPath path, float departure, float x, float y, float clearance)
        {
            for (float t = 0f; t < path.Duration; t += SampleStep)
            {
                path.Evaluate(t, out float px, out float py);
                if (Distance(px, py, x, y) >= clearance) return departure + t;
            }
            return departure + path.Duration;
        }

        /// <summary>Relative strength of a landing reaction <paramref name="depth"/> balls below the impact (0 = directly below).</summary>
        public static float ReactionStrength(int depth, float falloff)
        {
            if (depth < 0) throw new ArgumentOutOfRangeException(nameof(depth));
            if (falloff < 0f || falloff > 1f) throw new ArgumentOutOfRangeException(nameof(falloff), "Falloff must be in 0..1.");
            return (float)Math.Pow(falloff, depth);
        }

        private static bool IsClear(IReadOnlyList<FlightPath> paths, float[] departures, int index, float delay, float minSeparation)
        {
            const float Slack = 1e-4f;
            var requiredSquared = new float[index];
            for (int j = 0; j < index; j++)
            {
                float required = RequiredSeparation(paths[index], paths[j], minSeparation) - Slack;
                requiredSquared[j] = required * required;
            }

            float end = delay + paths[index].Duration;
            for (float t = delay; ; t += SampleStep)
            {
                float time = Math.Min(t, end);
                paths[index].Evaluate(time - delay, out float x, out float y);
                for (int j = 0; j < index; j++)
                {
                    paths[j].Evaluate(time - departures[j], out float jx, out float jy);
                    float dx = x - jx, dy = y - jy;
                    if (dx * dx + dy * dy < requiredSquared[j]) return false;
                }
                if (time >= end) return true;
            }
        }

        private static float Distance(float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
