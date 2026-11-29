using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// The only place moves are committed: plans against the current state, snapshots the board,
    /// moves the balls, consumes Key Balls and reveals Mystery Balls the move exposed, opens the curtains its completed
    /// bottle satisfies, and records the snapshot in the
    /// <see cref="MoveHistory"/>.
    /// The group is planned before anything moves, so an exposed Mystery Ball never joins the move that exposed it.
    /// Rejected moves change nothing and record nothing.
    /// </summary>
    public sealed class MoveExecutor
    {
        private readonly Board board;
        private readonly MovePlanner planner;

        public MoveHistory History { get; }

        public MoveExecutor(Board board, MovePlanner planner, MoveHistory history)
        {
            this.board = board ?? throw new ArgumentNullException(nameof(board));
            this.planner = planner ?? throw new ArgumentNullException(nameof(planner));
            History = history ?? throw new ArgumentNullException(nameof(history));
        }

        /// <summary>Whether the player may currently pick up balls from <paramref name="source"/>.</summary>
        public bool CanSelect(Bottle source)
        {
            EnsureOnBoard(source, nameof(source));
            return planner.CanSelect(source);
        }

        /// <summary>What the move would do right now, without changing anything.</summary>
        public MovePlan Preview(Bottle source, Bottle destination, int maxBalls = int.MaxValue)
        {
            EnsureOnBoard(source, nameof(source));
            EnsureOnBoard(destination, nameof(destination));
            return planner.Plan(source, destination, maxBalls);
        }

        /// <summary>Plans against the current state and commits if allowed.</summary>
        public MoveResult Execute(Bottle source, Bottle destination, int maxBalls = int.MaxValue)
        {
            MovePlan plan = Preview(source, destination, maxBalls);
            if (!plan.IsAllowed) return MoveResult.Rejected(plan);

            BoardSnapshot before = board.CreateSnapshot();
            int firstSlot = destination.Count;

            var moved = new Ball[plan.MoveCount];
            for (int i = 0; i < moved.Length; i++)
                moved[i] = board.MoveTopBall(source, destination);

            // Part of the same move (no extra history entry): an exposed Key Ball is consumed and opens its cabinet,
            // then the newly accessible top of the source shows its color.
            List<KeyActivation> keys = board.ActivateExposedKeys();
            List<Ball> revealed = board.RevealAccessibleTops();
            // A completed bottle opens the curtains of its color (permanently: outside the history, like cabinets).
            List<Curtain> curtains = board.OpenSatisfiedCurtains();

            History.Record(before);
            return MoveResult.Committed(plan, moved, firstSlot, destination.IsCompleted, board.IsSolved, before, revealed, keys, curtains);
        }

        private void EnsureOnBoard(Bottle bottle, string paramName)
        {
            if (bottle == null) throw new ArgumentNullException(paramName);
            if (!board.TryGetBottle(bottle.Id, out Bottle registered) || registered != bottle)
                throw new ArgumentException($"Bottle '{bottle.Id}' does not belong to this board.", paramName);
        }
    }
}
