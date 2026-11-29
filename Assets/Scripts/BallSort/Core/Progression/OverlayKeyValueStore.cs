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
        private readonly HashSet<string> deleted = new HashSet<string>(StringComparer.Ordinal);

        public OverlayKeyValueStore(IKeyValueStore baseStore)
        {
            this.baseStore = baseStore ?? throw new ArgumentNullException(nameof(baseStore));
        }

        public bool HasKey(string key) => written.ContainsKey(key) || (!deleted.Contains(key) && baseStore.HasKey(key));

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

        public void DeleteKey(string key)
        {
            written.Remove(key);
            deleted.Add(key);
        }

        public void Save() { }
    }
}
