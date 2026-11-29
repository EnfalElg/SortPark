using System;

namespace BallSort
{
    /// <summary>
    /// A Color Reader bottle's restrictions: it is input only (never a source) and accepts only balls of
    /// <see cref="RequiredColorId"/>.
    /// Declared per bottle in the level JSON (<see cref="BottleTypes.ColorReader"/>), only on bottles of
    /// <see cref="SupportedCapacity"/>. It is an extra rule on top of the normal transfer rules
    /// (<see cref="ColorReaderRule"/>), never a replacement for them.
    /// </summary>
    public sealed class ColorReader
    {
        /// <summary>The only bottle capacity a Color Reader can be declared on.</summary>
        public const int SupportedCapacity = 4;

        public string BottleId { get; }
        public string RequiredColorId { get; }

        public ColorReader(string bottleId, string requiredColorId)
        {
            if (string.IsNullOrEmpty(bottleId)) throw new ArgumentException("Bottle id is required.", nameof(bottleId));
            if (string.IsNullOrEmpty(requiredColorId)) throw new ArgumentException("Required color id is required.", nameof(requiredColorId));
            BottleId = bottleId;
            RequiredColorId = requiredColorId;
        }

        /// <summary>Whether <paramref name="ball"/> may enter: its visible color is the required one (a hidden Mystery Ball never matches).</summary>
        public bool Accepts(Ball ball) =>
            ball != null && !ball.IsHidden && string.Equals(ball.ColorId, RequiredColorId, StringComparison.Ordinal);

        public override string ToString() => $"ColorReader({BottleId}, {RequiredColorId})";
    }
}
