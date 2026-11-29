using System;

namespace BallSort
{
    /// <summary>
    /// The closed curtain of a Curtain Bottle at board scale 1, measured from its artwork by the presentation layer:
    /// centred on the bottle, from the bottle's visible bottom up. It is wider than the bottle, so a Curtain Bottle's
    /// layout slot is as wide as this.
    /// </summary>
    public readonly struct CurtainFootprint
    {
        public float Width { get; }
        public float Height { get; }

        public CurtainFootprint(float width, float height)
        {
            if (width <= 0f || height <= 0f)
                throw new ArgumentOutOfRangeException(nameof(width), "A curtain footprint must have a positive size.");
            Width = width;
            Height = height;
        }
    }
}
