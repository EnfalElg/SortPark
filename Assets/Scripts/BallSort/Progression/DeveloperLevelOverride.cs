#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Editor-only level selection for testing (Tools ▸ Ball Sort ▸ Level Selector): while active, the game plays the
    /// chosen level instead of the saved current level. It lives in the editor session (SessionState), never in the save:
    /// winning a selected level never records progress (the selection simply moves on to the next level), and tutorial
    /// flags are only read, never written (or ignored entirely with <see cref="ForceTutorialReplay"/>). Clearing it
    /// returns to normal progression exactly where the save left off. Compiled out of player builds (always inactive).
    /// </summary>
    public static class DeveloperLevelOverride
    {
#if UNITY_EDITOR
        private const string LevelKey = "BallSort.Dev.LevelOverride";
        private const string ForceKey = "BallSort.Dev.ForceTutorialReplay";

        /// <summary>The selected level; 0 = normal progression.</summary>
        public static int Level
        {
            get => SessionState.GetInt(LevelKey, 0);
            set => SessionState.SetInt(LevelKey, Mathf.Max(0, value));
        }

        /// <summary>Show the selected level's tutorials as if never seen (nothing is saved either way).</summary>
        public static bool ForceTutorialReplay
        {
            get => SessionState.GetBool(ForceKey, false);
            set => SessionState.SetBool(ForceKey, value);
        }

        public static void Clear()
        {
            SessionState.EraseInt(LevelKey);
            SessionState.EraseBool(ForceKey);
            GameSaveStore.EndDeveloperSession(); // back to the real save
        }
#else
        public static int Level => 0;
        public static bool ForceTutorialReplay => false;
        public static void Clear() { }
#endif

        public static bool IsActive => Level > 0;
    }
}
