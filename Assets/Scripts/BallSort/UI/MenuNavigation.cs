using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The existing bottom navigation (Shop · Home · Leaderboard icons). With a <see cref="MenuPages"/> in the scene (the
    /// Main Menu) each button switches tab pages in place: no scene load, no iris, no loading screen. Without one it opens
    /// the section's scene through the iris (legacy standalone scenes). The selected button grows with a gentle pulse; the
    /// others return to their smaller, dimmer look, animated with DOTween. The art itself is never changed.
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

        [Header("Highlight")]
        [Range(1f, 1.6f)] [SerializeField] private float activeScale = 1.18f;
        [Range(0.5f, 1f)] [SerializeField] private float inactiveScale = 0.92f;
        [Range(0f, 1f)] [SerializeField] private float inactiveAlpha = 0.8f;
        [Min(0.01f)] [SerializeField] private float selectDuration = 0.25f;
        [Min(0f)] [SerializeField] private float pulseDuration = 0.9f;

        public Section Current => current;
        public MenuPages Pages => pages;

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
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => Open(section));
        }

        private void Highlight(bool animate)
        {
            foreach (Section section in new[] { Section.Shop, Section.Home, Section.Leaderboard })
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
                    if (active && pulseDuration > 0f) grow.OnComplete(() => Pulse(t, button.gameObject));
                    if (graphic != null)
                        DOTween.To(() => graphic.color.a, a => SetAlpha(graphic, a), alpha, selectDuration).SetTarget(graphic).SetLink(button.gameObject);
                }
                else
                {
                    t.localScale = Vector3.one * scale;
                    if (graphic != null) SetAlpha(graphic, alpha);
                    if (active && pulseDuration > 0f) Pulse(t, button.gameObject);
                }
            }
        }

        private void Pulse(Transform t, GameObject link) =>
            t.DOScale(activeScale * 1.05f, pulseDuration).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(link);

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
#endif
    }
}
