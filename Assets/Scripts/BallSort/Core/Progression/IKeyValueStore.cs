using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Minimal persistent key/value storage used by progression and tutorial state. The game uses PlayerPrefs
    /// (<c>PlayerPrefsStore</c>); tests use <see cref="MemoryKeyValueStore"/>. Keeping the state behind this interface
    /// keeps the progression rules engine-free and testable.
    /// </summary>
    public interface IKeyValueStore
    {
        bool HasKey(string key);
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        string GetString(string key, string fallback);
        void SetString(string key, string value);
        void DeleteKey(string key);

        /// <summary>Flushes pending writes to disk (no-op for in-memory stores).</summary>
        void Save();
    }

    /// <summary>In-memory <see cref="IKeyValueStore"/> (tests, previews).</summary>
    public sealed class MemoryKeyValueStore : IKeyValueStore
    {
        private readonly Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> strings = new Dictionary<string, string>(StringComparer.Ordinal);

        public int SaveCount { get; private set; }

        public IReadOnlyDictionary<string, int> Values => values;

        public bool HasKey(string key) => values.ContainsKey(key) || strings.ContainsKey(key);

        public int GetInt(string key, int fallback) => values.TryGetValue(key, out int value) ? value : fallback;

        public void SetInt(string key, int value) => values[key] = value;

        public string GetString(string key, string fallback) => strings.TryGetValue(key, out string value) ? value : fallback;

        public void SetString(string key, string value) => strings[key] = value ?? string.Empty;

        public void DeleteKey(string key)
        {
            values.Remove(key);
            strings.Remove(key);
        }

        public void Save() => SaveCount++;
    }
}
