using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Level progression and onboarding flow settings: which levels exist (<see cref="LevelCatalog"/>), how many are
    /// played back to back before the main menu appears, and the scenes involved.
    /// </summary>
    [CreateAssetMenu(fileName = "ProgressionSettings", menuName = "Ball Sort/Progression Settings")]
    public sealed class ProgressionSettings : ScriptableObject
    {
        [SerializeField] private LevelCatalog catalog;

        [Tooltip("Gameplay scene (Build Settings name).")]
        [SerializeField] private string gameScene = "SampleScene";

        [Tooltip("Main menu scene (Build Settings name).")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        public LevelCatalog Catalog => catalog;
        /// <summary>Levels 1..9 are the onboarding (<see cref="OnboardingRules.LastOnboardingLevel"/>).</summary>
        public int LastOnboardingLevel => OnboardingRules.LastOnboardingLevel;
        public string GameScene => gameScene;
        public string MainMenuScene => mainMenuScene;

        public bool LevelExists(int number) => catalog != null && catalog.Contains(number);

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetCatalog(LevelCatalog value) => catalog = value;
#endif

        /// <summary>Runtime / tests.</summary>
        public static ProgressionSettings Create(LevelCatalog catalog, string gameScene = "SampleScene", string mainMenuScene = "MainMenu")
        {
            var settings = CreateInstance<ProgressionSettings>();
            settings.catalog = catalog;
            settings.gameScene = gameScene;
            settings.mainMenuScene = mainMenuScene;
            return settings;
        }
    }
}
