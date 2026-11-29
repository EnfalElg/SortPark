using System;
using System.Collections.Generic;

namespace BallSort
{
    public enum LevelDifficulty
    {
        Normal,
        Hard,
        SuperHard
    }

    /// <summary>
    /// The one place that decides a level's difficulty and its first-clear coin reward. Levels listed as Hard or Super
    /// Hard are so; every other level is Normal. UI (e.g. a future difficulty-specific Level button sprite) and rewards
    /// both ask this table, so the rule is never duplicated.
    /// </summary>
    public sealed class DifficultyTable
    {
        public static readonly int[] DefaultHard = { 15, 25, 35, 45, 55, 65, 75, 85, 95 };
        public static readonly int[] DefaultSuperHard = { 20, 30, 40, 50, 60, 70, 80, 90, 100 };

        private readonly HashSet<int> hard;
        private readonly HashSet<int> superHard;

        public int NormalReward { get; }
        public int HardReward { get; }
        public int SuperHardReward { get; }

        public DifficultyTable(IEnumerable<int> hardLevels, IEnumerable<int> superHardLevels,
                               int normalReward = 50, int hardReward = 150, int superHardReward = 250)
        {
            hard = new HashSet<int>(hardLevels ?? Array.Empty<int>());
            superHard = new HashSet<int>(superHardLevels ?? Array.Empty<int>());
            NormalReward = Math.Max(0, normalReward);
            HardReward = Math.Max(0, hardReward);
            SuperHardReward = Math.Max(0, superHardReward);
        }

        public static DifficultyTable Default => new DifficultyTable(DefaultHard, DefaultSuperHard);

        public LevelDifficulty Resolve(int level)
        {
            if (superHard.Contains(level)) return LevelDifficulty.SuperHard;
            if (hard.Contains(level)) return LevelDifficulty.Hard;
            return LevelDifficulty.Normal;
        }

        public int RewardFor(int level)
        {
            switch (Resolve(level))
            {
                case LevelDifficulty.SuperHard: return SuperHardReward;
                case LevelDifficulty.Hard: return HardReward;
                default: return NormalReward;
            }
        }
    }
}
