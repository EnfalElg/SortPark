using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>Shared pieces of the full-screen menu screens (Shop, Leaderboard): title, scrolling list, toast.</summary>
    public static class MenuScreenKit
    {
        public static readonly Color Ink = new Color(0.24f, 0.09f, 0.42f);
        public static readonly Color TitleYellow = new Color(1f, 0.82f, 0.2f);
        public static readonly Color TitleOutline = new Color(0.36f, 0.12f, 0.6f);

        /// <summary>Big yellow title with a purple outline, as in the references.</summary>
        public static Text Title(Transform parent, Font font, string text, float y)
        {
            Text title = UiKit.Text("Title", parent, font, text, 110, TitleYellow);
            UiKit.Outline(title, TitleOutline, 6f);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.2f, 0.05f, 0.35f, 0.9f);
            shadow.effectDistance = new Vector2(0f, -8f);
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(900f, 140f));
            return title;
        }

        /// <summary>A vertical scrolling list filling <paramref name="area"/>; returns the content to add rows to.</summary>
        public static RectTransform ScrollList(RectTransform area, float spacing, float padding)
        {
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;

            RectTransform viewport = UiKit.Stretch(UiKit.Rect("Viewport", area));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>(); // receives drags between rows
            hit.color = new Color(0f, 0f, 0f, 0f);

            RectTransform content = UiKit.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        /// <summary>A row of fixed height in a list.</summary>
        public static RectTransform Row(Transform list, string name, float height)
        {
            RectTransform row = UiKit.Rect(name, list);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            return row;
        }

        /// <summary>
        /// Background art whose visible part (<paramref name="visible"/>, normalized to the sprite, transparent margins
        /// excluded) exactly covers <paramref name="parent"/>: the image is a plain (non-sliced) Image stretched with
        /// anchors outside 0..1, so the transparent margins hang outside the row instead of eating its height.
        /// </summary>
        public static Image CardBackground(RectTransform parent, Sprite sprite, Rect visible, string name = "Background")
        {
            Image image = UiKit.Image(name, parent, sprite);
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;
            FitVisible(image.rectTransform, visible);
            return image;
        }

        /// <summary>Stretches <paramref name="rect"/> so the normalized <paramref name="visible"/> part fills its parent.</summary>
        public static void FitVisible(RectTransform rect, Rect visible)
        {
            if (visible.width <= 0.001f || visible.height <= 0.001f) visible = new Rect(0f, 0f, 1f, 1f);
            rect.anchorMin = new Vector2(-visible.x / visible.width, -visible.y / visible.height);
            rect.anchorMax = new Vector2((1f - visible.x) / visible.width, (1f - visible.y) / visible.height);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>A section heading inside a list.</summary>
        public static Text Section(Transform list, Font font, string text) => Section(list, font, text, 110f);

        /// <summary>A section heading of <paramref name="height"/> inside a list.</summary>
        public static Text Section(Transform list, Font font, string text, float height)
        {
            RectTransform row = Row(list, "Section", height);
            Text label = UiKit.Text("Label", row, font, text, 60, Color.white);
            UiKit.Outline(label, TitleOutline, 4f);
            UiKit.Stretch(label.rectTransform);
            return label;
        }

        /// <summary>Short floating message (e.g. "Coming Soon!") centred on <paramref name="parent"/>.</summary>
        public static Text Toast(Transform parent, Font font, string text, Text reuse = null)
        {
            Text toast = reuse;
            if (toast == null)
            {
                toast = UiKit.Text("Toast", parent, font, text, 64, Color.white);
                UiKit.Outline(toast, TitleOutline, 4f);
                UiKit.Place(toast.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 140f));
            }
            toast.text = text;
            toast.transform.SetAsLastSibling();
            toast.gameObject.SetActive(true);
            toast.DOKill();
            toast.rectTransform.DOKill();
            toast.color = Color.white;
            toast.rectTransform.localScale = Vector3.one * 0.6f;
            toast.rectTransform.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetLink(toast.gameObject);
            DOTween.To(() => toast.color.a, a => { Color c = toast.color; c.a = a; toast.color = c; }, 0f, 0.4f)
                .SetDelay(1.1f).SetTarget(toast).SetLink(toast.gameObject).OnComplete(() => toast.gameObject.SetActive(false));
            return toast;
        }
    }
}
