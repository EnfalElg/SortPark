using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Main menu Play button. Its label shows the level the player will play next ("Level 25"), read from the saved
    /// progression (<see cref="LevelProgress"/>) and refreshed whenever that changes. Play opens the gameplay scene through
    /// the iris transition (with the loading screen), which plays that level (see <see cref="LevelFlow"/>). With
    /// progression settings assigned, Play does nothing (and says why) while the current level's file doesn't exist yet,
    /// instead of loading an unrelated level.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button playButton;
        [Tooltip("Gameplay scene loaded by Play. Must be in Build Settings.")]
        [SerializeField] private string gameScene = "SampleScene";
        [Tooltip("Optional: checks that the current level exists before Play. Assigned by Tools ▸ Ball Sort ▸ Set Up Onboarding.")]
        [SerializeField] private ProgressionSettings progression;
        [Tooltip("The Play button's label; shows the next level. Assigned by Tools ▸ Ball Sort ▸ Set Up Onboarding.")]
        [SerializeField] private Text playLabel;
        [Tooltip("{0} = the level number.")]
        [SerializeField] private string playLabelFormat = "Level {0}";

        private void Awake()
        {
            if (playButton != null) playButton.onClick.AddListener(Play);
        }

        private void OnEnable()
        {
            LevelProgress.Changed += RefreshLabel;
            RefreshLabel();
        }

        private void OnDisable() => LevelProgress.Changed -= RefreshLabel;

        private void OnDestroy()
        {
            if (playButton != null) playButton.onClick.RemoveListener(Play);
        }

        /// <summary>The level Play starts (the first level not yet completed).</summary>
        public int NextLevel => new LevelProgress(GameSaveStore.Current).CurrentLevel;

        public string PlayLabelText => playLabel != null ? playLabel.text : null;

        /// <summary>Whether Play can start the current level (always true without progression settings).</summary>
        public bool CurrentLevelAvailable =>
            progression == null || progression.LevelExists(DeveloperLevelOverride.IsActive ? DeveloperLevelOverride.Level : NextLevel);

        public void RefreshLabel()
        {
            if (playLabel != null) playLabel.text = string.Format(playLabelFormat, NextLevel);
        }

        public void Play()
        {
            if (SceneTransition.IsBusy) return; // repeated taps
            if (!Application.CanStreamedLevelBeLoaded(gameScene))
            {
                Debug.LogError($"{name}: scene '{gameScene}' is not in Build Settings.", this);
                return;
            }
            if (!CurrentLevelAvailable)
            {
                int current = NextLevel;
                Debug.LogWarning($"{name}: level {current} ({LevelCatalog.FileNameFor(current)}) is not available yet; Play is ignored.", this);
                return;
            }
            // No lives: a normal level can't start (onboarding levels and developer tests are exempt).
            int level = DeveloperLevelOverride.IsActive ? DeveloperLevelOverride.Level : NextLevel;
            if (!DeveloperLevelOverride.IsActive && Economy.LivesApplyTo(level) && Economy.Current.Lives <= 0)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                OutOfLivesPopup.Show(canvas != null ? canvas : FindFirstObjectByType<Canvas>());
                return;
            }
            AudioManager.Play(SoundEffect.PlayButton); // the manager outlives the menu, so the tap plays to its end
            if (!SceneTransition.TryLoad(gameScene)) SceneManager.LoadScene(gameScene);
        }
    }
}
