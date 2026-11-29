using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// End-to-end onboarding through the real scenes: launch routing, Levels 1-9 auto-advance, guided steps that only the
    /// real move advances, rule-based hints, blocker introductions and their persistence, missing levels. Save data lives
    /// in a <see cref="MemoryKeyValueStore"/> so real PlayerPrefs are never touched.
    /// </summary>
    public class OnboardingPlayModeTests
    {
        private const float Timeout = 8f;
        private MemoryKeyValueStore store;
        private readonly List<string> loadedScenes = new List<string>();

        private LevelFlow Flow => UnityEngine.Object.FindFirstObjectByType<LevelFlow>();
        private LevelBootstrapper Level => UnityEngine.Object.FindFirstObjectByType<LevelBootstrapper>();
        private TransferController Controller => Level.Controller;
        private LevelProgress Progress => new LevelProgress(store);
        private TutorialProgress Tutorials => new TutorialProgress(store);

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            LevelFlow.LoadScenes = true;
            loadedScenes.Clear();
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
            shipped = ProgressionSettings.Create(asset.Catalog);
            LevelFlow.ProgressionOverrideForTests = shipped;
#endif
            SceneManager.sceneLoaded += RecordScene;
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= RecordScene;
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
            LevelFlow.TutorialsOverrideForTests = null;
            LevelFlow.LoadScenes = true;
            DeveloperLevelOverride.Clear();
        }

        // A transition still opening must not leak into the next test.
        [UnityTearDown]
        public IEnumerator WaitForTransitions()
        {
            float t = 0f;
            while (SceneTransition.IsBusy && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private void RecordScene(Scene scene, LoadSceneMode mode) => loadedScenes.Add(scene.name);

        // ------------------------------------------------------------ helpers

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float timeout = Timeout)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for: {what}");
        }

        // Loads the game scene and waits until its bottles have entered (gameplay and tutorial live).
        private IEnumerator LoadGame()
        {
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && (Flow.IsReady || Flow.LevelMissing), "the level entrance");
        }

        private IEnumerator WaitWhileBusy()
        {
            yield return null;
            yield return WaitUntil(() => !Controller.IsBusy, "animations to finish");
        }

        private BottleView View(string id) => Level.BoardView.GetBottleView(id);

        // Every visible ball sits exactly in its bottle's slot (slots follow the bottle's transform): balls travel with
        // their bottles, in their current order. Magazine reserves are parked inside the magazine, not in slots.
        private static void AssertBallsInTheirBottles(LevelBootstrapper level, string context)
        {
            foreach (BottleView bottle in level.BoardView.BottleViews)
            {
                if (bottle == null || bottle.Bottle.IsMagazine) continue;
                for (int i = 0; i < bottle.Bottle.Count; i++)
                {
                    BallView ball = level.BoardView.GetBallView(bottle.Bottle.GetBall(i));
                    if (ball == null || !ball.gameObject.activeInHierarchy) continue;
                    Assert.Less(Vector3.Distance(ball.transform.position, bottle.GetSlotPosition(i)), 1e-3f,
                        $"{context}: {ball.name} left its place in '{bottle.Bottle.Id}'.");
                }
            }
        }
        private void Tap(string id) => Controller.SimulateTap(id == null ? null : View(id));
        private string Selected => Controller.SelectedBottle != null ? Controller.SelectedBottle.Bottle.Id : null;
        private TutorialOverlayView Overlay => Flow.Director?.Overlay;

        private static TextAsset TestLevel(string file) =>
            new TextAsset(File.ReadAllText(Path.Combine(Application.dataPath, "TestLevels", file))) { name = file };

        // A real catalog with some numbers replaced, for content the shipped levels don't have yet.
        private ProgressionSettings shipped;

        private ProgressionSettings CatalogWith(Dictionary<int, TextAsset> replacements, int? remove = null)
        {
            Assert.IsNotNull(shipped, "Call LoadShippedSettings first.");
            var entries = shipped.Catalog.Entries
                .Where(e => e.number != remove && !replacements.ContainsKey(e.number))
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json })
                .ToList();
            foreach (KeyValuePair<int, TextAsset> pair in replacements) entries.Add(new LevelCatalog.Entry { number = pair.Key, json = pair.Value });
            return ProgressionSettings.Create(LevelCatalog.Create(entries));
        }

        private IEnumerator LoadShippedSettings()
        {
            Assert.IsNotNull(shipped, "Shipped progression settings not loaded.");
            yield break;
        }

        // ------------------------------------------------------------ 1, 5: launch routing (LoadingScene)

        private const string LaunchScene = "LoadingScene";

        // The app launch: Build Index 0. Returns how long the launch artwork stayed on screen.
        private IEnumerator Launch(Func<bool> arrived, string what, float[] artSeconds = null)
        {
            float started = Time.realtimeSinceStartup, artUntil = started;
            SceneManager.LoadScene(LaunchScene);
            yield return null;
            Assert.IsTrue(SceneTransition.LoadingVisible, "The launch artwork covers the startup from the first frame.");
            float t = 0f;
            while (!(arrived() && !SceneTransition.IsBusy) && t < Timeout)
            {
                if (SceneTransition.LoadingVisible) artUntil = Time.realtimeSinceStartup;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(arrived() && !SceneTransition.IsBusy, $"Timed out waiting for: {what}");
            Assert.IsFalse(SceneTransition.LoadingVisible, "The artwork is gone once the destination is revealed.");
            Assert.IsFalse(SceneTransition.BlocksInput, "Input is released.");
            Assert.AreEqual(LaunchScene, loadedScenes.FirstOrDefault(), "The launch goes through LoadingScene.");
            Assert.AreEqual(2, loadedScenes.Count, $"LoadingScene, then straight to the destination: {string.Join(", ", loadedScenes)}");
            if (artSeconds != null) artSeconds[0] = artUntil - started;
        }

        [UnityTest]
        public IEnumerator NewPlayer_LaunchSkipsTheMenu_AndStartsLevel1Guidance()
        {
            yield return Launch(() => Flow != null && Flow.LevelNumber == 1 && Overlay != null && Overlay.IsShowingGuidance,
                                "Level 1 with its tutorial");

            Assert.AreEqual("SampleScene", SceneManager.GetActiveScene().name);
            CollectionAssert.DoesNotContain(loadedScenes, "MainMenu", "No main menu during onboarding.");
            Assert.AreEqual(GuidedPhase.AwaitSelect, Flow.Director.Guided.Phase);
            Assert.AreEqual("Tap to pick from the top", Overlay.MessageText);
            Assert.IsTrue(Overlay.PointerVisible);
            Assert.IsTrue(Overlay.Dimmer.BlocksOutsideHoles, "A guided step restricts taps to the highlighted bottle.");
            Assert.AreEqual(0, Progress.HighestCompletedLevel, "Loading a level never counts as completing it.");
        }

        [UnityTest]
        public IEnumerator Relaunch_DuringOnboarding_ResumesTheCurrentLevel()
        {
            Progress.SetCurrentLevel(5);
            yield return Launch(() => Flow != null && Flow.LevelNumber == 5 && Level.Session != null, "level 5 after relaunch");
            Assert.AreEqual("SampleScene", SceneManager.GetActiveScene().name);
            CollectionAssert.DoesNotContain(loadedScenes, "MainMenu");
            Assert.AreEqual(4, Progress.HighestCompletedLevel, "Completed levels are kept.");
            Assert.AreEqual(5, Progress.CurrentLevel);
        }

        [UnityTest]
        public IEnumerator AfterOnboarding_LaunchShowsTheMainMenu()
        {
            Progress.SetCurrentLevel(10); // Level 9 completed
            var artSeconds = new float[1];
            yield return Launch(() => SceneManager.GetActiveScene().name == "MainMenu", "the main menu", artSeconds);
            CollectionAssert.DoesNotContain(loadedScenes, "SampleScene", "Onboarding is never restarted.");
            Assert.GreaterOrEqual(artSeconds[0], 0.75f, "A short minimum display, so the artwork doesn't flash.");
            Assert.Less(artSeconds[0], 3f, "No unnecessary delay.");
            Assert.AreEqual(10, Progress.CurrentLevel, "Progress is untouched.");
            Assert.AreEqual(9, Progress.HighestCompletedLevel);
        }

        [UnityTest]
        public IEnumerator MainMenu_LoadedLater_NeverRoutesNorShowsTheLaunchArtwork()
        {
            // A brand-new player would be routed into Level 1 on launch: reaching the menu any other way never redirects.
            SceneManager.LoadScene("MainMenu");
            for (int i = 0; i < 10; i++)
            {
                Assert.IsFalse(SceneTransition.LoadingVisible, "No loading artwork outside the app launch.");
                yield return null;
            }
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<StartupRouter>(), "Routing lives only in LoadingScene.");
            CollectionAssert.AreEqual(new[] { "MainMenu" }, loadedScenes);
        }

        // ------------------------------------------------------------ 2, 6, 7: Level 1 guided move, auto-advance

        [UnityTest]
        public IEnumerator Level1_OnlyTheRealGuidedMoveAdvances_ThenLevel2LoadsWithoutTheMenu()
        {
            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingGuidance, "guidance");
            LevelFlow firstFlow = Flow;

            Tap("bottle_02"); // wrong bottle
            yield return WaitWhileBusy();
            Assert.IsNull(Selected, "Tapping another bottle does nothing.");
            Tap(null);
            yield return WaitWhileBusy();
            Assert.AreEqual(GuidedPhase.AwaitSelect, firstFlow.Director.Guided.Phase, "Invalid taps don't advance the tutorial.");

            Tap("bottle_01");
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected);
            Assert.AreEqual(GuidedPhase.AwaitDestination, firstFlow.Director.Guided.Phase);

            Tap("bottle_01"); // would cancel
            yield return WaitWhileBusy();
            Tap(null);        // would cancel
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected, "The required step can't be bypassed by cancelling.");
            Assert.AreEqual(0, Progress.HighestCompletedLevel);

            Tap("bottle_02");
            LevelBootstrapper firstLevel = Level;
            BottleView emptied = View("bottle_01"), filled = View("bottle_02");
            float restX = emptied.transform.position.x;
            yield return WaitUntil(() => firstFlow == null || firstFlow.IsExiting, "the carousel exit");
            Assert.IsNotNull(firstFlow, "The level slid out before being replaced.");
            Assert.IsFalse(UnityEngine.Object.FindFirstObjectByType<ConfettiCelebration>().IsPlaying, "No confetti between onboarding levels.");

            // The solved board leaves exactly as it is: bottle_01 empty, bottle_02 with all four reds, every ball in its slot.
            bool moved = false;
            while (firstFlow != null && emptied != null)
            {
                Assert.AreEqual(0, emptied.Bottle.Count, "The emptied bottle leaves empty.");
                Assert.AreEqual(4, filled.Bottle.Count, "The filled bottle leaves full.");
                AssertBallsInTheirBottles(firstLevel, "exit");
                moved |= emptied.transform.position.x < restX - 0.5f;
                yield return null;
            }
            Assert.IsTrue(moved, "The bottles slid left.");
            yield return WaitUntil(() => Flow != null && Flow != firstFlow && Flow.LevelNumber == 2 && Flow.IsReady, "level 2");

            Assert.AreEqual(1, Progress.HighestCompletedLevel, "Level 1 was saved when its win condition was met.");
            Assert.IsTrue(Tutorials.IsBasicLevelDone(1));
            CollectionAssert.DoesNotContain(loadedScenes, "MainMenu", "No main menu (and no tap-to-continue screen) between onboarding levels.");
            CollectionAssert.DoesNotContain(loadedScenes, LaunchScene, "No LoadingScene between onboarding levels.");
        }

        [UnityTest]
        public IEnumerator RestartDuringAGuidedStep_StartsTheStepOver()
        {
            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingGuidance, "guidance");
            Tap("bottle_01");
            yield return WaitWhileBusy();
            Assert.AreEqual(GuidedPhase.AwaitDestination, Flow.Director.Guided.Phase);

            Level.SessionController.Restart();
            yield return null;
            Assert.AreEqual(GuidedPhase.AwaitSelect, Flow.Director.Guided.Phase);
            Assert.IsTrue(Overlay.IsShowingGuidance);
            Assert.AreEqual(0, Progress.HighestCompletedLevel, "Restart never advances progression.");
        }

        // ------------------------------------------------------------ 8: Level 2 hints

        [UnityTest]
        public IEnumerator Level2_HintsReflectTheRules_AndTheGuidedDestinationIsRequired()
        {
            Progress.SetCurrentLevel(2);
            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingGuidance, "guidance");

            Tap("bottle_01"); // [yellow, yellow, red, red]
            yield return WaitWhileBusy();
            Assert.AreEqual(1, Overlay.LegalMarkCount, "bottle_03 (red) can take the reds.");
            Assert.AreEqual(1, Overlay.IllegalMarkCount, "bottle_02 (yellow) can't.");
            Assert.AreEqual("Only stack balls of the same color", Overlay.MessageText);

            int before = View("bottle_02").Bottle.Count;
            Tap("bottle_02");
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected, "An illegal / unrequired destination is ignored, the selection stays.");
            Assert.AreEqual(before, View("bottle_02").Bottle.Count);

            Tap("bottle_03");
            yield return WaitWhileBusy();
            Assert.IsTrue(Flow.Director.Guided.IsFinished);
            Assert.IsTrue(Tutorials.IsBasicLevelDone(2));

            // Free play with hints: nothing is restricted any more.
            Assert.IsFalse(Overlay.BlocksInput, "Guidance leaves no blocking UI behind.");
            Tap("bottle_01"); // now [yellow, yellow]
            yield return WaitWhileBusy();
            Assert.AreEqual(1, Overlay.LegalMarkCount, "bottle_02 (yellow) is legal now.");
            Assert.AreEqual(1, Overlay.IllegalMarkCount, "bottle_03 is complete.");
            Assert.IsFalse(Overlay.Dimmer.BlocksOutsideHoles, "Hints never block taps.");
            Tap(null); // cancel works normally again
            yield return WaitWhileBusy();
            Assert.IsNull(Selected);
        }

        [UnityTest]
        public IEnumerator UndoAndRestart_NeverAdvanceProgression()
        {
            Progress.SetCurrentLevel(3);
            yield return LoadGame();
            Tap("bottle_01");
            yield return WaitWhileBusy();
            Tap("bottle_04");
            yield return WaitWhileBusy();
            Assert.IsTrue(Controller.TryUndo());
            yield return WaitWhileBusy();
            Level.SessionController.Restart();
            yield return null;
            Assert.AreEqual(2, Progress.HighestCompletedLevel);
        }

        // ------------------------------------------------------------ 9: Level 5 onward

        [UnityTest]
        public IEnumerator Level5_HasNoBasicGuidance()
        {
            Progress.SetCurrentLevel(5);
            yield return LoadGame();
            Assert.AreEqual(5, Flow.LevelNumber);
            Assert.IsTrue(Flow.IsOnboardingLevel, "Levels 5-9 still auto-advance.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<TutorialOverlayView>(), "No tutorial overlay at all.");
            Assert.IsNull(Controller.TapFilter, "No guided restriction.");
            Tap("bottle_01");
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected);
        }

        // ------------------------------------------------------------ 10-13, 16: blocker introductions

        [UnityTest]
        public IEnumerator MysteryIntro_OnLevel11_BlocksUntilDismissed_AndIsSavedOnlyThen()
        {
            Progress.SetCurrentLevel(11);

            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingIntro, "the Mystery Ball introduction");
            Assert.AreEqual(11, Flow.LevelNumber);
            Assert.AreEqual("Mystery Ball!", Overlay.TitleText);
            Assert.IsTrue(Overlay.BlocksInput);
            Assert.IsTrue(Overlay.IsShowingIllustration, "A large centred Mystery Ball illustration.");
            Tap("bottle_01");
            yield return WaitWhileBusy();
            Assert.IsNull(Selected, "Gameplay is blocked while the introduction shows.");
            Assert.IsFalse(Tutorials.IsIntroSeen("mystery_ball"), "Showing is not seeing.");

            // App closed before dismissing: it shows again.
            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingIntro, "the introduction again after relaunch");

            Overlay.Dismiss(force: true);
            Assert.IsTrue(Tutorials.IsIntroSeen("mystery_ball"));
            yield return WaitUntil(() => !Overlay.gameObject.activeSelf, "overlay to close");
            Assert.IsFalse(Overlay.BlocksInput, "Nothing invisible keeps blocking input.");
            Tap("bottle_01");
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected, "Gameplay works after dismissing.");

            // Restart or return: never again.
            yield return LoadGame();
            Assert.IsTrue(Flow.Director == null || Overlay == null || !Overlay.IsShowingIntro);
            Assert.AreEqual(10, Progress.HighestCompletedLevel, "Introductions never touch progression.");
        }

        [UnityTest]
        public IEnumerator Level7_NoLongerShowsTheMysteryIntroduction()
        {
            Progress.SetCurrentLevel(7);
            yield return LoadGame();
            Assert.AreEqual(7, Flow.LevelNumber);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<TutorialOverlayView>());
            Assert.IsFalse(Tutorials.IsIntroSeen("mystery_ball"));
        }

        [UnityTest]
        public IEnumerator Introductions_OnlyAppearOnTheirConfiguredLevel()
        {
            yield return LoadShippedSettings();
            LevelFlow.ProgressionOverrideForTests = CatalogWith(new Dictionary<int, TextAsset> { { 8, TestLevel("level_mystery_test.json") } });
            Progress.SetCurrentLevel(8);
            yield return LoadGame();
            Assert.AreEqual(8, Flow.LevelNumber);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<TutorialOverlayView>(), "Mystery Balls on level 8 get no introduction.");
            Assert.IsFalse(Tutorials.IsIntroSeen("mystery_ball"));
        }

        [UnityTest]
        public IEnumerator ShippedCurtainIntro_ShowsOnLevel21_WithTheRealCurtains()
        {
            Progress.SetCurrentLevel(21);
            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingIntro, "the Curtain introduction");
            Assert.AreEqual("Curtain!", Overlay.TitleText);
            Assert.IsTrue(Overlay.IsShowingIllustration, "A large centred Curtain illustration.");
            Assert.IsFalse(Flow.IsOnboardingLevel, "Level 21 uses the normal win screen.");
        }

        // ------------------------------------------------------------ 4: end of onboarding

        [UnityTest]
        public IEnumerator WinningLevel9_ReturnsToTheMainMenu()
        {
            yield return LoadShippedSettings();
            const string oneMove = "{\"schemaVersion\":1,\"id\":\"9\",\"bottles\":[" +
                                   "{\"id\":\"a\",\"capacity\":4,\"position\":[0.3,0.5],\"balls\":[{\"color\":\"red\"},{\"color\":\"red\"},{\"color\":\"red\"}]}," +
                                   "{\"id\":\"b\",\"capacity\":4,\"position\":[0.7,0.5],\"balls\":[{\"color\":\"red\"}]}]}";
            LevelFlow.ProgressionOverrideForTests = CatalogWith(new Dictionary<int, TextAsset> { { 9, new TextAsset(oneMove) { name = "nine" } } });
            Progress.SetCurrentLevel(9);
            yield return LoadGame();
            Assert.AreEqual(9, Flow.LevelNumber);

            Tap("a");
            yield return WaitWhileBusy();
            Tap("b");
            bool loadingArtSeen = false, irisSeen = false;
            float waited = 0f;
            while (SceneManager.GetActiveScene().name != "MainMenu" && waited < Timeout)
            {
                loadingArtSeen |= SceneTransition.LoadingVisible;
                irisSeen |= SceneTransition.IsBusy;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "Level 9 leads to the main menu.");
            for (int i = 0; i < 5; i++)
            {
                loadingArtSeen |= SceneTransition.LoadingVisible;
                yield return null;
            }
            Assert.IsTrue(irisSeen, "Through the iris transition.");
            Assert.IsFalse(loadingArtSeen, "No loading artwork between gameplay and the menu.");
            CollectionAssert.DoesNotContain(loadedScenes, LaunchScene, "LoadingScene is for the app launch only.");
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "The menu stays: onboarding is over.");
            Assert.AreEqual(10, Progress.CurrentLevel);
        }

        // ------------------------------------------------------------ fast-tap softlock (regression)

        [UnityTest]
        public IEnumerator Level1_TapsDuringAndRightAfterTheEntrance_NeverSoftlock()
        {
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.LevelNumber == 1, "level 1");

            // Hammer the first bottle while the bottles are still entering: input is closed, nothing is selected.
            while (!Flow.IsReady)
            {
                Assert.IsTrue(Controller.IsBusy, "Gameplay input stays closed during the entrance.");
                Tap("bottle_01");
                Assert.IsNull(Selected, "A tap during the entrance is never accepted.");
                yield return null;
            }

            // The very first moment input opens, the tutorial is already observing.
            Assert.IsNotNull(Flow.Director.Guided, "The guided tutorial exists before input opens.");
            Assert.AreEqual(GuidedPhase.AwaitSelect, Flow.Director.Guided.Phase);
            Tap("bottle_01");
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected);
            Assert.AreEqual(GuidedPhase.AwaitDestination, Flow.Director.Guided.Phase, "The tutorial saw the fast pick-up.");

            Tap("bottle_02");
            yield return WaitWhileBusy();
            Assert.AreEqual(4, View("bottle_02").Bottle.Count, "The guided pour went through.");
            Assert.IsTrue(Flow.Director == null || Flow.Director.Guided.IsFinished);
        }

        [UnityTest]
        public IEnumerator Level1_FastTapInTheSameFrameInputOpens_IsRecognized()
        {
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return WaitUntil(() => Flow != null && Flow.LevelNumber == 1, "level 1");
            LevelFlow flow = Flow;
            bool tapped = false;
            void TapOnReady()
            {
                Tap("bottle_01"); // same call stack in which input opens
                tapped = true;
            }
            flow.Ready += TapOnReady;
            yield return WaitUntil(() => tapped, "input to open");
            flow.Ready -= TapOnReady;
            yield return WaitWhileBusy();
            Assert.AreEqual("bottle_01", Selected);
            Assert.AreEqual(GuidedPhase.AwaitDestination, flow.Director.Guided.Phase);
            Tap("bottle_02");
            yield return WaitWhileBusy();
            Assert.AreEqual(4, View("bottle_02").Bottle.Count, "No softlock: the destination tap works.");
        }

        // ------------------------------------------------------------ entrance

        [UnityTest]
        public IEnumerator Entrance_StartsOffScreenRight_BlocksInput_AndEndsExactlyOnTheLayout()
        {
            yield return EntranceCheck(1);
        }

        [UnityTest]
        public IEnumerator Entrance_KeepsSpecialBottlesAndBlockersTogether()
        {
            // Curtains (21), Locked Cabinets (31), Color Readers (51), Magazine (71), Pressure Button (91).
            foreach (int level in new[] { 21, 31, 51, 71, 91 })
                yield return EntranceCheck(level);
        }

        private IEnumerator EntranceCheck(int level)
        {
            Progress.SetCurrentLevel(level);
            var laidOut = new Dictionary<Transform, Vector3>();
            void Record(Scene scene, LoadSceneMode mode)
            {
                var bootstrapper = UnityEngine.Object.FindFirstObjectByType<LevelBootstrapper>();
                // Subscribed before LevelFlow (whose Start runs after sceneLoaded): sees the layout before the entrance moves it.
                bootstrapper.Built += () =>
                {
                    foreach (BottleView v in bootstrapper.BoardView.BottleViews)
                    {
                        laidOut[v.transform] = v.transform.position;
                        foreach (Transform child in v.GetComponentsInChildren<Transform>(true)) laidOut[child] = child.position;
                        for (int i = 0; i < v.Bottle.Count; i++)
                        {
                            Transform ball = bootstrapper.BoardView.GetBallView(v.Bottle.GetBall(i)).transform;
                            laidOut[ball] = ball.position;
                        }
                    }
                };
            }
            SceneManager.sceneLoaded += Record;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            SceneManager.sceneLoaded -= Record;
            yield return WaitUntil(() => Flow != null && Flow.LevelNumber == level, $"level {level}");
            Assert.Greater(laidOut.Count, 0);

            if (!Flow.IsReady)
            {
                BottleView first = Level.BoardView.BottleViews[0];
                Assert.Greater(first.transform.position.x, laidOut[first.transform].x, $"L{level}: bottles start to the right.");
                Assert.IsTrue(Controller.IsBusy, $"L{level}: input is blocked while entering.");
                Assert.IsFalse(Controller.CanUndo, $"L{level}: no undo during the entrance.");
            }
            float t = 0f;
            while (!Flow.IsReady && t < Timeout)
            {
                AssertBallsInTheirBottles(Level, $"L{level} entrance");
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Flow.IsReady, $"L{level} entrance");
            if (Overlay != null && Overlay.IsShowingIntro) Overlay.Dismiss(force: true);
            Assert.IsFalse(Controller.IsBusy, $"L{level}: input opens after the entrance.");

            foreach (KeyValuePair<Transform, Vector3> pair in laidOut)
            {
                if (pair.Key == null || !pair.Key.gameObject.activeInHierarchy) continue;
                Assert.Less(Vector3.Distance(pair.Key.position, pair.Value), 1e-4f, $"L{level}: {pair.Key.name} did not end on its laid-out position.");
            }
        }

        // ------------------------------------------------------------ onboarding boundary

        private const string OneMove = "{{\"schemaVersion\":1,\"id\":\"{0}\",\"bottles\":[" +
                                       "{{\"id\":\"a\",\"capacity\":4,\"position\":[0.3,0.5],\"balls\":[{{\"color\":\"red\"}},{{\"color\":\"red\"}},{{\"color\":\"red\"}}]}}," +
                                       "{{\"id\":\"b\",\"capacity\":4,\"position\":[0.7,0.5],\"balls\":[{{\"color\":\"red\"}}]}}]}}";

        private static TextAsset OneMoveLevel(int number) => new TextAsset(string.Format(OneMove, number)) { name = $"one_move_{number}" };

        [UnityTest]
        public IEnumerator Level8_LeadsStraightToLevel9()
        {
            LevelFlow.ProgressionOverrideForTests = CatalogWith(new Dictionary<int, TextAsset> { { 8, OneMoveLevel(8) } });
            Progress.SetCurrentLevel(8);
            yield return LoadGame();
            LevelFlow first = Flow;
            Tap("a");
            yield return WaitWhileBusy();
            Tap("b");
            yield return WaitUntil(() => Flow != null && Flow != first && Flow.LevelNumber == 9 && Flow.IsReady, "level 9");
            Assert.AreEqual(9, Progress.CurrentLevel);
            CollectionAssert.DoesNotContain(loadedScenes, "MainMenu");
        }

        [UnityTest]
        public IEnumerator Level10_UsesTheNormalWinFlow_AndNeverContinuesToLevel11()
        {
            LevelFlow.ProgressionOverrideForTests = CatalogWith(new Dictionary<int, TextAsset> { { 10, OneMoveLevel(10) } });
            Progress.SetCurrentLevel(10);
            yield return LoadGame();
            LevelFlow flow = Flow;
            Assert.IsFalse(flow.IsOnboardingLevel);
            Tap("a");
            yield return WaitWhileBusy();
            Tap("b");
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(flow, Flow, "No automatic level change after Level 10.");
            Assert.IsNull(flow.PendingScene);
            Assert.AreEqual("SampleScene", SceneManager.GetActiveScene().name);
            Assert.AreEqual(11, Progress.CurrentLevel, "Level 10 is saved as completed.");
        }

        // ------------------------------------------------------------ developer level selection

        [UnityTest]
        public IEnumerator DeveloperLevel_PlaysTheSelectedLevel_WithoutTouchingTheSave()
        {
            Progress.SetCurrentLevel(10); // saved progress (an existing level)
            DeveloperLevelOverride.Level = 51;
            DeveloperLevelOverride.ForceTutorialReplay = true;
            new TutorialProgress(store).MarkIntroSeen("color_reader"); // seen in the real save

            yield return LoadGame();
            Assert.AreEqual(51, Flow.LevelNumber);
            Assert.IsTrue(Flow.IsDeveloperLevel);
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingIntro, "the forced Color Reader introduction");
            Overlay.Dismiss(force: true);
            Assert.AreEqual(10, Progress.CurrentLevel, "Saved progress stays at 10.");

            DeveloperLevelOverride.ForceTutorialReplay = false;
            new TutorialProgress(store).ResetIntro("color_reader");
            yield return LoadGame();
            yield return WaitUntil(() => Overlay != null && Overlay.IsShowingIntro, "the introduction (unseen in the save)");
            Overlay.Dismiss(force: true);
            Assert.IsFalse(Tutorials.IsIntroSeen("color_reader"), "A test run never writes tutorial flags.");

            DeveloperLevelOverride.Clear();
            yield return LoadGame();
            Assert.AreEqual(10, Flow.LevelNumber, "Back to normal progression where the save left off.");
            Assert.IsFalse(Flow.IsDeveloperLevel);
        }

        // ------------------------------------------------------------ 17: missing levels

        [UnityTest]
        public IEnumerator MissingLevel_IsNotLoaded_OrSubstituted_AndProgressStays()
        {
            LevelFlow.LoadScenes = false;
            int missing = shipped.Catalog.HighestNumber + 1; // e.g. 101
            Progress.SetCurrentLevel(missing);
            LogAssert.Expect(LogType.Error, new Regex($@"Level {missing} can.t be loaded: .*sp_level_{missing:000}\.json is not in the level catalog"));
            yield return LoadGame();

            Assert.IsTrue(Flow.LevelMissing);
            Assert.IsNull(Level.Session, "No level (and no stand-in level) was built.");
            Assert.AreEqual("MainMenu", Flow.PendingScene);
            Assert.AreEqual(missing - 1, Progress.HighestCompletedLevel);
            Assert.AreEqual(missing, Progress.CurrentLevel);
        }

        // ------------------------------------------------------------ 18: every shipped level still plays

        [UnityTest]
        public IEnumerator EveryCatalogLevel_LoadsThroughProgression()
        {
            yield return LoadShippedSettings();
            foreach (LevelCatalog.Entry entry in shipped.Catalog.Entries.ToList())
            {
                Progress.SetCurrentLevel(entry.number);
                yield return LoadGame();
                Assert.AreEqual(entry.number, Flow.LevelNumber);
                Assert.IsNotNull(Level.Session, $"Level {entry.number} failed to build.");
                Assert.AreEqual(GameSessionState.Playing, Level.Session.State, $"Level {entry.number}");
                if (Overlay != null && Overlay.IsShowingIntro) Overlay.Dismiss(force: true);
            }
        }
    }
}
