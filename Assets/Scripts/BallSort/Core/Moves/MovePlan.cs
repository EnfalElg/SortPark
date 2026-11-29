namespace BallSort
{
    /// <summary>
    /// What a move from <see cref="Source"/> to <see cref="Destination"/> would do, computed without changing state.
    /// </summary>
    public readonly struct MovePlan
    {
        public Bottle Source { get; }
        public Bottle Destination { get; }
        public TransferResult Result { get; }

        /// <summary>Consecutive same-color balls at the top of the source (0 if the source is empty).</summary>
        public int GroupSize { get; }

        /// <summary>Balls that would actually move: the group, limited by free space and the caller's limit.</summary>
        public int MoveCount { get; }

        public bool IsAllowed => Result == TransferResult.Allowed && MoveCount > 0;

        /// <summary>Some of the group stays behind (destination space or caller limit).</summary>
        public bool IsPartial => IsAllowed && MoveCount < GroupSize;

        public MovePlan(Bottle source, Bottle destination, TransferResult result, int groupSize, int moveCount)
        {
            Source = source;
            Destination = destination;
            Result = result;
            GroupSize = groupSize;
            MoveCount = moveCount;
        }
    }
}
