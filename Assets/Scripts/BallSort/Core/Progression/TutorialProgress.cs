using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Persistent tutorial flags, kept apart from level progression (<see cref="LevelProgress"/>):
    ///   - Basic tutorial: one flag per level whose guided moves the player finished.
    ///   - Blocker introductions: one flag per introduction id, set only when the player dismisses it.
    /// Every key starts with <see cref="KeyPrefix"/>, so resets never touch progression, audio or any other save data.
    /// </summary>
    public sealed class TutorialProgress
    {
        public const string KeyPrefix = "BallSort.Tutorial.";
        public const string BasicKeyPrefix = KeyPrefix + "Basic.Level";
        public const string IntroKeyPrefix = KeyPrefix + "Intro.";

        private readonly IKeyValueStore store;

        public TutorialProgress(IKeyValueStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public static string BasicKey(int level) => BasicKeyPrefix + level;

        public static string IntroKey(string introId)
        {
            if (string.IsNullOrWhiteSpace(introId)) throw new ArgumentException("An introduction id is required.", nameof(introId));
            return IntroKeyPrefix + introId;
        }

        // ------------------------------------------------------------ basic tutorial

        public bool IsBasicLevelDone(int level) => store.GetInt(BasicKey(level), 0) == 1;

        public void MarkBasicLevelDone(int level)
        {
            store.SetInt(BasicKey(level), 1);
            store.Save();
        }

        public void ResetBasic(IEnumerable<int> levels)
        {
            if (levels == null) throw new ArgumentNullException(nameof(levels));
            foreach (int level in levels) store.DeleteKey(BasicKey(level));
            store.Save();
        }

        // ------------------------------------------------------------ blocker introductions

        public bool IsIntroSeen(string introId) => store.GetInt(IntroKey(introId), 0) == 1;

        /// <summary>Call when the player dismisses the introduction, never when it merely appears.</summary>
        public void MarkIntroSeen(string introId)
        {
            store.SetInt(IntroKey(introId), 1);
            store.Save();
        }

        public void ResetIntro(string introId)
        {
            store.DeleteKey(IntroKey(introId));
            store.Save();
        }

        public void ResetIntros(IEnumerable<string> introIds)
        {
            if (introIds == null) throw new ArgumentNullException(nameof(introIds));
            foreach (string id in introIds) store.DeleteKey(IntroKey(id));
            store.Save();
        }
    }
}
