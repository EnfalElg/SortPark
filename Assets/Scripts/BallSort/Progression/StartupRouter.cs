using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort
{
    /// <summary>
    /// Lives in LoadingScene, the app's entry scene (Build Index 0), which is only ever loaded when the application
    /// launches: nothing else loads it, so ordinary scene changes (menu ↔ gameplay, restart, win, loss) never pass through
    /// here and keep using the iris transition.
    ///
    /// On launch it decides where the player goes, from the saved progression: while the player is still in onboarding
    /// (current level within Levels 1..9 and its file exists) the gameplay scene, which starts the current level (a new
    /// player gets Level 1, a returning one resumes the first level not yet completed); otherwise the main menu. The
    /// launch artwork stays on screen (<see cref="SceneTransition.LoadFromCovered"/>) until the destination has loaded
    /// and initialised, then the iris opens on it.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class StartupRouter : MonoBehaviour
    {
        [SerializeField] private ProgressionSettings progression;

        /// <summary>The scene the router decided to load on this launch.</summary>
        public string RoutedTo { get; private set; }

        /// <summary>
        /// Where the app goes on launch: the gameplay scene while the current level is a playable onboarding level (or a
        /// developer-selected level is pending), otherwise the main menu. Never changes the save.
        /// </summary>
        public static string ChooseScene(ProgressionSettings progression, int currentLevel, bool developerLevel, Object context = null)
        {
            if (progression == null) return "MainMenu";
            if (developerLevel || OnboardingRules.ShouldStartInGame(currentLevel, progression.LastOnboardingLevel, progression.LevelExists))
                return progression.GameScene;
            if (OnboardingRules.IsOnboardingLevel(currentLevel, progression.LastOnboardingLevel))
            {
                string reason = progression.Catalog != null ? progression.Catalog.DescribeMissing(currentLevel) : "no level catalog is assigned to the progression settings.";
                Debug.LogError($"Onboarding level {currentLevel} can't be loaded: {reason} Showing the main menu.", context);
            }
            return progression.MainMenuScene;
        }

        private void Awake()
        {
            if (progression == null) Debug.LogError($"{name}: no progression settings assigned; going to the main menu.", this);

            int current = new LevelProgress(GameSaveStore.Current).CurrentLevel;
            string scene = ChooseScene(progression, current, DeveloperLevelOverride.IsActive, this);
            string menu = progression != null ? progression.MainMenuScene : "MainMenu";
            if (scene != menu && !Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"{name}: scene '{scene}' is not in Build Settings; going to the main menu.", this);
                scene = menu;
            }

            RoutedTo = scene;
            // The launch artwork covers the screen from the first frame; the iris opens once the destination has started.
            if (!SceneTransition.LoadFromCovered(scene)) SceneManager.LoadScene(scene);
        }
    }
}
