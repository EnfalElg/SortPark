namespace BallSort
{
    /// <summary>One ball that sits in a different place in two snapshots of the same board.</summary>
    public readonly struct BallRelocation
    {
        public int BallId { get; }
        public string FromBottleId { get; }
        public int FromSlot { get; }
        public string ToBottleId { get; }
        public int ToSlot { get; }

        public BallRelocation(int ballId, string fromBottleId, int fromSlot, string toBottleId, int toSlot)
        {
            BallId = ballId;
            FromBottleId = fromBottleId;
            FromSlot = fromSlot;
            ToBottleId = toBottleId;
            ToSlot = toSlot;
        }

        public override string ToString() => $"Ball#{BallId}: {FromBottleId}[{FromSlot}] -> {ToBottleId}[{ToSlot}]";
    }
}
