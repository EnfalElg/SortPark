using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>One bottle's part of a shuffle: the same balls before and after, bottom to top.</summary>
    public sealed class BottleShuffle
    {
        public Bottle Bottle { get; }
        public IReadOnlyList<Ball> Before { get; }
        public IReadOnlyList<Ball> After { get; }

        public BottleShuffle(Bottle bottle, IReadOnlyList<Ball> before, IReadOnlyList<Ball> after)
        {
            Bottle = bottle ?? throw new ArgumentNullException(nameof(bottle));
            Before = before ?? throw new ArgumentNullException(nameof(before));
            After = after ?? throw new ArgumentNullException(nameof(after));
        }

        /// <summary>The slot (stack index) <paramref name="ball"/> moved to.</summary>
        public int NewSlotOf(Ball ball)
        {
            for (int i = 0; i < After.Count; i++)
                if (After[i] == ball) return i;
            return -1;
        }
    }

    /// <summary>Outcome of a Shuffle Booster use: the bottle that changed (one). Empty when nothing could.</summary>
    public sealed class ShuffleResult
    {
        public static readonly ShuffleResult None = new ShuffleResult(new BottleShuffle[0]);

        public IReadOnlyList<BottleShuffle> Bottles { get; }

        /// <summary>At least one bottle changed (the booster was used).</summary>
        public bool Succeeded => Bottles.Count > 0;

        public ShuffleResult(IReadOnlyList<BottleShuffle> bottles)
        {
            Bottles = bottles ?? throw new ArgumentNullException(nameof(bottles));
        }
    }
}
