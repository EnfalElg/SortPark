using System;

namespace BallSort
{
    /// <summary>
    /// A light rising around a bottle, drawn in 2D: height moves linearly with progress, x follows a sine,
    /// and depth (cos) says whether the light is in front of (&gt; 0) or behind (&lt; 0) the bottle.
    /// Starts and, for whole rotation counts, ends at the front center.
    /// </summary>
    public static class SpiralPath
    {
        public static void Evaluate(float progress, float bottomY, float topY, float radius, float rotations,
                                    out float x, out float y, out float depth)
        {
            float p = progress < 0f ? 0f : progress > 1f ? 1f : progress;
            double angle = 2.0 * Math.PI * rotations * p;
            x = radius * (float)Math.Sin(angle);
            y = bottomY + (topY - bottomY) * p;
            depth = (float)Math.Cos(angle);
        }
    }
}
