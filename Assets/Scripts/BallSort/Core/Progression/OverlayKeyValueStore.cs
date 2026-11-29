using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Reads through to a base store but keeps every write in memory (developer test runs): the real save is never
    /// changed, while the session still sees its own writes.
    /// </summary>
    public sealed class OverlayKeyValueStore : IKeyValueStore
    {
        private readonly IKeyValueStore baseStore;
        private readonly Dictionary<string, int> written = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> writtenStrings = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> deleted = new HashSet<string>(StringComparer.Ordinal);

        public OverlayKeyValueStore(IKeyValueStore baseStore)
        {
            this.baseStore = baseStore ?? throw new ArgumentNullException(nameof(baseStore));
        }

        public bool HasKey(string key) =>
            written.ContainsKey(key) || writtenStrings.ContainsKey(key) || (!deleted.Contains(key) && baseStore.HasKey(key));

        public int GetInt(string key, int fallback)
        {
            if (written.TryGetValue(key, out int value)) return value;
            return deleted.Contains(key) ? fallback : baseStore.GetInt(key, fallback);
        }

        public void SetInt(string key, int value)
        {
            written[key] = value;
            deleted.Remove(key);
        }

        public string GetString(string key, string fallback)
        {
            if (writtenStrings.TryGetValue(key, out string value)) return value;
            return deleted.Contains(key) ? fallback : baseStore.GetString(key, fallback);
        }

        public void SetString(string key, string value)
        {
            writtenStrings[key] = value ?? string.Empty;
            deleted.Remove(key);
        }

        public void DeleteKey(string key)
        {
            written.Remove(key);
            writtenStrings.Remove(key);
            deleted.Add(key);
        }

        public void Save() { }
    }
}
