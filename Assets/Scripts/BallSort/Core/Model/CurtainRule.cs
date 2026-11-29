using System;

namespace BallSort
{
    /// <summary>
    /// Adds the Curtain Bottle restriction to another rule: a bottle behind a closed curtain can't be selected, poured
    /// from or poured into. The curtain state is read from the <see cref="Board"/> each time, so a curtain opened by a
    /// completed bottle makes its bottle playable at once. Everything else is decided by the inner rule.
    /// </summary>
    public sealed class CurtainRule : ITransferRule
    {
        private readonly ITransferRule inner;
        private readonly Board board;

        public CurtainRule(ITransferRule inner, Board board)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.board = board ?? throw new ArgumentNullException(nameof(board));
        }

        public bool CanSelect(Bottle source) => !board.IsCovered(source) && inner.CanSelect(source);

        public TransferResult Evaluate(Bottle source, Bottle destination)
        {
            if (source != destination && (board.IsCovered(source) || board.IsCovered(destination)))
                return TransferResult.BottleCovered;
            return inner.Evaluate(source, destination);
        }
    }
}
