using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>One leaderboard row (demo data: there is no backend yet).</summary>
    public readonly struct LeaderboardEntry
    {
        public int Rank { get; }
        public string RankLabel { get; }
        public string Name { get; }
        public int Level { get; }
        public int AvatarIndex { get; }
        public int FrameIndex { get; }
        public bool IsPlayer { get; }

        public LeaderboardEntry(int rank, string rankLabel, string name, int level, int avatarIndex, int frameIndex, bool isPlayer)
        {
            Rank = rank;
            RankLabel = rankLabel;
            Name = name;
            Level = level;
            AvatarIndex = avatarIndex;
            FrameIndex = frameIndex;
            IsPlayer = isPlayer;
        }
    }

    /// <summary>
    /// Deterministic demo leaderboards: the same seed always gives the same fictional names, avatars, frames and levels,
    /// sorted by descending level so ranks match the levels shown. The local player's row uses their real progression
    /// level and a simulated rank; nothing here is ever written to the save.
    /// </summary>
    public static class LeaderboardGenerator
    {
        public static readonly string[] GlobalFirst =
            { "Feather", "Clever", "Stormy", "Keen", "Pine", "Hasty", "Pearl", "Sunny", "Lucky", "Misty", "Brave", "Cosmic",
              "Fuzzy", "Jolly", "Swift", "Velvet", "Maple", "Bubbly", "Silver", "Cocoa" };
        public static readonly string[] GlobalSecond =
            { "Buff", "Chick", "Seal", "Bee", "Finch", "Bear", "Legend", "Otter", "Panda", "Fox", "Koala", "Owl", "Wren",
              "Tiger", "Lynx", "Robin", "Gecko", "Moth", "Puffin", "Badger" };
        public static readonly string[] TurkeyFirst =
            { "Zeynep", "Mert", "Elif", "Can", "Ayşe", "Emre", "Defne", "Kerem", "Ece", "Burak", "Selin", "Arda",
              "Deniz", "Yusuf", "İrem", "Ozan", "Naz", "Efe", "Duru", "Kaan" };
        public static readonly string[] TurkeySecond =
            { "K.", "Y.", "A.", "D.", "Ş.", "T.", "Ö.", "B.", "Ç.", "E.", "G.", "M.", "S.", "U.", "İ." };

        public static List<LeaderboardEntry> Generate(int seed, int count, int topLevel, int avatarCount, int frameCount,
                                                      string[] firstNames, string[] secondNames)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (firstNames == null || firstNames.Length == 0) throw new ArgumentException("Names are required.", nameof(firstNames));
            if (secondNames == null || secondNames.Length == 0) throw new ArgumentException("Names are required.", nameof(secondNames));

            var random = new Random(seed);
            var used = new HashSet<string>(StringComparer.Ordinal);
            var rows = new List<LeaderboardEntry>(count);
            int level = Math.Max(count + 1, topLevel);
            for (int i = 0; i < count; i++)
            {
                string name;
                int guard = 0;
                do
                {
                    name = firstNames[random.Next(firstNames.Length)] + " " + secondNames[random.Next(secondNames.Length)];
                } while (!used.Add(name) && ++guard < 50);

                rows.Add(new LeaderboardEntry(i + 1, (i + 1).ToString(), name, level,
                                              avatarCount > 0 ? random.Next(avatarCount) : 0,
                                              frameCount > 0 ? random.Next(frameCount) : 0, false));
                level -= 1 + random.Next(Math.Max(2, topLevel / Math.Max(1, count * 3)));
                level = Math.Max(1, level);
            }
            return rows;
        }

        /// <summary>
        /// The local player's row: real <paramref name="playerLevel"/>, simulated rank among <paramref name="others"/>
        /// (shown as "N+" when below every listed player).
        /// </summary>
        public static LeaderboardEntry PlayerEntry(IReadOnlyList<LeaderboardEntry> others, string name, int playerLevel,
                                                   int avatarIndex, int frameIndex, int notListedRank = 100)
        {
            int above = 0;
            foreach (LeaderboardEntry entry in others)
                if (entry.Level > playerLevel) above++;
            bool listed = above < others.Count;
            int rank = listed ? above + 1 : Math.Max(notListedRank, others.Count + 1);
            string label = listed ? rank.ToString() : rank + "+";
            return new LeaderboardEntry(rank, label, name, playerLevel, avatarIndex, frameIndex, true);
        }
    }
}
