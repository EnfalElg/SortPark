using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Plays any level JSON in the game scene without editing the scene: right-click a level in the Project window
    /// ▸ Ball Sort ▸ Play Level, or one of the Tools ▸ Ball Sort ▸ Play ... Test Level / Preview items. The choice
    /// lasts for that play session (restart and returning from the main menu keep it); the scene's own level is used
    /// again afterwards.
    /// </summary>
    [InitializeOnLoad]
    public static class LevelPlayLauncher
    {
        public const string ColorReaderTestLevelPath = "Assets/TestLevels/level_color_reader_test.json";
        public const string PourAnimationTestLevelPath = "Assets/TestLevels/level_pour_animation_test.json";
        public const string LockedCabinetTestLevelPath = "Assets/TestLevels/level_locked_cabinet_test.json";
        public const string CabinetSizesPreviewLevelPath = "Assets/TestLevels/level_cabinet_sizes_preview.json";
        public const string MagazineBottleTestLevelPath = "Assets/TestLevels/level_magazine_bottle_test.json";
        public const string PressureButtonTestLevelPath = "Assets/TestLevels/level_pressure_button_test.json";
        public const string CurtainTestLevelPath = "Assets/TestLevels/level_curtain_test.json";
        public const string BottleCapacitiesLevelPath = "Assets/TestLevels/level_bottle_capacities.json";
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

        static LevelPlayLauncher()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.EraseString(LevelBootstrapper.EditorLevelOverrideKey);
            };
        }

        [MenuItem("Tools/Ball Sort/Play Color Reader Test Level")]
        private static void PlayColorReaderTestLevel() => Play(ColorReaderTestLevelPath);

        [MenuItem("Tools/Ball Sort/Play Pour Animation Test Level")]
        private static void PlayPourAnimationTestLevel() => Play(PourAnimationTestLevelPath);

        [MenuItem("Tools/Ball Sort/Play Locked Cabinet Test Level")]
        private static void PlayLockedCabinetTestLevel() => Play(LockedCabinetTestLevelPath);

        [MenuItem("Tools/Ball Sort/Play Cabinet Sizes Preview")]
        private static void PlayCabinetSizesPreview() => Play(CabinetSizesPreviewLevelPath);

        [MenuItem("Tools/Ball Sort/Play Magazine Bottle Test Level")]
        private static void PlayMagazineBottleTestLevel() => Play(MagazineBottleTestLevelPath);

        [MenuItem("Tools/Ball Sort/Play Pressure Button Test Level")]
        private static void PlayPressureButtonTestLevel() => Play(PressureButtonTestLevelPath);

        [MenuItem("Tools/Ball Sort/Play Curtain Bottle Test Level")]
        private static void PlayCurtainTestLevel() => Play(CurtainTestLevelPath);

        [MenuItem("Tools/Ball Sort/Play Bottle Capacities Level")]
        private static void PlayBottleCapacitiesLevel() => Play(BottleCapacitiesLevelPath);

        [MenuItem("Assets/Ball Sort/Play Level", true)]
        private static bool CanPlaySelected() =>
            Selection.activeObject is TextAsset && AssetDatabase.GetAssetPath(Selection.activeObject).EndsWith(".json");

        [MenuItem("Assets/Ball Sort/Play Level")]
        private static void PlaySelected() => Play(AssetDatabase.GetAssetPath(Selection.activeObject));

        public static void Play(string levelPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Play Level] Exit Play Mode first.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<TextAsset>(levelPath) == null)
            {
                Debug.LogError($"[Play Level] Level '{levelPath}' not found.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            SessionState.SetString(LevelBootstrapper.EditorLevelOverrideKey, levelPath);
            EditorApplication.EnterPlaymode();
        }
    }
}
