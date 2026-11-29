using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Binds a <see cref="CurrencyBarView"/> (heart + coin pills, existing art) to the player's economy: coins, "lives/max"
    /// and the countdown to the next life ("Full" at maximum). Updates on every economy change and once per second for
    /// the countdown (real time, so it is right after returning from the background too). Display only.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CurrencyBarView))]
    public sealed class EconomyBarPresenter : MonoBehaviour
    {
        [Tooltip("Countdown under the lives pill. Created automatically when empty.")]
        [SerializeField] private Text livesTimer;
        [Tooltip("Optional: lives text replaced by \"lives/max\".")]
        [SerializeField] private bool showMaxLives = true;

        private CurrencyBarView view;
        private Coroutine ticker;

        public string TimerText => livesTimer != null ? livesTimer.text : null;

        private void Awake()
        {
            view = GetComponent<CurrencyBarView>();
            if (livesTimer == null) livesTimer = CreateTimer();
        }

        private void OnEnable()
        {
            PlayerEconomy.Changed += Refresh;
            Refresh();
            ticker = StartCoroutine(Tick());
        }

        private void OnDisable()
        {
            PlayerEconomy.Changed -= Refresh;
            if (ticker != null) StopCoroutine(ticker);
            ticker = null;
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus) Refresh();
        }

        private IEnumerator Tick()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (true)
            {
                yield return wait;
                Refresh();
            }
        }

        public void Refresh()
        {
            if (view == null) return;
            PlayerEconomy economy = Economy.Current;
            int lives = economy.Lives;
            view.SetCoins(economy.Coins);
            view.SetLives(lives);
            if (showMaxLives) view.SetLivesText($"{lives}/{economy.MaxLives}");
            if (livesTimer != null)
            {
                int seconds = economy.SecondsUntilNextLife;
                EconomySettings settings = Economy.Settings;
                livesTimer.text = seconds <= 0 ? (settings != null ? settings.LivesFullText : "Full") : Economy.FormatTime(seconds);
            }
        }

        // Small countdown under the lives pill, styled like the bar's own text.
        private Text CreateTimer()
{
    Text livesLabel = view != null
        ? view.LivesLabel
        : null;

    if (livesLabel == null)
        return null;

    // Count is under Icon, which is under Lives.
    Transform livesRoot = livesLabel.transform.parent.parent;

    Text timer = UiKit.Outline(
        UiKit.Text(
            "LivesTimer",
            livesRoot,
            livesLabel.font,
            string.Empty,
            32,
            Color.white
        ),
        new Color(0.25f, 0.05f, 0.3f, 1f),
        2f
    );

    UiKit.Place(
        timer.rectTransform,
        new Vector2(0.5f, 0f),  // Anchor: Bottom Center
        new Vector2(0.5f, 1f),  // Pivot
        new Vector2(40f, 66f), // Position
        new Vector2(200f, 44f) // Width, Height
    );

    return timer;
}
    }
}
