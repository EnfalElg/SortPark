using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// The bottles one move involves, which no other move may touch while it plays out: its source and destination, the
    /// other half of a Pressure Button pair either of them belongs to (putting a ball on or taking it off a button changes
    /// whether its controlled bottle is usable, and both animate together), and, once committed, the bottles the move
    /// frees (the cabinets its keys open, the curtains it opens), which only become usable once their opening has been
    /// shown. Engine-free: derived from the board model only.
    /// </summary>
    public sealed class MoveFootprint
    {
        private readonly List<Bottle> bottles = new List<Bottle>(4);

        private MoveFootprint() { }

        public IReadOnlyList<Bottle> Bottles => bottles;

        public bool Contains(Bottle bottle) => bottle != null && bottles.Contains(bottle);

        /// <summary>The footprint of a move from <paramref name="source"/> to <paramref name="destination"/>, before it is committed.</summary>
        public static MoveFootprint Of(Board board, Bottle source, Bottle destination)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            var footprint = new MoveFootprint();
            footprint.AddWithLinked(board, source ?? throw new ArgumentNullException(nameof(source)));
            footprint.AddWithLinked(board, destination ?? throw new ArgumentNullException(nameof(destination)));
            return footprint;
        }

        /// <summary>One bottle and what is linked to it (a selection put back into its own bottle).</summary>
        public static MoveFootprint Of(Board board, Bottle bottle)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            var footprint = new MoveFootprint();
            footprint.AddWithLinked(board, bottle ?? throw new ArgumentNullException(nameof(bottle)));
            return footprint;
        }

        /// <summary>Adds the bottles the committed move <paramref name="result"/> freed: those of the cabinets its keys opened and behind the curtains it opened.</summary>
        public void AddFreedBy(Board board, MoveResult result)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (result == null || !result.Succeeded) return;
            foreach (KeyActivation key in result.KeyActivations)
            {
                if (!board.TryGetCabinet(key.CabinetId, out Cabinet cabinet)) continue;
                foreach (string id in cabinet.BottleIds)
                    if (board.TryGetBottle(id, out Bottle bottle)) Add(bottle);
            }
            foreach (Curtain curtain in result.OpenedCurtains) Add(curtain.Bottle);
        }

        private void AddWithLinked(Board board, Bottle bottle)
        {
            Add(bottle);
            foreach (PressureButton button in board.PressureButtons)
            {
                if (button.Button == bottle) Add(button.Controlled);
                else if (button.Controlled == bottle) Add(button.Button);
            }
        }

        private void Add(Bottle bottle)
        {
            if (bottle != null && !bottles.Contains(bottle)) bottles.Add(bottle);
        }
    }
}
