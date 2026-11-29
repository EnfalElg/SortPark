using System;
using System.Text;

namespace BallSort
{
    /// <summary>
    /// The player's local profile: username, selected avatar and selected frame, each in one save key under
    /// <see cref="KeyPrefix"/>. Avatars and frames are stored by their stable id (see ProfileArtCatalog), never by a list
    /// index, so reordering or adding art never changes a saved choice; an id that no longer exists reads as the default.
    ///
    /// The level is deliberately not stored here: it always comes from the progression save (<see cref="LevelProgress"/>),
    /// so the profile can never disagree with the player's real progress. Nothing here is touched by losing, restarting
    /// or the economy; a first launch simply reads the defaults (no account, nothing to create).
    /// </summary>
    public sealed class PlayerProfile
    {
        public const string KeyPrefix = "BallSort.Profile.";
        public const string NameKey = KeyPrefix + "Name";
        public const string AvatarKey = KeyPrefix + "Avatar";
        public const string FrameKey = KeyPrefix + "Frame";

        public const string DefaultName = "Player";
        public const int MaxNameLength = 16;

        private readonly IKeyValueStore store;
        private readonly Func<string, bool> avatarExists;
        private readonly Func<string, bool> frameExists;

        /// <summary>Raised after a successful <see cref="TrySave"/> (any instance), so every view can refresh.</summary>
        public static event Action Changed;

        /// <param name="avatarExists">Whether an avatar id is known (null = any non-empty id).</param>
        /// <param name="frameExists">Whether a frame id is known (null = any non-empty id).</param>
        public PlayerProfile(IKeyValueStore store, string defaultAvatarId, string defaultFrameId,
                             Func<string, bool> avatarExists = null, Func<string, bool> frameExists = null)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            DefaultAvatarId = defaultAvatarId ?? string.Empty;
            DefaultFrameId = defaultFrameId ?? string.Empty;
            this.avatarExists = avatarExists;
            this.frameExists = frameExists;
        }

        public string DefaultAvatarId { get; }
        public string DefaultFrameId { get; }

        /// <summary>The saved username, or <see cref="DefaultName"/> before one is saved (or if the saved one is invalid).</summary>
        public string Name => TryNormalizeName(store.GetString(NameKey, null), out string name, out _) ? name : DefaultName;

        public string AvatarId => Known(store.GetString(AvatarKey, null), avatarExists) ?? DefaultAvatarId;

        public string FrameId => Known(store.GetString(FrameKey, null), frameExists) ?? DefaultFrameId;

        /// <summary>
        /// Saves all three values at once, only if the name is valid (nothing is written otherwise). Unknown avatar / frame
        /// ids are replaced by the defaults.
        /// </summary>
        public bool TrySave(string name, string avatarId, string frameId, out string error)
        {
            if (!TryNormalizeName(name, out string cleanName, out error)) return false;
            store.SetString(NameKey, cleanName);
            store.SetString(AvatarKey, Known(avatarId, avatarExists) ?? DefaultAvatarId);
            store.SetString(FrameKey, Known(frameId, frameExists) ?? DefaultFrameId);
            store.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// A username as it will be saved: control characters removed, runs of whitespace collapsed to one space, trimmed.
        /// Fails when nothing is left or it is longer than <see cref="MaxNameLength"/> characters. Any letters are kept
        /// (Turkish ç ğ ı İ ö ş ü included); the text is stored in Unicode composed form.
        /// </summary>
        public static bool TryNormalizeName(string raw, out string name, out string error)
        {
            name = null;
            error = null;
            if (raw == null)
            {
                error = "Please enter a name.";
                return false;
            }

            var builder = new StringBuilder(raw.Length);
            bool pendingSpace = false;
            foreach (char c in raw.Normalize(NormalizationForm.FormC))
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = builder.Length > 0;
                    continue;
                }
                if (char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) continue;
                if (pendingSpace) builder.Append(' ');
                pendingSpace = false;
                builder.Append(c);
            }

            if (builder.Length == 0)
            {
                error = "Please enter a name.";
                return false;
            }
            if (builder.Length > MaxNameLength)
            {
                error = $"Use at most {MaxNameLength} characters.";
                return false;
            }
            name = builder.ToString();
            return true;
        }

        private static string Known(string id, Func<string, bool> exists)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return exists == null || exists(id) ? id : null;
        }
    }
}
