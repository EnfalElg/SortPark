using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// LoadingScene is for the application launch only: every later scene change (menu → gameplay, win → menu) uses the
    /// iris alone, and in-level events (restart, loss, Continue) load no scene at all.
    /// </summary>
    public class LoadingScenePlayModeTests
    {
        private const float Timeout = 8f;
        private const string LaunchScene = "LoadingScene";

        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;
        private readonly List<string> loadedScenes = new List<string>();
        private bool loadingArtSeen, irisSeen;

        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Level => Object.FindFirstObjectByType<LevelBootstrapper>();

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            BallSort.Economy.ClockOverrideForTests = new ManualEconomyClock();
            DeveloperLevelOverride.Clear();
#if UNITY_EDITOR
            shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
#endif
            loadedScenes.Clear();
            SceneManager.sceneLoaded += Record;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.sceneLoaded -= Record;
            float t = 0f;
            while (SceneTransition.IsBusy && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            BallSort.Economy.ClockOverrideForTests = null;
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
        }

        private void Record(Scene scene, LoadSceneMode mode) => loadedScenes.Add(scene.name);

        // Waits frame by frame, noting whether the launch artwork or the iris showed meanwhile.
        private IEnumerator Watch(System.Func<bool> condition, string what)
        {
            float t = 0f;
            while (!condition() && t < Timeout)
            {
                loadingArtSeen |= SceneTransition.LoadingVisible;
                irisSeen |= SceneTransition.IsBusy;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        private IEnumerator Idle(string what) =>
            Watch(() => !Level.Controller.IsBusy && Level.Session.IsPresentationIdle && !SceneTransition.IsBusy, what);

        private static string Json(int id, params string[] bottles) =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" + string.Join(",", bottles) + "]}";

        private static string Bottle(string id, int capacity, float x, params string[] colors) =>
            "{\"id\":\"" + id + "\",\"capacity\":" + capacity + ",\"position\":[" + x.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            ",0.5],\"balls\":[" + string.Join(",", colors.Select(c => "{\"color\":\"" + c + "\"}")) + "]}";

        private void UseLevel(int number, string json)
        {
            var entries = shipped.Catalog.Entries.Where(e => e.number != number)
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = number, json = new TextAsset(json) { name = "test_" + number } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
            new LevelProgress(store).SetCurrentLevel(number);
        }

        private void Tap(string id) => Level.Controller.SimulateTap(Level.BoardView.GetBottleView(id));

        [UnityTest]
        public IEnumerator MenuToGameplay_Restart_Win_BackToMenu_UseOnlyTheIris()
        {
            // b -> a completes the level (a normal, post-onboarding level: the "You Won!" panel and Continue to the menu).
            UseLevel(12, Json(12, Bottle("a", 4, 0.3f, "red", "red", "red"), Bottle("b", 4, 0.7f, "red")));
            SceneManager.LoadScene("MainMenu");
            yield return Watch(() => Object.FindFirstObjectByType<MainMenuController>() != null, "the menu");

            irisSeen = false;
            Object.FindFirstObjectByType<MainMenuController>().Play();
            yield return Watch(() => SceneManager.GetActiveScene().name == "SampleScene" && Flow != null && Flow.IsReady && !SceneTransition.IsBusy,
                               "gameplay");
            Assert.IsTrue(irisSeen, "Main menu -> gameplay through the iris.");
            Assert.AreEqual(12, Flow.LevelNumber);

            int loadsBefore = loadedScenes.Count;
            Level.SessionController.Restart();
            yield return null;
            yield return Idle("the restarted level");
            Assert.AreEqual(loadsBefore, loadedScenes.Count, "Restart loads no scene.");

            Tap("b");
            yield return Idle("the selection");
            Tap("a");
            WinResultView win = Object.FindFirstObjectByType<WinResultView>(FindObjectsInactive.Include);
            yield return Watch(() => win.IsShown && win.AcceptsContinue, "the win panel");
            Assert.AreEqual(loadsBefore, loadedScenes.Count, "Winning loads no scene by itself.");

            irisSeen = false;
            win.ContinueButton.onClick.Invoke();
            yield return Watch(() => SceneManager.GetActiveScene().name == "MainMenu" && !SceneTransition.IsBusy, "the menu after the win");
            Assert.IsTrue(irisSeen, "Gameplay -> main menu through the iris.");

            CollectionAssert.AreEqual(new[] { "MainMenu", "SampleScene", "MainMenu" }, loadedScenes);
            CollectionAssert.DoesNotContain(loadedScenes, LaunchScene);
            Assert.IsFalse(loadingArtSeen, "The launch artwork never shows outside the app launch.");
            Assert.AreEqual(13, new LevelProgress(store).CurrentLevel);
        }

        [UnityTest]
        public IEnumerator Loss_AndContinue_LoadNoScene()
        {
            // a -> c leaves no move (from the Continue tests' small stuck level).
            UseLevel(12, Json(12, Bottle("a", 2, 0.4f, "red", "blue"), Bottle("b", 2, 0.5f, "green"), Bottle("c", 1, 0.6f)));
            BallSort.Economy.Current.AddCoins(5000);
            SceneManager.LoadScene("SampleScene");
            yield return Watch(() => Flow != null && Flow.IsReady, "the level");
            yield return Idle("an idle board");
            int loadsBefore = loadedScenes.Count;

            Tap("a");
            yield return Idle("the selection");
            Tap("c");
            yield return Watch(() => Level.Session.State == GameSessionState.NoAvailableMoves && Level.Session.IsPresentationIdle, "the loss");
            yield return null;
            Assert.IsTrue(Level.SessionController.ContinueAfterLossWithExtraBottle(), "Continue after the loss.");
            yield return Idle("the extra bottle");
            Assert.AreEqual(GameSessionState.Playing, Level.Session.State);

            Assert.AreEqual(loadsBefore, loadedScenes.Count, "Loss and Continue load no scene.");
            CollectionAssert.DoesNotContain(loadedScenes, LaunchScene);
            Assert.IsFalse(loadingArtSeen);
        }
    }
}
