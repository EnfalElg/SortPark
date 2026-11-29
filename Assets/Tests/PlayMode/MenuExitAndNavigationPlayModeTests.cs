using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>Settings menu Exit (one life, back to the menu), the three-section bottom navigator, and the Play button art.</summary>
    public class MenuExitAndNavigationPlayModeTests
    {
        private const float Timeout = 8f;
        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private MenuPages Pages => Object.FindFirstObjectByType<MenuPages>();
        private MenuNavigation Navigation => Object.FindFirstObjectByType<MenuNavigation>();
        private MainMenuController Menu => Object.FindFirstObjectByType<MainMenuController>();
        private PlayerEconomy Economy => BallSort.Economy.Current;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests();
            DeveloperLevelOverride.Clear();
#if UNITY_EDITOR
            shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
#endif
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            float t = 0f;
            while (SceneTransition.IsBusy && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            DeveloperLevelOverride.Clear();
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
            LevelFlow.LoadScenes = true;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string what, float timeout = Timeout)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        private void UseLevel(int number)
        {
            string json = "{\"schemaVersion\":1,\"id\":\"" + number + "\",\"bottles\":[" +
                          "{\"id\":\"a\",\"capacity\":4,\"position\":[0.2,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
                          "{\"id\":\"b\",\"capacity\":4,\"position\":[0.5,0.5],\"balls\":[{\"color\":\"blue\"}]}," +
                          "{\"id\":\"c\",\"capacity\":4,\"position\":[0.8,0.5],\"balls\":[]}]}";
            var entries = shipped.Catalog.Entries.Where(e => e.number != number)
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = number, json = new TextAsset(json) { name = "test_" + number } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
        }

        private IEnumerator LoadGame(int level)
        {
            UseLevel(level);
            new LevelProgress(store).SetCurrentLevel(level);
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
        }

        private static IEnumerator LoadMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
        }

        // ------------------------------------------------------------ exit

        [UnityTest]
        public IEnumerator Quit_UsesExactlyOneLife_KeepsTheLevel_AndIrisesToTheMenuWithoutLoadingArt()
        {
            yield return LoadGame(15);
            Assert.IsNotNull(Flow.ExitButton, "Run Tools ▸ Ball Sort ▸ Set Up Menu Navigation, Play Button and Exit.");
            Assert.IsNotNull(Flow.ExitConfirm, "Run Tools ▸ Ball Sort ▸ Set Up Haptics and Exit Confirmation.");
            Assert.AreEqual(0, Flow.ExitButton.onClick.GetPersistentEventCount(), "Wired once, in code.");
            int coins = Economy.Coins;

            Flow.ExitButton.onClick.Invoke(); // Settings ▸ Exit: asks first
            Assert.IsTrue(Flow.ExitConfirm.IsOpen, "The confirmation opens.");
            Assert.AreEqual(5, Economy.Lives, "Opening the confirmation costs nothing.");
            for (int i = 0; i < 4; i++) Flow.ExitConfirm.QuitButton.onClick.Invoke(); // rapid taps on Quit
            Flow.ExitToMainMenu();
            Assert.AreEqual(4, Economy.Lives, "Exactly one life.");
            Assert.IsTrue(SceneTransition.IsBusy, "The iris runs.");

            float t = 0f;
            while ((SceneTransition.IsBusy || SceneManager.GetActiveScene().name != "MainMenu") && t < Timeout)
            {
                Assert.IsFalse(SceneTransition.LoadingVisible, "No loading screen.");
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.AreEqual(4, Economy.Lives);
            Assert.AreEqual(coins, Economy.Coins, "No coins.");
            Assert.AreEqual(15, new LevelProgress(store).CurrentLevel, "The same level is played next.");
            Assert.AreEqual(15, Menu.NextLevel);
            Assert.Greater(Economy.SecondsUntilNextLife, 0, "The 30-minute refill countdown runs.");
        }

        [UnityTest]
        public IEnumerator Exit_NeverTakesLivesBelowZero()
        {
            LevelFlow.LoadScenes = false;
            Economy.SetLives(0);
            yield return LoadGame(21);
            Flow.ExitToMainMenu();
            Assert.AreEqual(0, Economy.Lives);
            Assert.AreEqual("MainMenu", Flow.PendingScene);
            Assert.IsTrue(Flow.ExitedToMenu);
        }

        [UnityTest]
        public IEnumerator Exit_OnADeveloperTest_LeavesTheRealLivesAlone()
        {
            LevelFlow.LoadScenes = false;
            UseLevel(30);
            DeveloperLevelOverride.Level = 30;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
            Assert.IsTrue(Flow.IsDeveloperLevel);
            Flow.ExitToMainMenu();
            DeveloperLevelOverride.Clear();
            Assert.AreEqual(5, new PlayerEconomy(store, new EconomyRules(), new SystemEconomyClock()).Lives);
            Assert.AreEqual("MainMenu", Flow.PendingScene);
        }

        // ------------------------------------------------------------ bottom navigator

        private void AssertBarLayout(string when)
        {
            var nav = (RectTransform)Navigation.transform;
            var sections = new[] { MenuNavigation.Section.Shop, MenuNavigation.Section.Home, MenuNavigation.Section.Leaderboard };
            float bottom = Navigation.TabFor(sections[0]).anchoredPosition.y;
            float left = float.MaxValue, right = float.MinValue;
            for (int i = 0; i < sections.Length; i++)
            {
                RectTransform tab = Navigation.TabFor(sections[i]);
                Vector2 size = Navigation.TabDisplaySize(sections[i]);
                Assert.AreEqual(bottom, tab.anchoredPosition.y, 0.01f, $"{when}: bottoms aligned.");
                Assert.AreEqual(tab.rect.width / tab.rect.height, size.x / size.y, 0.001f, $"{when}: {sections[i]} keeps its proportions.");
                left = Mathf.Min(left, tab.anchoredPosition.x - size.x / 2f);
                right = Mathf.Max(right, tab.anchoredPosition.x + size.x / 2f);
                if (i == 0) continue;
                RectTransform previous = Navigation.TabFor(sections[i - 1]);
                float previousRight = previous.anchoredPosition.x + Navigation.TabDisplaySize(sections[i - 1]).x / 2f;
                float thisLeft = tab.anchoredPosition.x - size.x / 2f;
                Assert.GreaterOrEqual(previousRight - thisLeft, -0.01f, $"{when}: no gap between {sections[i - 1]} and {sections[i]}.");
                Assert.Less(previousRight - thisLeft, 20f, $"{when}: no heavy overlap between {sections[i - 1]} and {sections[i]}.");
            }
            Assert.LessOrEqual(right - left, nav.rect.width + 0.5f, $"{when}: the bar fits the screen width.");
            Assert.AreEqual(0f, (left + right) / 2f, 0.5f, $"{when}: the bar is centred.");
        }

        private void AssertSelected(MenuNavigation.Section selected)
        {
            Assert.AreEqual(selected, Navigation.Current);
            Assert.AreEqual(selected, Pages.Current, "The selected tab matches the visible page.");
            float selectedHeight = Navigation.TabDisplaySize(selected).y;
            foreach (MenuNavigation.Section other in new[] { MenuNavigation.Section.Shop, MenuNavigation.Section.Home, MenuNavigation.Section.Leaderboard })
            {
                if (other == selected) continue;
                Assert.Greater(selectedHeight, Navigation.TabDisplaySize(other).y * 1.2f, $"{selected} is clearly taller than {other}.");
                Assert.AreEqual(Navigation.InactiveScale / Navigation.ActiveScale,
                                Navigation.TabFor(other).localScale.x / Navigation.TabFor(selected).localScale.x, 0.001f,
                                $"{other} is shrunk relative to {selected}.");
            }
            AssertBarLayout($"{selected} selected");
        }

        private IEnumerator WaitForTabs()
        {
            yield return null;
            yield return WaitUntil(() => !Pages.IsSwitching && !Navigation.IsAnimating, "the tab switch");
        }

        [UnityTest]
        public IEnumerator Navigator_SelectedSectionGrows_OthersShrink_WithoutGaps()
        {
            yield return LoadMenu();
            Assert.IsTrue(Navigation.UsesTabSections, "Run Tools ▸ Ball Sort ▸ Set Up Menu Navigation, Play Button and Exit.");
            foreach (MenuNavigation.Section section in new[] { MenuNavigation.Section.Shop, MenuNavigation.Section.Home, MenuNavigation.Section.Leaderboard })
                Assert.AreSame(Navigation.BackgroundFor(section), Navigation.TabFor(section).GetComponent<UnityEngine.UI.Image>().sprite);
            yield return null;
            AssertSelected(MenuNavigation.Section.Home);
            Assert.Less(Navigation.TabFor(MenuNavigation.Section.Shop).anchoredPosition.x, Navigation.TabFor(MenuNavigation.Section.Home).anchoredPosition.x);
            Assert.Less(Navigation.TabFor(MenuNavigation.Section.Home).anchoredPosition.x, Navigation.TabFor(MenuNavigation.Section.Leaderboard).anchoredPosition.x);

            foreach (MenuNavigation.Section section in new[] { MenuNavigation.Section.Shop, MenuNavigation.Section.Leaderboard, MenuNavigation.Section.Home })
            {
                Navigation.Open(section);
                // Every frame of the animation keeps the bar closed and on screen.
                float t = 0f;
                while (Navigation.IsAnimating && t < 2f)
                {
                    AssertBarLayout($"animating to {section}");
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return WaitForTabs();
                AssertSelected(section);
            }
        }

        [UnityTest]
        public IEnumerator Navigator_RapidTaps_EndWithTheVisiblePageSelected()
        {
            yield return LoadMenu();
            for (int i = 0; i < 20; i++)
            {
                Navigation.Open((MenuNavigation.Section)(i % 3));
                if (i % 2 == 0) yield return null;
                AssertBarLayout($"tap {i}");
            }
            yield return WaitForTabs();
            AssertSelected(Pages.Current);
        }

        [UnityTest]
        public IEnumerator Navigator_TappingASectionBackground_OpensItsPage()
        {
            yield return LoadMenu();
            var area = Navigation.TabFor(MenuNavigation.Section.Shop).GetComponent<UnityEngine.UI.Button>();
            Assert.IsNotNull(area, "The whole section is a touch target.");
            area.onClick.Invoke();
            yield return WaitForTabs();
            AssertSelected(MenuNavigation.Section.Shop);
        }

        // ------------------------------------------------------------ play button

        [UnityTest]
        public IEnumerator PlayButton_SpriteFollowsTheNextLevelsDifficulty()
        {
            var expected = new Dictionary<int, LevelDifficulty>
            {
                { 14, LevelDifficulty.Normal }, { 15, LevelDifficulty.Hard }, { 20, LevelDifficulty.SuperHard }, { 21, LevelDifficulty.Normal }
            };
            var sprites = new HashSet<Sprite>();
            foreach (KeyValuePair<int, LevelDifficulty> pair in expected)
            {
                new LevelProgress(store).SetCurrentLevel(pair.Key);
                yield return LoadMenu();
                Sprite sprite = Menu.SpriteFor(pair.Value);
                Assert.IsNotNull(sprite, $"{pair.Value} sprite assigned.");
                Assert.AreEqual(pair.Value, Menu.PlayDifficulty, $"Level {pair.Key}");
                Assert.AreSame(sprite, Menu.PlayBackground.sprite, $"Level {pair.Key}: {pair.Value} sprite.");
                Assert.AreEqual($"Level {pair.Key}", Menu.PlayLabelText);
                sprites.Add(sprite);
            }
            Assert.AreEqual(3, sprites.Count, "Three distinct sprites.");
            Assert.AreEqual(150, BallSort.Economy.Difficulty.RewardFor(15), "Rewards untouched.");
        }

        [UnityTest]
        public IEnumerator PlayButton_FollowsCompletionAndTheDeveloperSelector()
        {
            new LevelProgress(store).SetCurrentLevel(14);
            yield return LoadMenu();
            Assert.AreSame(Menu.SpriteFor(LevelDifficulty.Normal), Menu.PlayBackground.sprite);
            new LevelProgress(store).RecordCompletion(14); // as after winning Level 14
            yield return null;
            Assert.AreSame(Menu.SpriteFor(LevelDifficulty.Hard), Menu.PlayBackground.sprite, "Level 15 is next.");

            DeveloperLevelOverride.Level = 20;
            yield return null;
            yield return null;
            Assert.AreSame(Menu.SpriteFor(LevelDifficulty.SuperHard), Menu.PlayBackground.sprite, "Developer selection: Level 20.");
            Assert.AreEqual("Level 20", Menu.PlayLabelText);
            DeveloperLevelOverride.Clear();
            yield return null;
            Assert.AreEqual("Level 15", Menu.PlayLabelText);
        }
    }
}
