using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The avatars and avatar frames a player can choose (Edit Profile). Each entry has a stable <see cref="Item.id"/>:
    /// the save stores that id, so entries can be reordered, added or renamed in the list without changing anyone's
    /// choice (only changing an id does). To add art: import the sprite, add an entry with a new, unique id. Lives in
    /// Resources (<see cref="ResourceName"/>) so every scene reads the same list. Created by
    /// Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves and Font.
    /// </summary>
    [CreateAssetMenu(fileName = "ProfileArt", menuName = "Ball Sort/Profile Art Catalog")]
    public sealed class ProfileArtCatalog : ScriptableObject
    {
        public const string ResourceName = "ProfileArt";

        [Serializable]
        public sealed class Item
        {
            [Tooltip("Stable id stored in the save. Never reuse or change an id once released.")]
            public string id;
            public Sprite sprite;
        }

        [SerializeField] private List<Item> avatars = new List<Item>();
        [SerializeField] private List<Item> frames = new List<Item>();
        [Tooltip("Used on first launch and when a saved id no longer exists. Empty = the first entry.")]
        [SerializeField] private string defaultAvatarId;
        [SerializeField] private string defaultFrameId;

        [Header("Composition")]
        [Tooltip("Rounded-square sprite the avatar is clipped to (inside the frame).")]
        [SerializeField] private Sprite avatarMask;
        [Tooltip("Inset of the avatar inside the frame, as a fraction of the frame's size on each side.")]
        [Range(0f, 0.4f)] [SerializeField] private float avatarInset = 0.1f;

        public IReadOnlyList<Item> Avatars => avatars;
        public IReadOnlyList<Item> Frames => frames;
        public Sprite AvatarMask => avatarMask;
        public float AvatarInset => avatarInset;

        public string DefaultAvatarId => Resolve(avatars, defaultAvatarId);
        public string DefaultFrameId => Resolve(frames, defaultFrameId);

        public bool HasAvatar(string id) => Find(avatars, id) != null;
        public bool HasFrame(string id) => Find(frames, id) != null;

        /// <summary>The avatar sprite for <paramref name="id"/> (the default one when unknown).</summary>
        public Sprite Avatar(string id) => (Find(avatars, id) ?? Find(avatars, DefaultAvatarId))?.sprite;

        /// <summary>The frame sprite for <paramref name="id"/> (the default one when unknown).</summary>
        public Sprite Frame(string id) => (Find(frames, id) ?? Find(frames, DefaultFrameId))?.sprite;

        /// <summary>The profile over <paramref name="store"/>, with this catalog's defaults and known ids.</summary>
        public PlayerProfile ProfileFor(IKeyValueStore store) =>
            new PlayerProfile(store, DefaultAvatarId, DefaultFrameId, HasAvatar, HasFrame);

        private static string Resolve(List<Item> items, string preferred)
        {
            if (Find(items, preferred) != null) return preferred;
            foreach (Item item in items)
                if (item != null && !string.IsNullOrEmpty(item.id) && item.sprite != null) return item.id;
            return string.Empty;
        }

        private static Item Find(List<Item> items, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (Item item in items)
                if (item != null && item.sprite != null && string.Equals(item.id, id, StringComparison.Ordinal)) return item;
            return null;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetUp(List<Item> avatarItems, List<Item> frameItems, string avatarId, string frameId, Sprite mask, float inset)
        {
            avatars = avatarItems ?? new List<Item>();
            frames = frameItems ?? new List<Item>();
            defaultAvatarId = avatarId;
            defaultFrameId = frameId;
            avatarMask = mask;
            avatarInset = inset;
        }
#endif
    }
}
