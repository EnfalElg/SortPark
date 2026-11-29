using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort
{
    /// <summary>
    /// Lives in the first scene (MainMenu). On app launch, while the player is still in onboarding (current level within
    /// Levels 1..N and its file exists), it hides the menu and goes straight into the gameplay scene, which loads the
    /// current level: a new player starts Level 1, a returning one resumes the first level not yet completed. Otherwise
    /// (onboarding finished) the menu shows as before. It routes once per launch, so a later visit to the menu behaves
    /// normally. Only the scene the app launches into is routed: a MainMenu loaded later (from gameplay, tests) is
    /// never redirected.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class StartupRouter : MonoBehaviour
    {
        [SerializeField] private ProgressionSettings progression;
        [Tooltip("Hidden while routing so the menu never flashes (optional).")]
        [SerializeField] private GameObject menuRoot;

        // True from app start until the first scene has finished loading: Awake of the launch scene runs inside that
        // window, a later-loaded MainMenu doesn't.
        private static bool launchScenePending = true;

        /// <summary>The scene the router decided to load on this launch (tests); null when the menu stays.</summary>
        public string RoutedTo { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => launchScenePending = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LaunchSceneLoaded() => launchScenePending = false;

        /// <summary>Tests: the next MainMenu load behaves like the app's launch scene.</summary>
        internal static void ResetLaunchForTests() => launchScenePending = true;

        /// <summary>Tests: the next MainMenu load behaves like a normal (non-launch) visit.</summary>
        internal static void EndLaunchForTests() => launchScenePending = false;

        private string MissingReason(int number) =>
            progression.Catalog != null ? progression.Catalog.DescribeMissing(number) : "no level catalog is assigned to the progression settings.";

        private void Awake()
        {
            if (!launchScenePending) return;
            launchScenePending = false;
            if (progression == null) return;

            var progress = new LevelProgress(GameSaveStore.Current);
            int current = progress.CurrentLevel;
            bool developerLevel = DeveloperLevelOverride.IsActive;
            if (!developerLevel && !OnboardingRules.ShouldStartInGame(current, progression.LastOnboardingLevel, progression.LevelExists))
            {
                if (OnboardingRules.IsOnboardingLevel(current, progression.LastOnboardingLevel))
                    Debug.LogError($"Onboarding level {current} can't be loaded: {MissingReason(current)} Showing the main menu.", this);
                SceneTransition.RevealLaunchScene(); // launch artwork over the menu while it initialises, then the iris opens
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(progression.GameScene))
            {
                Debug.LogError($"{name}: scene '{progression.GameScene}' is not in Build Settings.", this);
                return;
            }

            if (menuRoot != null) menuRoot.SetActive(false);
            RoutedTo = progression.GameScene;
            // Covered by the loading screen from the first frame; the iris opens on the level once it has started.
            if (!SceneTransition.LoadFromCovered(progression.GameScene)) SceneManager.LoadScene(progression.GameScene);
        }
    }
}
