using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>Whether one bottle can receive the selected group right now, and why not.</summary>
    public readonly struct DestinationHint
    {
        public Bottle Bottle { get; }
        public bool IsLegal { get; }
        public TransferResult Result { get; }

        public DestinationHint(Bottle bottle, bool isLegal, TransferResult result)
        {
            Bottle = bottle;
            IsLegal = isLegal;
            Result = result;
        }
    }

    /// <summary>
    /// Legal / illegal destinations for the selected source, asked from the session's own move validation
    /// (<see cref="GameSession.Preview"/>): capacity, free space, top color, Color Readers, Magazine Bottles, locked
    /// cabinets, closed curtains and Pressure Buttons all come from the same rule chain the player is held to.
    /// Positions are never consulted.
    /// </summary>
    public static class DestinationHints
    {
        public static List<DestinationHint> Evaluate(GameSession session, Bottle source)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (source == null) throw new ArgumentNullException(nameof(source));

            var hints = new List<DestinationHint>(session.Board.Bottles.Count);
            foreach (Bottle bottle in session.Board.Bottles)
            {
                if (bottle == source) continue;
                MovePlan plan = session.Preview(source, bottle);
                hints.Add(new DestinationHint(bottle, plan.IsAllowed, plan.Result));
            }
            return hints;
        }
    }
}
