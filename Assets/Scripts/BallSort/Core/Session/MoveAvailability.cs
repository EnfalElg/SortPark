using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Whether any legal transfer exists right now, using exactly the rules the player is held to.
    /// Deliberately not a solver: a move counts if it is legal, even if it is pointless or just undoes the last one.
    /// </summary>
    public static class MoveAvailability
    {
        public static bool HasAnyLegalMove(Board board, MovePlanner planner)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (planner == null) throw new ArgumentNullException(nameof(planner));

            IReadOnlyList<Bottle> bottles = board.Bottles;
            for (int s = 0; s < bottles.Count; s++)
            {
                Bottle source = bottles[s];
                if (!planner.CanSelect(source)) continue;

                for (int d = 0; d < bottles.Count; d++)
                {
                    if (d != s && planner.Plan(source, bottles[d]).IsAllowed) return true;
                }
            }
            return false;
        }
    }
}
