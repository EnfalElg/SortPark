using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The dedicated bottle artwork per capacity (Assets/Sprites/Bottles: 1, 2, 4, 8 and 10 balls), assigned by
    /// Tools ▸ Ball Sort ▸ Set Up Bottle Sprites. A bottle shows the sprite of its own capacity at that artwork's own
    /// proportions (uniformly scaled to the board's bottle width, never stretched for its capacity), and its body height
    /// (visible bottom to mouth) comes from the same artwork (<see cref="BodyHeights"/>, used by the layout through
    /// <see cref="BoardMetrics"/>). The capacities listed here are the only ones levels may use.
    ///
    /// Every sprite shares the same glass (wall and floor thickness, rim), so the balls stand on its floor with the
    /// board's bottom padding and stack with the board's ball spacing in every bottle.
    /// </summary>
    [CreateAssetMenu(fileName = "BottleSprites", menuName = "Ball Sort/Bottle Sprites")]
    public sealed class BottleSpriteSet : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Min(1)] public int capacity;
            public Sprite sprite;
            [Tooltip("Normalized rect (0..1, origin bottom-left) of the visible bottle inside the sprite, transparent padding excluded " +
                     "(measured by the setup tool; the bottom is the visible bottom, the top is the mouth).")]
            public Rect visibleRect = new Rect(0f, 0f, 1f, 1f);
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        private Dictionary<int, float> bodyHeights;

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>The artwork of <paramref name="capacity"/>; false when there is none (an unsupported capacity).</summary>
        public bool TryGet(int capacity, out Entry entry)
        {
            foreach (Entry e in entries)
            {
                if (e != null && e.capacity == capacity && e.sprite != null)
                {
                    entry = e;
                    return true;
                }
            }
            entry = null;
            return false;
        }

        /// <summary>The capacities that have artwork: the only ones a level may use.</summary>
        public HashSet<int> CreateCapacitySet()
        {
            var set = new HashSet<int>();
            foreach (Entry e in entries)
                if (e != null && e.sprite != null) set.Add(e.capacity);
            return set;
        }

        /// <summary>Each capacity's visible height in visible widths (the artwork's own proportions).</summary>
        public IReadOnlyDictionary<int, float> BodyHeights
        {
            get
            {
                if (bodyHeights != null) return bodyHeights;
                bodyHeights = new Dictionary<int, float>();
                foreach (Entry e in entries)
                {
                    if (e == null || e.sprite == null) continue;
                    Rect rect = e.sprite.rect;
                    float width = rect.width * e.visibleRect.width, height = rect.height * e.visibleRect.height;
                    if (width > 0f) bodyHeights[e.capacity] = height / width;
                }
                return bodyHeights;
            }
        }

        private void OnValidate() => bodyHeights = null;
        private void OnEnable() => bodyHeights = null;

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetEntries(List<Entry> value)
        {
            entries = value;
            bodyHeights = null;
        }
#endif
    }
}
