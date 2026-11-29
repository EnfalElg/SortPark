using System.Collections.Generic;

namespace BallSort
{
    /// <summary>Element sizes in world units at a given board scale. All gameplay geometry derives from these.</summary>
    public readonly struct BoardMetrics
    {
        private readonly IReadOnlyDictionary<int, float> bodyHeights; // capacity -> body height in bottle widths (artwork)

        public float Scale { get; }
        public float BallDiameter { get; }
        public float BallSpacing { get; }
        public float BottleWidth { get; }
        public float BottleBottomPadding { get; }
        public float BottleTopPadding { get; }

        /// <param name="bodyHeights">
        /// Optional: each supported capacity's body height (visible bottom to mouth) in bottle widths, measured from its
        /// dedicated artwork. Capacities not listed use the stacked-balls formula (see <see cref="BottleBodyHeight"/>).
        /// </param>
        public BoardMetrics(float scale, float ballDiameter, float ballSpacing, float bottleWidth,
                            float bottleBottomPadding, float bottleTopPadding, IReadOnlyDictionary<int, float> bodyHeights = null)
        {
            Scale = scale;
            BallDiameter = ballDiameter;
            BallSpacing = ballSpacing;
            BottleWidth = bottleWidth;
            BottleBottomPadding = bottleBottomPadding;
            BottleTopPadding = bottleTopPadding;
            this.bodyHeights = bodyHeights;
        }

        public BoardMetrics Scaled(float factor)
        {
            return new BoardMetrics(Scale * factor, BallDiameter * factor, BallSpacing * factor, BottleWidth * factor,
                                    BottleBottomPadding * factor, BottleTopPadding * factor, bodyHeights);
        }

        /// <summary>Whether <paramref name="capacity"/> has its own artwork height (see the constructor).</summary>
        public bool HasArtworkFor(int capacity) => bodyHeights != null && bodyHeights.ContainsKey(capacity);

        /// <summary>
        /// Height from the bottle's visible bottom to its mouth for the given capacity: the dedicated artwork's own
        /// proportions (in bottle widths, so it follows the board scale like everything else) when the capacity has one,
        /// otherwise the balls stacked with the paddings.
        /// </summary>
        public float BottleBodyHeight(int capacity)
        {
            if (bodyHeights != null && bodyHeights.TryGetValue(capacity, out float widths)) return widths * BottleWidth;
            return BottleBottomPadding + capacity * BallDiameter + (capacity - 1) * BallSpacing + BottleTopPadding;
        }
    }
}
