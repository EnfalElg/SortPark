using System;

namespace BallSort
{
    /// <summary>
    /// Adds the Locked Cabinet restriction to another rule: a bottle inside a cabinet that is still locked can't be
    /// selected, poured from or poured into. The lock state is read from the <see cref="Board"/> each time, so a
    /// cabinet opened by a Key Ball makes its bottles playable at once. Everything else is decided by the inner rule.
    /// </summary>
    public sealed class CabinetLockRule : ITransferRule
    {
        private readonly ITransferRule inner;
        private readonly Board board;

        public CabinetLockRule(ITransferRule inner, Board board)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.board = board ?? throw new ArgumentNullException(nameof(board));
        }

        public bool CanSelect(Bottle source) => !board.IsLocked(source) && inner.CanSelect(source);

        public TransferResult Evaluate(Bottle source, Bottle destination)
        {
            if (source != destination && (board.IsLocked(source) || board.IsLocked(destination)))
                return TransferResult.BottleLocked;
            return inner.Evaluate(source, destination);
        }
    }
}
