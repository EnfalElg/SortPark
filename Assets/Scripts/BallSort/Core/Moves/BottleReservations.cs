using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// The bottles taken by moves whose animations are still playing, each by exactly one move (its
    /// <see cref="MoveFootprint"/>). A move takes all of its bottles or none, may extend its own reservation (the bottles
    /// its commit freed), and releases only what it holds; a resync releases everything. Owned by one controller (no
    /// global state); engine-free.
    /// </summary>
    public sealed class BottleReservations
    {
        private readonly Dictionary<Bottle, MoveFootprint> owners = new Dictionary<Bottle, MoveFootprint>();

        /// <summary>No bottle is reserved: no move is playing out.</summary>
        public bool IsEmpty => owners.Count == 0;

        public int Count => owners.Count;

        public bool IsReserved(Bottle bottle) => bottle != null && owners.ContainsKey(bottle);

        /// <summary>Whether every bottle of <paramref name="footprint"/> is free or already held by it.</summary>
        public bool CanReserve(MoveFootprint footprint)
        {
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            foreach (Bottle bottle in footprint.Bottles)
                if (owners.TryGetValue(bottle, out MoveFootprint owner) && owner != footprint) return false;
            return true;
        }

        /// <summary>Takes every bottle of <paramref name="footprint"/>, or none (false) if another move holds any of them.</summary>
        public bool TryReserve(MoveFootprint footprint)
        {
            if (!CanReserve(footprint)) return false;
            foreach (Bottle bottle in footprint.Bottles) owners[bottle] = footprint;
            return true;
        }

        /// <summary>Gives back the bottles <paramref name="footprint"/> holds (never another move's).</summary>
        public void Release(MoveFootprint footprint)
        {
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            foreach (Bottle bottle in footprint.Bottles)
                if (owners.TryGetValue(bottle, out MoveFootprint owner) && owner == footprint) owners.Remove(bottle);
        }

        public void Clear() => owners.Clear();
    }
}
