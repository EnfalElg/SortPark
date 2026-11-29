using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// "Are You Sure?" confirmation opened by the gameplay settings menu's Exit button. It only asks: X closes it with no
    /// consequence; Quit raises <see cref="QuitConfirmed"/>, which <see cref="LevelFlow"/> answers with its one exit flow
    /// (one life, iris to the main menu).
    ///
    /// Built in code from the art referenced here (cream panel with purple rim, yellow title plaque, broken heart, purple
    /// frame, yellow Quit pill, purple X), at a fixed design size that is scaled down to fit narrow screens. While open, a
    /// full-screen dim catches every tap, so nothing behind it (bottles, boosters, HUD) can be touched; gameplay taps over
    /// UI are already ignored by the tap rules. Opening: dim fades in, the panel pops from 0.85 with a small overshoot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExitConfirmPanel : MonoBehaviour
    {
        // Art. The *Visible fields are the opaque part of each sprite (normalized to its rect; transparent margins and
        // stray specks excluded), so the visible art, not the file's padding, fills each slot.
        [Header("Art")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Rect panelVisible = new Rect(0.004f, 0.009f, 0.992f, 0.925f);
        [SerializeField] private Sprite headerSprite;
        [SerializeField] private Rect headerVisible = new Rect(0.0426f, 0.0586f, 0.930f, 0.856f);
        [SerializeField] private Sprite heartSprite;
        [SerializeField] private Rect heartVisible = new Rect(0.0076f, 0.097f, 0.966f, 0.848f);
        [SerializeField] private Sprite cardFrameSprite;
        [SerializeField] private Rect cardFrameVisible = new Rect(0.075f, 0.0705f, 0.872f, 0.854f);
        [Tooltip("The frame is 9-sliced (its corners keep their shape at any card size): border in texture pixels.")]
        [Min(0f)] [SerializeField] private float cardFrameBorder = 260f;
        [Tooltip("Texture pixels per canvas unit of the frame (higher = thinner rim).")]
        [Min(0.1f)] [SerializeField] private float cardFrameDensity = 3.6f;
        [SerializeField] private Sprite quitSprite;
        [SerializeField] private Rect quitVisible = new Rect(0f, 0f, 1f, 1f);
        [SerializeField] private Sprite closeSprite;
        [SerializeField] private Rect closeVisible = new Rect(0.0986f, 0.1039f, 0.7955f, 0.8019f);
        [SerializeField] private Font font;

        [Header("Text")]
        [SerializeField] private string title = "Are You Sure?";
        [SerializeField] private string message = "If you give up now, you will lose 1 life!";
        [SerializeField] private string quitLabel = "Quit";
        [SerializeField] private Color ink = new Color(0.58f, 0.26f, 0.72f);

        [Header("Behaviour")]
        [Tooltip("Closed when the panel opens, so its own dark overlay doesn't stack on the panel's dim.")]
        [SerializeField] private SettingsMenuAnimator settingsMenu;
        [Range(0f, 1f)] [SerializeField] private float dimAlpha = 0.6f;
        [Min(0f)] [SerializeField] private float openDuration = 0.3f;
        [Min(0f)] [SerializeField] private float closeDuration = 0.15f;
        [Range(0.5f, 1f)] [SerializeField] private float startScale = 0.85f;
        [Min(0f)] [SerializeField] private float overshoot = 1.6f;
        [Tooltip("Side margin kept on narrow screens (canvas units).")]
        [Min(0f)] [SerializeField] private float screenMargin = 40f;

        // Design size of the cream panel (canvas units, 1080x1920 reference); everything is laid out inside it.
        private static readonly Vector2 PanelSize = new Vector2(800f, 986f);
        private const float GroupWidth = 870f; // panel plus the close button sticking out on the right

        private GameObject overlay;
        private Image dim;
        private RectTransform panel;
        private CanvasGroup group;
        private Button quitButton;
        private Button closeButton;
        private Sequence sequence;
        private bool quitting;

        /// <summary>The player confirmed leaving the level (raised once).</summary>
        public event Action QuitConfirmed;

        public bool IsOpen { get; private set; }
        public Button QuitButton => quitButton;
        public Button CloseButton => closeButton;
        public RectTransform Panel => panel;
        public bool IsAnimating => sequence != null && sequence.IsActive();

        private void Awake()
        {
            Build();
            overlay.SetActive(false);
        }

        public void Show()
        {
            if (IsOpen || quitting) return;
            IsOpen = true;
            if (settingsMenu != null) settingsMenu.Close();
            transform.SetAsLastSibling(); // above the HUD and the settings menu
            overlay.SetActive(true);
            FitToScreen();
            quitButton.interactable = true;
            closeButton.interactable = true;
            group.blocksRaycasts = true;

            Kill();
            SetDim(0f);
            group.alpha = 0f;
            panel.localScale = Vector3.one * startScale * FitScale;
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(DOTween.To(() => dim.color.a, SetDim, dimAlpha, openDuration * 0.7f).SetEase(Ease.OutQuad))
                .Join(DOTween.To(() => group.alpha, a => group.alpha = a, 1f, openDuration * 0.5f))
                .Join(panel.DOScale(FitScale, openDuration).SetEase(Ease.OutBack, overshoot))
                .OnKill(() => sequence = null);
        }

        /// <summary>X: closes without any consequence; gameplay continues exactly where it was.</summary>
        public void Hide()
        {
            if (!IsOpen || quitting) return;
            IsOpen = false;
            closeButton.interactable = false;
            quitButton.interactable = false;
            Kill();
            if (closeDuration <= 0f)
            {
                Finish();
                return;
            }
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(DOTween.To(() => dim.color.a, SetDim, 0f, closeDuration))
                .Join(DOTween.To(() => group.alpha, a => group.alpha = a, 0f, closeDuration))
                .Join(panel.DOScale(startScale * FitScale, closeDuration).SetEase(Ease.InQuad))
                .OnComplete(Finish)
                .OnKill(() => sequence = null);
        }

        /// <summary>Quit: hands over to the exit flow once; further taps do nothing. The panel stays up under the iris.</summary>
        public void Quit()
        {
            if (!IsOpen || quitting) return;
            quitting = true;
            quitButton.interactable = false;
            closeButton.interactable = false;
            QuitConfirmed?.Invoke();
        }

        private void Finish()
        {
            Kill();
            overlay.SetActive(false); // nothing left to catch taps: gameplay input is back
        }

        private void Kill()
        {
            sequence?.Kill();
            sequence = null;
        }

        private void OnDestroy() => Kill();

        private void SetDim(float alpha)
        {
            Color c = dim.color;
            c.a = alpha;
            dim.color = c;
        }

        // Narrow screens: the whole group shrinks to keep its margins.
        private float FitScale
        {
            get
            {
                var root = (RectTransform)transform;
                float width = root.rect.width;
                if (width <= 1f) return 1f;
                return Mathf.Min(1f, (width - 2f * screenMargin) / GroupWidth);
            }
        }

        private void FitToScreen() => panel.localScale = Vector3.one * FitScale;

        // ------------------------------------------------------------ construction

        private void Build()
        {
            var root = (RectTransform)transform;
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            overlay = UiKit.Stretch(UiKit.Rect("Overlay", root)).gameObject;
            group = overlay.AddComponent<CanvasGroup>();

            dim = UiKit.Image("Dim", overlay.transform, null, new Color(0f, 0f, 0f, dimAlpha), raycast: true);
            dim.preserveAspect = false;
            UiKit.Stretch(dim.rectTransform);

            panel = UiKit.Place(UiKit.Rect("Panel", overlay.transform), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                new Vector2(0f, -40f), PanelSize);
            Art("PanelArt", panel, panelSprite, panelVisible, new Color(1f, 0.95f, 0.89f));

            // Title plaque, overlapping the panel's top edge.
            RectTransform header = Slot("Header", panel, new Vector2(0f, 477f), new Vector2(755f, 214f));
            Art("Plaque", header, headerSprite, headerVisible, new Color(1f, 0.82f, 0.2f));
            Label("Title", header, title, 74, new Vector2(40f, 20f));

            // Inner card: purple frame, broken heart, message.
            RectTransform card = Slot("Card", panel, new Vector2(0f, 88f), new Vector2(621f, 482f));
            SlicedFrame(card);
            RectTransform heart = Slot("BrokenHeart", panel, new Vector2(0f, 159f), new Vector2(295f, 252f));
            Art("Heart", heart, heartSprite, heartVisible, new Color(0.85f, 0.1f, 0.15f));
            RectTransform text = Slot("Message", panel, new Vector2(0f, -56f), new Vector2(500f, 116f));
            Text body = Label("Text", text, message, 40, Vector2.zero);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 0.95f;

            // Quit.
            RectTransform quit = Slot("QuitButton", panel, new Vector2(0f, -286f), new Vector2(577f, 186f));
            Image quitArt = Art("Pill", quit, quitSprite, quitVisible, new Color(1f, 0.82f, 0.2f));
            quitArt.raycastTarget = true;
            quitButton = UiKit.Button(quitArt, Quit);
            Label("Label", quit, quitLabel, 104, new Vector2(40f, 10f));

            // Close (X), on the plaque's top-right corner.
            RectTransform close = Slot("CloseButton", panel, new Vector2(339f, 540f), new Vector2(96f, 96f));
            Image closeArt = Art("X", close, closeSprite, closeVisible, new Color(0.55f, 0.25f, 0.8f));
            closeArt.raycastTarget = true;
            closeButton = UiKit.Button(closeArt, Hide);
            // A comfortable touch target around the small X.
            Image hit = UiKit.Image("TouchArea", close, null, new Color(0f, 0f, 0f, 0f), raycast: true);
            hit.preserveAspect = false;
            UiKit.Place(hit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
            hit.transform.SetAsFirstSibling();
            var hitButton = hit.gameObject.AddComponent<Button>();
            hitButton.targetGraphic = hit;
            UiKit.KeepArtColors(hitButton);
            hitButton.onClick.AddListener(() => closeButton.onClick.Invoke());
        }

        // 9-sliced, with the image grown by the sprite's transparent margins so its visible rim lands on the card edge.
        private void SlicedFrame(RectTransform card)
        {
            if (cardFrameSprite == null)
            {
                Art("Frame", card, null, cardFrameVisible, new Color(0.62f, 0.3f, 0.82f));
                return;
            }
            Image frame = UiKit.SlicedImage("Frame", card, cardFrameSprite, cardFrameBorder, cardFrameDensity);
            frame.raycastTarget = false;
            Vector2 size = cardFrameSprite.rect.size / cardFrameDensity; // canvas units at this density
            RectTransform rect = frame.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = -new Vector2(cardFrameVisible.xMin * size.x, cardFrameVisible.yMin * size.y);
            rect.offsetMax = new Vector2((1f - cardFrameVisible.xMax) * size.x, (1f - cardFrameVisible.yMax) * size.y);
        }

        private static RectTransform Slot(string name, RectTransform parent, Vector2 position, Vector2 size) =>
            UiKit.Place(UiKit.Rect(name, parent), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

        // The sprite's visible part fills the slot; without art a flat placeholder keeps the layout readable.
        private static Image Art(string name, RectTransform slot, Sprite sprite, Rect visible, Color fallback)
        {
            if (sprite == null)
            {
                Image flat = UiKit.Image(name, slot, null, fallback);
                flat.preserveAspect = false;
                UiKit.Stretch(flat.rectTransform);
                return flat;
            }
            return MenuScreenKit.CardBackground(slot, sprite, visible, name);
        }

        private Text Label(string name, RectTransform parent, string value, int size, Vector2 padding)
        {
            Text label = UiKit.Text(name, parent, font, value, size, ink);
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

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(Sprite panelArt, Sprite header, Sprite heart, Sprite cardFrame, Sprite quit, Sprite close,
                           SettingsMenuAnimator menu)
        {
            panelSprite = panelArt;
            headerSprite = header;
            heartSprite = heart;
            cardFrameSprite = cardFrame;
            quitSprite = quit;
            closeSprite = close;
            settingsMenu = menu;
        }
#endif
    }
}
