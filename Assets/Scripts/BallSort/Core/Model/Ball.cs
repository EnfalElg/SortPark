using System;

namespace BallSort
{
    /// <summary>
    /// Logical ball: a stable id plus a color id. Plain C#, no Unity types.
    /// The color id is resolved to visuals by the presentation layer (ColorCatalog).
    ///
    /// Mystery Ball: its real color is fixed by the level data and never changes; only whether it is still hidden
    /// changes. A hidden ball matches no color (it breaks same-color groups and can't complete a bottle). The board
    /// reveals it once it becomes the accessible top ball of its bottle; snapshots capture the hidden state.
    ///
    /// Key Ball: a bubble holding a key (<see cref="KeyVariant"/>) for one Locked Cabinet (<see cref="TargetCabinetId"/>).
    /// It has no color: it matches nothing, so it never joins a group or completes a bottle. The board consumes it
    /// the moment it becomes the top ball of its bottle (<see cref="Board.ActivateExposedKeys"/>).
    /// </summary>
    public sealed class Ball
    {
        public int Id { get; }

        /// <summary>The real color, also for a hidden Mystery Ball (the view must not show it while hidden).</summary>
        public string ColorId { get; }

        /// <summary>Defined as a Mystery Ball in the level (stays true after the reveal).</summary>
        public bool IsMystery { get; }

        /// <summary>A Mystery Ball whose color hasn't been revealed yet.</summary>
        public bool IsHidden { get; private set; }

        /// <summary>Key Ball: the key's variant (e.g. "red"); null for every other ball.</summary>
        public string KeyVariant { get; }

        /// <summary>Key Ball: id of the cabinet its key opens; null for every other ball.</summary>
        public string TargetCabinetId { get; }

        public bool IsKey => KeyVariant != null;

        public Ball(int id, string colorId, bool isMystery = false)
        {
            if (string.IsNullOrEmpty(colorId)) throw new ArgumentException("Color id is required.", nameof(colorId));
            Id = id;
            ColorId = colorId;
            IsMystery = isMystery;
            IsHidden = isMystery;
        }

        /// <summary>
        /// A Key Ball for <paramref name="targetCabinetId"/>. Its <see cref="ColorId"/> is a placeholder that no color
        /// uses; matching is by <see cref="IsKey"/>, never by that id.
        /// </summary>
        public static Ball CreateKey(int id, string keyVariant, string targetCabinetId)
        {
            if (string.IsNullOrEmpty(keyVariant)) throw new ArgumentException("Key variant is required.", nameof(keyVariant));
            if (string.IsNullOrEmpty(targetCabinetId)) throw new ArgumentException("Target cabinet is required.", nameof(targetCabinetId));
            return new Ball(id, KeyColorPrefix + keyVariant, keyVariant, targetCabinetId);
        }

        /// <summary>Prefix of a Key Ball's placeholder <see cref="ColorId"/>.</summary>
        public const string KeyColorPrefix = "key:";

        private Ball(int id, string colorId, string keyVariant, string targetCabinetId) : this(id, colorId)
        {
            KeyVariant = keyVariant;
            TargetCabinetId = targetCabinetId;
        }

        /// <summary>Same visible color: never true while either ball is hidden or for a Key Ball (it has no color).</summary>
        public bool HasSameColor(Ball other) =>
            other != null && !IsHidden && !other.IsHidden && !IsKey && !other.IsKey &&
            string.Equals(other.ColorId, ColorId, StringComparison.Ordinal);

        /// <summary>Board and snapshot restore only. Only Mystery Balls can be hidden.</summary>
        internal void SetHidden(bool hidden)
        {
            if (hidden && !IsMystery) throw new InvalidOperationException($"{this} is not a Mystery Ball.");
            IsHidden = hidden;
        }

        public override string ToString() => IsKey ? $"Ball#{Id}(key {KeyVariant} -> {TargetCabinetId})" : IsMystery ? $"Ball#{Id}({ColorId}, mystery{(IsHidden ? ", hidden" : "")})" : $"Ball#{Id}({ColorId})";
    }
}
