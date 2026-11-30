using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The lives (heart) and coins display. Display only: an <see cref="EconomyBarPresenter"/> feeds it the player's
    /// economy; without one it shows the Inspector values. It never changes a value by itself.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CurrencyBarView : MonoBehaviour
    {
        [SerializeField] private Text livesLabel;
        [SerializeField] private Text coinsLabel;
        [Tooltip("Initial value shown until the economy presenter sets it.")]
        [Min(0)] [SerializeField] private int lives = 5;
        [Tooltip("Initial value shown until the economy presenter sets it.")]
        [Min(0)] [SerializeField] private int coins = 510;

        public int Lives => lives;
        public int Coins => coins;
        public Text LivesLabel => livesLabel;
        public Text CoinsLabel => coinsLabel;
        private string livesTextOverride;

        private void Awake() => Refresh();

        private void OnValidate() => Refresh();

        public void SetLives(int value)
        {
            lives = Mathf.Max(0, value);
            livesTextOverride = null;
            Refresh();
        }

        /// <summary>Custom lives text (e.g. "3/5").</summary>
        public void SetLivesText(string text)
        {
            livesTextOverride = text;
            Refresh();
        }

        public void SetCoins(int value)
        {
            coins = Mathf.Max(0, value);
            Refresh();
        }

        private void Refresh()
        {
            if (livesLabel != null) livesLabel.text = livesTextOverride ?? lives.ToString();
            if (coinsLabel != null) coinsLabel.text = UiKit.FormatNumber(coins);
        }
    }
}
