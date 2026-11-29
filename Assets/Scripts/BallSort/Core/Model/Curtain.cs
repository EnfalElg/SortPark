using System;

namespace BallSort
{
    /// <summary>
    /// Curtain Bottle: an ordinary capacity-<see cref="BottleCapacity"/> bottle hidden behind a curtain of one ball color.
    /// While the curtain is closed the bottle and its balls are hidden, and the bottle can't be selected, poured from or
    /// poured into (<see cref="CurtainRule"/>), so it is never part of a legal move either.
    ///
    /// The curtain opens when any uncovered bottle on the board is completed with <see cref="BottleCapacity"/> balls of
    /// its <see cref="TargetColorId"/> (<see cref="Board.OpenSatisfiedCurtains"/>): by a move, or already at level start.
    /// The target color has nothing to do with the hidden balls. Opening is permanent for the attempt: board snapshots
    /// don't hold it, so Undo never closes a curtain. Only a restart (<see cref="Board.ResetLocksAndKeys"/>) does, after
    /// which curtains already satisfied by the level's start open again at once.
    /// </summary>
    public sealed class Curtain
    {
        /// <summary>A curtain hides a capacity-4 bottle, and opens on a completed bottle of four balls.</summary>
        public const int BottleCapacity = 4;

        public Bottle Bottle { get; }

        /// <summary>The ball color whose completed bottle opens this curtain (also the curtain's own color).</summary>
        public string TargetColorId { get; }

        public bool IsOpen { get; private set; }

        public Curtain(Bottle bottle, string targetColorId)
        {
            Bottle = bottle ?? throw new ArgumentNullException(nameof(bottle));
            if (bottle.Capacity != BottleCapacity)
                throw new ArgumentException($"A curtain hides a capacity-{BottleCapacity} bottle; '{bottle.Id}' holds {bottle.Capacity}.", nameof(bottle));
            if (string.IsNullOrEmpty(targetColorId)) throw new ArgumentException("A curtain needs a target color.", nameof(targetColorId));
            TargetColorId = targetColorId;
        }

        /// <summary>Whether <paramref name="bottle"/> is completed in a way that opens this curtain.</summary>
        public bool IsOpenedBy(Bottle bottle) =>
            bottle != null && bottle != Bottle && bottle.IsCompleted && bottle.Count == BottleCapacity && bottle.Top.ColorId == TargetColorId;

        internal void Open() => IsOpen = true;
        internal void Close() => IsOpen = false;

        public override string ToString() => $"Curtain({Bottle.Id}, {TargetColorId}, {(IsOpen ? "open" : "closed")})";
    }
}
