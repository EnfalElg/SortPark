using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// In-game HUD: Undo and Restart at the top, the Extra Bottle and Shuffle boosters at the bottom. No costs yet; the
    /// Shuffle button shows the uses left.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameHudView : MonoBehaviour
    {
        [SerializeField] private Button undoButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button extraBottleButton;
        [SerializeField] private Button shuffleButton;
        [Tooltip("The Shuffle button's label; shows the uses left.")]
        [SerializeField] private Text shuffleLabel;

        public event Action UndoRequested;
        public event Action RestartRequested;
        public event Action ExtraBottleRequested;
        public event Action ShuffleRequested;

        private int shownShuffleCount = -1;

        private void Awake()
        {
            if (undoButton != null) undoButton.onClick.AddListener(HandleUndo);
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
            if (extraBottleButton != null) extraBottleButton.onClick.AddListener(HandleExtraBottle);
            if (shuffleButton != null)
            {
                shuffleButton.onClick.AddListener(HandleShuffle);
                // The Shuffle art keeps its own colours when unavailable: no tint/swap transition (it still ignores taps
                // while not interactable).
                shuffleButton.transition = Selectable.Transition.None;
                if (shuffleButton.targetGraphic != null) shuffleButton.targetGraphic.canvasRenderer.SetColor(Color.white);
            }
        }

        private void OnDestroy()
        {
            if (undoButton != null) undoButton.onClick.RemoveListener(HandleUndo);
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestart);
            if (extraBottleButton != null) extraBottleButton.onClick.RemoveListener(HandleExtraBottle);
            if (shuffleButton != null) shuffleButton.onClick.RemoveListener(HandleShuffle);
        }

        public void SetUndoInteractable(bool interactable) => SetInteractable(undoButton, interactable);

        public void SetRestartInteractable(bool interactable) => SetInteractable(restartButton, interactable);

        public void SetExtraBottleInteractable(bool interactable) => SetInteractable(extraBottleButton, interactable);

        public void SetShuffleInteractable(bool interactable) => SetInteractable(shuffleButton, interactable);

        /// <summary>Shows the Shuffle uses left; the button is hidden when the level has no Shuffle booster (negative).</summary>
        public void SetShuffleCount(int remaining)
        {
            if (shuffleButton != null && shuffleButton.gameObject.activeSelf != remaining >= 0) shuffleButton.gameObject.SetActive(remaining >= 0);
            if (shuffleLabel == null || remaining == shownShuffleCount) return;
            shownShuffleCount = remaining;
            shuffleLabel.text = $"Shuffle x{Mathf.Max(0, remaining)}";
        }

        // ------------------------------------------------------------ booster badges (economy)

        private sealed class Badge
        {
            public RectTransform Count;
            public Text CountText;
            public RectTransform Price;
            public Text PriceText;
        }

        private readonly Badge[] badges = new Badge[3];
        private Text toast;
        private Tween toastTween;

        public Button BoosterButton(BoosterKind kind) => kind == BoosterKind.Undo ? undoButton : kind == BoosterKind.Shuffle ? shuffleButton : extraBottleButton;

        /// <summary>
        /// Bottom-right corner of a booster button: the owned quantity while it is above zero, otherwise a coin and the
        /// price. The booster art and colours are never changed.
        /// </summary>
        public void SetBoosterBadge(BoosterKind kind, int count, int price)
        {
            Badge badge = EnsureBadge(kind);
            if (badge == null) return;
            bool owned = count > 0;
            badge.Count.gameObject.SetActive(owned);
            badge.Price.gameObject.SetActive(!owned);
            if (owned) badge.CountText.text = count.ToString();
            else badge.PriceText.text = price.ToString();
        }

        public void HideBoosterBadges()
        {
            foreach (Badge badge in badges)
            {
                if (badge == null) continue;
                badge.Count.gameObject.SetActive(false);
                badge.Price.gameObject.SetActive(false);
            }
        }

        /// <summary>Whether the quantity (true) or the price (false) shows on <paramref name="kind"/>'s badge (tests).</summary>
        public bool BadgeShowsCount(BoosterKind kind) => badges[(int)kind] != null && badges[(int)kind].Count.gameObject.activeSelf;
        public bool BadgeShowsPrice(BoosterKind kind) => badges[(int)kind] != null && badges[(int)kind].Price.gameObject.activeSelf;
        public string BadgeText(BoosterKind kind) =>
            badges[(int)kind] == null ? null : BadgeShowsCount(kind) ? badges[(int)kind].CountText.text : badges[(int)kind].PriceText.text;

        /// <summary>Not enough coins to buy <paramref name="kind"/>: a gentle shake and a short message, nothing else happens.</summary>
        public void ShowNotEnoughCoins(BoosterKind kind)
        {
            Button button = BoosterButton(kind);
            if (button == null) return;
            var rect = (RectTransform)button.transform;
            rect.DOKill(true);
            rect.DOShakePosition(0.35f, new Vector3(14f, 0f, 0f), 18, 0f).SetLink(button.gameObject);

            EconomySettings settings = Economy.Settings;
            if (toast == null)
            {
                toast = UiKit.Outline(UiKit.Text("NotEnoughCoins", transform, settings != null ? settings.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                                                 string.Empty, 46, Color.white), new Color(0.3f, 0.05f, 0.25f, 1f), 3f);
                toast.rectTransform.sizeDelta = new Vector2(700f, 80f);
            }
            toast.text = settings != null ? settings.NotEnoughCoinsText : "Not enough coins!";
            toast.rectTransform.anchorMin = toast.rectTransform.anchorMax = rect.anchorMin;
            toast.rectTransform.pivot = new Vector2(0.5f, 0f);
            Vector2 start = rect.anchoredPosition + new Vector2(0f, rect.sizeDelta.y + 20f);
            toast.rectTransform.anchoredPosition = start;
            toast.gameObject.SetActive(true);
            toastTween?.Kill();
            toast.color = Color.white;
            toastTween = DOTween.Sequence().SetLink(toast.gameObject)
                .Join(DOTween.To(() => toast.rectTransform.anchoredPosition, p => toast.rectTransform.anchoredPosition = p, start + new Vector2(0f, 60f), 1.1f).SetEase(Ease.OutCubic))
                .Insert(0.6f, DOTween.To(() => toast.color.a, a => { Color c = toast.color; c.a = a; toast.color = c; }, 0f, 0.5f))
                .OnComplete(() => toast.gameObject.SetActive(false));
        }

        private Badge EnsureBadge(BoosterKind kind)
        {
            int index = (int)kind;
            if (badges[index] != null) return badges[index];
            Button button = BoosterButton(kind);
            if (button == null) return null;
            EconomySettings settings = Economy.Settings;
            Font font = settings != null ? settings.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var badge = new Badge();

            Image disc = UiKit.Image("CountBadge", button.transform, settings != null ? settings.BadgeCircle : null,
                                     settings != null ? settings.BadgeColor : new Color(0.86f, 0.16f, 0.27f));
            disc.preserveAspect = true;
            badge.Count = UiKit.Place(disc.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-22f, 22f), new Vector2(66f, 66f));
            badge.CountText = UiKit.Outline(UiKit.Text("Count", disc.transform, font, "0", 40, Color.white), new Color(0.35f, 0f, 0.05f, 0.9f), 2f);
            UiKit.Stretch(badge.CountText.rectTransform);

            badge.Price = UiKit.Place(UiKit.Rect("PriceBadge", button.transform), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(6f, -4f), new Vector2(150f, 56f));
            Image coin = UiKit.Image("Coin", badge.Price, settings != null ? settings.CoinIcon : null);
            UiKit.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            badge.PriceText = UiKit.Outline(UiKit.Text("Price", badge.Price, font, "0", 38, Color.white, TextAnchor.MiddleLeft), new Color(0.3f, 0.05f, 0.25f, 1f), 3f);
            UiKit.Stretch(badge.PriceText.rectTransform, 58f, 0f, 0f, 0f);

            badge.Count.gameObject.SetActive(false);
            badge.Price.gameObject.SetActive(false);
            badges[index] = badge;
            return badge;
        }

        private static void SetInteractable(Button button, bool interactable)
        {
            if (button != null && button.interactable != interactable) button.interactable = interactable;
        }

        private void HandleUndo() => UndoRequested?.Invoke();

        private void HandleRestart() => RestartRequested?.Invoke();

        private void HandleExtraBottle() => ExtraBottleRequested?.Invoke();

        private void HandleShuffle() => ShuffleRequested?.Invoke();
    }
}
