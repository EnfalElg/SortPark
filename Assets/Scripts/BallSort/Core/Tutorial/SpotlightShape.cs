using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// A clear (or partly dimmed) rounded rectangle cut out of the tutorial dimmer, in screen pixels
    /// (origin bottom-left, like <c>Input</c> / <c>Camera.WorldToScreenPoint</c>).
    /// </summary>
    public readonly struct SpotlightHole
    {
        public float CenterX { get; }
        public float CenterY { get; }
        public float HalfWidth { get; }
        public float HalfHeight { get; }
        public float CornerRadius { get; }

        /// <summary>How much of the dim remains inside the hole: 0 = fully clear, 1 = as dark as the rest.</summary>
        public float Residual { get; }

        public SpotlightHole(float centerX, float centerY, float halfWidth, float halfHeight, float cornerRadius, float residual = 0f)
        {
            CenterX = centerX;
            CenterY = centerY;
            HalfWidth = Math.Max(0f, halfWidth);
            HalfHeight = Math.Max(0f, halfHeight);
            CornerRadius = Math.Max(0f, Math.Min(cornerRadius, Math.Min(HalfWidth, HalfHeight)));
            Residual = Clamp01(residual);
        }

        public static SpotlightHole FromMinMax(float minX, float minY, float maxX, float maxY, float cornerRadius, float residual = 0f) =>
            new SpotlightHole((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (maxX - minX) * 0.5f, (maxY - minY) * 0.5f, cornerRadius, residual);

        public float MinX => CenterX - HalfWidth;
        public float MaxX => CenterX + HalfWidth;
        public float MinY => CenterY - HalfHeight;
        public float MaxY => CenterY + HalfHeight;

        /// <summary>The same hole scaled around its centre (pop animations).</summary>
        public SpotlightHole Scaled(float factor) =>
            new SpotlightHole(CenterX, CenterY, HalfWidth * factor, HalfHeight * factor, CornerRadius * factor, Residual);

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>Engine-free shading and hit testing of spotlight holes, shared by the dimmer texture and its raycast filter.</summary>
    public static class SpotlightShape
    {
        /// <summary>Signed distance to the rounded rectangle: negative inside, positive outside (pixels).</summary>
        public static float SignedDistance(in SpotlightHole hole, float x, float y)
        {
            float r = hole.CornerRadius;
            float qx = Math.Abs(x - hole.CenterX) - (hole.HalfWidth - r);
            float qy = Math.Abs(y - hole.CenterY) - (hole.HalfHeight - r);
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            float outside = (float)Math.Sqrt(ox * ox + oy * oy);
            float inside = Math.Min(Math.Max(qx, qy), 0f);
            return outside + inside - r;
        }

        /// <summary>Whether (x, y) lies inside any hole (the area where taps pass through to gameplay).</summary>
        public static bool Contains(IReadOnlyList<SpotlightHole> holes, float x, float y)
        {
            if (holes == null) return false;
            for (int i = 0; i < holes.Count; i++)
                if (SignedDistance(holes[i], x, y) <= 0f) return true;
            return false;
        }

        /// <summary>
        /// Dim factor (0 = clear, 1 = full dim) and glow amount (0..1, only just outside a hole) at (x, y).
        /// The dim eases from each hole's residual to 1 over <paramref name="feather"/> pixels; overlapping holes keep
        /// the clearest value.
        /// </summary>
        public static void Shade(IReadOnlyList<SpotlightHole> holes, float x, float y, float feather, float glowWidth,
                                 out float dim, out float glow)
        {
            dim = 1f;
            glow = 0f;
            if (holes == null) return;
            for (int i = 0; i < holes.Count; i++)
            {
                SpotlightHole hole = holes[i];
                float d = SignedDistance(hole, x, y);
                float local;
                if (d <= 0f) local = hole.Residual;
                else if (feather <= 0f || d >= feather) local = 1f;
                else
                {
                    float t = d / feather;
                    t = t * t * (3f - 2f * t);
                    local = hole.Residual + (1f - hole.Residual) * t;
                }
                if (local < dim) dim = local;

                if (glowWidth > 0f && d > 0f && d < glowWidth && hole.Residual <= 0f)
                {
                    float g = 1f - d / glowWidth;
                    g *= g;
                    if (g > glow) glow = g;
                }
            }
        }
    }
}
