using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Developer-only level selection, tutorial and progression tools (editor assembly: never part of a player build).
    ///
    /// LEVEL SELECTOR plays any level through the normal game flow without touching the save
    /// (<see cref="DeveloperLevelOverride"/>, kept in the editor session): no completion is recorded and tutorial flags
    /// are never written. "Return to normal progression" goes back to the saved current level.
    /// TUTORIAL resets only delete "BallSort.Tutorial.*" keys; PROGRESSION tools only change "BallSort.Progress.*".
    /// Coins, lives, boosters, audio and other PlayerPrefs are never touched (no DeleteAll anywhere).
    /// </summary>
    public sealed class TutorialDevTools : EditorWindow
    {
        private const string MenuRoot = "Tools/Ball Sort/Dev/";
        private int selectedLevel = 1;
        private int savedLevel = 1;
        private Vector2 scroll;

        private static readonly (int level, string label)[] Shortcuts =
        {
            (1, "1 · Basic tutorial"), (2, "2 · Valid / invalid"), (4, "4 · Last guided"), (5, "5 · Normal"),
            (9, "9 · End of onboarding"), (10, "10 · Normal flow"), (11, "11 · Mystery Ball"), (21, "21 · Curtain"),
            (31, "31 · Locked Cabinet"), (51, "51 · Color Reader"), (71, "71 · Magazine"), (91, "91 · Pressure Button")
        };

        [MenuItem("Tools/Ball Sort/Level Selector", priority = 0)]
        public static void OpenLevelSelector() => Open();

        [MenuItem(MenuRoot + "Tutorial and Progress Window", priority = 0)]
        public static void Open() => GetWindow<TutorialDevTools>("Level Selector");

        // ------------------------------------------------------------ menu items

        [MenuItem(MenuRoot + "Return to Normal Progression (clear level selection)", priority = 10)]
        public static void ReturnToNormalProgression()
        {
            DeveloperLevelOverride.Clear();
            Debug.Log($"[Dev] Level selection cleared: the game plays the saved current level ({new LevelProgress(new PlayerPrefsStore()).CurrentLevel}) again.");
        }

        [MenuItem(MenuRoot + "Tutorials/Reset ALL Tutorial Flags (basic + introductions)", priority = 20)]
        public static void ResetAllTutorialsMenu()
        {
            TutorialSettings settings = LoadTutorials();
            if (settings == null) return;
            ResetAllTutorials(new PlayerPrefsStore(), settings);
            Debug.Log("[Dev] All tutorial flags reset (basic tutorial + every introduction). Level progress unchanged.");
        }

        [MenuItem(MenuRoot + "Tutorials/Reset Basic Tutorial Only (Levels 1-4)", priority = 21)]
        public static void ResetBasicMenu()
        {
            TutorialSettings settings = LoadTutorials();
            if (settings == null) return;
            new TutorialProgress(new PlayerPrefsStore()).ResetBasic(settings.BasicTutorialLevels());
            Debug.Log("[Dev] Basic tutorial flags reset. Introductions and level progress unchanged.");
        }

        [MenuItem(MenuRoot + "Tutorials/Reset All Blocker Introductions", priority = 22)]
        public static void ResetIntrosMenu()
        {
            TutorialSettings settings = LoadTutorials();
            if (settings == null) return;
            new TutorialProgress(new PlayerPrefsStore()).ResetIntros(settings.IntroIds());
            Debug.Log("[Dev] Every blocker introduction will show again. Basic tutorial and level progress unchanged.");
        }

        [MenuItem(MenuRoot + "Progression/Reset Saved Progress To Level 1 (keeps tutorial flags)", priority = 40)]
        public static void ResetProgressMenu()
        {
            new LevelProgress(new PlayerPrefsStore()).ResetToFirstLevel();
            Debug.Log("[Dev] Saved level progress reset: the next launch starts Level 1. Tutorial flags unchanged.");
        }

        [MenuItem(MenuRoot + "Simulate First Launch (reset progress AND tutorials)", priority = 60)]
        public static void SimulateFirstLaunchMenu()
        {
            TutorialSettings settings = LoadTutorials();
            var store = new PlayerPrefsStore();
            DeveloperLevelOverride.Clear();
            new LevelProgress(store).ResetToFirstLevel();
            if (settings != null) ResetAllTutorials(store, settings);
            Debug.Log("[Dev] Brand-new player state (progress + tutorials). Other save data unchanged. Press Play from LoadingScene (the launch scene).");
        }

        // ------------------------------------------------------------ economy (real save; developer only)

        private static PlayerEconomy RealEconomy() =>
            new PlayerEconomy(new PlayerPrefsStore(), Economy.Settings != null ? Economy.Settings.ToRules() : new EconomyRules(), new SystemEconomyClock());

        [MenuItem(MenuRoot + "Economy/Reset Economy To New Player (coins, lives, boosters)", priority = 80)]
        public static void ResetEconomyMenu()
        {
            RealEconomy().ResetToNewProfile();
            Debug.Log("[Dev] Economy reset: 1,000 coins, full lives, 3 of each booster. Progress and tutorials unchanged.");
        }

        [MenuItem(MenuRoot + "Economy/Add 1,000 Coins", priority = 81)]
        public static void AddCoinsMenu() => RealEconomy().AddCoins(1000);

        [MenuItem(MenuRoot + "Economy/Set Coins To 0", priority = 82)]
        public static void ZeroCoinsMenu()
        {
            PlayerEconomy economy = RealEconomy();
            economy.TrySpendCoins(economy.Coins);
        }

        [MenuItem(MenuRoot + "Economy/Lose One Life", priority = 83)]
        public static void LoseLifeMenu() => RealEconomy().LoseLife();

        [MenuItem(MenuRoot + "Economy/Set Lives To 0", priority = 84)]
        public static void ZeroLivesMenu() => RealEconomy().SetLives(0);

        [MenuItem(MenuRoot + "Economy/Refill Lives", priority = 85)]
        public static void RefillLivesMenu() => RealEconomy().SetLives(int.MaxValue);

        [MenuItem(MenuRoot + "Economy/Empty Booster Inventory", priority = 86)]
        public static void EmptyBoostersMenu()
        {
            PlayerEconomy economy = RealEconomy();
            foreach (BoosterKind kind in new[] { BoosterKind.Undo, BoosterKind.Shuffle, BoosterKind.ExtraBottle })
                while (economy.TryConsumeBooster(kind)) { }
        }

        // ------------------------------------------------------------ shared operations (also used by tests)

        public static void ResetAllTutorials(IKeyValueStore store, TutorialSettings settings)
        {
            var tutorials = new TutorialProgress(store);
            tutorials.ResetBasic(settings.BasicTutorialLevels());
            tutorials.ResetIntros(settings.IntroIds());
        }

        /// <summary>Changes the SAVED current level (earlier levels count as completed). Tutorial flags unchanged.</summary>
        public static void SetSavedLevel(IKeyValueStore store, int level) => new LevelProgress(store).SetCurrentLevel(level);

        /// <summary>Selects <paramref name="level"/> for testing; the save is never changed.</summary>
        public static void SelectLevel(int level, bool forceTutorialReplay)
        {
            DeveloperLevelOverride.Level = Mathf.Max(1, level);
            DeveloperLevelOverride.ForceTutorialReplay = forceTutorialReplay;
        }

        // ------------------------------------------------------------ window

        private void OnEnable()
        {
            if (DeveloperLevelOverride.IsActive) selectedLevel = DeveloperLevelOverride.Level;
            savedLevel = new LevelProgress(new PlayerPrefsStore()).CurrentLevel;
        }

        private void OnGUI()
        {
            TutorialSettings settings = LoadTutorials(quiet: true);
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(OnboardingSetup.CatalogPath);
            var store = new PlayerPrefsStore();
            var progress = new LevelProgress(store);
            var tutorials = new TutorialProgress(store);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (settings == null || catalog == null)
            {
                EditorGUILayout.HelpBox("Tutorial settings or level catalog missing. Run Tools ▸ Ball Sort ▸ Set Up Onboarding and Tutorials.", MessageType.Warning);
                if (GUILayout.Button("Run Set Up Onboarding and Tutorials")) OnboardingSetup.SetUp();
                EditorGUILayout.EndScrollView();
                return;
            }

            // ---------------- level selector
            EditorGUILayout.LabelField("LEVEL SELECTOR (testing — never changes the save)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Mode", DeveloperLevelOverride.IsActive
                ? $"Testing level {DeveloperLevelOverride.Level}{(DeveloperLevelOverride.ForceTutorialReplay ? " (tutorials forced)" : string.Empty)}"
                : "Normal progression");
            selectedLevel = Mathf.Max(1, EditorGUILayout.IntField("Level", selectedLevel));
            bool force = EditorGUILayout.Toggle(new GUIContent("Force tutorial replay",
                "Show this level's tutorial / introduction even if already seen. Nothing is saved either way."),
                DeveloperLevelOverride.IsActive ? DeveloperLevelOverride.ForceTutorialReplay : false);
            if (DeveloperLevelOverride.IsActive && force != DeveloperLevelOverride.ForceTutorialReplay) DeveloperLevelOverride.ForceTutorialReplay = force;

            bool exists = catalog.Contains(selectedLevel);
            if (!exists) EditorGUILayout.HelpBox($"{LevelCatalog.FileNameFor(selectedLevel)} does not exist.", MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!exists))
                {
                    if (GUILayout.Button("Play Selected Level"))
                    {
                        SelectLevel(selectedLevel, force);
                        PlayGameScene();
                    }
                    if (GUILayout.Button("Restart Selected Level"))
                    {
                        SelectLevel(selectedLevel, force);
                        if (EditorApplication.isPlaying) SceneManager.LoadScene(System.IO.Path.GetFileNameWithoutExtension(GameSessionSetup.GameScenePath));
                        else PlayGameScene();
                    }
                }
            }
            if (GUILayout.Button("Return to Normal Progression")) ReturnToNormalProgression();

            EditorGUILayout.LabelField("Shortcuts", EditorStyles.miniBoldLabel);
            for (int i = 0; i < Shortcuts.Length; i += 3)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int j = i; j < Mathf.Min(i + 3, Shortcuts.Length); j++)
                    {
                        using (new EditorGUI.DisabledScope(!catalog.Contains(Shortcuts[j].level)))
                        {
                            if (GUILayout.Button(Shortcuts[j].label, EditorStyles.miniButton)) selectedLevel = Shortcuts[j].level;
                        }
                    }
                }
            }

            EditorGUILayout.Space(10);

            // ---------------- saved progression
            EditorGUILayout.LabelField("SAVED PROGRESSION (modifies the save)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Saved current level", progress.CurrentLevel +
                                       (catalog.Contains(progress.CurrentLevel) ? string.Empty : "   (FILE MISSING)"));
            using (new EditorGUILayout.HorizontalScope())
            {
                savedLevel = Mathf.Max(1, EditorGUILayout.IntField("Set saved level", savedLevel));
                if (GUILayout.Button("Apply", GUILayout.Width(70))) SetSavedLevel(store, savedLevel);
            }
            if (GUILayout.Button("Reset saved progress to Level 1")) progress.ResetToFirstLevel();

            EditorGUILayout.Space(10);

            // ---------------- tutorials
            EditorGUILayout.LabelField("TUTORIAL FLAGS (saved; level progress untouched)", EditorStyles.boldLabel);
            foreach (int level in settings.BasicTutorialLevels())
                EditorGUILayout.LabelField($"Basic tutorial · Level {level}", tutorials.IsBasicLevelDone(level) ? "done" : "not done");
            if (GUILayout.Button("Reset basic tutorial only")) tutorials.ResetBasic(settings.BasicTutorialLevels());
            foreach (TutorialSettings.BlockerIntro intro in settings.BlockerIntros)
            {
                if (intro == null || string.IsNullOrWhiteSpace(intro.id)) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    string state = tutorials.IsIntroSeen(intro.id) ? "seen" : "not seen";
                    EditorGUILayout.LabelField($"{intro.title} (L{intro.level})", state);
                    if (GUILayout.Button("Reset", GUILayout.Width(60))) tutorials.ResetIntro(intro.id);
                    using (new EditorGUI.DisabledScope(!catalog.Contains(intro.level)))
                    {
                        if (GUILayout.Button("Replay", GUILayout.Width(60)))
                        {
                            // Test run of that level with its tutorials forced: the saved flag and progress stay as they are.
                            SelectLevel(intro.level, forceTutorialReplay: true);
                            selectedLevel = intro.level;
                            PlayGameScene();
                        }
                    }
                }
            }
            if (GUILayout.Button("Reset all blocker introductions")) tutorials.ResetIntros(settings.IntroIds());
            if (GUILayout.Button("Reset ALL tutorial flags")) ResetAllTutorials(store, settings);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("ECONOMY (real save; level tests never change it)", EditorStyles.boldLabel);
            PlayerEconomy economy = RealEconomy();
            EditorGUILayout.LabelField("Coins", UiKit.FormatNumber(economy.Coins));
            EditorGUILayout.LabelField("Lives", $"{economy.Lives}/{economy.MaxLives}" +
                                       (economy.SecondsUntilNextLife > 0 ? $"   next in {Economy.FormatTime(economy.SecondsUntilNextLife)}" : string.Empty));
            EditorGUILayout.LabelField("Boosters", $"Undo {economy.BoosterCount(BoosterKind.Undo)} · Shuffle {economy.BoosterCount(BoosterKind.Shuffle)} · " +
                                                   $"Extra Bottle {economy.BoosterCount(BoosterKind.ExtraBottle)}");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+1,000 coins")) AddCoinsMenu();
                if (GUILayout.Button("Coins 0")) ZeroCoinsMenu();
                if (GUILayout.Button("Lose life")) LoseLifeMenu();
                if (GUILayout.Button("Lives 0")) ZeroLivesMenu();
                if (GUILayout.Button("Refill")) RefillLivesMenu();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Empty boosters")) EmptyBoostersMenu();
                if (GUILayout.Button("Reset economy to new player")) ResetEconomyMenu();
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("PLAY", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Play from launch (LoadingScene)")) PlayScene(OnboardingSetup.LoadingScenePath);
                if (GUILayout.Button("Simulate first launch")) SimulateFirstLaunchMenu();
            }

            List<int> missing = catalog.MissingUpTo(Mathf.Max(catalog.HighestNumber, 9));
            EditorGUILayout.HelpBox("Missing level files: " + (missing.Count == 0 ? "none" : OnboardingSetup.Ranges(missing)), MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private void OnInspectorUpdate() => Repaint();

        private static void PlayGameScene() => PlayScene(GameSessionSetup.GameScenePath);

        private static void PlayScene(string path)
        {
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.EraseString(LevelBootstrapper.EditorLevelOverrideKey); // a Play Level file choice would bypass progression
            EditorSceneManager.OpenScene(path);
            EditorApplication.isPlaying = true;
        }

        private static TutorialSettings LoadTutorials(bool quiet = false)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TutorialSettings>(OnboardingSetup.TutorialPath);
            if (settings == null && !quiet)
                Debug.LogError($"[Dev] {OnboardingSetup.TutorialPath} not found. Run Tools ▸ Ball Sort ▸ Set Up Onboarding and Tutorials.");
            return settings;
        }
    }
}
