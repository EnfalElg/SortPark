using System;

namespace BallSort
{
    /// <summary>
    /// Proportions of the cabinet housing artwork, in its own pixels (measured from the PNG by the builder): the whole
    /// housing, the posts on each side of the opening and the top bar above it. The opening runs from the top bar to
    /// the bottom.
    /// </summary>
    public readonly struct CabinetArtGeometry
    {
        public float Width { get; }
        public float Height { get; }
        public float LeftPost { get; }
        public float RightPost { get; }
        public float TopBar { get; }

        public CabinetArtGeometry(float width, float height, float leftPost, float rightPost, float topBar)
        {
            if (width <= 0f || height <= 0f) throw new ArgumentOutOfRangeException(nameof(width), "Artwork size must be positive.");
            if (leftPost < 0f || rightPost < 0f || leftPost + rightPost >= width) throw new ArgumentOutOfRangeException(nameof(leftPost));
            if (topBar < 0f || topBar >= height) throw new ArgumentOutOfRangeException(nameof(topBar));
            Width = width;
            Height = height;
            LeftPost = leftPost;
            RightPost = rightPost;
            TopBar = topBar;
        }

        public float OpeningHeight => Height - TopBar;
    }

    /// <summary>
    /// How bottles sit inside a cabinet, at board scale 1 (world units): the gap between neighbouring bottles for each
    /// size (1-5 bottles), the free space beside the outer bottles and above / below them, and the artwork proportions.
    /// </summary>
    public sealed class CabinetLayoutRules
    {
        private readonly float[] gaps;

        public float SidePadding { get; }
        public float TopClearance { get; }
        public float BottomPadding { get; }
        public CabinetArtGeometry Art { get; }

        /// <param name="gaps">Gap between neighbouring bottles for 1..<see cref="Cabinet.MaxBottles"/> bottles (index 0 = 1 bottle, unused).</param>
        public CabinetLayoutRules(float[] gaps, float sidePadding, float topClearance, float bottomPadding, CabinetArtGeometry art)
        {
            if (gaps == null || gaps.Length != Cabinet.MaxBottles) throw new ArgumentException($"One gap per cabinet size (1-{Cabinet.MaxBottles}).", nameof(gaps));
            foreach (float gap in gaps)
                if (gap < 0f) throw new ArgumentOutOfRangeException(nameof(gaps), "Gaps can't be negative.");
            if (sidePadding < 0f || topClearance < 0f || bottomPadding < 0f) throw new ArgumentOutOfRangeException(nameof(sidePadding));
            this.gaps = (float[])gaps.Clone();
            SidePadding = sidePadding;
            TopClearance = topClearance;
            BottomPadding = bottomPadding;
            Art = art;
        }

        public float GapFor(int bottleCount) => gaps[bottleCount - 1];
    }

    /// <summary>A cabinet's footprint and the positions of its bottles, relative to its bottom-center, at scale 1.</summary>
    public readonly struct CabinetPlacement
    {
        public int BottleCount { get; }
        public float Width { get; }
        public float Height { get; }

        /// <summary>World units per housing artwork pixel at scale 1 (the artwork is never stretched vertically).</summary>
        public float ArtScale { get; }

        /// <summary>Width of the opening between the posts.</summary>
        public float OpeningWidth { get; }

        /// <summary>Bottom-center x of each bottle, left to right.</summary>
        public float[] BottleOffsetsX { get; }

        /// <summary>Bottom of every bottle above the cabinet's bottom.</summary>
        public float BottleOffsetY { get; }

        public CabinetPlacement(int bottleCount, float width, float height, float artScale, float openingWidth, float[] bottleOffsetsX, float bottleOffsetY)
        {
            BottleCount = bottleCount;
            Width = width;
            Height = height;
            ArtScale = artScale;
            OpeningWidth = openingWidth;
            BottleOffsetsX = bottleOffsetsX;
            BottleOffsetY = bottleOffsetY;
        }
    }

    /// <summary>
    /// The five predefined cabinet sizes. A cabinet's opening is exactly tall enough for a capacity-4 bottle (plus the
    /// clearances), which fixes one uniform artwork scale, so the height, posts, corners and top ornament keep their
    /// proportions; only the plain middle widens to fit the bottles side by side. Bottle positions follow from the
    /// size's gap: centered, evenly spaced, and fixed relative to each other at every board scale.
    /// </summary>
    public static class CabinetLayout
    {
        /// <param name="unit">Board metrics at scale 1 (bottle width and body height).</param>
        public static CabinetPlacement Compute(int bottleCount, CabinetLayoutRules rules, BoardMetrics unit)
        {
            if (bottleCount < 1 || bottleCount > Cabinet.MaxBottles)
                throw new ArgumentOutOfRangeException(nameof(bottleCount), $"A cabinet holds 1 to {Cabinet.MaxBottles} bottles.");
            if (rules == null) throw new ArgumentNullException(nameof(rules));

            CabinetArtGeometry art = rules.Art;
            float bodyHeight = unit.BottleBodyHeight(Cabinet.BottleCapacity);
            float openingHeight = rules.BottomPadding + bodyHeight + rules.TopClearance;
            float artScale = openingHeight / art.OpeningHeight;

            float gap = bottleCount > 1 ? rules.GapFor(bottleCount) : 0f;
            float step = unit.BottleWidth + gap;
            float bottlesWidth = bottleCount * unit.BottleWidth + (bottleCount - 1) * gap;
            float openingWidth = bottlesWidth + 2f * rules.SidePadding;
            float width = openingWidth + (art.LeftPost + art.RightPost) * artScale;
            float height = art.Height * artScale;

            var offsets = new float[bottleCount];
            for (int i = 0; i < bottleCount; i++)
                offsets[i] = (i - (bottleCount - 1) * 0.5f) * step;

            return new CabinetPlacement(bottleCount, width, height, artScale, openingWidth, offsets, rules.BottomPadding);
        }
    }
}
