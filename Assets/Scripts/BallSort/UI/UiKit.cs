using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>Small helpers for UI built in code (badges, popups, Shop, Leaderboard) with the project's legacy Text.</summary>
    public static class UiKit
    {
        private static readonly Dictionary<(Sprite, float), Sprite> slicedCache = new Dictionary<(Sprite, float), Sprite>();

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color? color = null, bool raycast = false)
        {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color ?? Color.white;
            image.raycastTarget = raycast;
            image.preserveAspect = sprite != null;
            return image;
        }

        /// <summary>An image of <paramref name="sprite"/> 9-sliced with <paramref name="border"/> texture pixels (import settings untouched).</summary>
        public static Image SlicedImage(string name, Transform parent, Sprite sprite, float border, float pixelsPerUnitMultiplier = 2f,
                                        Color? color = null, bool raycast = false)
        {
            Image image = Image(name, parent, Sliced(sprite, border), color, raycast);
            image.preserveAspect = false;
            if (image.sprite != null)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            }
            return image;
        }

        public static Sprite Sliced(Sprite source, float border)
        {
            if (source == null) return null;
            if (slicedCache.TryGetValue((source, border), out Sprite cached) && cached != null) return cached;
            Rect r = source.rect;
            float b = Mathf.Min(border, r.width * 0.45f, r.height * 0.45f);
            Sprite sliced = Sprite.Create(source.texture, r, new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0,
                                          SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sliced.name = source.name + " (sliced)";
            slicedCache[(source, border)] = sliced;
            return sliced;
        }

        public static Text Text(string name, Transform parent, Font font, string value, int size, Color color,
                                TextAnchor alignment = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            RectTransform rect = Rect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = GameFonts.Or(font); // every code-built text uses the game font
            text.text = value;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;
            return text;
        }

        public static T Outline<T>(T graphic, Color color, float distance) where T : Graphic
        {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
            return graphic;
        }

        public static Button Button(Image target, System.Action onClick)
        {
            target.raycastTarget = true;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            KeepArtColors(button);
            if (onClick != null) button.onClick.AddListener(() => onClick());
            Haptics.AttachTap(button); // every code-built button taps like the scene's buttons
            return button;
        }

        /// <summary>
        /// Turns off a selectable's colour transition so its art keeps its own colours, and clears any tint the transition
        /// has already applied. A Button starts as Color Tint and applies its state's tint (to the CanvasRenderer, not to
        /// Image.color) as soon as it is enabled: added while a parent CanvasGroup is non-interactable (e.g. a menu page
        /// being built mid-switch) that is the Disabled tint (grey, half alpha). With the transition then off, nothing
        /// would ever restore it, and the art stays washed out.
        /// </summary>
        public static void KeepArtColors(Selectable selectable)
        {
            if (selectable == null) return;
            selectable.transition = Selectable.Transition.None;
            Graphic graphic = selectable.targetGraphic;
            if (graphic != null) graphic.canvasRenderer.SetColor(Color.white);
        }

        public static string FormatNumber(int value) => value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
