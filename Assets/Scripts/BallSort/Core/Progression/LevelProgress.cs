using System;

namespace BallSort
{
    /// <summary>
    /// Sequential level progression: the highest completed level is the only persisted value, so the current level
    /// is always the first one not yet completed (levels are never skipped) and completed levels are never lost
    /// (the value only grows, except through an explicit reset).
    ///
    /// Only <see cref="RecordCompletion"/> advances progression, and the game calls it only when the session reports
    /// <see cref="GameSessionState.Won"/>. Restart, loss, Undo and tutorial steps never touch it.
    /// Stored separately from tutorial flags (<see cref="TutorialProgress"/>).
    /// </summary>
    public sealed class LevelProgress
    {
        public const string HighestCompletedKey = "BallSort.Progress.HighestCompletedLevel";
        public const int FirstLevel = 1;

        private readonly IKeyValueStore store;

        /// <summary>Raised after any change of the saved progression (completion, reset, developer jump).</summary>
        public static event Action Changed;

        public LevelProgress(IKeyValueStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>0 when the player has not completed any level yet.</summary>
        public int HighestCompletedLevel => Math.Max(0, store.GetInt(HighestCompletedKey, 0));

        /// <summary>The level the player plays next (Level 1 for a new player).</summary>
        public int CurrentLevel => HighestCompletedLevel + 1;

        public bool IsNewPlayer => HighestCompletedLevel == 0;

        public bool IsCompleted(int level) => level >= FirstLevel && level <= HighestCompletedLevel;

        /// <summary>
        /// Records that <paramref name="level"/> was won. Only the current level can be completed: replaying an earlier
        /// level changes nothing, and a level beyond the current one is refused (no skipping). Returns whether the
        /// progression advanced. Saved immediately so an app kill right after the win never loses it.
        /// </summary>
        public bool RecordCompletion(int level)
        {
            if (level < FirstLevel) throw new ArgumentOutOfRangeException(nameof(level), "Levels start at 1.");
            if (level != CurrentLevel) return false;

            store.SetInt(HighestCompletedKey, level);
            store.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Developer reset: back to a new player's progression (Level 1). Tutorial flags are untouched.</summary>
        public void ResetToFirstLevel()
        {
            store.DeleteKey(HighestCompletedKey);
            store.Save();
            Changed?.Invoke();
        }

        /// <summary>Developer tool: makes <paramref name="level"/> the current level (every earlier level counts as completed).</summary>
        public void SetCurrentLevel(int level)
        {
            if (level < FirstLevel) throw new ArgumentOutOfRangeException(nameof(level), "Levels start at 1.");
            if (level == FirstLevel) store.DeleteKey(HighestCompletedKey);
            else store.SetInt(HighestCompletedKey, level - 1);
            store.Save();
            Changed?.Invoke();
        }
    }
}
