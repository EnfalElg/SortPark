using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Base of the code-built modal popups (Out of Moves, Profile, Edit Profile), sharing the look and behaviour of the
    /// "Are You Sure?" panel: a full-screen dim that catches every tap (nothing behind can be touched), and a panel laid
    /// out at a fixed design size (1080 x 1920 reference) that is scaled down to fit small screens. Opening: the dim fades
    /// in and the panel pops from <see cref="startScale"/> with a small overshoot; closing reverses it quickly.
    /// The content is built once, on first use, from the art serialized on the subclass.
    /// </summary>
    public abstract class PopupPanel : MonoBehaviour
    {
        [Header("Popup")]
        [Tooltip("Empty = the game font (Lilita One).")]
        [SerializeField] protected Font font;
        [Tooltip("UI blends in linear colour space here: 0.8 reads as a clearly darkened screen (about 45% brightness).")]
        [Range(0f, 1f)] [SerializeField] private float dimAlpha = 0.8f;
        [Min(0f)] [SerializeField] private float openDuration = 0.3f;
        [Min(0f)] [SerializeField] private float closeDuration = 0.15f;
        [Range(0.5f, 1f)] [SerializeField] private float startScale = 0.85f;
        [Min(0f)] [SerializeField] private float overshoot = 1.6f;
        [Tooltip("Margin kept around the panel on small screens (canvas units).")]
        [Min(0f)] [SerializeField] private float screenMargin = 40f;

        private GameObject overlay;
        private Image dim;
        private RectTransform panel;
        private CanvasGroup group;
        private Sequence sequence;

        public bool IsOpen { get; private set; }
        public bool IsAnimating => sequence != null && sequence.IsActive();
        public RectTransform Panel
        {
            get
            {
                EnsureBuilt();
                return panel;
            }
        }

        /// <summary>Raised when the panel starts opening / has finished closing.</summary>
        public event Action Opened;
        public event Action Closed;

        protected Font Font => GameFonts.Or(font);

        /// <summary>Size of everything the panel draws (including parts sticking out), used to fit small screens.</summary>
        protected abstract Vector2 DesignSize { get; }

        /// <summary>Size of the panel rect the content is laid out in (centred).</summary>
        protected abstract Vector2 PanelSize { get; }

        /// <summary>Vertical offset of the panel's centre from the screen centre.</summary>
        protected virtual float PanelOffsetY => 0f;

        protected abstract void BuildContent(RectTransform panelRect);

        /// <summary>Called right before the panel opens (refresh the content here).</summary>
        protected virtual void OnOpening() { }

        /// <summary>Called when the panel has fully closed.</summary>
        protected virtual void OnClosed() { }

        protected virtual void Awake()
        {
            EnsureBuilt();
            if (!IsOpen) overlay.SetActive(false);
        }

        protected virtual void OnDestroy() => Kill();

        /// <summary>Returns <paramref name="value"/> once the panel is built (for lazily built members read by callers and tests).</summary>
        protected T Built<T>(T value)
        {
            EnsureBuilt();
            return value;
        }

        protected void EnsureBuilt()
        {
            if (overlay != null) return;
            var root = (RectTransform)transform;
            overlay = UiKit.Stretch(UiKit.Rect("Overlay", root)).gameObject;
            group = overlay.AddComponent<CanvasGroup>();

            dim = UiKit.Image("Dim", overlay.transform, null, new Color(0f, 0f, 0f, dimAlpha), raycast: true);
            dim.preserveAspect = false;
            UiKit.Stretch(dim.rectTransform);

            panel = UiKit.Place(UiKit.Rect("Panel", overlay.transform), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                new Vector2(0f, PanelOffsetY), PanelSize);
            BuildContent(panel);
            overlay.SetActive(false);
        }

        public void Show()
        {
            EnsureBuilt();
            if (IsOpen) return;
            IsOpen = true;
            OnOpening();
            transform.SetAsLastSibling(); // above every page, bar and HUD of this canvas
            overlay.SetActive(true);
            group.blocksRaycasts = true;
            group.interactable = true;

            Kill();
            float fit = FitScale;
            SetDim(0f);
            group.alpha = 0f;
            panel.localScale = Vector3.one * startScale * fit;
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(DOTween.To(() => dim.color.a, SetDim, dimAlpha, openDuration * 0.7f).SetEase(Ease.OutQuad))
                .Join(DOTween.To(() => group.alpha, a => group.alpha = a, 1f, openDuration * 0.5f))
                .Join(panel.DOScale(fit, openDuration).SetEase(Ease.OutBack, overshoot))
                .OnKill(() => sequence = null);
            Opened?.Invoke();
        }

        /// <summary>Closes with the short fade; taps stop reaching the panel at once.</summary>
        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            group.interactable = false;
            Kill();
            if (closeDuration <= 0f)
            {
                Finish();
                return;
            }
            float fit = FitScale;
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(DOTween.To(() => dim.color.a, SetDim, 0f, closeDuration))
                .Join(DOTween.To(() => group.alpha, a => group.alpha = a, 0f, closeDuration))
                .Join(panel.DOScale(startScale * fit, closeDuration).SetEase(Ease.InQuad))
                .OnComplete(Finish)
                .OnKill(() => sequence = null);
        }

        /// <summary>Closes at once, without animation.</summary>
        public void HideImmediate()
        {
            EnsureBuilt();
            bool wasOpen = IsOpen || overlay.activeSelf;
            IsOpen = false;
            Kill();
            overlay.SetActive(false);
            if (wasOpen) Done();
        }

        private void Finish()
        {
            Kill();
            overlay.SetActive(false); // nothing left to catch taps
            Done();
        }

        private void Done()
        {
            OnClosed();
            Closed?.Invoke();
        }

        private void Kill()
        {
            sequence?.Kill();
            sequence = null;
        }

        private void SetDim(float alpha)
        {
            Color c = dim.color;
            c.a = alpha;
            dim.color = c;
        }

        // Small screens: the whole panel shrinks to keep its margins (both directions).
        private float FitScale
        {
            get
            {
                Rect area = ((RectTransform)transform).rect;
                if (area.width <= 1f || area.height <= 1f) return 1f;
                Vector2 size = DesignSize;
                return Mathf.Min(1f, (area.width - 2f * screenMargin) / size.x, (area.height - 2f * screenMargin) / size.y);
            }
        }

        // ------------------------------------------------------------ building helpers

        protected static RectTransform Slot(string name, RectTransform parent, Vector2 position, Vector2 size) =>
            UiKit.Place(UiKit.Rect(name, parent), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

        /// <summary>A label filling <paramref name="parent"/> (minus padding) that shrinks to fit rather than clip.</summary>
        protected Text Label(string name, RectTransform parent, string value, int size, Color color, Vector2 padding,
                             TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            Text label = UiKit.Text(name, parent, Font, value, size, color, alignment, FontStyle.Normal);
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextMinSize = Mathf.Max(10, size / 2);
            label.resizeTextMaxSize = size;
            UiKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = padding * 0.5f;
            label.rectTransform.offsetMax = -padding * 0.5f;
            return label;
        }

        /// <summary>
        /// 9-sliced art (corners keep their shape at any size): <paramref name="border"/> in sprite pixels,
        /// <paramref name="density"/> sprite pixels per canvas unit. The image is grown by the sprite's transparent
        /// margins, so the visible art lands exactly on the slot's edges.
        /// </summary>
        protected static Image SlicedArt(string name, RectTransform slot, UiArt art, float border, float density, Color fallback)
        {
            if (!art.IsSet) return art.Place(slot, name, fallback);
            Image image = UiKit.SlicedImage(name, slot, art.sprite, border, density);
            image.raycastTarget = false;
            Rect v = art.visible.width > 0.001f ? art.visible : new Rect(0f, 0f, 1f, 1f);
            Vector2 size = art.sprite.rect.size / density;
            RectTransform r = image.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = -new Vector2(v.xMin * size.x, v.yMin * size.y);
            r.offsetMax = new Vector2((1f - v.xMax) * size.x, (1f - v.yMax) * size.y);
            return image;
        }

        /// <summary>A pill (rounded ends) stretched to any width: its ends keep their shape, its height fills the slot.</summary>
        protected static Image PillArt(string name, RectTransform slot, UiArt art, Color fallback)
        {
            if (!art.IsSet) return art.Place(slot, name, fallback);
            Rect v = art.visible.width > 0.001f ? art.visible : new Rect(0f, 0f, 1f, 1f);
            float visibleHeight = art.sprite.rect.height * v.height;
            float density = visibleHeight / Mathf.Max(1f, slot.sizeDelta.y);
            return SlicedArt(name, slot, art, art.sprite.rect.height * 0.45f, density, fallback);
        }

        /// <summary>Makes <paramref name="art"/> a button, with an invisible larger touch area when <paramref name="touchSize"/> is set.</summary>
        protected static Button MakeButton(Image art, Action onClick, Vector2? touchSize = null)
        {
            art.raycastTarget = true;
            Button button = UiKit.Button(art, onClick);
            if (touchSize == null) return button;
            var slot = (RectTransform)art.transform.parent;
            Image hit = UiKit.Image("TouchArea", slot, null, new Color(0f, 0f, 0f, 0f), raycast: true);
            hit.preserveAspect = false;
            UiKit.Place(hit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, touchSize.Value);
            hit.transform.SetAsFirstSibling();
            var hitButton = hit.gameObject.AddComponent<Button>();
            hitButton.targetGraphic = hit;
            UiKit.KeepArtColors(hitButton);
            hitButton.onClick.AddListener(() =>
            {
                if (button.interactable && button.isActiveAndEnabled) button.onClick.Invoke();
            });
            return button;
        }
    }
}
