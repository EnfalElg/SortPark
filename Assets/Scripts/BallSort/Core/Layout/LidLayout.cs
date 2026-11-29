using System;

namespace BallSort
{
    /// <summary>Where and how large the lid sprite is drawn on a bottle (bottle-local units).</summary>
    public readonly struct LidPlacement
    {
        /// <summary>Uniform scale of the lid sprite (never stretched).</summary>
        public float SpriteScale { get; }

        /// <summary>Lid sprite offset inside the lid pivot, so the seam (plug/cap junction) sits on the pivot.</summary>
        public float SpriteOffsetX { get; }
        public float SpriteOffsetY { get; }

        /// <summary>Closed position of the lid pivot above the bottle's visible bottom.</summary>
        public float ClosedY { get; }

        public LidPlacement(float spriteScale, float spriteOffsetX, float spriteOffsetY, float closedY)
        {
            SpriteScale = spriteScale;
            SpriteOffsetX = spriteOffsetX;
            SpriteOffsetY = spriteOffsetY;
            ClosedY = closedY;
        }
    }

    /// <summary>
    /// Fits a lid sprite to a bottle: its visible width matches the target (bottle) width with one uniform scale,
    /// and the seam between plug and cap rests on the bottle mouth.
    /// </summary>
    public static class LidLayout
    {
        /// <param name="spriteMinX">Sprite bounds min / size in sprite units (pivot-relative, any PPU).</param>
        /// <param name="visibleX">Normalized visible area of the lid inside the sprite (x and width).</param>
        /// <param name="seamHeight">Normalized height of the plug/cap seam from the sprite bottom.</param>
        /// <param name="targetWidth">Cap width in bottle-local units (bottle width at the current board scale).</param>
        /// <param name="mouthY">Bottle mouth height above the bottle's visible bottom.</param>
        /// <param name="seatOffset">Extra vertical adjustment of the closed lid, already scaled.</param>
        public static LidPlacement Compute(float spriteMinX, float spriteMinY, float spriteWidth, float spriteHeight,
                                           float visibleX, float visibleWidth, float seamHeight,
                                           float targetWidth, float mouthY, float seatOffset)
        {
            if (spriteWidth <= 0f || spriteHeight <= 0f) throw new ArgumentOutOfRangeException(nameof(spriteWidth));
            if (visibleWidth <= 0f) throw new ArgumentOutOfRangeException(nameof(visibleWidth));
            if (targetWidth <= 0f) throw new ArgumentOutOfRangeException(nameof(targetWidth));

            float scale = targetWidth / (spriteWidth * visibleWidth);
            float centerX = spriteMinX + spriteWidth * (visibleX + visibleWidth * 0.5f);
            float seamY = spriteMinY + spriteHeight * seamHeight;
            return new LidPlacement(scale, -centerX * scale, -seamY * scale, mouthY + seatOffset);
        }
    }
}
