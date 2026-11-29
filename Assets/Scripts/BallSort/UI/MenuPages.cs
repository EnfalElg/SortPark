using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Tab pages of the Main Menu scene (Home, Shop, Leaderboard): exactly one page is visible and interactable; switching
    /// is a short fade + horizontal slide inside the same scene (no scene load, no iris, no loading screen). Taps during a
    /// switch are ignored. Inactive pages are disabled, so they never block raycasts or run. The menu always opens on
    /// Home (e.g. when returning from gameplay). More pages: add an entry (and a <see cref="MenuNavigation.Section"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuPages : MonoBehaviour
    {
        [Serializable]
        public sealed class Page
        {
            public MenuNavigation.Section section;
            public RectTransform root;
        }

        [SerializeField] private List<Page> pages = new List<Page>();
        [SerializeField] private MenuNavigation.Section startPage = MenuNavigation.Section.Home;
        [Tooltip("Shared parts of the menu drawn above every page, bottom to top (top bar, navigation, popups).")]
        [SerializeField] private List<RectTransform> keepAbovePages = new List<RectTransform>();

        [Header("Transition")]
        [Min(0.01f)] [SerializeField] private float duration = 0.22f;
        [Tooltip("Horizontal slide distance (canvas units); the direction follows the tab order.")]
        [Min(0f)] [SerializeField] private float slideDistance = 70f;
        [SerializeField] private Ease ease = Ease.OutCubic;

        private Sequence transition;

        private bool initialized;
        private MenuNavigation.Section current;

        /// <summary>The visible page (the start page until the first switch, whatever the Awake order).</summary>
        public MenuNavigation.Section Current
        {
            get => initialized ? current : startPage;
            private set
            {
                current = value;
                initialized = true;
            }
        }
        public bool IsSwitching => transition != null && transition.IsActive();
        public IReadOnlyList<Page> Pages => pages;

        /// <summary>Raised when a page has become the current one (after its transition).</summary>
        public event Action<MenuNavigation.Section> Shown;

        private void Awake()
        {
            Current = startPage;
            foreach (Page page in pages)
            {
                if (page?.root == null) continue;
                bool active = page.section == startPage;
                CanvasGroup group = Group(page);
                group.alpha = active ? 1f : 0f;
                group.interactable = active;
                group.blocksRaycasts = active;
                page.root.anchoredPosition = Vector2.zero;
                page.root.gameObject.SetActive(active);
            }
        }

        public RectTransform RootOf(MenuNavigation.Section section)
        {
            foreach (Page page in pages)
                if (page != null && page.section == section) return page.root;
            return null;
        }

        /// <summary>Shows <paramref name="section"/>'s page. False while another switch runs, or when it's already shown.</summary>
        public bool Show(MenuNavigation.Section section, bool animate = true)
        {
            if (section == Current || IsSwitching) return false;
            Page from = Find(Current), to = Find(section);
            if (to?.root == null) return false;

            float direction = Mathf.Sign((int)section - (int)Current);
            Current = section;
            CanvasGroup toGroup = Group(to);
            to.root.gameObject.SetActive(true);
            to.root.SetAsLastSibling();
            KeepNavigationOnTop();
            toGroup.interactable = false;
            toGroup.blocksRaycasts = false;
            CanvasGroup fromGroup = from?.root != null ? Group(from) : null;
            if (fromGroup != null)
            {
                fromGroup.interactable = false;
                fromGroup.blocksRaycasts = false;
            }

            if (!animate)
            {
                Finish(from, to);
                return true;
            }

            to.root.anchoredPosition = new Vector2(slideDistance * direction, 0f);
            toGroup.alpha = 0f;
            transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(DOTween.To(() => toGroup.alpha, a => toGroup.alpha = a, 1f, duration).SetEase(ease))
                .Join(DOTween.To(() => to.root.anchoredPosition, p => to.root.anchoredPosition = p, Vector2.zero, duration).SetEase(ease));
            if (fromGroup != null)
            {
                RectTransform fromRoot = from.root;
                transition.Join(DOTween.To(() => fromGroup.alpha, a => fromGroup.alpha = a, 0f, duration * 0.8f).SetEase(ease))
                          .Join(DOTween.To(() => fromRoot.anchoredPosition, p => fromRoot.anchoredPosition = p,
                                           new Vector2(-slideDistance * direction, 0f), duration).SetEase(ease));
            }
            transition.OnComplete(() => Finish(from, to)).OnKill(() => transition = null);
            return true;
        }

        private void Finish(Page from, Page to)
        {
            transition = null;
            if (from?.root != null && from != to)
            {
                CanvasGroup fromGroup = Group(from);
                fromGroup.alpha = 0f;
                from.root.anchoredPosition = Vector2.zero;
                from.root.gameObject.SetActive(false);
            }
            CanvasGroup toGroup = Group(to);
            toGroup.alpha = 1f;
            toGroup.interactable = true;
            toGroup.blocksRaycasts = true;
            to.root.anchoredPosition = Vector2.zero;
            Shown?.Invoke(to.section);
        }

        // Pages live under the same canvas as the bottom navigation, the shared top bar and the popups, which must stay
        // drawn above them (in their listed order).
        private void KeepNavigationOnTop()
        {
            MenuNavigation navigation = GetComponentInChildren<MenuNavigation>(true);
            if (navigation != null && navigation.transform.parent == transform) navigation.transform.SetAsLastSibling();
            foreach (RectTransform shared in keepAbovePages)
                if (shared != null && shared.parent == transform) shared.SetAsLastSibling();
        }

        private Page Find(MenuNavigation.Section section)
        {
            foreach (Page page in pages)
                if (page != null && page.section == section) return page;
            return null;
        }

        private static CanvasGroup Group(Page page)
        {
            if (!page.root.TryGetComponent(out CanvasGroup group)) group = page.root.gameObject.AddComponent<CanvasGroup>();
            return group;
        }

        private void OnDestroy() => transition?.Kill();

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetPages(List<Page> value) => pages = value;

        /// <summary>Editor (setup tool) only.</summary>
        public void SetKeepAbovePages(List<RectTransform> value) => keepAbovePages = value ?? new List<RectTransform>();
#endif
    }
}
