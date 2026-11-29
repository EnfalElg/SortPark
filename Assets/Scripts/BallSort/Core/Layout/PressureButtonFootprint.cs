using System;

namespace BallSort
{
    /// <summary>
    /// A Pressure Button assembly at board scale 1, measured from its fixed artwork by the presentation layer: the whole
    /// mechanism (short tube, bridge, long tube, shared base, lid) as one layout element, and where its two bottles stand
    /// in it. The pivot is the assembly's JSON position: the bottom-center of the shared base. Offsets are bottle anchors
    /// (each bottle view's root) relative to the pivot; they only ever scale with the board, never change otherwise.
    /// </summary>
    public readonly struct PressureButtonFootprint
    {
        /// <summary>Whole assembly, centred on the pivot.</summary>
        public float Width { get; }

        /// <summary>From the bottom of the base to the top of the tallest part (headroom not included).</summary>
        public float Height { get; }

        public float ButtonOffsetX { get; }
        public float ButtonOffsetY { get; }
        public float ControlledOffsetX { get; }
        public float ControlledOffsetY { get; }

        public PressureButtonFootprint(float width, float height, float buttonOffsetX, float buttonOffsetY,
                                       float controlledOffsetX, float controlledOffsetY)
        {
            if (width <= 0f || height <= 0f)
                throw new ArgumentOutOfRangeException(nameof(width), "A pressure button footprint must have a positive size.");
            Width = width;
            Height = height;
            ButtonOffsetX = buttonOffsetX;
            ButtonOffsetY = buttonOffsetY;
            ControlledOffsetX = controlledOffsetX;
            ControlledOffsetY = controlledOffsetY;
        }
    }
}
