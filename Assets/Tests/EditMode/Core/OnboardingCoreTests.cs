using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Engine-free rules of progression, onboarding, tutorial flags, guided moves, destination hints and spotlights.</summary>
    public class OnboardingCoreTests
    {
        private const int LastOnboarding = 9;
        private static readonly HashSet<int> Existing = new HashSet<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 21, 31, 51, 71, 91 };
        private static bool Exists(int n) => Existing.Contains(n);

        // ------------------------------------------------------------ progression

        [Test]
        public void NewPlayer_StartsAtLevel1()
        {
            var progress = new LevelProgress(new MemoryKeyValueStore());
            Assert.IsTrue(progress.IsNewPlayer);
            Assert.AreEqual(1, progress.CurrentLevel);
            Assert.AreEqual(0, progress.HighestCompletedLevel);
        }

        [Test]
        public void Completion_UnlocksNextLevel_AndIsSavedImmediately()
        {
            var store = new MemoryKeyValueStore();
            var progress = new LevelProgress(store);

            Assert.IsTrue(progress.RecordCompletion(1));
            Assert.AreEqual(2, progress.CurrentLevel);
            Assert.IsTrue(progress.IsCompleted(1));
            Assert.GreaterOrEqual(store.SaveCount, 1, "Completion must be flushed at once (app kill right after the win).");
            Assert.AreEqual(2, new LevelProgress(store).CurrentLevel, "A relaunch reads the same progress.");
        }

        [Test]
        public void Progress_NeverSkipsOrLosesLevels()
        {
            var progress = new LevelProgress(new MemoryKeyValueStore());
            Assert.IsFalse(progress.RecordCompletion(3), "A level beyond the current one can't be completed.");
            Assert.AreEqual(1, progress.CurrentLevel);

            progress.RecordCompletion(1);
            progress.RecordCompletion(2);
            Assert.IsFalse(progress.RecordCompletion(1), "Replaying an earlier level changes nothing.");
            Assert.AreEqual(3, progress.CurrentLevel, "Completed levels are never lost.");
        }

        [Test]
        public void Levels1To9_AreConsecutive_ThenMainMenu()
        {
            var progress = new LevelProgress(new MemoryKeyValueStore());
            var order = new List<int>();
            WinContinuation last = WinContinuation.ShowResultScreen;
            for (int guard = 0; guard < 20; guard++)
            {
                int level = progress.CurrentLevel;
                order.Add(level);
                Assert.IsTrue(progress.RecordCompletion(level));
                last = OnboardingRules.AfterWin(level, LastOnboarding, Exists);
                if (last != WinContinuation.AutoAdvanceToNextLevel) break;
            }

            CollectionAssert.AreEqual(Enumerable.Range(1, 9).ToList(), order);
            Assert.AreEqual(WinContinuation.ReturnToMainMenu, last, "Level 9 leaves the onboarding for the main menu.");
            Assert.AreEqual(10, progress.CurrentLevel);
        }

        [Test]
        public void OnboardingIsExactlyLevels1To9()
        {
            Assert.AreEqual(9, OnboardingRules.LastOnboardingLevel);
            int last = OnboardingRules.LastOnboardingLevel;
            Assert.AreEqual(WinContinuation.AutoAdvanceToNextLevel, OnboardingRules.AfterWin(8, last, Exists), "8 -> 9");
            Assert.AreEqual(WinContinuation.ReturnToMainMenu, OnboardingRules.AfterWin(9, last, Exists), "9 -> menu (never 10)");
            Assert.AreEqual(WinContinuation.ShowResultScreen, OnboardingRules.AfterWin(10, last, Exists), "10 never continues to 11");
            Assert.IsTrue(OnboardingRules.ShouldStartInGame(9, last, Exists), "Level 9 not yet won: resume it on launch.");
            Assert.IsFalse(OnboardingRules.ShouldStartInGame(10, last, Exists), "Level 9 won: launch shows the menu.");
        }

        [Test]
        public void OverlayStore_ReadsTheSave_ButNeverWritesIt()
        {
            var save = new MemoryKeyValueStore();
            save.SetInt("BallSort.Tutorial.Intro.curtain", 1);
            var overlay = new OverlayKeyValueStore(save);
            var tutorials = new TutorialProgress(overlay);
            Assert.IsTrue(tutorials.IsIntroSeen("curtain"), "Reads the real flags.");
            tutorials.MarkIntroSeen("color_reader");
            tutorials.ResetIntro("curtain");
            Assert.IsTrue(tutorials.IsIntroSeen("color_reader"));
            Assert.IsFalse(tutorials.IsIntroSeen("curtain"));
            Assert.IsFalse(save.HasKey("BallSort.Tutorial.Intro.color_reader"), "Writes stay in memory.");
            Assert.AreEqual(1, save.GetInt("BallSort.Tutorial.Intro.curtain", 0), "Deletes stay in memory.");
        }

        [Test]
        public void AfterOnboarding_TheNormalWinScreenIsKept()
        {
            Assert.AreEqual(WinContinuation.ShowResultScreen, OnboardingRules.AfterWin(10, LastOnboarding, Exists));
            Assert.AreEqual(WinContinuation.ShowResultScreen, OnboardingRules.AfterWin(31, LastOnboarding, Exists));
        }

        [Test]
        public void MissingNextOnboardingLevel_IsNeverSubstituted()
        {
            var withHole = new HashSet<int> { 1, 2, 4 };
            Assert.AreEqual(WinContinuation.ReturnToMainMenu, OnboardingRules.AfterWin(2, LastOnboarding, withHole.Contains),
                "Level 3 is missing: no auto-advance (and never into level 4).");
            Assert.IsFalse(OnboardingRules.ShouldStartInGame(3, LastOnboarding, withHole.Contains));
        }

        [Test]
        public void Launch_SkipsMenuOnlyDuringOnboarding()
        {
            Assert.IsTrue(OnboardingRules.ShouldStartInGame(1, LastOnboarding, Exists), "New player: straight into Level 1.");
            Assert.IsTrue(OnboardingRules.ShouldStartInGame(6, LastOnboarding, Exists), "Returning onboarding player resumes.");
            Assert.IsFalse(OnboardingRules.ShouldStartInGame(10, LastOnboarding, Exists), "After Level 9 the menu shows.");
        }

        [Test]
        public void DeveloperLevelTools_OnlyTouchProgression()
        {
            var store = new MemoryKeyValueStore();
            store.SetInt("BallSort.Audio.MusicOn", 0);
            store.SetInt("Coins", 3000);
            var tutorials = new TutorialProgress(store);
            tutorials.MarkIntroSeen("curtain");
            tutorials.MarkBasicLevelDone(1);
            var progress = new LevelProgress(store);

            progress.SetCurrentLevel(21);
            Assert.AreEqual(21, progress.CurrentLevel);
            progress.ResetToFirstLevel();
            Assert.AreEqual(1, progress.CurrentLevel);

            Assert.IsTrue(tutorials.IsIntroSeen("curtain"));
            Assert.IsTrue(tutorials.IsBasicLevelDone(1));
            Assert.AreEqual(0, store.GetInt("BallSort.Audio.MusicOn", 1));
            Assert.AreEqual(3000, store.GetInt("Coins", 0));
        }

        // ------------------------------------------------------------ tutorial flags

        [Test]
        public void IntroFlags_AreSetOnlyExplicitly_AndPersist()
        {
            var store = new MemoryKeyValueStore();
            var tutorials = new TutorialProgress(store);
            Assert.IsFalse(tutorials.IsIntroSeen("mystery_ball"));

            tutorials.MarkIntroSeen("mystery_ball");
            Assert.IsTrue(new TutorialProgress(store).IsIntroSeen("mystery_ball"));
            Assert.IsFalse(tutorials.IsIntroSeen("curtain"));
            Assert.AreEqual(0, new LevelProgress(store).HighestCompletedLevel, "Tutorial flags never count as level progress.");
        }

        [Test]
        public void TutorialResets_AreSelective_AndKeepUnrelatedData()
        {
            var store = new MemoryKeyValueStore();
            store.SetInt("BallSort.Audio.SfxOn", 0);
            store.SetInt("Lives", 5);
            new LevelProgress(store).SetCurrentLevel(8);
            var tutorials = new TutorialProgress(store);
            tutorials.MarkBasicLevelDone(1);
            tutorials.MarkBasicLevelDone(2);
            tutorials.MarkIntroSeen("mystery_ball");
            tutorials.MarkIntroSeen("curtain");

            tutorials.ResetIntro("curtain");
            Assert.IsFalse(tutorials.IsIntroSeen("curtain"));
            Assert.IsTrue(tutorials.IsIntroSeen("mystery_ball"), "Resetting one introduction leaves the others.");

            tutorials.ResetBasic(new[] { 1, 2, 3, 4 });
            Assert.IsFalse(tutorials.IsBasicLevelDone(1));
            Assert.IsTrue(tutorials.IsIntroSeen("mystery_ball"), "Basic reset leaves introductions.");

            tutorials.ResetIntros(new[] { "mystery_ball", "curtain" });
            Assert.IsFalse(tutorials.IsIntroSeen("mystery_ball"));

            Assert.AreEqual(8, new LevelProgress(store).CurrentLevel, "Tutorial resets never change level progress.");
            Assert.AreEqual(0, store.GetInt("BallSort.Audio.SfxOn", 1));
            Assert.AreEqual(5, store.GetInt("Lives", 0));
            Assert.IsTrue(store.Values.Keys.Where(k => k.StartsWith("BallSort.Tutorial.")).All(k => store.GetInt(k, 0) == 0));
        }

        // ------------------------------------------------------------ guided moves

        private static GuidedTutorial Guide() =>
            new GuidedTutorial(new[] { new GuidedMoveStep("a", "b"), new GuidedMoveStep("c", "b") });

        [Test]
        public void GuidedStep_AcceptsOnlyTheRequiredPickUp()
        {
            GuidedTutorial guide = Guide();
            Assert.AreEqual(GuidedPhase.AwaitSelect, guide.Phase);
            Assert.IsTrue(guide.AllowsTap(null, "a"));
            Assert.IsFalse(guide.AllowsTap(null, "b"), "Another bottle can't be picked up.");
            Assert.IsFalse(guide.AllowsTap(null, "c"));
            Assert.IsFalse(guide.AllowsTap(null, null), "Empty space does nothing.");
        }

        [Test]
        public void GuidedStep_AcceptsOnlyTheRequiredDestination()
        {
            GuidedTutorial guide = Guide();
            guide.OnSelectionChanged("a");
            Assert.AreEqual(GuidedPhase.AwaitDestination, guide.Phase);
            Assert.IsTrue(guide.AllowsTap("a", "b"));
            Assert.IsFalse(guide.AllowsTap("a", "c"), "A different (even legal) destination can't bypass the step.");
            Assert.IsFalse(guide.AllowsTap("a", "a"), "Cancelling by tapping the source is ignored.");
            Assert.IsFalse(guide.AllowsTap("a", null), "Cancelling by tapping empty space is ignored.");
        }

        [Test]
        public void GuidedStep_CompletesOnlyWhenItsMoveHasLanded()
        {
            GuidedTutorial guide = Guide();
            guide.OnSelectionChanged("a");
            Assert.IsFalse(guide.OnTransferCompleted("a", "b"), "Nothing landed before the move started.");
            Assert.IsTrue(guide.OnTransferStarted("a", "b"));
            Assert.AreEqual(GuidedPhase.AwaitLanding, guide.Phase);
            Assert.IsFalse(guide.AllowsTap(null, "c"), "No taps while the balls are flying.");
            guide.OnSelectionChanged(null); // the controller clears the selection after starting the move
            Assert.AreEqual(GuidedPhase.AwaitLanding, guide.Phase);

            Assert.IsFalse(guide.OnTransferCompleted("c", "b"), "A different move never completes the step.");
            Assert.IsTrue(guide.OnTransferCompleted("a", "b"));
            Assert.AreEqual(1, guide.StepIndex);
            Assert.AreEqual(GuidedPhase.AwaitSelect, guide.Phase);
        }

        [Test]
        public void ExistingSelection_IsSynchronized_NeverADeadEnd()
        {
            // Fast-tap softlock: the source got selected before the tutorial observed it.
            GuidedTutorial guide = Guide();
            Assert.IsTrue(guide.AllowsTap("a", "b"), "Even out of sync, the step's own move is allowed.");
            Assert.IsTrue(guide.Synchronize("a"));
            Assert.AreEqual(GuidedPhase.AwaitDestination, guide.Phase);
            Assert.IsTrue(guide.AllowsTap("a", "b"));

            // An unrelated selection can always be put back, then the step continues.
            GuidedTutorial other = Guide();
            Assert.IsFalse(other.Synchronize("c"));
            Assert.IsTrue(other.AllowsTap("c", "c"), "Tapping the selected bottle drops it.");
            Assert.IsTrue(other.AllowsTap("c", null), "Tapping empty space drops it.");
            Assert.IsFalse(other.AllowsTap("c", "b"), "But it can't be poured elsewhere.");
        }

        [Test]
        public void OutOfSyncMove_StillCompletesTheStep()
        {
            GuidedTutorial guide = Guide(); // never saw the selection
            Assert.IsTrue(guide.OnTransferStarted("a", "b"));
            Assert.IsTrue(guide.OnTransferCompleted("a", "b"));
            Assert.AreEqual(1, guide.StepIndex);
        }

        [Test]
        public void ProgressChanges_AreAnnounced()
        {
            int calls = 0;
            void Count() => calls++;
            LevelProgress.Changed += Count;
            try
            {
                var progress = new LevelProgress(new MemoryKeyValueStore());
                progress.RecordCompletion(1);
                progress.RecordCompletion(5); // refused: no event
                progress.SetCurrentLevel(10);
                progress.ResetToFirstLevel();
            }
            finally
            {
                LevelProgress.Changed -= Count;
            }
            Assert.AreEqual(3, calls);
        }

        [Test]
        public void GuidedSteps_FinishThenAllowEverything()
        {
            GuidedTutorial guide = Guide();
            foreach (GuidedMoveStep step in guide.Steps.ToList())
            {
                guide.OnSelectionChanged(step.SourceId);
                guide.OnTransferStarted(step.SourceId, step.DestinationId);
                guide.OnTransferCompleted(step.SourceId, step.DestinationId);
            }
            Assert.IsTrue(guide.IsFinished);
            Assert.IsTrue(guide.AllowsTap(null, "x"));
            Assert.IsTrue(guide.AllowsTap("x", null));
        }

        [Test]
        public void DroppedSelection_ReturnsToPickUp_AndRestartGoesBackToTheFirstStep()
        {
            GuidedTutorial guide = Guide();
            guide.OnSelectionChanged("a");
            guide.OnSelectionChanged(null);
            Assert.AreEqual(GuidedPhase.AwaitSelect, guide.Phase);

            guide.OnSelectionChanged("a");
            guide.OnTransferStarted("a", "b");
            guide.OnTransferCompleted("a", "b");
            guide.Restart();
            Assert.AreEqual(0, guide.StepIndex);
            Assert.AreEqual(GuidedPhase.AwaitSelect, guide.Phase);

            guide.Abandon();
            Assert.IsTrue(guide.AllowsTap(null, "z"), "An abandoned guide never restricts input.");
        }

        // ------------------------------------------------------------ destination hints

        private static GameSession Session(LevelData level, LevelValidationContext context)
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, context));
            Board board = BoardFactory.Create(level);
            return new GameSession(board, BoardFactory.CreateTransferRule(level, board));
        }

        private static Bottle B(GameSession session, string id)
        {
            Assert.IsTrue(session.Board.TryGetBottle(id, out Bottle bottle), id);
            return bottle;
        }

        [Test]
        public void Hints_FollowTheRealRules_NotPositions()
        {
            // Level 2's layout: top red pair on the left; yellow middle; red pair right.
            GameSession session = Session(TestLevels.Level(
                TestLevels.Bottle("left", 4, 0.25f, 0.5f, "blue", "blue", "red", "red"),
                TestLevels.Bottle("middle", 4, 0.5f, 0.5f, "blue", "blue"),
                TestLevels.Bottle("right", 4, 0.75f, 0.5f, "red", "red"),
                TestLevels.Bottle("full", 4, 1f, 0.5f, "red", "red", "red", "red"),
                TestLevels.Bottle("empty", 4, 0f, 0.5f)), TestLevels.Context);

            Dictionary<string, DestinationHint> hints = DestinationHints.Evaluate(session, B(session, "left")).ToDictionary(h => h.Bottle.Id);

            Assert.IsFalse(hints.ContainsKey("left"), "The source gets no mark.");
            Assert.IsTrue(hints["right"].IsLegal, "Same top color with room.");
            Assert.IsTrue(hints["empty"].IsLegal, "An empty tube accepts any color.");
            Assert.IsFalse(hints["middle"].IsLegal);
            Assert.AreEqual(TransferResult.ColorMismatch, hints["middle"].Result);
            Assert.IsFalse(hints["full"].IsLegal, "No room (completed / full).");
        }

        [Test]
        public void Hints_RespectSpecialBottles()
        {
            GameSession session = Session(TestLevels.Level(
                TestLevels.Bottle("source", 4, 0f, 0.5f, "red"),
                TestLevels.Reader("blueReader", "blue", 0.5f, 0.5f),
                TestLevels.Reader("redReader", "red", 1f, 0.5f)), TestLevels.ReaderContext);

            Dictionary<string, DestinationHint> hints = DestinationHints.Evaluate(session, B(session, "source")).ToDictionary(h => h.Bottle.Id);
            Assert.IsFalse(hints["blueReader"].IsLegal);
            Assert.AreEqual(TransferResult.ColorReaderMismatch, hints["blueReader"].Result);
            Assert.IsTrue(hints["redReader"].IsLegal);
        }

        [Test]
        public void Hints_MatchWhatTheMoveWouldReallyDo()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("a", 4, 0f, 0.5f, "red", "blue"),
                TestLevels.Bottle("b", 4, 0.3f, 0.5f, "blue"),
                TestLevels.Bottle("c", 4, 0.6f, 0.5f, "red"),
                TestLevels.Bottle("d", 2, 1f, 0.5f, "green", "blue"));
            GameSession preview = Session(level, TestLevels.Context);
            foreach (DestinationHint hint in DestinationHints.Evaluate(preview, B(preview, "a")))
            {
                GameSession real = Session(level, TestLevels.Context); // fresh board for each attempt
                MoveResult result = real.Execute(B(real, "a"), B(real, hint.Bottle.Id));
                Assert.AreEqual(result.Succeeded, hint.IsLegal, $"Hint for '{hint.Bottle.Id}' disagrees with the move itself.");
            }
        }

        // ------------------------------------------------------------ spotlight geometry

        [Test]
        public void Spotlight_ClearInside_DimOutside_ResidualForInvalid()
        {
            var holes = new List<SpotlightHole>
            {
                SpotlightHole.FromMinMax(100f, 100f, 200f, 300f, 20f),
                SpotlightHole.FromMinMax(400f, 100f, 500f, 300f, 20f, 0.45f)
            };
            Assert.IsTrue(SpotlightShape.Contains(holes, 150f, 200f));
            Assert.IsFalse(SpotlightShape.Contains(holes, 300f, 200f));
            Assert.IsFalse(SpotlightShape.Contains(holes, 101f, 101f), "Rounded corner is outside.");

            SpotlightShape.Shade(holes, 150f, 200f, 10f, 0f, out float clear, out _);
            SpotlightShape.Shade(holes, 450f, 200f, 10f, 0f, out float residual, out _);
            SpotlightShape.Shade(holes, 300f, 200f, 10f, 0f, out float dim, out _);
            Assert.AreEqual(0f, clear, 1e-4f);
            Assert.AreEqual(0.45f, residual, 1e-4f);
            Assert.AreEqual(1f, dim, 1e-4f);
        }
    }
}
