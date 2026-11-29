using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// A Locked Cabinet: hides its bottles (1 to <see cref="MaxBottles"/>, capacity <see cref="BottleCapacity"/>) until
    /// the matching Key Ball is consumed. While locked, its bottles can't be selected, poured from or poured into
    /// (<see cref="CabinetLockRule"/>); their contents are kept as they are.
    ///
    /// Unlocking is permanent for the attempt: board snapshots don't hold it, so Undo never relocks a cabinet. Only
    /// a restart (<see cref="Board.ResetLocksAndKeys"/>) does.
    /// </summary>
    public sealed class Cabinet
    {
        public const int MaxBottles = 5;
        public const int BottleCapacity = 4;

        private readonly string[] bottleIds;

        public string Id { get; }

        /// <summary>The lock's variant; only a key of the same variant targeting this cabinet opens it.</summary>
        public string LockVariant { get; }

        /// <summary>Ids of the hidden bottles, left to right.</summary>
        public IReadOnlyList<string> BottleIds => bottleIds;

        public bool IsUnlocked { get; private set; }

        public Cabinet(string id, string lockVariant, IReadOnlyList<string> bottleIds)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Cabinet id is required.", nameof(id));
            if (string.IsNullOrEmpty(lockVariant)) throw new ArgumentException("Lock variant is required.", nameof(lockVariant));
            if (bottleIds == null || bottleIds.Count < 1 || bottleIds.Count > MaxBottles)
                throw new ArgumentException($"A cabinet holds 1 to {MaxBottles} bottles.", nameof(bottleIds));
            Id = id;
            LockVariant = lockVariant;
            this.bottleIds = new string[bottleIds.Count];
            for (int i = 0; i < bottleIds.Count; i++) this.bottleIds[i] = bottleIds[i];
        }

        public bool Contains(string bottleId) => Array.IndexOf(bottleIds, bottleId) >= 0;

        internal void Unlock() => IsUnlocked = true;

        internal void Relock() => IsUnlocked = false;
    }
}
