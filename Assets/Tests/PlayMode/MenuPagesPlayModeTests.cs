using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>Home / Shop / Leaderboard as tab pages of the Main Menu scene.</summary>
    public class MenuPagesPlayModeTests
    {
        private MemoryKeyValueStore store;
        private int scenesLoaded;

        private MenuPages Pages => Object.FindFirstObjectByType<MenuPages>();
        private MenuNavigation Navigation => Object.FindFirstObjectByType<MenuNavigation>();

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= CountScene;
            GameSaveStore.OverrideForTests(null);
        }

        private void CountScene(Scene scene, LoadSceneMode mode) => scenesLoaded++;

        private IEnumerator LoadMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            scenesLoaded = 0;
            SceneManager.sceneLoaded += CountScene;
        }

        private IEnumerator WaitForSwitch()
        {
            float t = 0f;
            yield return null;
            while (Pages.IsSwitching && t < 3f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsFalse(Pages.IsSwitching);
        }

        private void AssertOnlyPageShown(MenuNavigation.Section section)
        {
            foreach (MenuPages.Page page in Pages.Pages)
            {
                bool shown = page.section == section;
                Assert.AreEqual(shown, page.root.gameObject.activeSelf, $"{page.section} visibility.");
                if (shown)
                {
                    var group = page.root.GetComponent<CanvasGroup>();
                    Assert.AreEqual(1f, group.alpha);
                    Assert.IsTrue(group.interactable && group.blocksRaycasts, $"{page.section} is interactable.");
                }
            }
            Assert.AreEqual(section, Pages.Current);
            Assert.AreEqual(section, Navigation.Current, "The selected tab follows the page.");
            Assert.IsTrue(Navigation.gameObject.activeInHierarchy, "The bottom navigation stays visible.");
            foreach (MenuPages.Page page in Pages.Pages)
                Assert.Greater(Navigation.transform.GetSiblingIndex(), page.root.GetSiblingIndex(), "...and on top of the pages.");
        }

        [UnityTest]
        public IEnumerator Tabs_SwitchInPlace_HomeShopLeaderboardHome_WithoutSceneLoads()
        {
            yield return LoadMenu();
            Assert.IsNotNull(Pages, "Run Tools ▸ Ball Sort ▸ Set Up Economy, Shop and Leaderboard.");
            AssertOnlyPageShown(MenuNavigation.Section.Home);
            Assert.IsNotNull(Object.FindFirstObjectByType<MainMenuController>(), "Home keeps the Main Menu content.");

            Navigation.Open(MenuNavigation.Section.Shop);
            Assert.IsFalse(SceneTransition.IsBusy, "No iris between tabs.");
            yield return WaitForSwitch();
            AssertOnlyPageShown(MenuNavigation.Section.Shop);
            Assert.IsNotNull(Object.FindFirstObjectByType<ShopScreen>());

            Navigation.Open(MenuNavigation.Section.Leaderboard);
            yield return WaitForSwitch();
            AssertOnlyPageShown(MenuNavigation.Section.Leaderboard);
            Assert.IsNotNull(Object.FindFirstObjectByType<LeaderboardScreen>());

            Navigation.Open(MenuNavigation.Section.Home);
            yield return WaitForSwitch();
            AssertOnlyPageShown(MenuNavigation.Section.Home);

            Assert.AreEqual(0, scenesLoaded, "Switching tabs never loads a scene.");
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.IsFalse(SceneTransition.LoadingVisible);
        }

        [UnityTest]
        public IEnumerator RapidTapping_IsIgnoredDuringASwitch_AndEndsConsistent()
        {
            yield return LoadMenu();
            Navigation.Open(MenuNavigation.Section.Shop);
            Navigation.Open(MenuNavigation.Section.Leaderboard); // ignored: a switch is running
            Navigation.Open(MenuNavigation.Section.Home);         // ignored
            Assert.IsFalse(Pages.Show(MenuNavigation.Section.Leaderboard), "No second switch while one runs.");
            yield return WaitForSwitch();
            AssertOnlyPageShown(MenuNavigation.Section.Shop);

            for (int i = 0; i < 12; i++)
            {
                Navigation.Open((MenuNavigation.Section)(i % 3));
                yield return null;
            }
            yield return WaitForSwitch();
            AssertOnlyPageShown(Pages.Current);
            Assert.AreEqual(0, scenesLoaded);
        }

        [UnityTest]
        public IEnumerator HiddenPages_NeverBlockRaycasts()
        {
            yield return LoadMenu();
            Navigation.Open(MenuNavigation.Section.Leaderboard);
            yield return WaitForSwitch();
            Navigation.Open(MenuNavigation.Section.Home);
            yield return WaitForSwitch();

            // A tap at the Play button reaches the Play button (nothing invisible on top of it).
            var play = Object.FindFirstObjectByType<MainMenuController>().GetComponentInChildren<UnityEngine.UI.Button>();
            RectTransform playRect = GameObject.Find("PlayButton").GetComponent<RectTransform>();
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, playRect.TransformPoint(playRect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
            Assert.Greater(hits.Count, 0);
            Assert.IsTrue(hits[0].gameObject.transform.IsChildOf(playRect), $"Top hit is '{hits[0].gameObject.name}', not the Play button.");
            Assert.IsNotNull(play);
        }

        [UnityTest]
        public IEnumerator ShopPage_ShowsLiveCoinsAndLives()
        {
            yield return LoadMenu();
            Navigation.Open(MenuNavigation.Section.Shop);
            yield return WaitForSwitch();
            MenuTopBar topBar = Object.FindFirstObjectByType<MenuTopBar>();
            Assert.IsNotNull(topBar, "The shared top bar shows coins and lives on every page.");
            Assert.Greater(topBar.transform.GetSiblingIndex(), Pages.RootOf(MenuNavigation.Section.Shop).GetSiblingIndex(), "Above the Shop page.");
            CurrencyBarView bar = topBar.Currency;
            yield return null;
            Assert.AreEqual("1,000", bar.CoinsLabel.text);
            Economy.Current.AddCoins(500);
            Economy.Current.LoseLife();
            yield return null;
            Assert.AreEqual("1,500", bar.CoinsLabel.text);
            Assert.AreEqual("4", bar.LivesLabel.text, "The count on the heart.");
        }

        [UnityTest]
        public IEnumerator ReturningToTheMenu_AlwaysShowsHome()
        {
            yield return LoadMenu();
            Navigation.Open(MenuNavigation.Section.Shop);
            yield return WaitForSwitch();
            SceneManager.LoadScene("MainMenu"); // as when coming back from gameplay
            yield return null;
            yield return null;
            AssertOnlyPageShown(MenuNavigation.Section.Home);
        }
    }
}
