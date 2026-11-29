using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// <see cref="IKeyValueStore"/> over PlayerPrefs. Keys are used as given (progression and tutorial keys carry their own
    /// "BallSort.Progress." / "BallSort.Tutorial." prefixes), so nothing else in PlayerPrefs is read or deleted.
    /// </summary>
    public sealed class PlayerPrefsStore : IKeyValueStore
    {
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
        public void SetString(string key, string value) => PlayerPrefs.SetString(key, value ?? string.Empty);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>
    /// Where progression and tutorial state are stored. PlayerPrefs in the game; tests swap in a
    /// <see cref="MemoryKeyValueStore"/> through <see cref="OverrideForTests"/> so they never touch real saves.
    /// </summary>
    public static class GameSaveStore
    {
        private static IKeyValueStore testOverride;
        private static IKeyValueStore developerSession;

        public static IKeyValueStore Current => developerSession ?? testOverride ?? new PlayerPrefsStore();

        /// <summary>A developer test session (Level Selector) is running: reads go to the save, writes stay in memory.</summary>
        public static bool IsDeveloperSession => developerSession != null;

        /// <summary>
        /// Developer test session: from now on every write (coins, lives, boosters, progress) stays in memory, so testing
        /// never changes the player's real save. Ends with <see cref="EndDeveloperSession"/> or when play mode stops.
        /// </summary>
        public static void BeginDeveloperSession()
        {
            if (developerSession == null) developerSession = new OverlayKeyValueStore(testOverride ?? new PlayerPrefsStore());
        }

        public static void EndDeveloperSession() => developerSession = null;

        /// <summary>Tests only: null restores PlayerPrefs.</summary>
        internal static void OverrideForTests(IKeyValueStore store)
        {
            testOverride = store;
            developerSession = null;
        }

        // Domain reload may be disabled in the editor: never let a test store leak into a play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            testOverride = null;
            developerSession = null;
        }
    }
}
