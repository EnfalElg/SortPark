namespace BallSort
{
    /// <summary>
    /// Standard Ball Sort rule: move onto an empty bottle or onto a ball of the same color, if there is room.
    /// Completed bottles (full with one color, see <see cref="Bottle.IsCompleted"/>) are locked both ways.
    /// A hidden Mystery Ball on top can't be picked up (the board reveals accessible tops, so this is a safeguard).
    /// A Magazine Bottle is source only: nothing is ever moved into it, whatever the source (see <see cref="Magazine"/>).
    /// </summary>
    public sealed class ClassicTransferRule : ITransferRule
    {
        public bool CanSelect(Bottle source) => !source.IsEmpty && !source.IsCompleted && !source.Top.IsHidden;

        public TransferResult Evaluate(Bottle source, Bottle destination)
        {
            if (source == destination) return TransferResult.SameBottle;
            if (destination.IsMagazine) return TransferResult.DestinationIsMagazine;
            if (source.IsEmpty) return TransferResult.SourceEmpty;
            if (source.Top.IsHidden) return TransferResult.SourceHidden;
            if (source.IsCompleted) return TransferResult.SourceCompleted;
            if (destination.IsCompleted) return TransferResult.DestinationCompleted;
            if (destination.IsFull) return TransferResult.DestinationFull;
            if (!destination.IsEmpty && !destination.Top.HasSameColor(source.Top)) return TransferResult.ColorMismatch;
            return TransferResult.Allowed;
        }
    }
}
