
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class LeaderboardScreen : MonoBehaviour
    {
        public enum Tab
        {
            Global,
            Turkey
        }

        [SerializeField] private LeaderboardSettings settings;

        [Header("Layout")]
        [Min(0f)]
        [SerializeField] private float listTop = 470f;

        [Min(0f)]
        [SerializeField] private float listBottom = 540f;

        [Min(0f)]
        [SerializeField] private float playerRowBottom = 360f;

        [Header("Rows (canvas units, 1080 × 1920 reference)")]
        [Tooltip("Visible height of a ranking row. The row art's transparent margins are compensated (LeaderboardSettings ▸ Row Visible Rect), so this is the row you see.")]
        [Min(120f)]
        [SerializeField] private float rowHeight = 220f;

        [Tooltip("Visible gap between consecutive ranking rows (the list's spacing).")]
        [Min(0f)]
        [SerializeField] private float rowSpacing = 12f;

        [Tooltip("Inner padding of the scrolling list.")]
        [Min(0f)]
        [SerializeField] private float listPadding = 4f;

        [Tooltip("Visible height of the player's green row pinned under the list.")]
        [Min(120f)]
        [SerializeField] private float playerRowHeight = 200f;

        [Tooltip("Space between the screen edges and the player's row (it stretches with the screen width).")]
        [Min(0f)]
        [SerializeField] private float playerRowSideMargin = 20f;

        [Tooltip("Minimum gap between the list's bottom edge and the player's row (the list never runs under it).")]
        [Min(0f)]
        [SerializeField] private float playerRowGap = 16f;

        private Font font;
        private RectTransform list;
        private RectTransform playerRow;

        private Image globalTab;
        private Image turkeyTab;

        private readonly Dictionary<Tab, List<LeaderboardEntry>> data =
            new Dictionary<Tab, List<LeaderboardEntry>>();

        public Tab Current { get; private set; } = Tab.Global;

        public IReadOnlyList<LeaderboardEntry> Entries =>
            data.TryGetValue(Current, out List<LeaderboardEntry> rows)
                ? rows
                : null;

        public LeaderboardEntry Player { get; private set; }

        public int RowCount =>
            list != null ? list.childCount : 0;

        private void Start()
        {
            if (settings == null)
            {
                Debug.LogError(
                    $"{name}: no LeaderboardSettings assigned.",
                    this
                );
                return;
            }

            font = settings.Font;

            RectTransform root = (RectTransform)transform;

            MenuScreenKit.Title(
                root,
                font,
                settings.Title,
                -210f
            );

            BuildTabs(root);

            // The list stops above the player's row, whatever its height.
            float bottom = Mathf.Max(listBottom, playerRowBottom + playerRowHeight + playerRowGap);

            RectTransform area = UiKit.Stretch(
                UiKit.Rect("List", root),
                24f,
                bottom,
                24f,
                listTop
            );

            list = MenuScreenKit.ScrollList(
                area,
                rowSpacing,
                listPadding
            );

            Show(Tab.Global);
        }

        public List<LeaderboardEntry> DataFor(Tab tab)
        {
            if (data.TryGetValue(
                tab,
                out List<LeaderboardEntry> rows))
            {
                return rows;
            }

            bool global = tab == Tab.Global;

            rows = LeaderboardGenerator.Generate(
                global
                    ? settings.GlobalSeed
                    : settings.TurkeySeed,
                settings.EntryCount,
                global
                    ? settings.GlobalTopLevel
                    : settings.TurkeyTopLevel,
                settings.Avatars.Length,
                settings.Frames.Length,
                global
                    ? LeaderboardGenerator.GlobalFirst
                    : LeaderboardGenerator.TurkeyFirst,
                global
                    ? LeaderboardGenerator.GlobalSecond
                    : LeaderboardGenerator.TurkeySecond
            );

            data[tab] = rows;

            return rows;
        }

        public void Show(Tab tab)
        {
            Current = tab;

            List<LeaderboardEntry> rows = DataFor(tab);

            for (int i = list.childCount - 1; i >= 0; i--)
            {
                Destroy(list.GetChild(i).gameObject);
            }

            list.DetachChildren();

            foreach (LeaderboardEntry entry in rows)
            {
                BuildRow(
                    list,
                    entry,
                    inList: true
                );
            }

            // Real saved level, simulated leaderboard rank.
            int level = new LevelProgress(
                GameSaveStore.Current
            ).CurrentLevel;

            Player = LeaderboardGenerator.PlayerEntry(
                rows,
                settings.PlayerName,
                level,
                0,
                0,
                settings.UnlistedRank
            );

            if (playerRow != null)
            {
                Destroy(playerRow.gameObject);
            }

            playerRow = BuildRow(
                transform,
                Player,
                inList: false
            );

            // Full width minus the margins on any aspect ratio, pinned above the bottom navigation.
            playerRow.anchorMin = new Vector2(0f, 0f);
            playerRow.anchorMax = new Vector2(1f, 0f);
            playerRow.pivot = new Vector2(0.5f, 0f);
            playerRow.offsetMin = new Vector2(playerRowSideMargin, playerRowBottom);
            playerRow.offsetMax = new Vector2(-playerRowSideMargin, playerRowBottom + playerRowHeight);

            SetTabLook(
                globalTab,
                tab == Tab.Global
            );

            SetTabLook(
                turkeyTab,
                tab == Tab.Turkey
            );
        }

        private void BuildTabs(RectTransform root)
        {
            RectTransform tabs = UiKit.Place(
                UiKit.Rect("Tabs", root),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -340f),
                new Vector2(640f, 110f)
            );

            globalTab = TabButton(
                tabs,
                settings.GlobalTab,
                new Vector2(-160f, 0f),
                () => Show(Tab.Global)
            );

            turkeyTab = TabButton(
                tabs,
                settings.TurkeyTab,
                new Vector2(160f, 0f),
                () => Show(Tab.Turkey)
            );
        }

        private Image TabButton(
            Transform parent,
            string label,
            Vector2 position,
            System.Action onClick)
        {
            Image image = UiKit.Image(
                label,
                parent,
                settings.ActiveTab
            );

            image.type = Image.Type.Simple;
            image.preserveAspect = false;

            UiKit.Place(
                image.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                position,
                new Vector2(310f, 104f)
            );

            UiKit.Button(image, onClick);

            Text text = UiKit.Outline(
                UiKit.Text(
                    "Label",
                    image.transform,
                    font,
                    label,
                    46,
                    Color.white
                ),
                MenuScreenKit.TitleOutline,
                3f
            );

            UiKit.Stretch(text.rectTransform);

            return image;
        }

        private void SetTabLook(Image tab, bool active)
        {
            if (tab == null)
                return;

            tab.color = active
                ? Color.white
                : settings.InactiveTab;

            tab.rectTransform.localScale =
                Vector3.one * (active ? 1.05f : 0.95f);
        }

        private RectTransform BuildRow(
            Transform parent,
            LeaderboardEntry entry,
            bool inList)
        {
            RectTransform row = inList
                ? MenuScreenKit.Row(
                    parent,
                    $"Rank {entry.RankLabel}",
                    rowHeight
                )
                : UiKit.Rect("PlayerRow", parent);

            bool playerArt = entry.IsPlayer && settings.PlayerRowSprite != null;

            MenuScreenKit.CardBackground(
                row,
                playerArt ? settings.PlayerRowSprite : settings.RowSprite,
                playerArt ? settings.PlayerRowVisibleRect : settings.RowVisibleRect
            );

            Color ink = entry.IsPlayer
                ? Color.white
                : MenuScreenKit.Ink;

            Image badge = UiKit.Image(
                "Rank",
                row,
                settings.RankBadge,
                entry.IsPlayer
                    ? new Color(0.45f, 0.85f, 0.35f)
                    : settings.RankColor(entry.Rank)
            );

            UiKit.Place(
                badge.rectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(18f, 0f),
                new Vector2(120f, 114f)
            );

            Text rank = UiKit.Outline(
                UiKit.Text(
                    "Number",
                    badge.transform,
                    font,
                    entry.RankLabel,
                    entry.RankLabel.Length > 3 ? 32 : 46,
                    Color.white
                ),
                MenuScreenKit.Ink,
                3f
            );

            UiKit.Stretch(rank.rectTransform);

            RectTransform avatar = UiKit.Place(
                UiKit.Rect("Avatar", row),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(150f, 0f),
                new Vector2(130f, 130f)
            );

            if (settings.Avatars.Length > 0)
            {
                Image face = UiKit.Image(
                    "Face",
                    avatar,
                    settings.Avatars[
                        entry.AvatarIndex % settings.Avatars.Length
                    ]
                );

                UiKit.Stretch(
                    face.rectTransform,
                    14f,
                    14f,
                    14f,
                    14f
                );
            }

            if (settings.Frames.Length > 0)
            {
                Image frame = UiKit.Image(
                    "Frame",
                    avatar,
                    settings.Frames[
                        entry.FrameIndex % settings.Frames.Length
                    ]
                );

                UiKit.Stretch(frame.rectTransform);
            }

            Text name = UiKit.Text(
                "Name",
                row,
                font,
                entry.Name,
                50,
                ink,
                TextAnchor.MiddleLeft
            );

            UiKit.Place(
                name.rectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(300f, 0f),
                new Vector2(480f, 100f)
            );

            Text levelLabel = UiKit.Text(
                "LevelLabel",
                row,
                font,
                settings.LevelLabel,
                32,
                entry.IsPlayer
                    ? Color.white
                    : new Color(0.55f, 0.35f, 0.3f)
            );

            UiKit.Place(
                levelLabel.rectTransform,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-40f, 34f),
                new Vector2(200f, 44f)
            );

            Text level = UiKit.Outline(
                UiKit.Text(
                    "Level",
                    row,
                    font,
                    entry.Level.ToString(),
                    60,
                    Color.white
                ),
                entry.IsPlayer
                    ? new Color(0.1f, 0.35f, 0.1f)
                    : MenuScreenKit.Ink,
                4f
            );

            UiKit.Place(
                level.rectTransform,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-30f, -16f),
                new Vector2(220f, 80f)
            );

            return row;
        }
    }
}
