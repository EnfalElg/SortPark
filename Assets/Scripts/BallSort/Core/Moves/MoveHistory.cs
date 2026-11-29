using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Snapshots taken before each committed move, newest last. The basis for Undo: undoing restores the newest
    /// snapshot and removes it. Only committed moves are recorded (never rejected moves, cancelled selections or undos).
    /// </summary>
    public sealed class MoveHistory
    {
        private readonly Stack<BoardSnapshot> snapshots = new Stack<BoardSnapshot>();

        public int Count => snapshots.Count;

        public void Record(BoardSnapshot snapshotBefore)
        {
            snapshots.Push(snapshotBefore ?? throw new ArgumentNullException(nameof(snapshotBefore)));
        }

        /// <summary>The state before the most recent move, without removing it.</summary>
        public bool TryPeek(out BoardSnapshot snapshot)
        {
            if (snapshots.Count > 0)
            {
                snapshot = snapshots.Peek();
                return true;
            }
            snapshot = null;
            return false;
        }

        /// <summary>Removes and returns the state before the most recent move.</summary>
        public bool TryPop(out BoardSnapshot snapshot)
        {
            if (snapshots.Count > 0)
            {
                snapshot = snapshots.Pop();
                return true;
            }
            snapshot = null;
            return false;
        }

        public void Clear() => snapshots.Clear();
    }
}
