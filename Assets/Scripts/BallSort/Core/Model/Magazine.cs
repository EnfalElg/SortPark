using System;

namespace BallSort
{
    /// <summary>
    /// Magazine Bottle (Şarjörlü Tüp): a source-only ball elevator. A short tube shows exactly one playable ball; a
    /// closed magazine below it holds a fixed, hidden reserve sequence defined by the level. Each time the visible ball
    /// is moved out, the next reserve ball rises into the tube.
    ///
    /// Composed into its <see cref="BallSort.Bottle"/>, whose stack is the single source of truth: the top ball is the
    /// visible one and the balls below it are the reserve, the next to emerge right under the top. Snapshots, Undo and
    /// Restart therefore restore the exact sequence with no extra state, and the order can never change: the only way
    /// out is the top, and nothing can be pushed in (<see cref="BallSort.Bottle.Push"/>,
    /// <see cref="ClassicTransferRule"/> and <see cref="Board.MoveTopBall"/> all refuse it).
    ///
    /// Rules that read this: a move takes exactly one ball (<see cref="MovePlanner.CountTopGroup"/>), even when the next
    /// reserve ball has the same color; reserve colors are never part of any decision until they become the top; the
    /// bottle never completes and is solved only when <see cref="IsExhausted"/>.
    /// </summary>
    public sealed class Magazine
    {
        /// <summary>Balls the tube can show (and the player can take) at once.</summary>
        public const int VisibleCapacity = 1;

        public Bottle Bottle { get; }

        internal Magazine(Bottle bottle)
        {
            Bottle = bottle ?? throw new ArgumentNullException(nameof(bottle));
        }

        /// <summary>The one playable ball in the tube, or null once exhausted.</summary>
        public Ball VisibleBall => Bottle.Top;

        /// <summary>
        /// Balls still waiting in the hidden magazine: what the counter shows. Never includes the visible ball and never
        /// goes below 0 (0 while the last ball is still visible and playable).
        /// </summary>
        public int ReserveCount => Math.Max(0, Bottle.Count - VisibleCapacity);

        /// <summary>A reserve ball by release order: 0 is the next one to emerge.</summary>
        public Ball GetReserveBall(int releaseOrder)
        {
            if (releaseOrder < 0 || releaseOrder >= ReserveCount)
                throw new ArgumentOutOfRangeException(nameof(releaseOrder), $"The reserve holds {ReserveCount} ball(s).");
            return Bottle.GetBall(Bottle.Count - 2 - releaseOrder);
        }

        /// <summary>No visible ball and no reserve left: inactive for the rest of the attempt (until Undo or Restart).</summary>
        public bool IsExhausted => Bottle.IsEmpty;

        /// <summary>The visible ball is the last one (the counter shows 0 but the ball is still playable).</summary>
        public bool IsOnLastBall => Bottle.Count == VisibleCapacity;

        public override string ToString() => $"Magazine({Bottle.Id}, visible {VisibleBall?.ToString() ?? "none"}, reserve {ReserveCount})";
    }
}
