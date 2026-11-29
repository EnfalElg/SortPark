using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>One bottle's animated move between two board layouts, in world units.</summary>
    public readonly struct BottleMotion
    {
        /// <summary>Bottom-centre anchors.</summary>
        public float StartX { get; }
        public float StartY { get; }
        public float EndX { get; }
        public float EndY { get; }

        /// <summary>Visible footprint at board scale 1 (body only; headroom is empty space).</summary>
        public float Width { get; }
        public float Height { get; }

        /// <summary>When this bottle starts moving (s).</summary>
        public float Delay { get; }

        public BottleMotion(float startX, float startY, float endX, float endY, float width, float height, float delay)
        {
            StartX = startX;
            StartY = startY;
            EndX = endX;
            EndY = endY;
            Width = width;
            Height = height;
            Delay = delay;
        }
    }

    /// <summary>
    /// Checks that an animated layout change never shows two bottles overlapping. Every bottle travels from its start
    /// to its end anchor with the same ease and duration after its own delay, while one board scale eases from the
    /// start to the end value over <c>scaleDuration</c> (bottles scale around their bottom-centre anchor).
    ///
    /// Without delays this is overlap-free whenever both layouts are (gaps change monotonically). Staggering can
    /// break that, so callers test the staggered plan and fall back to no stagger.
    /// </summary>
    public static class LayoutTransition
    {
        /// <param name="ease">Maps 0..1 progress to 0..1 eased progress.</param>
        /// <param name="staticFootprints">
        /// Bottles that don't move (e.g. the new bottle at its final anchor), at end scale, present from their
        /// <see cref="BottleMotion.Delay"/> on (the moment they appear).
        /// </param>
        public static bool IsOverlapFree(IReadOnlyList<BottleMotion> motions, IReadOnlyList<BottleMotion> staticFootprints,
                                         float startScale, float endScale, float duration, float scaleDuration,
                                         Func<float, float> ease, int samples = 60)
        {
            if (motions == null) throw new ArgumentNullException(nameof(motions));
            if (ease == null) throw new ArgumentNullException(nameof(ease));
            if (duration <= 0f) throw new ArgumentOutOfRangeException(nameof(duration));
            if (samples < 2) throw new ArgumentOutOfRangeException(nameof(samples));

            float maxDelay = 0f;
            foreach (BottleMotion m in motions) maxDelay = Math.Max(maxDelay, m.Delay);
            float total = Math.Max(maxDelay + duration, scaleDuration);
            if (staticFootprints != null)
            {
                foreach (BottleMotion f in staticFootprints) total = Math.Max(total, f.Delay);
            }

            int staticCount = staticFootprints?.Count ?? 0;
            var x = new float[motions.Count + staticCount];
            var y = new float[x.Length];
            var w = new float[x.Length];
            var h = new float[x.Length];

            for (int step = 0; step <= samples; step++)
            {
                float time = total * step / samples;
                float scale = Lerp(startScale, endScale, ease(Progress(time, scaleDuration)));

                for (int i = 0; i < motions.Count; i++)
                {
                    BottleMotion m = motions[i];
                    float p = ease(Progress(time - m.Delay, duration));
                    x[i] = Lerp(m.StartX, m.EndX, p);
                    y[i] = Lerp(m.StartY, m.EndY, p);
                    w[i] = m.Width * scale;
                    h[i] = m.Height * scale;
                }
                for (int i = 0; i < staticCount; i++)
                {
                    BottleMotion f = staticFootprints[i];
                    bool present = time >= f.Delay;
                    x[motions.Count + i] = f.EndX;
                    y[motions.Count + i] = f.EndY;
                    w[motions.Count + i] = present ? f.Width * endScale : 0f;
                    h[motions.Count + i] = present ? f.Height * endScale : 0f;
                }

                for (int a = 0; a < x.Length; a++)
                {
                    for (int b = a + 1; b < x.Length; b++)
                    {
                        if (w[a] <= 0f || w[b] <= 0f) continue;
                        if (Overlaps(x[a], y[a], w[a], h[a], x[b], y[b], w[b], h[b])) return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// General form: <paramref name="footprintAt"/> gives bottle i's bottom-centre and visible size at a time
        /// (width or height 0 = not present). Sampled over [0, <paramref name="totalTime"/>].
        /// </summary>
        public static bool IsOverlapFree(int count, float totalTime, Func<int, float, (float x, float y, float w, float h)> footprintAt,
                                         int samples = 60)
        {
            if (footprintAt == null) throw new ArgumentNullException(nameof(footprintAt));
            if (samples < 2) throw new ArgumentOutOfRangeException(nameof(samples));

            var current = new (float x, float y, float w, float h)[count];
            for (int step = 0; step <= samples; step++)
            {
                float time = totalTime * step / samples;
                for (int i = 0; i < count; i++) current[i] = footprintAt(i, time);
                for (int a = 0; a < count; a++)
                {
                    for (int b = a + 1; b < count; b++)
                    {
                        var p = current[a];
                        var q = current[b];
                        if (p.w <= 0f || q.w <= 0f) continue;
                        if (Overlaps(p.x, p.y, p.w, p.h, q.x, q.y, q.w, q.h)) return false;
                    }
                }
            }
            return true;
        }

        public static bool Overlaps(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh)
        {
            const float touch = 1e-4f; // touching edges are not an overlap
            bool horizontal = Math.Abs(ax - bx) < (aw + bw) * 0.5f - touch;
            bool vertical = ay < by + bh - touch && by < ay + ah - touch;
            return horizontal && vertical;
        }

        private static float Progress(float time, float duration)
        {
            if (duration <= 0f) return time >= 0f ? 1f : 0f;
            float p = time / duration;
            return p < 0f ? 0f : p > 1f ? 1f : p;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
