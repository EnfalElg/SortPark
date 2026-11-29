using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// "You Won!" panel shown after a level is completed (levels after onboarding; onboarding levels skip it). Shows the
    /// coins the level actually paid (<see cref="SetReward"/>, set by <see cref="LevelFlow"/> from the one reward rule;
    /// this panel never pays anything). Continue raises <see cref="ContinueRequested"/> once.
    ///
    /// Animation: the screen dims and the panel scales in (<see cref="PopupPanel"/>), the trophy starts a gentle
    /// heartbeat, the coin bounces in over a soft glow that slowly turns, then the reward number pops in and only then
    /// does Continue accept taps. Every tween is linked to this object and killed when the panel closes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WinResultView : PopupPanel
    {
        [Header("Art")]
        [SerializeField] private UiArt panelArt;
        [SerializeField] private float panelBorder = 170f;
        [SerializeField] private float panelDensity = 1.05f;
        [SerializeField] private UiArt headerArt;
        [SerializeField] private UiArt trophyArt;
        [SerializeField] private UiArt coinArt;
        [SerializeField] private UiArt buttonArt;
        [SerializeField] private Color buttonTint = new Color(1f, 0.6f, 0.16f);
        [Tooltip("Soft radial glow behind the coin.")]
        [SerializeField] private Sprite glowSprite;
        [Tooltip("Small glints around the coin.")]
        [SerializeField] private Sprite sparkleSprite;

        [Header("Text")]
        [SerializeField] private string title = "You Won!";
        [SerializeField] private string continueLabel = "Continue";
        [SerializeField] private Color titleColor = Color.white;
        [SerializeField] private Color titleOutline = new Color32(74, 16, 102, 255);

        [Header("Animation")]
        [SerializeField] private float trophyBeatScale = 1.08f;
        [SerializeField] private float trophyBeatDuration = 0.32f;
        [SerializeField] private float trophyBeatPause = 0.35f;
        [SerializeField] private float coinDelay = 0.3f;
        [SerializeField] private float rewardDelay = 0.65f;
        [SerializeField] private float continueDelay = 0.9f;

        private static readonly Vector2 Size = new Vector2(810f, 896f);

        private RectTransform trophy;
        private RectTransform coin;
        private Image glow;
        private RectTransform sparkles;
        private RectTransform rewardSlot;
        private Text rewardText;
        private Button continueButton;
        private Sequence intro;
        private Sequence trophyLoop;
        private Tween glowSpin;
        private int reward;
        private bool continued;

        public bool IsShown => IsOpen;
        public int Reward => reward;
        public string RewardText => rewardText != null && rewardSlot.gameObject.activeSelf ? rewardText.text : null;
        public Button ContinueButton => Built(continueButton);
        public bool IsTrophyBeating => trophyLoop != null && trophyLoop.IsActive() && trophyLoop.IsPlaying();
        public bool AcceptsContinue => continueButton != null && continueButton.interactable;

        /// <summary>Continue was pressed (raised once per showing).</summary>
        public event Action ContinueRequested;

        protected override Vector2 DesignSize => new Vector2(900f, 1150f);
        protected override Vector2 PanelSize => Size;
        protected override float PanelOffsetY => -60f;

        protected override void Awake()
        {
            // The prefab root may carry the old screen's CanvasGroup: it must never hide or block the popup.
            if (TryGetComponent(out CanvasGroup rootGroup))
            {
                rootGroup.alpha = 1f;
                rootGroup.interactable = true;
                rootGroup.blocksRaycasts = true;
            }
            base.Awake();
        }

        /// <summary>The coins this win paid (0 hides the number: nothing was paid, e.g. a replay).</summary>
        public void SetReward(int coins) => reward = Mathf.Max(0, coins);

        protected override void OnOpening()
        {
            AudioManager.Play(SoundEffect.LevelWin);
            continued = false;
            KillTweens();
            continueButton.interactable = false;
            rewardText.text = "+" + UiKit.FormatNumber(reward);
            rewardSlot.gameObject.SetActive(false);
            coin.localScale = Vector3.zero;
            SetAlpha(glow, 0f);
            sparkles.gameObject.SetActive(false);
            trophy.localScale = Vector3.one;

            intro = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .InsertCallback(0.25f, StartTrophyBeat)
                .Insert(coinDelay, coin.DOScale(1f, 0.45f).SetEase(Ease.OutBack, 2.2f))
                .Insert(coinDelay + 0.1f, DOTween.To(() => glow.color.a, a => SetAlpha(glow, a), 0.55f, 0.5f))
                .InsertCallback(coinDelay + 0.15f, () => sparkles.gameObject.SetActive(true))
                .InsertCallback(rewardDelay, ShowReward)
                .InsertCallback(continueDelay, () => continueButton.interactable = !continued)
                .OnKill(() => intro = null);
            glowSpin = glow.rectTransform.DOLocalRotate(new Vector3(0f, 0f, -360f), 14f, RotateMode.FastBeyond360)
                .SetEase(Ease.Linear).SetLoops(-1, LoopType.Restart).SetUpdate(true).SetLink(gameObject);
        }

        protected override void OnClosed() => KillTweens();

        protected override void OnDestroy()
        {
            KillTweens();
            base.OnDestroy();
        }

        private void ShowReward()
        {
            if (reward <= 0) return;
            rewardSlot.gameObject.SetActive(true);
            rewardSlot.localScale = Vector3.one * 0.4f;
            rewardSlot.DOScale(1f, 0.3f).SetEase(Ease.OutBack, 2.5f).SetUpdate(true).SetLink(gameObject);
        }

        // 1 -> 1.08 -> 1, a short rest, repeat: one looping sequence for the whole showing.
        private void StartTrophyBeat()
        {
            trophyLoop?.Kill();
            trophyLoop = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(trophy.DOScale(trophyBeatScale, trophyBeatDuration * 0.45f).SetEase(Ease.OutQuad))
                .Append(trophy.DOScale(1f, trophyBeatDuration * 0.55f).SetEase(Ease.InOutQuad))
                .AppendInterval(trophyBeatPause)
                .SetLoops(-1, LoopType.Restart);
        }

        private void HandleContinue()
        {
            if (!IsOpen || continued) return;
            continued = true;
            continueButton.interactable = false;
            ContinueRequested?.Invoke();
        }

        private void KillTweens()
        {
            intro?.Kill();
            intro = null;
            trophyLoop?.Kill();
            trophyLoop = null;
            glowSpin?.Kill();
            glowSpin = null;
            if (trophy != null) trophy.localScale = Vector3.one;
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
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

            // Coin with its glow and glints (under the header so the title stays on top).
            RectTransform coinArea = Slot("CoinArea", panel, new Vector2(0f, -30f), new Vector2(320f, 320f));
            glow = UiKit.Image("Glow", coinArea, glowSprite, new Color(1f, 0.86f, 0.35f, 0f));
            glow.preserveAspect = true;
            UiKit.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 620f));
            sparkles = UiKit.Stretch(UiKit.Rect("Sparkles", coinArea));
            foreach ((Vector2 position, float size) in new[] { (new Vector2(-150f, 110f), 70f), (new Vector2(160f, 70f), 52f), (new Vector2(-120f, -130f), 44f) })
            {
                Image glint = UiKit.Image("Glint", sparkles, sparkleSprite, new Color(1f, 0.97f, 0.8f, 0.9f));
                UiKit.Place(glint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
            }
            coin = Slot("Coin", coinArea, Vector2.zero, new Vector2(310f, 310f));
            coinArt.Place(coin, "Art", new Color(1f, 0.8f, 0.2f));

            // The reward, bottom-right of the coin, partly over it.
            rewardSlot = Slot("Reward", coinArea, new Vector2(130f, -112f), new Vector2(300f, 120f));
            rewardText = UiKit.Text("Text", rewardSlot, Font, "+50", 104, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
            UiKit.Stretch(rewardText.rectTransform);
            rewardText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Outline(rewardText, new Color32(120, 60, 8, 255), 5f);
            var shadow = rewardText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.25f, 0.1f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(0f, -6f);

            // Purple title plaque, the trophy rising above the panel's top edge.
            RectTransform header = Slot("Header", panel, new Vector2(0f, 284f), new Vector2(680f, 140f));
            PillArt("Plaque", header, headerArt, new Color(0.55f, 0.25f, 0.8f));
            UiKit.Outline(Label("Title", header, title, 84, titleColor, new Vector2(70f, 24f)), titleOutline, 4f);
            trophy = Slot("Trophy", panel, new Vector2(0f, 500f), new Vector2(300f, 280f));
            trophy.pivot = new Vector2(0.5f, 0.2f); // beats from its base
            trophy.anchoredPosition = new Vector2(0f, 500f - 280f * 0.3f);
            trophyArt.Place(trophy, "Art", new Color(1f, 0.8f, 0.2f));

            RectTransform button = Slot("ContinueButton", panel, new Vector2(0f, -318f), new Vector2(690f, 156f));
            Image buttonImage = PillArt("Pill", button, buttonArt, buttonTint);
            if (buttonArt.IsSet) buttonImage.color = buttonTint;
            buttonImage.raycastTarget = true;
            continueButton = UiKit.Button(buttonImage, HandleContinue);
            continueButton.name = "ContinueButton";
            Text label = Label("Label", button, continueLabel, 84, Color.white, new Vector2(60f, 28f));
            UiKit.Outline(label, new Color32(138, 56, 4, 255), 4f);
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(UiArt panel, UiArt header, UiArt trophySprite, UiArt coinSprite, UiArt button, Sprite glowArt, Sprite sparkleArt,
                           Font textFont)
        {
            panelArt = panel;
            headerArt = header;
            trophyArt = trophySprite;
            coinArt = coinSprite;
            buttonArt = button;
            glowSprite = glowArt;
            sparkleSprite = sparkleArt;
            font = textFont;
        }
#endif
    }
}
