using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Set Up Haptics and Exit Confirmation. Idempotent; safe to run again.
    ///
    /// - Game scene: adds the "Are You Sure?" <see cref="ExitConfirmPanel"/> on top of the gameplay UI and gives it to
    ///   <see cref="LevelFlow"/> (Exit now asks first); the settings menu's Vibration icon becomes a working toggle.
    /// - Main Menu settings panel (prefab): its Vibration icon becomes the same toggle.
    /// - iOS haptics plugin: limited to iOS.
    /// </summary>
    public static class HapticsAndExitSetup
    {
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SettingsPanelPrefabPath = "Assets/Prefabs/UI/SettingsPanel.prefab";
        private const string IosPluginPath = "Assets/Plugins/iOS/BallSortHaptics.mm";

        public const string PanelArtPath = "Assets/profil/Empty cream panel with satin purple rim.png";
        public const string HeaderArtPath = "Assets/Sprites/ShopAndLeaderBoard/panel.png";
        public const string HeartArtPath = "Assets/Sprites/AIDesigns/D0B566F2-990F-465E-BC5C-EF7A16805EAB.PNG";
        public const string CardFrameArtPath = "Assets/Sprites/AIDesigns/F4893B66-62CC-409E-99BF-7AE27F9CF3F3.PNG";
        public const string QuitArtPath = "Assets/no avaliable moves/Parlak altın sarısı yuvarlak oyun düğmesi.png";
        public const string CloseArtPath = "Assets/x.png";
        public const string VibrationOnPath = "Assets/settingsSprites/Mor titreşimli telefon butonu-3.png";
        public const string VibrationOffPath = "Assets/settingsSprites/Gri titreşimli telefon düğmesi-4.png";

        [MenuItem("Tools/Ball Sort/Set Up Haptics and Exit Confirmation")]
        public static void SetUp()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool plugin = SetUpIosPlugin();
            bool prefab = SetUpSettingsPanelPrefab();

            bool panel = false, toggle = false;
            if (File.Exists(GameScenePath))
            {
                Scene game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                panel = SetUpExitPanel(game);
                toggle = SetUpGameplayToggle(game);
                EditorSceneManager.MarkSceneDirty(game);
                EditorSceneManager.SaveScene(game);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Haptics & Exit] exit panel: {Ok(panel)}, gameplay vibration toggle: {Ok(toggle)}, " +
                      $"menu vibration toggle: {Ok(prefab)}, iOS plugin: {Ok(plugin)}.");
        }

        /// <summary>Batch mode entry point.</summary>
        public static void SetUpBatch() => SetUp();

        private static string Ok(bool value) => value ? "ok" : "FAILED";

        // ------------------------------------------------------------ exit confirmation

        private static bool SetUpExitPanel(Scene scene)
        {
            LevelFlow flow = Find<LevelFlow>(scene);
            SettingsMenuAnimator menu = Find<SettingsMenuAnimator>(scene);
            if (flow == null || menu == null)
            {
                Debug.LogError("[Haptics & Exit] Game scene has no LevelFlow or settings menu.");
                return false;
            }
            Transform canvas = menu.transform.parent; // the gameplay UI canvas (GameUI)
            Transform existing = canvas.Find("ExitConfirmPanel");
            GameObject go = existing != null ? existing.gameObject : new GameObject("ExitConfirmPanel", typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.SetAsLastSibling();

            if (!go.TryGetComponent(out ExitConfirmPanel panel)) panel = go.AddComponent<ExitConfirmPanel>();
            Sprite panelArt = MenuPolishSetup.MainSprite(PanelArtPath), header = MenuPolishSetup.MainSprite(HeaderArtPath),
                   heart = MenuPolishSetup.MainSprite(HeartArtPath), frame = MenuPolishSetup.MainSprite(CardFrameArtPath),
                   quit = MenuPolishSetup.MainSprite(QuitArtPath), close = MenuPolishSetup.MainSprite(CloseArtPath);
            foreach ((Sprite sprite, string path) in new[] { (panelArt, PanelArtPath), (header, HeaderArtPath), (heart, HeartArtPath),
                                                             (frame, CardFrameArtPath), (quit, QuitArtPath), (close, CloseArtPath) })
                if (sprite == null) Debug.LogError("[Haptics & Exit] Missing sprite " + path);
            panel.SetArt(panelArt, header, heart, frame, quit, close, menu);
            EditorUtility.SetDirty(panel);

            var so = new SerializedObject(flow);
            so.FindProperty("exitConfirm").objectReferenceValue = panel;
            so.ApplyModifiedPropertiesWithoutUndo();
            return panelArt != null && header != null && heart != null && frame != null && quit != null && close != null;
        }

        // ------------------------------------------------------------ vibration toggles

        private static bool SetUpGameplayToggle(Scene scene)
        {
            SettingsMenuAnimator menu = Find<SettingsMenuAnimator>(scene);
            Transform icon = menu != null ? menu.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("VibrationIcon")) : null;
            if (icon == null)
            {
                Debug.LogError("[Haptics & Exit] The gameplay settings menu has no VibrationIcon.");
                return false;
            }
            return MakeToggle(icon.gameObject);
        }

        private static bool SetUpSettingsPanelPrefab()
        {
            if (!File.Exists(SettingsPanelPrefabPath)) return false;
            GameObject root = PrefabUtility.LoadPrefabContents(SettingsPanelPrefabPath);
            try
            {
                Transform icon = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "VibrationIcon");
                if (icon == null)
                {
                    Debug.LogError("[Haptics & Exit] SettingsPanel has no VibrationIcon.");
                    return false;
                }
                bool ok = MakeToggle(icon.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, SettingsPanelPrefabPath);
                return ok;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The icon keeps its place and art; it gains a Button and the toggle (purple = on, grey = off, like Music / Sound).
        private static bool MakeToggle(GameObject icon)
        {
            if (!icon.TryGetComponent(out Image image)) return false;
            image.raycastTarget = true;
            if (!icon.TryGetComponent(out Button button)) button = icon.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            if (!icon.TryGetComponent(out HapticsToggleButton toggle)) toggle = icon.AddComponent<HapticsToggleButton>();
            Sprite on = MenuPolishSetup.MainSprite(VibrationOnPath), off = MenuPolishSetup.MainSprite(VibrationOffPath);
            toggle.SetSprites(on, off);
            if (on != null) image.sprite = on; // default state: on
            EditorUtility.SetDirty(toggle);
            EditorUtility.SetDirty(image);
            return on != null && off != null;
        }

        // ------------------------------------------------------------ iOS plugin

        private static bool SetUpIosPlugin()
        {
            AssetDatabase.ImportAsset(IosPluginPath);
            var importer = AssetImporter.GetAtPath(IosPluginPath) as PluginImporter;
            if (importer == null)
            {
                Debug.LogError("[Haptics & Exit] " + IosPluginPath + " is missing.");
                return false;
            }
            importer.SetCompatibleWithAnyPlatform(false);
            importer.SetCompatibleWithEditor(false);
            foreach (BuildTarget target in new[] { BuildTarget.StandaloneOSX, BuildTarget.StandaloneWindows64, BuildTarget.Android })
                importer.SetCompatibleWithPlatform(target, false);
            importer.SetCompatibleWithPlatform(BuildTarget.iOS, true);
            importer.SaveAndReimport();
            return true;
        }

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();
    }
}
