namespace BallSort
{
    /// <summary>
    /// A Key Ball that became the top ball of its bottle and was consumed by the move: where it was (so the view can
    /// burst it in place) and the cabinet it opened. Describes a change already applied to the board.
    /// </summary>
    public readonly struct KeyActivation
    {
        public Ball Key { get; }
        public string BottleId { get; }

        /// <summary>The slot the key occupied (now empty).</summary>
        public int Slot { get; }

        public string CabinetId { get; }

        public KeyActivation(Ball key, string bottleId, int slot, string cabinetId)
        {
            Key = key;
            BottleId = bottleId;
            Slot = slot;
            CabinetId = cabinetId;
        }

        public override string ToString() => $"{Key} from '{BottleId}'[{Slot}] opens '{CabinetId}'";
    }
}
