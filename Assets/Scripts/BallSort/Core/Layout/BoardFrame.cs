using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>An axis-aligned rectangle in world units (a layout's footprint bounds, or the gameplay area).</summary>
    public readonly struct LayoutBounds
    {
        public float MinX { get; }
        public float MinY { get; }
        public float MaxX { get; }
        public float MaxY { get; }

        public LayoutBounds(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public float Width => MaxX - MinX;
        public float Height => MaxY - MinY;
        public float CenterX => (MinX + MaxX) * 0.5f;

        public LayoutBounds Union(LayoutBounds other) =>
            new LayoutBounds(Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY), Math.Max(MaxX, other.MaxX), Math.Max(MaxY, other.MaxY));

        /// <summary>Whether this rectangle lies inside <paramref name="area"/> (with a small relative tolerance for float noise).</summary>
        public bool IsInside(LayoutBounds area)
        {
            float tolerance = 1e-4f * Math.Max(area.Width, area.Height);
            return MinX >= area.MinX - tolerance && MaxX <= area.MaxX + tolerance &&
                   MinY >= area.MinY - tolerance && MaxY <= area.MaxY + tolerance;
        }

        /// <summary>
        /// Footprint bounds of <paramref name="slots"/> placed at <paramref name="anchors"/> (bottom-centre anchors, as
        /// <see cref="BoardFit"/> gives them) at board scale <paramref name="scale"/>: each slot is its width wide and its
        /// height (headroom included) tall above its anchor.
        /// </summary>
        public static LayoutBounds Of(IReadOnlyList<LayoutSlot> slots, IReadOnlyDictionary<string, (float x, float y)> anchors, float scale)
        {
            if (slots == null || slots.Count == 0) throw new ArgumentException("At least one layout slot is required.", nameof(slots));
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (LayoutSlot slot in slots)
            {
                (float x, float y) = anchors[slot.BottleId];
                float half = slot.Width * scale * 0.5f;
                minX = Math.Min(minX, x - half);
                maxX = Math.Max(maxX, x + half);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y + slot.Height * scale);
            }
            return new LayoutBounds(minX, minY, maxX, maxY);
        }
    }

    /// <summary>
    /// One uniform magnification of a whole board layout: world = base × <see cref="Zoom"/> + offset. Every anchor and
    /// every size is multiplied by the same zoom, so the relative arrangement (positions, gaps, rows) is exactly kept;
    /// the board scale becomes the base scale × zoom.
    ///
    /// <see cref="Fill"/> picks the largest zoom that fits a content rectangle into the gameplay area (both directions
    /// respected), centres it horizontally and keeps the designer's vertical placement (the free space above and below
    /// is shared in the same ratio as before).
    /// </summary>
    public readonly struct BoardFrame : IEquatable<BoardFrame>
    {
        public float Zoom { get; }
        public float OffsetX { get; }
        public float OffsetY { get; }

        public static readonly BoardFrame Identity = new BoardFrame(1f, 0f, 0f);

        public BoardFrame(float zoom, float offsetX, float offsetY)
        {
            if (!(zoom > 0f)) throw new ArgumentOutOfRangeException(nameof(zoom), "The zoom must be positive.");
            Zoom = zoom;
            OffsetX = offsetX;
            OffsetY = offsetY;
        }

        public (float x, float y) Apply((float x, float y) point) => (point.x * Zoom + OffsetX, point.y * Zoom + OffsetY);

        public LayoutBounds Apply(LayoutBounds bounds) =>
            new LayoutBounds(bounds.MinX * Zoom + OffsetX, bounds.MinY * Zoom + OffsetY, bounds.MaxX * Zoom + OffsetX, bounds.MaxY * Zoom + OffsetY);

        /// <summary>Every anchor of <paramref name="anchors"/> through this frame (a new dictionary).</summary>
        public Dictionary<string, (float x, float y)> Apply(IReadOnlyDictionary<string, (float x, float y)> anchors)
        {
            var result = new Dictionary<string, (float x, float y)>(anchors.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, (float x, float y)> pair in anchors) result[pair.Key] = Apply(pair.Value);
            return result;
        }

        /// <summary>
        /// The largest zoom (at most <paramref name="maxZoom"/>) that puts <paramref name="content"/> inside
        /// <paramref name="area"/>, centred horizontally; vertically the free space goes
        /// <paramref name="freeBelow"/> (0..1) below the content and the rest above.
        /// </summary>
        public static BoardFrame Fill(LayoutBounds content, LayoutBounds area, float maxZoom, float freeBelow)
        {
            if (content.Width <= 0f || content.Height <= 0f) throw new ArgumentException("The content needs a size.", nameof(content));
            if (area.Width <= 0f || area.Height <= 0f) throw new ArgumentException("The area needs a size.", nameof(area));
            if (!(maxZoom > 0f)) throw new ArgumentOutOfRangeException(nameof(maxZoom));

            float zoom = Math.Min(maxZoom, Math.Min(area.Width / content.Width, area.Height / content.Height));
            float offsetX = area.CenterX - content.CenterX * zoom;
            float free = Math.Max(0f, area.Height - content.Height * zoom);
            float bottom = area.MinY + free * Clamp01(freeBelow);
            float offsetY = bottom - content.MinY * zoom;
            return new BoardFrame(zoom, offsetX, offsetY);
        }

        /// <summary>The share of <paramref name="area"/>'s free vertical space that lies below <paramref name="content"/> (0.5 when there is none).</summary>
        public static float FreeBelow(LayoutBounds content, LayoutBounds area)
        {
            float below = Math.Max(0f, content.MinY - area.MinY);
            float above = Math.Max(0f, area.MaxY - content.MaxY);
            return below + above > 1e-6f ? below / (below + above) : 0.5f;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        public bool Equals(BoardFrame other) => Zoom == other.Zoom && OffsetX == other.OffsetX && OffsetY == other.OffsetY;
        public override bool Equals(object obj) => obj is BoardFrame other && Equals(other);
        public override int GetHashCode() => (Zoom, OffsetX, OffsetY).GetHashCode();
        public override string ToString() => $"zoom {Zoom:0.###}, offset ({OffsetX:0.###}, {OffsetY:0.###})";
    }
}
