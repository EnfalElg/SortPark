using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Refill Lives popup of the Main Menu, offered when Play is pressed with no lives (<see cref="MainMenuController"/>).
    /// The orange button buys every life back for <see cref="PlayerEconomy.RefillLivesPrice"/> coins through the one
    /// economy (<see cref="PlayerEconomy.TryRefillLives"/>: all or nothing, one save). After a refill the panel closes
    /// and the action it was opened with runs (the level the player tried to start). Not enough coins: nothing changes,
    /// the price shakes and a message replaces the description; the panel stays. X closes it with no consequence.
    /// The heart beats gently while the panel is open; the loop is stopped when it closes or is destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RefillLivesPanel : PopupPanel
    {
        [Header("Art")]
        [SerializeField] private UiArt panelArt;
        [SerializeField] private float panelBorder = 170f;
        [SerializeField] private float panelDensity = 1.05f;
        [SerializeField] private UiArt headerArt;
        [SerializeField] private UiArt closeArt;
        [SerializeField] private UiArt heartArt;
        [SerializeField] private UiArt buttonArt;
        [SerializeField] private Color buttonTint = new Color(1f, 0.6f, 0.16f);
        [SerializeField] private UiArt coinArt;

        [Header("Text")]
        [SerializeField] private string title = "Refill Lives";
        [SerializeField] private string description = "Refill your lives.";
        [SerializeField] private string buttonLabel = "Refill";
        [SerializeField] private string notEnoughCoins = "Not enough coins!";
        [SerializeField] private Color ink = new Color32(74, 16, 102, 255);
        [SerializeField] private Color titleColor = new Color32(255, 246, 228, 255);

        [Header("Heartbeat")]
        [SerializeField] private float beatScale = 1.08f;
        [SerializeField] private float beatDuration = 0.18f;
        [SerializeField] private float beatPause = 0.7f;

        private static readonly Vector2 Size = new Vector2(860f, 792f);

        private RectTransform heart;
        private Button buyButton;
        private Button closeButton;
        private Text priceText;
        private Text descriptionText;
        private Sequence heartbeat;
        private Sequence feedback;
        private Action afterRefill;
        private bool busy;

        public Button BuyButton => Built(buyButton);
        public Button CloseButton => Built(closeButton);
        public string PriceText => Built(priceText)?.text;
        public string DescriptionText => Built(descriptionText)?.text;
        public bool IsHeartBeating => heartbeat != null && heartbeat.IsActive() && heartbeat.IsPlaying();

        protected override Vector2 DesignSize => new Vector2(960f, 900f);
        protected override Vector2 PanelSize => Size;

        /// <summary>Opens the offer; <paramref name="onRefilled"/> runs after a successful purchase (e.g. start the level).</summary>
        public void Show(Action onRefilled)
        {
            if (IsOpen) return;
            afterRefill = onRefilled;
            Show();
        }

        protected override void OnOpening()
        {
            busy = false;
            KillFeedback();
            descriptionText.text = description;
            descriptionText.color = ink;
            priceText.text = UiKit.FormatNumber(Economy.Current.RefillLivesPrice);
            buyButton.interactable = true;
            closeButton.interactable = true;
            StartHeartbeat();
        }

        protected override void OnClosed()
        {
            StopHeartbeat();
            KillFeedback();
        }

        protected override void OnDestroy()
        {
            StopHeartbeat();
            KillFeedback();
            base.OnDestroy();
        }

        /// <summary>Refill: pays and refills at once, or changes nothing. Repeated taps never buy twice.</summary>
        public void Buy()
        {
            if (!IsOpen || busy) return;
            switch (Economy.Current.TryRefillLives())
            {
                case RefillLivesResult.NotEnoughCoins:
                    ShowNotEnoughCoins();
                    return;
                case RefillLivesResult.Refilled:
                    Debug.Log($"Lives refilled for {Economy.Current.RefillLivesPrice} coins.");
                    break;
                case RefillLivesResult.AlreadyFull:
                    break; // regenerated meanwhile: nothing to buy, carry on as if refilled (nothing was charged)
            }
            busy = true;
            buyButton.interactable = false;
            closeButton.interactable = false;
            Action then = afterRefill;
            afterRefill = null;
            Hide();
            then?.Invoke();
        }

        /// <summary>X: closes; nothing is bought and nothing starts.</summary>
        public void Close()
        {
            if (!IsOpen || busy) return;
            afterRefill = null;
            Hide();
        }

        private void ShowNotEnoughCoins()
        {
            KillFeedback();
            var buttonRect = (RectTransform)buyButton.transform.parent;
            Vector3 rest = buttonRect.localPosition;
            Color priceColor = priceText.color;
            descriptionText.text = notEnoughCoins;
            descriptionText.color = new Color32(205, 30, 60, 255);
            feedback = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(buttonRect.DOShakePosition(0.35f, new Vector3(16f, 0f, 0f), 18, 0f))
                .Join(DOTween.To(() => priceText.color, c => priceText.color = c, new Color(1f, 0.35f, 0.35f), 0.12f).SetLoops(4, LoopType.Yoyo))
                .AppendInterval(1.4f)
                .OnKill(() =>
                {
                    feedback = null;
                    buttonRect.localPosition = rest;
                    priceText.color = priceColor;
                    descriptionText.text = description;
                    descriptionText.color = ink;
                });
        }

        private void KillFeedback() => feedback?.Kill();

        // Beat (up, back), pause, repeat: one sequence reused for the whole time the panel is open.
        private void StartHeartbeat()
        {
            StopHeartbeat();
            heart.localScale = Vector3.one;
            heartbeat = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(heart.DOScale(beatScale, beatDuration).SetEase(Ease.OutQuad))
                .Append(heart.DOScale(1f, beatDuration * 1.3f).SetEase(Ease.InOutQuad))
                .AppendInterval(beatPause)
                .SetLoops(-1, LoopType.Restart);
        }

        private void StopHeartbeat()
        {
            heartbeat?.Kill();
            heartbeat = null;
            if (heart != null) heart.localScale = Vector3.one;
        }

        private T Built<T>(T value)
        {
            EnsureBuilt();
            return value;
        }

        protected override void BuildContent(RectTransform panel)
        {
            RectTransform frame = UiKit.Stretch(UiKit.Rect("Frame", panel));
            SlicedArt("PanelArt", frame, panelArt, panelBorder, panelDensity, new Color(1f, 0.95f, 0.89f));

            RectTransform header = Slot("Header", panel, new Vector2(0f, 262f), new Vector2(580f, 134f));
            PillArt("Plaque", header, headerArt, new Color(0.55f, 0.25f, 0.8f));
            UiKit.Outline(Label("Title", header, title, 76, titleColor, new Vector2(70f, 26f)), new Color32(74, 16, 102, 255), 3f);

            heart = Slot("Heart", panel, new Vector2(0f, 34f), new Vector2(320f, 280f));
            heartArt.Place(heart, "Art", new Color(0.9f, 0.1f, 0.2f));

            RectTransform text = Slot("Description", panel, new Vector2(0f, -140f), new Vector2(720f, 80f));
            descriptionText = Label("Text", text, description, 60, ink, Vector2.zero);

            RectTransform buy = Slot("RefillButton", panel, new Vector2(0f, -268f), new Vector2(620f, 156f));
            Image buyImage = PillArt("Pill", buy, buttonArt, buttonTint);
            if (buttonArt.IsSet) buyImage.color = buttonTint;
            buyImage.raycastTarget = true;
            buyButton = UiKit.Button(buyImage, Buy);
            buyButton.name = "RefillButton";
            RectTransform row = UiKit.Stretch(UiKit.Rect("Content", buy), 24f, 14f, 24f, 8f);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 16f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            RowText(row, "Label", buttonLabel);
            RectTransform coin = UiKit.Rect("CoinIcon", row);
            var element = coin.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = element.minWidth = element.preferredHeight = element.minHeight = 92f;
            coinArt.Place(coin, "Art", new Color(1f, 0.8f, 0.2f));
            priceText = RowText(row, "Price", "900");

            RectTransform close = Slot("CloseButton", panel, new Vector2(336f, 300f), new Vector2(104f, 104f));
            closeButton = MakeButton(closeArt.Place(close, "X", new Color(0.85f, 0.15f, 0.2f)), Close, new Vector2(160f, 160f));
            closeButton.name = "CloseButton";
        }

        private Text RowText(Transform row, string name, string value)
        {
            Text text = UiKit.Text(name, row, Font, value, 76, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Outline(text, new Color32(138, 56, 4, 255), 3.5f);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -4f);
            return text;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(UiArt panel, UiArt header, UiArt close, UiArt heartSprite, UiArt button, UiArt coin, Font textFont)
        {
            panelArt = panel;
            headerArt = header;
            closeArt = close;
            heartArt = heartSprite;
            buttonArt = button;
            coinArt = coin;
            font = textFont;
        }
#endif
    }
}
