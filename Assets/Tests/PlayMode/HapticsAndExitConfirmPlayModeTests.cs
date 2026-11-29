using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>Haptic feedback (taps, bottle completion, on/off), the Exit confirmation panel, and the menu button colours.</summary>
    public class HapticsAndExitConfirmPlayModeTests
    {
        private const float Timeout = 8f;

        private sealed class RecordingBackend : IHapticsBackend
        {
            public readonly List<HapticKind> Events = new List<HapticKind>();
            public int Stops;
            public bool IsSupported => true;
            public void Play(HapticKind kind, float intensity) => Events.Add(kind);
            public void Stop() => Stops++;
            public int Count(HapticKind kind) => Events.Count(e => e == kind);
        }

        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;
        private RecordingBackend haptics;
        private bool hapticsWereEnabled;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Level => Object.FindFirstObjectByType<LevelBootstrapper>();
        private PlayerEconomy Economy => BallSort.Economy.Current;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests();
            DeveloperLevelOverride.Clear();
            haptics = new RecordingBackend();
            Haptics.BackendOverrideForTests = haptics;
            hapticsWereEnabled = Haptics.Enabled;
            Haptics.SetEnabled(true);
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
            Haptics.StopAll();
            Haptics.SetEnabled(hapticsWereEnabled);
            Haptics.BackendOverrideForTests = null;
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

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private IEnumerator LoadGame(int level, string json)
        {
            var entries = shipped.Catalog.Entries.Where(e => e.number != level)
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = level, json = new TextAsset(json) { name = "test_" + level } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
            new LevelProgress(store).SetCurrentLevel(level);
            SceneManager.LoadScene("SampleScene");
            yield return Frames(2);
            yield return WaitUntil(() => Flow != null && Flow.IsReady, "the level entrance");
        }

        private static string Playable(int id) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":4,\"position\":[0.2,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"blue\"}]}," +
            "{\"id\":\"b\",\"capacity\":4,\"position\":[0.5,0.5],\"balls\":[{\"color\":\"blue\"}]}," +
            "{\"id\":\"c\",\"capacity\":4,\"position\":[0.8,0.5],\"balls\":[]}]}";

        // a -> b completes b (four reds); a then still holds a blue and a red, so the level goes on.
        private static string CompletesOneBottle(int id) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" +
            "{\"id\":\"a\",\"capacity\":4,\"position\":[0.2,0.5],\"balls\":[{\"color\":\"blue\"},{\"color\":\"red\"}]}," +
            "{\"id\":\"b\",\"capacity\":4,\"position\":[0.5,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"red\"},{\"color\":\"red\"}]}," +
            "{\"id\":\"c\",\"capacity\":4,\"position\":[0.8,0.5],\"balls\":[{\"color\":\"blue\"}]}]}";

        private void Tap(string id) => Level.Controller.SimulateTap(Level.BoardView.GetBottleView(id));

        // The top UI element under a screen point (what a real tap would hit), or null.
        private static GameObject TopUiHit(Vector2 screen)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private Vector2 BottleOnScreen(string id) =>
            Camera.main.WorldToScreenPoint(Level.BoardView.GetBottleView(id).transform.position);

        private static Vector2 UiOnScreen(Component ui)
        {
            var rect = (RectTransform)ui.transform;
            Canvas canvas = ui.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        }

        // ------------------------------------------------------------ exit confirmation

        [UnityTest]
        public IEnumerator Exit_OpensTheConfirmation_WhichBlocksGameplay_AndXClosesItWithNoConsequence()
        {
            yield return LoadGame(15, Playable(15));
            ExitConfirmPanel panel = Flow.ExitConfirm;
            Assert.IsNotNull(panel, "Run Tools ▸ Ball Sort ▸ Set Up Haptics and Exit Confirmation.");
            var menu = Object.FindFirstObjectByType<SettingsMenuAnimator>();

            Flow.ExitButton.onClick.Invoke();
            Assert.IsTrue(panel.IsOpen);
            Assert.IsFalse(menu.IsOpen, "The slide menu folds away under the panel.");
            Assert.AreEqual(0.85f * FitScale(panel), panel.Panel.localScale.x, 0.02f, "Pops in from 0.85.");
            yield return WaitUntil(() => !panel.IsAnimating, "the opening");
            Assert.AreEqual(FitScale(panel), panel.Panel.localScale.x, 0.001f, "Settles at full size.");
            Assert.AreEqual(5, Economy.Lives, "Opening costs nothing.");

            // Nothing behind the panel can be touched: bottles, boosters.
            GameObject hit = TopUiHit(BottleOnScreen("a"));
            Assert.IsNotNull(hit, "A tap over a bottle hits the panel's dim (so gameplay ignores it).");
            Assert.IsTrue(hit.transform.IsChildOf(panel.transform), $"Top hit is {hit.name}.");
            Button undo = Object.FindFirstObjectByType<GameHudView>().BoosterButton(BoosterKind.Undo);
            hit = TopUiHit(UiOnScreen(undo));
            Assert.IsTrue(hit != null && hit.transform.IsChildOf(panel.transform), "Boosters are covered.");
            Assert.IsTrue(TopUiHit(UiOnScreen(panel.QuitButton)).transform.IsChildOf(panel.QuitButton.transform), "Quit stays tappable.");
            Assert.IsTrue(TopUiHit(UiOnScreen(panel.CloseButton)).transform.IsChildOf(panel.CloseButton.transform.parent), "X stays tappable.");

            panel.CloseButton.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);
            yield return WaitUntil(() => !panel.IsAnimating, "the closing");
            yield return null;
            Assert.AreEqual(5, Economy.Lives, "X never costs a life.");
            Assert.IsNull(Flow.PendingScene, "...never leaves...");
            Assert.IsFalse(Flow.ExitedToMenu);
            Assert.AreEqual(15, Flow.LevelNumber, "...and never resets the level.");
            Assert.AreEqual(GameSessionState.Playing, Level.Session.State);

            // Gameplay input is back.
            hit = TopUiHit(BottleOnScreen("a"));
            Assert.IsTrue(hit == null || !hit.transform.IsChildOf(panel.transform), "The panel no longer catches taps.");
            Tap("a");
            yield return null;
            Assert.IsNotNull(Level.Controller.SelectedBottle, "Bottles can be selected again.");

            // It can be opened again, and Quit still works exactly once.
            LevelFlow.LoadScenes = false;
            Flow.ExitButton.onClick.Invoke();
            Assert.IsTrue(panel.IsOpen);
            for (int i = 0; i < 3; i++) panel.QuitButton.onClick.Invoke();
            Assert.AreEqual(4, Economy.Lives);
            Assert.AreEqual("MainMenu", Flow.PendingScene);
            Assert.AreEqual(15, new LevelProgress(store).CurrentLevel);
        }

        private static float FitScale(ExitConfirmPanel panel)
        {
            var root = (RectTransform)panel.transform;
            return Mathf.Min(1f, (root.rect.width - 80f) / 870f);
        }

        // ------------------------------------------------------------ haptics

        [UnityTest]
        public IEnumerator EveryButton_TapsOnce_PerInteraction()
        {
            SceneManager.LoadScene("MainMenu");
            yield return Frames(3);
            var nav = Object.FindFirstObjectByType<MenuNavigation>();
            foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Assert.IsTrue(Haptics.HasTap(button), $"Main Menu button '{button.name}' gives tap feedback.");

            haptics.Events.Clear();
            nav.ButtonFor(MenuNavigation.Section.Shop).onClick.Invoke();
            Assert.AreEqual(1, haptics.Count(HapticKind.Tap), "Shop tab: one tap.");
            yield return new WaitForSecondsRealtime(0.5f);

            ShopScreen shop = Object.FindFirstObjectByType<ShopScreen>();
            Assert.IsTrue(Haptics.HasTap(shop.BuyButtons[0]), "Buttons built in code tap too.");
            haptics.Events.Clear();
            shop.BuyButtons[0].onClick.Invoke();
            Assert.AreEqual(1, haptics.Count(HapticKind.Tap), "Purchase button: one tap.");

            yield return null;
            haptics.Events.Clear();
            Haptics.Tap();
            Haptics.Tap();
            Assert.AreEqual(1, haptics.Events.Count, "Never two effects in one frame.");

            yield return LoadGame(21, Playable(21));
            foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Assert.IsTrue(Haptics.HasTap(button), $"Game button '{button.name}' gives tap feedback.");
            haptics.Events.Clear();
            Tap("a"); // pick up
            Assert.AreEqual(1, haptics.Count(HapticKind.Tap), "Selecting a bottle: one tap.");
            yield return WaitUntil(() => !Level.Controller.IsBusy, "the pick-up");
            Tap("c"); // destination
            Assert.AreEqual(2, haptics.Count(HapticKind.Tap), "Choosing the destination: one tap.");
        }

        [UnityTest]
        public IEnumerator BottleCompletion_PlaysGentlePulses_ForTheGlitter_ThenStops()
        {
            yield return LoadGame(22, CompletesOneBottle(22));
            haptics.Events.Clear();
            Tap("a");
            yield return WaitUntil(() => !Level.Controller.IsBusy, "the pick-up");
            Tap("b");
            yield return WaitUntil(() => Haptics.IsCompletionPlaying, "the completion pattern");
            float started = Time.unscaledTime;
            yield return WaitUntil(() => !Haptics.IsCompletionPlaying, "the pattern to end", 5f);
            float lasted = Time.unscaledTime - started;
            Assert.Greater(haptics.Count(HapticKind.CompletionPulse), 4, "A series of pulses.");
            Assert.AreEqual(1, haptics.Count(HapticKind.CompletionAccent), "One firmer pulse when the lid seats.");
            Assert.Greater(lasted, 0.5f, "Lasts about as long as the glitter.");
            Assert.Less(lasted, 3f);
        }

        [UnityTest]
        public IEnumerator SimultaneousCompletions_Merge_AndCancelWorks()
        {
            yield return null;
            object first = new object(), second = new object();
            Haptics.PlayCompletion(first, 0.6f, 0.3f);
            Haptics.PlayCompletion(second, 0.6f, 0.32f);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(1, haptics.Count(HapticKind.CompletionAccent), "Accents of simultaneous completions merge.");
            Assert.LessOrEqual(haptics.Count(HapticKind.CompletionPulse), 9, "One pattern, not two stacked (one pulse per 0.1 s).");
            Assert.IsFalse(Haptics.IsCompletionPlaying);

            haptics.Events.Clear();
            Haptics.PlayCompletion(first, 2f, 1f);
            yield return new WaitForSecondsRealtime(0.25f);
            Haptics.StopCompletion(first); // undo / restart
            int count = haptics.Events.Count;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(Haptics.IsCompletionPlaying);
            Assert.AreEqual(count, haptics.Events.Count, "Nothing after the cancel.");
        }

        [UnityTest]
        public IEnumerator Disabled_SilencesEverything_AndThePreferenceIsSaved()
        {
            yield return null;
            Haptics.PlayCompletion(new object(), 2f, 1f);
            Haptics.SetEnabled(false);
            Assert.AreEqual(0, PlayerPrefs.GetInt(Haptics.EnabledPrefKey, 1), "Saved.");
            Assert.IsFalse(Haptics.IsCompletionPlaying, "A running pattern stops at once.");
            haptics.Events.Clear();
            Haptics.Tap();
            Haptics.PlayCompletion(new object(), 1f, 0.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0, haptics.Events.Count, "Off means nothing at all.");

            Haptics.SetEnabled(true);
            yield return null;
            Haptics.Tap();
            Assert.AreEqual(1, haptics.Events.Count);
        }

        [UnityTest]
        public IEnumerator VibrationToggles_SwitchAndShowTheState()
        {
            yield return LoadGame(21, Playable(21));
            HapticsToggleButton toggle = Object.FindFirstObjectByType<HapticsToggleButton>(FindObjectsInactive.Include);
            Assert.IsNotNull(toggle, "The gameplay settings menu has a Vibration toggle.");
            toggle.gameObject.SetActive(true);
            Sprite on = toggle.Background.sprite;
            toggle.GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(Haptics.Enabled);
            Assert.AreNotSame(on, toggle.Background.sprite, "Grey when off.");
            toggle.GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(Haptics.Enabled);
            Assert.AreSame(on, toggle.Background.sprite);
        }

        [UnityTest]
        public IEnumerator UnsupportedPlatform_IsSilent_AndNeverThrows()
        {
            Haptics.BackendOverrideForTests = null; // the editor's own backend
            yield return null;
            Assert.IsFalse(Haptics.IsSupported);
            Assert.DoesNotThrow(() =>
            {
                Haptics.Tap();
                Haptics.PlayCompletion(new object(), 0.3f, 0.1f);
                Haptics.StopAll();
            });
        }

        // ------------------------------------------------------------ menu button colours

        [UnityTest]
        public IEnumerator ShopAndLeaderboardButtons_ShowTheirArtAtFullStrength_AtEveryDifficulty()
        {
            foreach (int level in new[] { 14, 15, 20 })
            {
                new LevelProgress(store).SetCurrentLevel(level);
                SceneManager.LoadScene("MainMenu");
                yield return Frames(2);
                var nav = Object.FindFirstObjectByType<MenuNavigation>();
                var pages = Object.FindFirstObjectByType<MenuPages>();
                foreach (MenuNavigation.Section section in new[] { MenuNavigation.Section.Shop, MenuNavigation.Section.Leaderboard })
                {
                    if (pages.Current != MenuNavigation.Section.Home)
                    {
                        nav.Open(MenuNavigation.Section.Home);
                        yield return WaitUntil(() => !pages.IsSwitching, "the switch home");
                    }
                    nav.Open(section); // pages are built mid-switch, while their group is not interactable
                    yield return WaitUntil(() => !pages.IsSwitching, $"the switch to {section}");
                    yield return null;
                    IEnumerable<Button> buttons = section == MenuNavigation.Section.Shop
                        ? Object.FindFirstObjectByType<ShopScreen>().BuyButtons
                        : Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name == "Global" || b.name == "Turkey");
                    int checkedCount = 0;
                    foreach (Button button in buttons)
                    {
                        Color tint = button.targetGraphic.canvasRenderer.GetColor();
                        Assert.AreEqual(Color.white, tint, $"L{level} {section} '{button.name}' carries no disabled tint.");
                        Assert.IsTrue(button.IsInteractable());
                        checkedCount++;
                    }
                    Assert.Greater(checkedCount, 0);
                    if (section == MenuNavigation.Section.Leaderboard)
                    {
                        var screen = Object.FindFirstObjectByType<LeaderboardScreen>();
                        Image global = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).First(i => i.name == "Global");
                        Image turkey = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).First(i => i.name == "Turkey");
                        Assert.AreEqual(Color.white, global.color, "The selected tab shows its own colours.");
                        Assert.AreNotEqual(global.color, turkey.color, "The unselected tab stays distinguishable.");
                        Assert.AreEqual(1f, turkey.color.a, "...without fading out.");
                        Assert.IsNotNull(screen);
                    }
                }
            }
        }
    }
}
