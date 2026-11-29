using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The existing bottom navigation (Shop · Home · Leaderboard icons). With a <see cref="MenuPages"/> in the scene (the
    /// Main Menu) each button switches tab pages in place: no scene load, no iris, no loading screen. Without one it opens
    /// the section's scene through the iris (legacy standalone scenes).
    ///
    /// With tab sections assigned (Main Menu), each tab is its own background sprite with its icon inside; the three sit
    /// side by side as one bar. The selected section (background and icon) grows and the others shrink, animated with
    /// DOTween; the layout is recomputed every frame so the bar always spans the same width without gaps (see
    /// <see cref="ApplyLayout"/>). Without sections, the selected icon alone grows with a gentle pulse (legacy scenes).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuNavigation : MonoBehaviour
    {
        public enum Section
        {
            Shop,
            Home,
            Leaderboard
        }

        [SerializeField] private Section current = Section.Home;
        [Tooltip("Tab pages in this scene. Empty = each button opens its scene instead.")]
        [SerializeField] private MenuPages pages;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button leaderboardButton;
        [SerializeField] private string shopScene = "Shop";
        [SerializeField] private string homeScene = "MainMenu";
        [SerializeField] private string leaderboardScene = "Leaderboard";

        [Header("Tab sections (background + icon)")]
        [Tooltip("Each tab's section: its background Image, with the tab's icon button as a child. Assigned = the three " +
                 "backgrounds form the bar and the selected one grows; empty = the icons are highlighted on their own.")]
        [SerializeField] private RectTransform shopTab;
        [SerializeField] private RectTransform homeTab;
        [SerializeField] private RectTransform leaderboardTab;
        [SerializeField] private Sprite shopBackground;
        [SerializeField] private Sprite homeBackground;
        [SerializeField] private Sprite leaderboardBackground;

        [Header("Highlight")]
        [Tooltip("Size of the selected tab (background and icon), relative to the others' base size.")]
        [Range(1f, 1.6f)] [SerializeField] private float activeScale = 1.25f;
        [Tooltip("Size of the unselected tabs.")]
        [Range(0.5f, 1f)] [SerializeField] private float inactiveScale = 0.9f;
        [Range(0f, 1f)] [SerializeField] private float inactiveAlpha = 0.8f;
        [Tooltip("Selection animation length (seconds).")]
        [Min(0.01f)] [SerializeField] private float selectDuration = 0.25f;
        [SerializeField] private Ease selectEase = Ease.OutBack;
        [Tooltip("Overshoot of Back / Elastic eases.")]
        [Min(0f)] [SerializeField] private float selectOvershoot = 1.1f;
        [Min(0f)] [SerializeField] private float pulseDuration = 0.9f;

        [Header("Bar layout")]
        [Tooltip("Widest the bar may be (canvas units). It never exceeds this navigator's width × the fraction below.")]
        [Min(100f)] [SerializeField] private float maxBarWidth = 1121f;
        [Range(0.5f, 1.2f)] [SerializeField] private float barWidthFraction = 1f;
        [Tooltip("Height of the sections' bottom edge above this navigator's bottom (negative = slightly below the screen edge).")]
        [SerializeField] private float bottomOffset = -10f;
        [Tooltip("How far neighbouring sections overlap (canvas units), so their soft edges join without a seam.")]
        [Min(0f)] [SerializeField] private float sectionOverlap = 8f;

        private static readonly Section[] Order = { Section.Shop, Section.Home, Section.Leaderboard };
        private readonly float[] weights = new float[3];
        private readonly float[] fromWeights = new float[3];
        private Tween selectTween;
        private bool layoutReady;

        public Section Current => current;
        public MenuPages Pages => pages;

        /// <summary>The three tab sections form the bar (backgrounds + icons) and are laid out together.</summary>
        public bool UsesTabSections => shopTab != null && homeTab != null && leaderboardTab != null;

        public float ActiveScale => activeScale;
        public float InactiveScale => inactiveScale;
        public float SelectDuration => selectDuration;

        public RectTransform TabFor(Section section) =>
            section == Section.Shop ? shopTab : section == Section.Home ? homeTab : leaderboardTab;

        public Sprite BackgroundFor(Section section) =>
            section == Section.Shop ? shopBackground : section == Section.Home ? homeBackground : leaderboardBackground;

        /// <summary>The selection animation is running.</summary>
        public bool IsAnimating => selectTween != null && selectTween.IsActive();

        /// <summary>The scene requested by the last tap in scene mode (tests).</summary>
        public string RequestedScene { get; private set; }

        private void Awake()
        {
            if (shopButton == null) shopButton = Find("Shop");
            if (homeButton == null) homeButton = Find("Playground");
            if (leaderboardButton == null) leaderboardButton = Find("Leadership");
            if (pages != null) current = pages.Current;
            Hook(shopButton, Section.Shop);
            Hook(homeButton, Section.Home);
            Hook(leaderboardButton, Section.Leaderboard);
            if (UsesTabSections) SetUpTabs();
            Highlight(animate: false);
        }

        public Button ButtonFor(Section section) =>
            section == Section.Shop ? shopButton : section == Section.Home ? homeButton : leaderboardButton;

        public string SceneFor(Section section) =>
            section == Section.Shop ? shopScene : section == Section.Home ? homeScene : leaderboardScene;

        public void Open(Section section)
        {
            if (section == current || SceneTransition.IsBusy) return;
            if (pages != null)
            {
                if (!pages.Show(section)) return; // a switch is still running: the tap is ignored
                current = section;
                Highlight(animate: true);
                return;
            }

            string scene = SceneFor(section);
            if (scene == SceneManager.GetActiveScene().name) return;
            RequestedScene = scene;
            if (!SceneTransition.TryLoad(scene) && Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
        }

        private void Hook(Button button, Section section)
        {
            if (button == null) return;
            UiKit.KeepArtColors(button);
            button.onClick.AddListener(() => Open(section));
        }

        private void Highlight(bool animate)
        {
            if (UsesTabSections)
            {
                HighlightTabs(animate);
                return;
            }
            foreach (Section section in Order)
            {
                Button button = ButtonFor(section);
                if (button == null) continue;
                bool active = section == current;
                Transform t = button.transform;
                Graphic graphic = button.targetGraphic;
                t.DOKill();
                if (graphic != null) graphic.DOKill();
                float scale = active ? activeScale : inactiveScale;
                float alpha = active ? 1f : inactiveAlpha;

                if (animate)
                {
                    Tween grow = t.DOScale(scale, selectDuration).SetEase(active ? Ease.OutBack : Ease.OutCubic).SetLink(button.gameObject);
                    if (active && pulseDuration > 0f) grow.OnComplete(() => Pulse(t, button.gameObject, scale));
                    if (graphic != null)
                        DOTween.To(() => graphic.color.a, a => SetAlpha(graphic, a), alpha, selectDuration).SetTarget(graphic).SetLink(button.gameObject);
                }
                else
                {
                    t.localScale = Vector3.one * scale;
                    if (graphic != null) SetAlpha(graphic, alpha);
                    if (active && pulseDuration > 0f) Pulse(t, button.gameObject, scale);
                }
            }
        }

        // ------------------------------------------------------------ tab sections

        // Each section: background Image on the section itself (also a touch target for the whole section), pivot at its
        // bottom centre on this navigator's bottom centre, base height from its RectTransform, width from the sprite's
        // proportions. The icon button sits centred inside it and scales with it.
        private void SetUpTabs()
        {
            foreach (Section section in Order)
            {
                RectTransform tab = TabFor(section);
                tab.anchorMin = tab.anchorMax = new Vector2(0.5f, 0f);
                tab.pivot = new Vector2(0.5f, 0f);
                if (!tab.TryGetComponent(out Image background)) background = tab.gameObject.AddComponent<Image>();
                Sprite sprite = BackgroundFor(section);
                if (sprite != null) background.sprite = sprite;
                background.preserveAspect = false; // the section's size already follows the sprite's proportions
                background.raycastTarget = true;
                float height = Mathf.Max(1f, tab.rect.height);
                tab.sizeDelta = new Vector2(height * Aspect(background), height);
                if (tab.TryGetComponent(out Button area))
                {
                    UiKit.KeepArtColors(area);
                    area.onClick.AddListener(() => Open(section));
                }
            }
        }

        private static float Aspect(Image image)
        {
            Sprite sprite = image.sprite;
            return sprite != null && sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1.6f;
        }

        private float TargetWeight(Section section) => section == current ? activeScale : inactiveScale;

        private void HighlightTabs(bool animate)
        {
            selectTween?.Kill();
            selectTween = null;
            RectTransform selected = TabFor(current);
            selected.SetAsLastSibling(); // drawn above its neighbours where they overlap

            foreach (Section section in Order)
            {
                Button button = ButtonFor(section);
                if (button == null) continue;
                bool active = section == current;
                Transform icon = button.transform;
                Graphic graphic = button.targetGraphic;
                icon.DOKill();
                if (graphic != null) graphic.DOKill();
                icon.localScale = Vector3.one; // the section carries the size; the icon only pulses
                float alpha = active ? 1f : inactiveAlpha;
                if (animate && graphic != null)
                    DOTween.To(() => graphic.color.a, a => SetAlpha(graphic, a), alpha, selectDuration).SetTarget(graphic).SetUpdate(true).SetLink(button.gameObject);
                else if (graphic != null) SetAlpha(graphic, alpha);
            }

            if (!animate || !layoutReady)
            {
                for (int i = 0; i < Order.Length; i++) weights[i] = TargetWeight(Order[i]);
                layoutReady = true;
                ApplyLayout();
                StartPulse();
                return;
            }

            // Rapid taps: always continue from the sizes on screen right now toward the newest selection.
            for (int i = 0; i < Order.Length; i++) fromWeights[i] = weights[i];
            float progress = 0f;
            selectTween = DOTween.To(() => progress, p =>
                {
                    progress = p;
                    for (int i = 0; i < Order.Length; i++) weights[i] = Mathf.LerpUnclamped(fromWeights[i], TargetWeight(Order[i]), p);
                    ApplyLayout();
                }, 1f, selectDuration)
                .SetEase(selectEase, selectOvershoot).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() =>
                {
                    for (int i = 0; i < Order.Length; i++) weights[i] = TargetWeight(Order[i]);
                    ApplyLayout();
                    StartPulse();
                })
                .OnKill(() => selectTween = null);
        }

        private void StartPulse()
        {
            Button button = ButtonFor(current);
            if (button != null && pulseDuration > 0f) Pulse(button.transform, button.gameObject, 1f);
        }

        /// <summary>
        /// Lays the three sections side by side so that, together, they always span exactly the bar width: every section
        /// is scaled by its weight (selected / unselected) and by one common factor that makes the row fit. A growing tab
        /// therefore pushes its neighbours aside and shrinks the row's other sections, never opening a gap or running off
        /// screen, at any aspect ratio and at every frame of the animation.
        /// </summary>
        public void ApplyLayout()
        {
            if (!UsesTabSections || !layoutReady) return;
            var rect = (RectTransform)transform;
            float available = rect.rect.width > 1f ? rect.rect.width : maxBarWidth;
            float barWidth = Mathf.Min(maxBarWidth, available * barWidthFraction);

            float natural = 0f;
            for (int i = 0; i < Order.Length; i++) natural += TabFor(Order[i]).rect.width * Mathf.Max(0.01f, weights[i]);
            if (natural <= 0f) return;
            float fit = (barWidth + sectionOverlap * (Order.Length - 1)) / natural;

            float x = -barWidth * 0.5f;
            for (int i = 0; i < Order.Length; i++)
            {
                RectTransform tab = TabFor(Order[i]);
                float scale = Mathf.Max(0.01f, weights[i]) * fit;
                float width = tab.rect.width * scale;
                tab.localScale = new Vector3(scale, scale, 1f);
                tab.anchoredPosition = new Vector2(x + width * 0.5f, bottomOffset);
                x += width - sectionOverlap;
            }
        }

        /// <summary>The section's current size on the canvas (tests, layout checks).</summary>
        public Vector2 TabDisplaySize(Section section)
        {
            RectTransform tab = TabFor(section);
            return tab == null ? Vector2.zero : Vector2.Scale(tab.rect.size, tab.localScale);
        }

        private void OnRectTransformDimensionsChange() => ApplyLayout(); // resolution / aspect changes

        private void Pulse(Transform t, GameObject link, float baseScale) =>
            t.DOScale(baseScale * 1.05f, pulseDuration).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(link);

        private void OnDestroy() => selectTween?.Kill();

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
        }

        private Button Find(string childName)
        {
            Transform child = transform.Find(childName);
            return child != null ? child.GetComponent<Button>() : null;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetSection(Section section) => current = section;

        /// <summary>Editor (setup tool) only.</summary>
        public void SetPages(MenuPages value) => pages = value;

        /// <summary>Editor (setup tool) only.</summary>
        public void SetTabs(RectTransform shop, RectTransform home, RectTransform leaderboard,
                            Sprite shopSprite, Sprite homeSprite, Sprite leaderboardSprite)
        {
            shopTab = shop;
            homeTab = home;
            leaderboardTab = leaderboard;
            shopBackground = shopSprite;
            homeBackground = homeSprite;
            leaderboardBackground = leaderboardSprite;
        }
#endif
    }
}
