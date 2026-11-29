using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Economy tuning: starting resources, lives and regeneration, booster price, level difficulty and rewards, and the
    /// small pieces of art the booster badges and economy displays use. In Resources (like AudioSettings) so every
    /// scene reads the same numbers. Created by Tools ▸ Ball Sort ▸ Set Up Economy, Shop and Leaderboard.
    /// </summary>
    [CreateAssetMenu(fileName = "EconomySettings", menuName = "Ball Sort/Economy Settings")]
    public sealed class EconomySettings : ScriptableObject
    {
        public const string ResourceName = "EconomySettings";

        [Header("New player (granted once)")]
        [Min(0)] [SerializeField] private int startCoins = 1000;
        [Min(0)] [SerializeField] private int startBoosters = 3;

        [Header("Lives")]
        [Min(1)] [SerializeField] private int maxLives = 5;
        [Tooltip("Minutes to regenerate one missing life (real time, offline included).")]
        [Min(1)] [SerializeField] private int lifeRefillMinutes = 30;
        [Tooltip("Levels 1-9 (onboarding) never cost lives and are never blocked.")]
        [SerializeField] private bool onboardingIsFree = true;

        [Header("Boosters")]
        [Min(0)] [SerializeField] private int boosterPrice = 300;

        [Header("Out of Moves")]
        [Tooltip("Coins to continue a lost level with one extra bottle.")]
        [Min(0)] [SerializeField] private int continuePrice = 900;

        [Header("Refill Lives")]
        [Tooltip("Coins to refill every life at once.")]
        [Min(0)] [SerializeField] private int refillLivesPrice = 900;

        [Header("Level difficulty and first-clear rewards (every other level is Normal)")]
        [SerializeField] private int[] hardLevels = { 15, 25, 35, 45, 55, 65, 75, 85, 95 };
        [SerializeField] private int[] superHardLevels = { 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        [Min(0)] [SerializeField] private int normalReward = 50;
        [Min(0)] [SerializeField] private int hardReward = 150;
        [Min(0)] [SerializeField] private int superHardReward = 250;

        [Header("Art (existing project sprites)")]
        [Tooltip("Coin icon for booster prices and coin displays.")]
        [SerializeField] private Sprite coinIcon;
        [Tooltip("Round badge behind booster counts (built-in Knob).")]
        [SerializeField] private Sprite badgeCircle;
        [SerializeField] private Color badgeColor = new Color(0.86f, 0.16f, 0.27f, 1f);
        [Tooltip("Panel of the out-of-lives message.")]
        [SerializeField] private Sprite messagePanel;
        [Tooltip("Button of the out-of-lives message.")]
        [SerializeField] private Sprite messageButton;
        [SerializeField] private Font font;

        [Header("Texts")]
        [SerializeField] private string livesFullText = "Full";
        [SerializeField] private string outOfLivesTitle = "Out of lives!";
        [Tooltip("{0} = time until the next life (mm:ss).")]
        [SerializeField] private string outOfLivesMessage = "Next life in {0}";
        [SerializeField] private string okText = "OK";
        [SerializeField] private string notEnoughCoinsText = "Not enough coins!";

        public int MaxLives => maxLives;
        public bool OnboardingIsFree => onboardingIsFree;
        public int BoosterPrice => boosterPrice;
        public int ContinuePrice => continuePrice;
        public int RefillLivesPrice => refillLivesPrice;
        public Sprite CoinIcon => coinIcon;
        public Sprite BadgeCircle => badgeCircle;
        public Color BadgeColor => badgeColor;
        public Sprite MessagePanel => messagePanel;
        public Sprite MessageButton => messageButton;
        public Font Font => GameFonts.Or(font);
        public string LivesFullText => livesFullText;
        public string OutOfLivesTitle => outOfLivesTitle;
        public string OutOfLivesMessage => outOfLivesMessage;
        public string OkText => okText;
        public string NotEnoughCoinsText => notEnoughCoinsText;

        public DifficultyTable Difficulty => new DifficultyTable(hardLevels, superHardLevels, normalReward, hardReward, superHardReward);

        public EconomyRules ToRules() => new EconomyRules
        {
            StartCoins = startCoins,
            StartLives = maxLives,
            MaxLives = maxLives,
            LifeRefillSeconds = lifeRefillMinutes * 60,
            StartBoosters = startBoosters,
            BoosterPrice = boosterPrice,
            ContinuePrice = continuePrice,
            RefillLivesPrice = refillLivesPrice,
            Difficulty = Difficulty
        };

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(Sprite coin, Sprite circle, Sprite panel, Sprite button)
        {
            coinIcon = coin;
            badgeCircle = circle;
            messagePanel = panel;
            messageButton = button;
        }
#endif
    }
}
