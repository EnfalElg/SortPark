using System;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// A sprite plus its visible part (normalized to the sprite's rect, transparent margins and stray specks excluded),
    /// measured by the setup tools. <see cref="Place"/> makes the visible art, not the file's padding, fill a slot.
    /// </summary>
    [Serializable]
    public struct UiArt
    {
        public Sprite sprite;
        public Rect visible;

        public UiArt(Sprite sprite, Rect visible)
        {
            this.sprite = sprite;
            this.visible = visible;
        }

        public bool IsSet => sprite != null;

        /// <summary>The art filling <paramref name="slot"/>; without a sprite, a flat <paramref name="fallback"/> placeholder.</summary>
        public Image Place(RectTransform slot, string name, Color fallback)
        {
            if (sprite == null)
            {
                Image flat = UiKit.Image(name, slot, null, fallback);
                flat.preserveAspect = false;
                UiKit.Stretch(flat.rectTransform);
                return flat;
            }
            return MenuScreenKit.CardBackground(slot, sprite, visible.width > 0.001f ? visible : new Rect(0f, 0f, 1f, 1f), name);
        }
    }
}
