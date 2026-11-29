using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Game-scene side of level progression and onboarding.
    ///
    /// Before <see cref="LevelBootstrapper"/> starts, it picks the player's current level (first level not yet completed)
    /// from the <see cref="LevelCatalog"/> and hands its JSON to the bootstrapper. When the session reports
    /// <see cref="GameSessionState.Won"/> (the existing win detection: last ball landed, last lid settled) it records the
    /// completion. On onboarding levels (1..N) it then replaces the interactive win screen: once the existing celebration
    /// has played, the next level loads (or, after the last onboarding level, the main menu). From then on the normal
    /// win screen and main menu flow apply. Tutorials for the level are run by a <see cref="TutorialDirector"/>.
    ///
    /// A level supplied from elsewhere (Tools ▸ Play Level, tests overriding the level) is played as-is: no progression,
    /// no tutorials. A missing level file is never replaced by another level: the bootstrapper is not started, the error
    /// is logged and the player is returned to the main menu with progress unchanged.
    /// </summary>
    [DefaultExecutionOrder(-50)] // before LevelBootstrapper.Start
    [DisallowMultipleComponent]
    public sealed class LevelFlow : MonoBehaviour
    {
        [SerializeField] private LevelBootstrapper bootstrapper;
        [SerializeField] private GameSessionController sessionController;
        [SerializeField] private ProgressionSettings progression;
        [Tooltip("Basic tutorial and blocker introductions. Empty = no tutorials.")]
        [SerializeField] private TutorialSettings tutorials;
        [Tooltip("Bottle entrance (every level) and onboarding carousel exit. Empty = bottles appear in place.")]
        [SerializeField] private LevelTransitionSettings transitions;
        [Tooltip("In-game settings menu Exit button: opens the confirmation panel (or, without one, leaves at once). " +
                 "Wired here in code, so its OnClick list stays empty.")]
        [SerializeField] private Button exitButton;
        [Tooltip("\"Are You Sure?\" panel. Its Quit runs the exit (one life, iris to the main menu); its X just closes it.")]
        [SerializeField] private ExitConfirmPanel exitConfirm;

        private LevelProgress progress;
        private TutorialProgress tutorialProgress;
        private TutorialDirector director;
        private TutorialOverlayView overlay;
        private GameSession session;
        private WinContinuation continuation = WinContinuation.ShowResultScreen;
        private bool leaving;
        private bool exitRequested;
        private BoardSlideAnimator slide;
        private Action releaseInput;

        // Tests: replace the scene's assets (null = use the serialized ones).
        internal static ProgressionSettings ProgressionOverrideForTests;
        internal static TutorialSettings TutorialsOverrideForTests;

        /// <summary>The progression level being played; 0 when the level came from elsewhere (free play).</summary>
        public int LevelNumber { get; private set; }

        public bool IsOnboardingLevel => LevelNumber > 0 && OnboardingRules.IsOnboardingLevel(LevelNumber, Progression.LastOnboardingLevel);

        /// <summary>Playing a level chosen with the developer Level Selector: nothing is saved.</summary>
        public bool IsDeveloperLevel { get; private set; }

        /// <summary>A missing level file stopped this scene (nothing was loaded).</summary>
        public bool LevelMissing { get; private set; }

        /// <summary>The scene this flow decided to load next (tests, logs); null until it leaves.</summary>
        public string PendingScene { get; private set; }

        /// <summary>The bottles have entered and gameplay (and the level's tutorial) is live.</summary>
        public bool IsReady { get; private set; }

        /// <summary>The onboarding carousel is sliding this level out.</summary>
        public bool IsExiting { get; private set; }

        /// <summary>The player left the level with the settings menu Exit button.</summary>
        public bool ExitedToMenu => exitRequested;

        /// <summary>Raised once when <see cref="IsReady"/> becomes true.</summary>
        public event Action Ready;

        internal TutorialDirector Director => director;
        internal ProgressionSettings SerializedProgression => progression;
        internal ProgressionSettings Progression => ProgressionOverrideForTests != null ? ProgressionOverrideForTests : progression;
        internal TutorialSettings Tutorials => TutorialsOverrideForTests != null ? TutorialsOverrideForTests : tutorials;
        internal LevelTransitionSettings Transitions => transitions;
        internal Button ExitButton => exitButton;
        internal ExitConfirmPanel ExitConfirm => exitConfirm;

        /// <summary>Tests: whether continuing should actually load scenes.</summary>
        internal static bool LoadScenes = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ProgressionOverrideForTests = null;
            TutorialsOverrideForTests = null;
            LoadScenes = true;
        }

        private void Awake()
        {
            if (exitButton != null) exitButton.onClick.AddListener(RequestExit);
            if (exitConfirm != null) exitConfirm.QuitConfirmed += ExitToMainMenu;
        }

        private void Start()
        {
            ProgressionSettings settings = Progression;
            if (bootstrapper == null || settings == null || settings.Catalog == null)
            {
                Debug.LogWarning($"{name}: no bootstrapper or progression settings / level catalog assigned; the scene's own level is played " +
                                 "without progression. Run Tools ▸ Ball Sort ▸ Set Up Onboarding.", this);
                IsReady = true;
                return;
            }
            // A test or tool chose the level: played as-is (no progression, entrance or tutorials).
            if (bootstrapper.IsLevelOverridden)
            {
                IsReady = true;
                return;
            }
#if UNITY_EDITOR
            if (LevelBootstrapper.HasEditorLevelOverride) // Tools ▸ Ball Sort ▸ Play Level
            {
                IsReady = true;
                return;
            }
#endif

            // Developer level selection (editor only): plays the chosen level without touching the save. Every write
            // (coins, lives, boosters) stays in memory for the session; tutorial flags are read but never written, or
            // ignored entirely when a replay is forced.
            IsDeveloperLevel = DeveloperLevelOverride.IsActive;
            if (IsDeveloperLevel) GameSaveStore.BeginDeveloperSession();
            else GameSaveStore.EndDeveloperSession();
            IKeyValueStore store = GameSaveStore.Current;
            progress = new LevelProgress(store);

            IKeyValueStore tutorialStore = !IsDeveloperLevel ? store
                : DeveloperLevelOverride.ForceTutorialReplay ? new MemoryKeyValueStore()
                : new OverlayKeyValueStore(store);
            tutorialProgress = new TutorialProgress(tutorialStore);

            int current = IsDeveloperLevel ? DeveloperLevelOverride.Level : progress.CurrentLevel;
            if (!settings.Catalog.TryGet(current, out TextAsset json))
            {
                LevelMissing = true;
                bootstrapper.enabled = false; // never fall back to the scene's serialized level
                Debug.LogError($"Level {current} can't be loaded: {settings.Catalog.DescribeMissing(current)} " +
                               $"Progress stays at level {progress.HighestCompletedLevel} completed; returning to the main menu.", this);
                Leave(settings.MainMenuScene, useIris: true);
                return;
            }

            LevelNumber = current;
            continuation = OnboardingRules.AfterWin(current, settings.LastOnboardingLevel, settings.LevelExists);
            bootstrapper.OverrideLevel(json);
            bootstrapper.Built += HandleBuilt;
        }

        private void HandleBuilt()
        {
            bootstrapper.Built -= HandleBuilt;
            session = bootstrapper.Session;
            session.ResultReady += HandleResult;

            // Onboarding: no confetti, no win screen; the carousel (or the iris to the menu) follows the win directly.
            if (continuation != WinContinuation.ShowResultScreen && sessionController != null)
                sessionController.SetWinContinuation(ContinueAfterWin, celebrate: false);

            // Economy: boosters are paid from the inventory (or coins); a lost attempt costs a life when restarted.
            if (sessionController != null)
            {
                sessionController.EnableEconomy();
                sessionController.SetRestartGate(GateRestart);
                sessionController.ContinuedAfterLoss += HandleContinued;
                sessionController.GiveUpRequested += ExitToMainMenu; // Out of Moves X: the same exit (one life, iris)
            }
            bootstrapper.Controller.TransferStarted += HandleMoveAfterLoss;

            TutorialSettings content = Tutorials;
            if (content != null)
                director = new TutorialDirector(bootstrapper, LevelNumber, content, tutorialProgress, CreateOverlay);
            StartEntrance();
            Debug.Log($"Level flow: playing level {LevelNumber}{(IsOnboardingLevel ? " (onboarding)" : string.Empty)}; after a win: {continuation}.");
        }

        // ------------------------------------------------------------ entrance

        // The bottles slide in as an exclusive animation of the transfer controller, so no tap, undo or booster can act
        // until they have arrived. Built runs before the first frame, so they are off screen from the start.
        private void StartEntrance()
        {
            TransferController controller = bootstrapper.Controller;
            if (transitions == null || controller == null || !controller.TryRunExclusive(PlayEntrance)) FinishEntrance();
        }

        private void PlayEntrance(Action release)
        {
            releaseInput = release;
            slide = BoardSlideAnimator.ForBoard(session.Board, bootstrapper.BoardView);
            slide.PrepareEntrance(transitions.EntranceDirection, ScreenWorldWidth * transitions.EntranceOffset);
            // Coming from another scene: slide in once the iris has opened, so the whole entrance is seen.
            SceneTransition.WhenRevealed(() =>
            {
                if (this == null || leaving) return;
                slide.PlayEntrance(transitions.EntranceDuration, transitions.EntranceStagger, transitions.EntranceEase,
                                   transitions.EntranceOvershoot, FinishEntrance);
            });
        }

        // The tutorial starts observing before input opens, in the same call: there is no frame in which a tap can reach
        // gameplay without the tutorial (the cause of the Level 1 fast-tap softlock).
        private void FinishEntrance()
        {
            if (IsReady) return;
            IsReady = true;
            slide = null; // its recorded positions describe the level start only
            if (director != null && director.HasWork && !leaving) director.Begin();
            Action release = releaseInput;
            releaseInput = null;
            release?.Invoke();
            Ready?.Invoke();
        }

        private float ScreenWorldWidth
        {
            get
            {
                Camera camera = bootstrapper.FitCamera != null ? bootstrapper.FitCamera : Camera.main;
                return camera != null ? camera.orthographicSize * 2f * camera.aspect : 12f;
            }
        }

        private TutorialOverlayView CreateOverlay()
        {
            if (overlay == null)
            {
                overlay = TutorialOverlayView.Create(Tutorials);
                overlay.transform.SetParent(transform, false);
            }
            return overlay;
        }

        // ------------------------------------------------------------ lives

        private bool lossPending;

        // A move after reaching No Available Moves (Extra Bottle continued the attempt): not a loss any more.
        private void HandleMoveAfterLoss(Bottle source, Bottle destination) => lossPending = false;

        // Continue after a loss resumes the attempt: the loss is withdrawn at once, so continuing never costs a life
        // (and a restart right after it is an ordinary, free restart).
        private void HandleContinued() => lossPending = false;

        /// <summary>
        /// Restarting after the attempt ran out of moves is a lost level: one life is used (never on onboarding levels or
        /// developer tests). With no life left the restart is cancelled and the player returns to the main menu, where
        /// the out-of-lives message explains the wait. Any other restart is free.
        /// </summary>
        private bool GateRestart()
        {
            if (!lossPending) return true;
            lossPending = false;
            if (IsDeveloperLevel || !Economy.LivesApplyTo(LevelNumber)) return true;
            PlayerEconomy economy = Economy.Current;
            economy.LoseLife();
            Debug.Log($"Level flow: level {LevelNumber} lost; {economy.Lives}/{economy.MaxLives} lives left.");
            if (economy.Lives > 0) return true;
            Leave(Progression.MainMenuScene, useIris: true);
            return false;
        }

        /// <summary>
        /// Settings menu Exit: asks first. Nothing is charged and nothing changes until the panel's Quit (which calls
        /// <see cref="ExitToMainMenu"/>); its X closes it with no consequence. Without a panel, leaves at once.
        /// </summary>
        public void RequestExit()
        {
            if (exitRequested || leaving || IsExiting) return;
            if (exitConfirm != null) exitConfirm.Show();
            else ExitToMainMenu();
        }

        /// <summary>
        /// Quit (confirmed exit): back to the main menu through the iris (no loading screen). Leaving is a lost level: one
        /// life is used, under the same rules as a restart after No Available Moves (never on onboarding levels, developer
        /// tests, free play, or a level already won; never below zero; the refill timer keeps running). Progress and coins
        /// are untouched, so the same level is played next. Only the first call counts: repeated taps do nothing.
        /// </summary>
        public void ExitToMainMenu()
        {
            if (exitRequested || leaving || IsExiting) return;
            exitRequested = true;
            if (exitButton != null) exitButton.interactable = false;

            bool won = session != null && session.State == GameSessionState.Won;
            lossPending = false; // the exit is the loss: never charged a second time by a restart
            if (LevelNumber > 0 && !won && !IsDeveloperLevel && Economy.LivesApplyTo(LevelNumber))
            {
                PlayerEconomy economy = Economy.Current;
                economy.LoseLife();
                Debug.Log($"Level flow: left level {LevelNumber} from the settings menu; counted as a loss, " +
                          $"{economy.Lives}/{economy.MaxLives} lives left.");
            }
            ProgressionSettings settings = Progression;
            Leave(settings != null ? settings.MainMenuScene : "MainMenu", useIris: true);
        }

        private void HandleResult(GameSessionState state)
        {
            if (state == GameSessionState.NoAvailableMoves) lossPending = true;
            if (state != GameSessionState.Won || LevelNumber <= 0) return;
            if (IsDeveloperLevel)
            {
                // Test run: the save is untouched; the selection moves on like progression would. The reward is paid into
                // the developer session (memory only, never the real save) so the win panel shows what a player earns.
                int testReward = Economy.Current.GrantLevelReward(LevelNumber);
                if (sessionController != null) sessionController.SetWinReward(testReward);
#if UNITY_EDITOR
                DeveloperLevelOverride.Level = LevelNumber + 1; // the override exists in the editor only (read-only 0 in builds)
#endif
                Debug.Log($"Level flow: developer level {LevelNumber} won (not saved); selection is now level {LevelNumber + 1}.");
                if (continuation != WinContinuation.ShowResultScreen && sessionController == null) ContinueAfterWin();
                return;
            }
            bool advanced = progress.RecordCompletion(LevelNumber);
            // First clear only: the reward key guards against repeated callbacks, replays and restarts too.
            int reward = advanced ? Economy.Current.GrantLevelReward(LevelNumber) : 0;
            if (sessionController != null) sessionController.SetWinReward(reward); // the panel shows exactly what was paid
            if (reward > 0) Debug.Log($"Level flow: +{reward} coins for level {LevelNumber} ({Economy.Difficulty.Resolve(LevelNumber)}).");
            Debug.Log(advanced
                ? $"Level flow: level {LevelNumber} completed and saved; current level is now {progress.CurrentLevel}."
                : $"Level flow: level {LevelNumber} won again; progression unchanged (current level {progress.CurrentLevel}).");

            // Without a session controller there is no celebration to wait for.
            if (continuation != WinContinuation.ShowResultScreen && sessionController == null) ContinueAfterWin();
        }

        private void ContinueAfterWin()
        {
            ProgressionSettings settings = Progression;
            switch (continuation)
            {
                case WinContinuation.AutoAdvanceToNextLevel:
                    PlayExitThen(() => Leave(settings.GameScene, useIris: false)); // the reloaded scene slides the next level in
                    break;
                case WinContinuation.ReturnToMainMenu:
                    Leave(settings.MainMenuScene, useIris: true);
                    break;
            }
        }

        // Carousel: the solved board slides out (after a short hold); only then is the level replaced.
        private void PlayExitThen(Action next)
        {
            if (IsExiting || leaving) return;
            if (transitions == null)
            {
                next();
                return;
            }
            IsExiting = true;
            director?.Dispose();
            // A fresh grouping of what is on screen right now: each bottle with the balls it holds now, at their current
            // positions. The entrance animator is never reused or reset here (its snapshot is the level's start).
            slide = BoardSlideAnimator.ForBoard(session.Board, bootstrapper.BoardView);
            slide.PlayExit(transitions.ExitDirection, ScreenWorldWidth * transitions.ExitOffset, transitions.ExitDuration,
                           transitions.ExitStagger, transitions.ExitEase, transitions.ExitOvershoot, transitions.WinHold, next);
        }

        private void Leave(string scene, bool useIris = true)
        {
            if (leaving) return;
            leaving = true;
            PendingScene = scene;
            director?.Dispose();
            if (!LoadScenes) return;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"{name}: scene '{scene}' is not in Build Settings.", this);
                return;
            }
            if (useIris)
            {
                // A transition still opening on this scene (e.g. a tap during the entrance): leave once it has finished.
                if (!SceneTransition.IsBusy) SceneTransition.TryLoad(scene);
                else SceneTransition.WhenRevealed(() =>
                {
                    if (this != null && !SceneTransition.IsBusy) SceneTransition.TryLoad(scene);
                });
                return;
            }
            SceneManager.LoadScene(scene);
        }

        private void OnDestroy()
        {
            if (exitButton != null) exitButton.onClick.RemoveListener(RequestExit);
            if (exitConfirm != null) exitConfirm.QuitConfirmed -= ExitToMainMenu;
            if (sessionController != null)
            {
                sessionController.ContinuedAfterLoss -= HandleContinued;
                sessionController.GiveUpRequested -= ExitToMainMenu;
            }
            if (bootstrapper != null) bootstrapper.Built -= HandleBuilt;
            if (bootstrapper != null && bootstrapper.Controller != null) bootstrapper.Controller.TransferStarted -= HandleMoveAfterLoss;
            if (session != null) session.ResultReady -= HandleResult;
            director?.Dispose();
            director = null;
        }
    }
}
