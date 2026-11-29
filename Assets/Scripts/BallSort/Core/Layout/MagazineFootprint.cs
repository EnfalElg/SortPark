using System;

namespace BallSort
{
    /// <summary>
    /// The complete visible bounds of a Magazine Bottle (short tube, gold collar and the wide reservoir) at board scale 1,
    /// measured from its artwork by the presentation layer. The bottle's JSON position is the bottom-center of these
    /// bounds, so <see cref="BoardFit"/> keeps the whole reservoir clear of its neighbours, not just the tube.
    /// </summary>
    public readonly struct MagazineFootprint
    {
        public float Width { get; }

        /// <summary>From the bottom of the reservoir to the tube's mouth (headroom not included).</summary>
        public float Height { get; }

        public MagazineFootprint(float width, float height)
        {
            if (width <= 0f || height <= 0f) throw new ArgumentOutOfRangeException(nameof(width), "A magazine footprint must have a positive size.");
            Width = width;
            Height = height;
        }
    }
}
