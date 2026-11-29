using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Solves one global board scale and the world anchor of every bottle.
    ///
    /// Anchoring: normalized positions are relative to the gameplay area, inset by the widest footprint
    /// horizontally and the tallest footprint vertically, so x = 0 / 1 put a bottle flush with the left / right
    /// edge and every bottle stays fully visible. Positions are never recentered or redistributed.
    ///
    /// Scale: the largest value such that every pair of bottles keeps the minimum spacing either horizontally
    /// or vertically, every bottle fits the area, and the max scale is respected. Fitting without overlap always
    /// wins: the min scale is only a readability threshold that produces a warning when the layout needs less.
    /// Pairs no positive scale can separate (identical normalized positions) are excluded from the scale and
    /// reported as unavoidable overlaps.
    ///
    /// Framing (<see cref="WithFrame"/>): the solved layout can then be magnified as one piece by a
    /// <see cref="BoardFrame"/> (one zoom for every anchor and size, plus an offset), so the arrangement is kept exactly
    /// while the board fills the screen. <see cref="Scale"/> and the anchors are then the framed ones;
    /// <see cref="BaseScale"/> is the solved scale before the zoom.
    /// </summary>
    public sealed class BoardFit
    {
        private const float ScaleTolerance = 1e-4f;

        private readonly Dictionary<string, int> indexById;
        private readonly Dictionary<string, (float x, float y)> memberAnchors = new Dictionary<string, (float x, float y)>(StringComparer.Ordinal);
        private readonly float[] anchorX;
        private readonly float[] anchorY;
        private readonly List<string> warnings;

        /// <summary>The board scale: <see cref="BaseScale"/> × the frame's zoom.</summary>
        public float Scale { get; }

        /// <summary>The scale solved from the normalized layout, before any framing.</summary>
        public float BaseScale { get; private set; }

        /// <summary>The magnification applied to the solved layout (identity until <see cref="WithFrame"/>).</summary>
        public BoardFrame Frame { get; private set; } = BoardFrame.Identity;

        /// <summary>Largest scale that satisfies spacing for all separable pairs (before max/edge limits).</summary>
        public float SpacingLimit { get; }

        /// <summary>True when the scale is below the configured readability threshold.</summary>
        public bool IsBelowMinScale { get; private set; }

        /// <summary>True when some bottles share a position and overlap at every scale.</summary>
        public bool HasUnavoidableOverlaps { get; private set; }

        public IReadOnlyList<string> Warnings => warnings;

        private BoardFit(float scale, float spacingLimit, Dictionary<string, int> indexById, float[] anchorX, float[] anchorY, List<string> warnings)
        {
            Scale = scale;
            SpacingLimit = spacingLimit;
            this.indexById = indexById;
            this.anchorX = anchorX;
            this.anchorY = anchorY;
            this.warnings = warnings;
        }

        /// <summary>
        /// World position of a slot's bottom-center (a bottle or a cabinet), or of a bottle laid out inside a group slot
        /// (<see cref="LayoutSlot.Members"/>): the group's anchor plus the member's offset at the fitted scale.
        /// </summary>
        public bool TryGetAnchor(string bottleId, out float x, out float y)
        {
            if (bottleId != null && indexById.TryGetValue(bottleId, out int index))
            {
                x = anchorX[index];
                y = anchorY[index];
                return true;
            }
            if (bottleId != null && memberAnchors.TryGetValue(bottleId, out (float x, float y) member))
            {
                x = member.x;
                y = member.y;
                return true;
            }
            x = y = 0f;
            return false;
        }

        public static BoardFit Compute(float areaX, float areaY, float areaWidth, float areaHeight,
                                       IReadOnlyList<LayoutSlot> slots, float minSpacing, float minScale, float maxScale)
        {
            if (areaWidth <= 0f || areaHeight <= 0f) throw new ArgumentOutOfRangeException(nameof(areaWidth), "Gameplay area must be positive.");
            if (slots == null || slots.Count == 0) throw new ArgumentException("At least one layout slot is required.", nameof(slots));
            if (minScale <= 0f || maxScale < minScale) throw new ArgumentOutOfRangeException(nameof(minScale), "Require 0 < minScale <= maxScale.");
            if (minSpacing < 0f) throw new ArgumentOutOfRangeException(nameof(minSpacing));

            float maxWidth = 0f, maxHeight = 0f;
            var indexById = new Dictionary<string, int>(slots.Count, StringComparer.Ordinal);
            for (int i = 0; i < slots.Count; i++)
            {
                LayoutSlot slot = slots[i];
                if (slot.Width <= 0f || slot.Height <= 0f) throw new ArgumentException($"Slot '{slot.BottleId}' has no size.", nameof(slots));
                if (!indexById.TryAdd(slot.BottleId, i)) throw new ArgumentException($"Duplicate slot id '{slot.BottleId}'.", nameof(slots));
                maxWidth = Math.Max(maxWidth, slot.Width);
                maxHeight = Math.Max(maxHeight, slot.Height);
            }

            float edgeLimit = Math.Min(areaWidth / maxWidth, areaHeight / maxHeight);

            var warnings = new List<string>();
            float spacingLimit = float.PositiveInfinity;
            bool unavoidableOverlaps = false;
            for (int i = 0; i < slots.Count; i++)
            {
                for (int j = i + 1; j < slots.Count; j++)
                {
                    float limit = PairLimit(slots[i], slots[j], areaWidth, areaHeight, maxWidth, maxHeight, minSpacing);
                    if (limit > 0f)
                    {
                        spacingLimit = Math.Min(spacingLimit, limit);
                    }
                    else
                    {
                        unavoidableOverlaps = true;
                        warnings.Add($"Bottles '{slots[i].BottleId}' and '{slots[j].BottleId}' share the same position and overlap at any scale; move them apart in the level data.");
                    }
                }
            }

            float scale = Math.Min(Math.Min(maxScale, edgeLimit), spacingLimit);

            var anchorX = new float[slots.Count];
            var anchorY = new float[slots.Count];
            float spanX = areaWidth - maxWidth * scale;
            float spanY = areaHeight - maxHeight * scale;
            for (int i = 0; i < slots.Count; i++)
            {
                anchorX[i] = areaX + maxWidth * scale * 0.5f + slots[i].X * spanX;
                anchorY[i] = areaY + slots[i].Y * spanY;
            }

            bool belowMin = scale < minScale;
            if (belowMin)
            {
                string cause = edgeLimit <= spacingLimit ? "the gameplay area is too small for the bottles" : "the layout is very dense";
                warnings.Add($"Board scale {scale:0.###} is below the readability threshold {minScale:0.###} because {cause}; elements may be hard to read on this screen.");
            }

            var fit = new BoardFit(scale, spacingLimit, indexById, anchorX, anchorY, warnings)
            {
                IsBelowMinScale = belowMin,
                HasUnavoidableOverlaps = unavoidableOverlaps,
                BaseScale = scale
            };
            for (int i = 0; i < slots.Count; i++)
            {
                foreach (LayoutMember member in slots[i].Members)
                {
                    if (indexById.ContainsKey(member.Id) || fit.memberAnchors.ContainsKey(member.Id))
                        throw new ArgumentException($"Duplicate slot id '{member.Id}'.", nameof(slots));
                    fit.memberAnchors[member.Id] = (anchorX[i] + member.OffsetX * scale, anchorY[i] + member.OffsetY * scale);
                }
            }
            return fit;
        }

        /// <summary>
        /// This layout magnified by <paramref name="frame"/> (applied to the solved, unframed layout): every anchor goes
        /// through the frame and the scale is multiplied by its zoom, so relative positions and gaps are unchanged.
        /// </summary>
        public BoardFit WithFrame(BoardFrame frame)
        {
            BoardFrame from = Frame;
            (float x, float y) Reframe(float wx, float wy) => frame.Apply(((wx - from.OffsetX) / from.Zoom, (wy - from.OffsetY) / from.Zoom));
            var x = new float[anchorX.Length];
            var y = new float[anchorY.Length];
            for (int i = 0; i < x.Length; i++) (x[i], y[i]) = Reframe(anchorX[i], anchorY[i]);
            var framed = new BoardFit(BaseScale * frame.Zoom, SpacingLimit, indexById, x, y, new List<string>(warnings))
            {
                IsBelowMinScale = IsBelowMinScale,
                HasUnavoidableOverlaps = HasUnavoidableOverlaps,
                BaseScale = BaseScale,
                Frame = frame
            };
            foreach (KeyValuePair<string, (float x, float y)> member in memberAnchors)
                framed.memberAnchors[member.Key] = Reframe(member.Value.x, member.Value.y);
            return framed;
        }

        /// <summary>
        /// True when every pair of <paramref name="slots"/> that any scale can separate keeps the minimum spacing at
        /// <paramref name="scale"/> (the spacing rule of <see cref="Compute"/>, without the area bound). Shrinking a
        /// layout uniformly keeps it overlap-free, so this is what a layout needs before it is framed smaller.
        /// </summary>
        public static bool SpacingHoldsAtScale(float areaWidth, float areaHeight, IReadOnlyList<LayoutSlot> slots, float minSpacing, float scale)
        {
            if (slots == null || slots.Count == 0) throw new ArgumentException("At least one layout slot is required.", nameof(slots));
            float maxWidth = 0f, maxHeight = 0f;
            foreach (LayoutSlot slot in slots)
            {
                maxWidth = Math.Max(maxWidth, slot.Width);
                maxHeight = Math.Max(maxHeight, slot.Height);
            }
            for (int i = 0; i < slots.Count; i++)
            for (int j = i + 1; j < slots.Count; j++)
            {
                float limit = PairLimit(slots[i], slots[j], areaWidth, areaHeight, maxWidth, maxHeight, minSpacing);
                if (limit > 0f && limit < scale * (1f - ScaleTolerance)) return false;
            }
            return true;
        }

        /// <summary>
        /// True when <paramref name="slots"/> fit the area at <paramref name="scale"/> under the rules of
        /// <see cref="Compute"/> (every bottle inside the area, every separable pair keeping the minimum spacing),
        /// i.e. the layout does not need a smaller scale. Lets a runtime layout change (Extra Bottle) keep the
        /// current board scale instead of solving a new one.
        /// </summary>
        public static bool FitsAtScale(float areaWidth, float areaHeight, IReadOnlyList<LayoutSlot> slots, float minSpacing, float scale)
        {
            if (scale <= 0f) throw new ArgumentOutOfRangeException(nameof(scale));
            BoardFit fit = Compute(0f, 0f, areaWidth, areaHeight, slots, minSpacing, scale, scale);
            // Relative tolerance: re-solving the layout the scale came from must not fail on float noise.
            return fit.Scale >= scale * (1f - ScaleTolerance);
        }

        /// <summary>
        /// World anchors of <paramref name="slots"/> at a given scale, using the same anchoring as
        /// <see cref="Compute"/>. A layout that fits at some scale stays overlap-free at every smaller one, so a
        /// layout change can first shrink the old arrangement to the new scale, then rearrange (Extra Bottle).
        /// </summary>
        public static Dictionary<string, (float x, float y)> AnchorsAtScale(float areaX, float areaY, float areaWidth, float areaHeight,
                                                                           IReadOnlyList<LayoutSlot> slots, float scale)
        {
            if (slots == null || slots.Count == 0) throw new ArgumentException("At least one layout slot is required.", nameof(slots));

            float maxWidth = 0f, maxHeight = 0f;
            foreach (LayoutSlot slot in slots)
            {
                maxWidth = Math.Max(maxWidth, slot.Width);
                maxHeight = Math.Max(maxHeight, slot.Height);
            }

            float spanX = areaWidth - maxWidth * scale;
            float spanY = areaHeight - maxHeight * scale;
            var anchors = new Dictionary<string, (float x, float y)>(slots.Count, StringComparer.Ordinal);
            foreach (LayoutSlot slot in slots)
            {
                (float x, float y) anchor = (areaX + maxWidth * scale * 0.5f + slot.X * spanX, areaY + slot.Y * spanY);
                anchors[slot.BottleId] = anchor;
                foreach (LayoutMember member in slot.Members)
                    anchors[member.Id] = (anchor.x + member.OffsetX * scale, anchor.y + member.OffsetY * scale);
            }
            return anchors;
        }

        // Largest scale at which the two footprints keep the gap horizontally or vertically
        // (each condition holds for every smaller scale, so the pair is fine up to the larger bound).
        private static float PairLimit(LayoutSlot a, LayoutSlot b, float areaWidth, float areaHeight,
                                       float maxWidth, float maxHeight, float gap)
        {
            float dx = Math.Abs(a.X - b.X);
            float horizontal = dx * areaWidth / ((a.Width + b.Width) * 0.5f + gap + dx * maxWidth);

            LayoutSlot lower = a.Y <= b.Y ? a : b;
            float dy = Math.Abs(a.Y - b.Y);
            float vertical = dy * areaHeight / (lower.Height + gap + dy * maxHeight);

            return Math.Max(horizontal, vertical);
        }
    }
}
