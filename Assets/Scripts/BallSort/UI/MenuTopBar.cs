using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The Main Menu's one top bar, shared by Home, Shop and Leaderboard: it lives on the menu canvas outside the pages
    /// (kept above them by <see cref="MenuPages"/>), so it stays put while pages switch and exists only once. Left to right:
    /// the player's avatar in its frame (opens <see cref="ProfilePanel"/>), coins and lives (<see cref="CurrencyBarView"/>
    /// fed by <see cref="EconomyBarPresenter"/>: the one economy, with the life countdown), and the Settings button
    /// (unchanged: it still opens the settings panel).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuTopBar : MonoBehaviour
    {
        [SerializeField] private Button profileButton;
        [SerializeField] private ProfileAvatarView avatar;
        [SerializeField] private ProfilePanel profilePanel;
        [SerializeField] private CurrencyBarView currency;
        [SerializeField] private Button settingsButton;
        [Tooltip("Holds the bar's elements; laid out for designWidth and scaled down uniformly on narrower screens.")]
        [SerializeField] private RectTransform row;
        [Min(1f)] [SerializeField] private float designWidth = 1080f;

        private float laidOutWidth = -1f;

        public Button ProfileButton => profileButton;
        public ProfileAvatarView Avatar => avatar;
        public ProfilePanel ProfilePanel => profilePanel;
        public CurrencyBarView Currency => currency;
        public Button SettingsButton => settingsButton;

        private void Awake()
        {
            if (profileButton != null) profileButton.onClick.AddListener(OpenProfile);
            FitRow();
        }

        private void OnRectTransformDimensionsChange() => FitRow();

        // Wider than the design: the elements spread (they are anchored at their share of the width). Narrower: the whole
        // row shrinks uniformly, so the pills, icons and buttons never overlap on narrow phones.
        private void FitRow()
        {
            if (row == null) return;
            float width = ((RectTransform)transform).rect.width;
            if (width <= 1f || Mathf.Approximately(width, laidOutWidth)) return;
            laidOutWidth = width;
            float scale = Mathf.Min(1f, width / designWidth);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0.5f);
            row.anchoredPosition = Vector2.zero;
            row.sizeDelta = new Vector2(width / scale, ((RectTransform)transform).rect.height);
            row.localScale = new Vector3(scale, scale, 1f);
        }

        private void OnDestroy()
        {
            if (profileButton != null) profileButton.onClick.RemoveListener(OpenProfile);
        }

        public void OpenProfile()
        {
            if (profilePanel != null) profilePanel.Show();
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetUp(Button profile, ProfileAvatarView avatarView, ProfilePanel panel, CurrencyBarView bar, Button settings,
                          RectTransform rowRect)
        {
            row = rowRect;
            profileButton = profile;
            avatar = avatarView;
            profilePanel = panel;
            currency = bar;
            settingsButton = settings;
        }
#endif
    }
}
