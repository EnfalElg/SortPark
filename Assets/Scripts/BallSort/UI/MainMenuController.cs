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
    ///
    /// The button's background follows the difficulty of that level (Normal / Hard / Super Hard), read from the one
    /// difficulty table (<see cref="Economy.Difficulty"/>, the same table that decides coin rewards).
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

        [Header("Difficulty art")]
        [Tooltip("The Play button's background image. Empty = the Play button's own Image.")]
        [SerializeField] private Image playBackground;
        [Tooltip("Green.")]
        [SerializeField] private Sprite normalSprite;
        [Tooltip("Navy (Level butonlari/SuperHard.png: the file names don't match their colours).")]
        [SerializeField] private Sprite hardSprite;
        [Tooltip("Red (Level butonlari/Hard.png).")]
        [SerializeField] private Sprite superHardSprite;

        [Header("No lives")]
        [Tooltip("Offered when Play is pressed with no lives; after a refill the level starts. Empty = the old message.")]
        [SerializeField] private RefillLivesPanel refillLives;

        private int shownDeveloperLevel = -1;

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

        /// <summary>The level Play will start: the developer Level Selector's choice while active, else <see cref="NextLevel"/>.</summary>
        public int PlayLevel => DeveloperLevelOverride.IsActive ? DeveloperLevelOverride.Level : NextLevel;

        /// <summary>Difficulty of <see cref="PlayLevel"/>, from the shared difficulty table.</summary>
        public LevelDifficulty PlayDifficulty => Economy.Difficulty.Resolve(PlayLevel);

        public Image PlayBackground => playBackground != null ? playBackground : playButton != null ? playButton.image : null;

        public Sprite SpriteFor(LevelDifficulty difficulty)
        {
            switch (difficulty)
            {
                case LevelDifficulty.SuperHard: return superHardSprite; // red
                case LevelDifficulty.Hard: return hardSprite;           // navy
                default: return normalSprite;
            }
        }

        /// <summary>Whether Play can start the current level (always true without progression settings).</summary>
        public bool CurrentLevelAvailable =>
            progression == null || progression.LevelExists(DeveloperLevelOverride.IsActive ? DeveloperLevelOverride.Level : NextLevel);

        public void RefreshLabel()
        {
            int level = PlayLevel;
            shownDeveloperLevel = DeveloperLevelOverride.Level;
            if (playLabel != null) playLabel.text = string.Format(playLabelFormat, level);
            Image background = PlayBackground;
            Sprite sprite = SpriteFor(Economy.Difficulty.Resolve(level));
            if (background != null && sprite != null) background.sprite = sprite; // no art assigned: the scene's sprite stays
        }

#if UNITY_EDITOR
        // The developer Level Selector lives in an editor window: follow its choice while the menu is open.
        private void Update()
        {
            if (DeveloperLevelOverride.Level != shownDeveloperLevel) RefreshLabel();
        }
#endif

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
            int level = PlayLevel;
            if (!DeveloperLevelOverride.IsActive && Economy.LivesApplyTo(level) && Economy.Current.Lives <= 0)
            {
                if (refillLives != null)
                {
                    refillLives.Show(Play); // after a successful refill, the level the player chose starts at once
                    return;
                }
                Canvas canvas = GetComponentInParent<Canvas>();
                OutOfLivesPopup.Show(canvas != null ? canvas : FindFirstObjectByType<Canvas>());
                return;
            }
            AudioManager.Play(SoundEffect.PlayButton); // the clip clicks at once (no leading silence), before the iris closes
            if (!SceneTransition.TryLoad(gameScene)) SceneManager.LoadScene(gameScene);
        }
    }
}
