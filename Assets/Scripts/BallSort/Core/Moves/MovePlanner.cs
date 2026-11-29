using System;

namespace BallSort
{
    /// <summary>
    /// Decides what a move would do: validates it with the transfer rule, finds the top same-color group,
    /// and limits the count to the destination's free space. Never changes state.
    /// </summary>
    public sealed class MovePlanner
    {
        private readonly ITransferRule rule;

        public MovePlanner(ITransferRule rule)
        {
            this.rule = rule ?? throw new ArgumentNullException(nameof(rule));
        }

        /// <summary>Whether the player may pick up balls from <paramref name="source"/> (not empty, not completed, ...).</summary>
        public bool CanSelect(Bottle source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return rule.CanSelect(source);
        }

        /// <summary>
        /// Consecutive balls from the top sharing the top ball's color; stops at the first different color. A Magazine
        /// Bottle only ever offers its one visible ball: the reserve below never joins, even in the same color.
        /// </summary>
        public static int CountTopGroup(Bottle bottle)
        {
            if (bottle.IsEmpty) return 0;
            if (bottle.IsMagazine) return Magazine.VisibleCapacity;

            Ball top = bottle.Top;
            int count = 1;
            for (int i = bottle.Count - 2; i >= 0; i--)
            {
                if (!top.HasSameColor(bottle.GetBall(i))) break;
                count++;
            }
            return count;
        }

        /// <param name="maxBalls">Upper limit on balls moved (e.g. 1 for single-ball moves).</param>
        public MovePlan Plan(Bottle source, Bottle destination, int maxBalls = int.MaxValue)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (destination == null) throw new ArgumentNullException(nameof(destination));
            if (maxBalls < 1) throw new ArgumentOutOfRangeException(nameof(maxBalls), "At least one ball must be allowed to move.");

            int groupSize = CountTopGroup(source);
            TransferResult result = rule.Evaluate(source, destination);
            if (result != TransferResult.Allowed)
                return new MovePlan(source, destination, result, groupSize, 0);

            int freeSlots = destination.Capacity - destination.Count;
            int moveCount = Math.Min(Math.Min(groupSize, freeSlots), maxBalls);
            return new MovePlan(source, destination, result, groupSize, moveCount);
        }
    }
}
