using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Demo leaderboard (no backend yet): deterministic seeds for the Global and Turkey lists, how many rows, the top
    /// level, and the supplied art (avatars and frames picked from it at random, rank badge, rows).
    /// </summary>
    [CreateAssetMenu(fileName = "LeaderboardSettings", menuName = "Ball Sort/Leaderboard Settings")]
    public sealed class LeaderboardSettings : ScriptableObject
    {
        [Header("Demo data")]
        [SerializeField] private int globalSeed = 1860;
        [SerializeField] private int turkeySeed = 9034;
        [Min(1)] [SerializeField] private int entryCount = 40;
        [Min(1)] [SerializeField] private int globalTopLevel = 1860;
        [Min(1)] [SerializeField] private int turkeyTopLevel = 1240;
        [Tooltip("Rank shown (as \"N+\") when the player is below every listed row.")]
        [Min(1)] [SerializeField] private int unlistedRank = 100;

        [Header("Texts")]
        [SerializeField] private string title = "Leaderboard";
        [SerializeField] private string globalTab = "Global";
        [SerializeField] private string turkeyTab = "Turkey";
        [SerializeField] private string levelLabel = "Level";
        [SerializeField] private string playerName = "You";

        [Header("Art (Assets/Sprites/ShopAndLeaderBoard)")]
        [SerializeField] private Sprite[] avatars = new Sprite[0];
        [SerializeField] private Sprite[] frames = new Sprite[0];
        [SerializeField] private Sprite rowSprite;
        [Tooltip("Part of the row art that is visible (0..1, origin bottom-left). The sprite's transparent margins are " +
                 "pushed outside the row, so the visible card fills the row height exactly and the list spacing is the real " +
                 "visible gap. Measured from the PNG's alpha; (0, 0, 1, 1) = no compensation.")]
        [SerializeField] private Rect rowVisibleRect = new Rect(0.0056f, 0.26f, 0.9828f, 0.51f);
        [SerializeField] private Sprite playerRowSprite;
        [Tooltip("Visible part of the player's (green) row art; see Row Visible Rect.")]
        [SerializeField] private Rect playerRowVisibleRect = new Rect(0.0149f, 0.0964f, 0.9713f, 0.7943f);
        [SerializeField] private Sprite rankBadge;
        [SerializeField] private Sprite activeTab;
        [SerializeField] private Color inactiveTab = new Color(0.45f, 0.3f, 0.82f);
        [SerializeField] private Color[] rankColors =
        {
            new Color(1f, 0.85f, 0.25f), new Color(0.6f, 0.82f, 1f), new Color(1f, 0.55f, 0.3f), new Color(1f, 0.95f, 0.86f)
        };
        [SerializeField] private Font font;

        public int GlobalSeed => globalSeed;
        public int TurkeySeed => turkeySeed;
        public int EntryCount => entryCount;
        public int GlobalTopLevel => globalTopLevel;
        public int TurkeyTopLevel => turkeyTopLevel;
        public int UnlistedRank => unlistedRank;
        public string Title => title;
        public string GlobalTab => globalTab;
        public string TurkeyTab => turkeyTab;
        public string LevelLabel => levelLabel;
        public string PlayerName => playerName;
        public Sprite[] Avatars => avatars;
        public Sprite[] Frames => frames;
        public Sprite RowSprite => rowSprite;
        public Sprite PlayerRowSprite => playerRowSprite;
        public Rect RowVisibleRect => rowVisibleRect;
        public Rect PlayerRowVisibleRect => playerRowVisibleRect;
        public Sprite RankBadge => rankBadge;
        public Sprite ActiveTab => activeTab;
        public Color InactiveTab => inactiveTab;
        public Font Font => font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>Badge tint: gold, silver-blue, bronze, then cream.</summary>
        public Color RankColor(int rank) => rankColors.Length == 0 ? Color.white : rankColors[Mathf.Clamp(rank - 1, 0, rankColors.Length - 1)];

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(Sprite[] avatarSprites, Sprite[] frameSprites, Sprite row, Sprite playerRow, Sprite badge, Sprite tab)
        {
            avatars = avatarSprites;
            frames = frameSprites;
            rowSprite = row;
            playerRowSprite = playerRow;
            rankBadge = badge;
            activeTab = tab;
        }
#endif
    }
}
