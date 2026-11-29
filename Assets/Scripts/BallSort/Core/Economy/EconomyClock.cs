using System;

namespace BallSort
{
    /// <summary>Real time in whole seconds (life regeneration runs on wall-clock time, including while the app is closed).</summary>
    public interface IEconomyClock
    {
        long NowSeconds { get; }
    }

    /// <summary>UTC wall clock.</summary>
    public sealed class SystemEconomyClock : IEconomyClock
    {
        public long NowSeconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    /// <summary>Clock moved by hand (tests).</summary>
    public sealed class ManualEconomyClock : IEconomyClock
    {
        public long NowSeconds { get; set; }

        public ManualEconomyClock(long start = 1_800_000_000) => NowSeconds = start;

        public void Advance(long seconds) => NowSeconds += seconds;
    }
}
