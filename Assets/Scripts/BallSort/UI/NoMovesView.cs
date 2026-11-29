using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Out of Moves panel, shown when the level is lost (No Available Moves, from <see cref="GameSession"/>). A modal
    /// popup over the whole gameplay screen (board, HUD and boosters can't be touched while it is up):
    /// <list type="bullet">
    /// <item>Green (coin + price): <see cref="ContinueRequested"/> — continue this attempt with one extra bottle for coins.</item>
    /// <item>Orange "Try Again": <see cref="TryAgainRequested"/> — the level restarts (a lost attempt costs a life).</item>
    /// <item>Purple X: <see cref="CloseRequested"/> — give up: one life, back to the main menu.</item>
    /// </list>
    /// Presentation only: <see cref="GameSessionController"/> decides what each choice does. After Try Again or X the
    /// panel locks, so repeated taps can never act twice; Continue is guarded by the controller (the level is no longer
    /// lost once it has continued, and the panel closes at once).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NoMovesView : PopupPanel
    {
        [Header("Art")]
        [SerializeField] private UiArt panelArt;
        [Tooltip("Cream panel 9-slice border (sprite pixels) and density (sprite pixels per canvas unit).")]
        [SerializeField] private float panelBorder = 170f;
        [SerializeField] private float panelDensity = 1.05f;
        [SerializeField] private UiArt headerArt;
        [SerializeField] private UiArt closeArt;
        [SerializeField] private UiArt boosterIconArt;
        [SerializeField] private UiArt continueButtonArt;
        [SerializeField] private UiArt tryAgainButtonArt;
        [SerializeField] private Color tryAgainTint = new Color(1f, 0.62f, 0.18f);
        [SerializeField] private UiArt coinArt;
        [SerializeField] private UiArt brokenHeartArt;

        [Header("Text")]
        [SerializeField] private string title = "Out of Moves";
        [SerializeField] private string offer = "+1 Extra\nBottle";
        [SerializeField] private string tryAgainLabel = "Try Again";
        [SerializeField] private string notEnoughCoins = "Not enough coins!";
        [SerializeField] private string continueUnavailable = "No room for another bottle";
        [SerializeField] private Color ink = new Color32(92, 26, 130, 255);
        [SerializeField] private Color titleColor = new Color32(255, 246, 228, 255);
        [SerializeField] private Color titleOutline = new Color32(74, 16, 102, 255);

        private static readonly Vector2 Size = new Vector2(876f, 864f);

        private Button continueButton;
        private Button tryAgainButton;
        private Button closeButton;
        private Text priceText;
        private Text feedback;
        private CanvasGroup continueGroup;
        private Sequence feedbackTween;
        private bool locked;
        private bool continueAvailable = true;

        public bool IsShown => IsOpen;
        public Button ContinueButton => Built(continueButton);
        public Button TryAgainButton => Built(tryAgainButton);
        public Button CloseButton => Built(closeButton);
        public string PriceText => Built(priceText) != null ? priceText.text : null;
        public string FeedbackText => feedback != null && feedback.gameObject.activeSelf ? feedback.text : null;
        public bool IsLocked => locked;

        /// <summary>Continue with one extra bottle for coins.</summary>
        public event Action ContinueRequested;
        /// <summary>Restart the level.</summary>
        public event Action TryAgainRequested;
        /// <summary>Give up and return to the main menu.</summary>
        public event Action CloseRequested;

        protected override Vector2 DesignSize => new Vector2(960f, 1000f);
        protected override Vector2 PanelSize => Size;
        protected override float PanelOffsetY => -30f;

        protected override void Awake()
        {
            // The prefab root may carry the old overlay's CanvasGroup: it must never hide or block the popup.
            if (TryGetComponent(out CanvasGroup rootGroup))
            {
                rootGroup.alpha = 1f;
                rootGroup.interactable = true;
                rootGroup.blocksRaycasts = true;
            }
            base.Awake();
        }

        protected override void OnOpening()
        {
            AudioManager.Play(SoundEffect.LevelStuck);
            locked = false;
            feedbackTween?.Kill(true);
            if (feedback != null) feedback.gameObject.SetActive(false);
            priceText.text = UiKit.FormatNumber(Economy.Current.ContinuePrice);
            RefreshButtons();
        }

        /// <summary>Whether the extra bottle can be placed at all (set before showing; a full board disables Continue).</summary>
        public void SetContinueAvailable(bool available)
        {
            continueAvailable = available;
            if (continueButton != null) RefreshButtons();
        }

        /// <summary>Not enough coins: the price shakes and turns red briefly, a short message shows; the panel stays open.</summary>
        public void ShowNotEnoughCoins() => Feedback(notEnoughCoins, shake: true);

        /// <summary>The bottle couldn't be added (nothing was charged); the panel stays open.</summary>
        public void ShowContinueUnavailable()
        {
            continueAvailable = false;
            RefreshButtons();
            Feedback(continueUnavailable, shake: false);
        }

        private void RefreshButtons()
        {
            bool open = IsOpen && !locked;
            continueButton.interactable = open && continueAvailable;
            continueGroup.alpha = continueAvailable ? 1f : 0.55f;
            tryAgainButton.interactable = open;
            closeButton.interactable = open;
        }

        private void HandleContinue()
        {
            if (!IsOpen || locked || !continueAvailable) return;
            ContinueRequested?.Invoke();
        }

        private void HandleTryAgain()
        {
            if (!IsOpen || locked) return;
            Lock();
            TryAgainRequested?.Invoke();
        }

        private void HandleClose()
        {
            if (!IsOpen || locked) return;
            Lock();
            CloseRequested?.Invoke();
        }

        /// <summary>The chosen action couldn't run: accept a choice again.</summary>
        public void Unlock()
        {
            locked = false;
            if (continueButton != null) RefreshButtons();
        }

        // Taken: no other choice is accepted until the panel is shown again.
        private void Lock()
        {
            locked = true;
            RefreshButtons();
        }

        private void Feedback(string message, bool shake)
        {
            if (feedback == null) return;
            feedbackTween?.Kill(true);
            feedback.text = message;
            feedback.gameObject.SetActive(true);
            feedback.color = new Color(1f, 1f, 1f, 1f);
            var rect = (RectTransform)continueButton.transform.parent;
            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (shake)
            {
                Vector3 rest = rect.localPosition;
                Color priceColor = priceText.color;
                seq.Join(rect.DOShakePosition(0.35f, new Vector3(16f, 0f, 0f), 18, 0f).OnKill(() => rect.localPosition = rest));
                seq.Join(DOTween.To(() => priceText.color, c => priceText.color = c, new Color(1f, 0.35f, 0.35f), 0.12f)
                                .SetLoops(4, LoopType.Yoyo).OnKill(() => priceText.color = priceColor));
            }
            seq.Insert(1.4f, DOTween.To(() => feedback.color.a, a => { Color c = feedback.color; c.a = a; feedback.color = c; }, 0f, 0.4f));
            seq.OnComplete(() => feedback.gameObject.SetActive(false));
            feedbackTween = seq.OnKill(() => feedbackTween = null);
        }

        protected override void OnDestroy()
        {
            feedbackTween?.Kill();
            base.OnDestroy();
        }

        private T Built<T>(T value)
        {
            EnsureBuilt();
            return value;
        }

        // ------------------------------------------------------------ construction

        protected override void BuildContent(RectTransform panel)
        {
            RectTransform frame = UiKit.Stretch(UiKit.Rect("Frame", panel));
            SlicedArt("PanelArt", frame, panelArt, panelBorder, panelDensity, new Color(1f, 0.95f, 0.89f));

            // Purple title plaque over the top edge.
            RectTransform header = Slot("Header", panel, new Vector2(0f, 425f), new Vector2(672f, 138f));
            PillArt("Plaque", header, headerArt, new Color(0.55f, 0.25f, 0.8f));
            UiKit.Outline(Label("Title", header, title, 72, titleColor, new Vector2(70f, 26f)), titleOutline, 4f);

            // Offer: the Extra Bottle booster icon and its text.
            RectTransform icon = Slot("BoosterIcon", panel, new Vector2(-150f, 196f), new Vector2(250f, 250f));
            boosterIconArt.Place(icon, "Icon", new Color(0.55f, 0.25f, 0.8f));
            RectTransform offerSlot = Slot("Offer", panel, new Vector2(170f, 196f), new Vector2(330f, 220f));
            Text offerText = Label("Text", offerSlot, offer, 64, ink, Vector2.zero);
            offerText.lineSpacing = 0.9f;

            // Green: coin + price.
            RectTransform continueSlot = Slot("ContinueButton", panel, new Vector2(0f, -72f), new Vector2(560f, 168f));
            continueGroup = continueSlot.gameObject.AddComponent<CanvasGroup>();
            Image continueImage = PillArt("Pill", continueSlot, continueButtonArt, new Color(0.3f, 0.8f, 0.2f));
            continueImage.raycastTarget = true;
            continueButton = UiKit.Button(continueImage, HandleContinue);
            continueButton.name = "ContinueButton";
            Transform continueRow = Row(continueSlot);
            RowIcon(continueRow, "CoinIcon", coinArt, 92f);
            priceText = RowText(continueRow, "Price", "900", 76, new Color32(28, 92, 10, 255));

            // Orange: Try Again + broken heart.
            RectTransform tryAgainSlot = Slot("TryAgainButton", panel, new Vector2(0f, -276f), new Vector2(560f, 168f));
            Image tryAgainImage = PillArt("Pill", tryAgainSlot, tryAgainButtonArt, tryAgainTint);
            if (tryAgainButtonArt.IsSet) tryAgainImage.color = tryAgainTint;
            tryAgainImage.raycastTarget = true;
            tryAgainButton = UiKit.Button(tryAgainImage, HandleTryAgain);
            tryAgainButton.name = "TryAgainButton";
            Transform tryAgainRow = Row(tryAgainSlot);
            RowText(tryAgainRow, "Label", tryAgainLabel, 64, new Color32(138, 56, 4, 255));
            RowIcon(tryAgainRow, "BrokenHeartIcon", brokenHeartArt, 88f);

            // Close (X), on the frame's top-right corner.
            RectTransform close = Slot("CloseButton", panel, new Vector2(352f, 342f), new Vector2(104f, 104f));
            Image closeImage = closeArt.Place(close, "X", new Color(0.55f, 0.25f, 0.8f));
            closeButton = MakeButton(closeImage, HandleClose, new Vector2(160f, 160f));
            closeButton.name = "CloseButton";

            // Feedback line (not enough coins / no room), between the offer and the buttons.
            RectTransform feedbackSlot = Slot("Feedback", panel, new Vector2(0f, 46f), new Vector2(760f, 70f));
            feedback = UiKit.Outline(Label("Text", feedbackSlot, string.Empty, 46, Color.white, Vector2.zero), new Color32(150, 20, 40, 255), 3f);
            feedback.gameObject.SetActive(false);
        }

        private static Transform Row(RectTransform button)
        {
            RectTransform row = UiKit.Stretch(UiKit.Rect("Content", button), 24f, 14f, 24f, 8f);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 14f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return row;
        }

        private Text RowText(Transform row, string name, string value, int size, Color outline)
        {
            Text text = UiKit.Text(name, row, Font, value, size, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Outline(text, outline, 3.5f);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -4f);
            return text;
        }

        private static void RowIcon(Transform row, string name, UiArt art, float size)
        {
            RectTransform slot = UiKit.Rect(name, row);
            var element = slot.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = element.minWidth = size;
            element.preferredHeight = element.minHeight = size;
            art.Place(slot, "Art", new Color(1f, 0.8f, 0.2f));
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(UiArt panel, UiArt header, UiArt close, UiArt boosterIcon, UiArt continueButtonPill, UiArt tryAgainPill,
                           UiArt coin, UiArt brokenHeart, Font textFont)
        {
            panelArt = panel;
            headerArt = header;
            closeArt = close;
            boosterIconArt = boosterIcon;
            continueButtonArt = continueButtonPill;
            tryAgainButtonArt = tryAgainPill;
            coinArt = coin;
            brokenHeartArt = brokenHeart;
            font = textFont;
        }
#endif
    }
}
