using System;

namespace BallSort
{
    /// <summary>
    /// Adds the Pressure Button restriction to another rule: a controlled bottle whose button is empty can't be
    /// selected, poured from or poured into. The button state is read from the <see cref="Board"/> each time, so a ball
    /// landing on the button opens its bottle at once. Everything else (capacity, colors, completion) is decided by the
    /// inner rule; the button bottle itself is an ordinary capacity-1 bottle there.
    /// </summary>
    public sealed class PressureButtonRule : ITransferRule
    {
        private readonly ITransferRule inner;
        private readonly Board board;

        public PressureButtonRule(ITransferRule inner, Board board)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.board = board ?? throw new ArgumentNullException(nameof(board));
        }

        public bool CanSelect(Bottle source) => !board.IsBlockedByButton(source) && inner.CanSelect(source);

        public TransferResult Evaluate(Bottle source, Bottle destination)
        {
            if (source != destination && (board.IsBlockedByButton(source) || board.IsBlockedByButton(destination)))
                return TransferResult.ButtonNotPressed;
            return inner.Evaluate(source, destination);
        }
    }
}
