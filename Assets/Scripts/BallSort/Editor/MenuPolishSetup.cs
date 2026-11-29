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
    /// Tools ▸ Ball Sort ▸ Set Up Menu Navigation, Play Button and Exit. Idempotent; safe to run again.
    ///
    /// Main Menu: the bottom navigator becomes three tab sections (Shop · Home · Leaderboard), each with its own
    /// background sprite from Assets/Sprites/Home alt panel and its existing icon button centred inside (the old single
    /// bar sprite is switched off, not deleted). The Play button gets its Normal / Hard / Super Hard sprites from
    /// Assets/Sprites/Level butonlari. Game scene: the settings menu Exit button is wired to <see cref="LevelFlow"/>.
    /// </summary>
    public static class MenuPolishSetup
    {
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
        private const string NavFolder = "Assets/Sprites/Home alt panel/";
        private const string PlayFolder = "Assets/Sprites/Level butonlari/";

        public const string ShopBackgroundPath = NavFolder + "IMG_5864-3.png";        // left
        public const string HomeBackgroundPath = NavFolder + "IMG_5864-1.png";        // centre (tall)
        public const string LeaderboardBackgroundPath = NavFolder + "IMG_5864-2.png"; // right
        public const string NormalPlayPath = PlayFolder + "Normal.png";
        // By colour: Hard is navy, Super Hard is red. The files are named the other way round.
        public const string HardPlayPath = PlayFolder + "SuperHard.png";
        public const string SuperHardPlayPath = PlayFolder + "Hard.png";

        /// <summary>Base (unscaled) section height; the runtime layout scales the sections to fit the bar width.</summary>
        private const float SectionHeight = 240f;
        private static readonly Vector2 IconBox = new Vector2(0.95f, 0.8f); // × section height; icons keep their aspect
        private const float IconRaise = 0.03f;                              // × section height: centre on the lit face

        [MenuItem("Tools/Ball Sort/Set Up Menu Navigation, Play Button and Exit")]
        public static void SetUp()
        {
            if (!File.Exists(GameSessionSetup.MainMenuScenePath))
            {
                Debug.LogError($"[Menu Polish] {GameSessionSetup.MainMenuScenePath} is missing.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene menu = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
            bool navOk = SetUpNavigation(menu);
            bool playOk = SetUpPlayButton(menu);
            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);

            bool exitOk = false;
            if (File.Exists(GameScenePath))
            {
                Scene game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                exitOk = SetUpExitButton(game);
                EditorSceneManager.MarkSceneDirty(game);
                EditorSceneManager.SaveScene(game);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Menu Polish] navigation: {(navOk ? "ok" : "FAILED")}, play button: {(playOk ? "ok" : "FAILED")}, " +
                      $"exit button: {(exitOk ? "ok" : "FAILED")}.");
        }

        /// <summary>Batch mode entry point.</summary>
        public static void SetUpBatch() => SetUp();

        // ------------------------------------------------------------ navigation

        private static bool SetUpNavigation(Scene scene)
        {
            MenuNavigation navigation = Find<MenuNavigation>(scene);
            if (navigation == null)
            {
                Debug.LogError("[Menu Polish] Main Menu has no MenuNavigation (BottomNavigator).");
                return false;
            }
            Sprite shop = MainSprite(ShopBackgroundPath), home = MainSprite(HomeBackgroundPath), leaderboard = MainSprite(LeaderboardBackgroundPath);
            if (shop == null || home == null || leaderboard == null)
            {
                Debug.LogError("[Menu Polish] Missing bottom navigator sprites in " + NavFolder);
                return false;
            }

            // The navigator spans the bottom of the canvas; the sections sit on its bottom edge (laid out at runtime).
            var navRect = (RectTransform)navigation.transform;
            navRect.anchorMin = new Vector2(0f, 0f);
            navRect.anchorMax = new Vector2(1f, 0f);
            navRect.pivot = new Vector2(0.5f, 0f);
            navRect.anchoredPosition = Vector2.zero;
            navRect.sizeDelta = new Vector2(0f, 420f);
            if (navigation.TryGetComponent(out Image oldBar)) oldBar.enabled = false; // the single bar sprite is replaced

            RectTransform shopTab = Section(navRect, "ShopTab", shop, "Shop", -1);
            RectTransform homeTab = Section(navRect, "HomeTab", home, "Playground", 0);
            RectTransform leaderboardTab = Section(navRect, "LeaderboardTab", leaderboard, "Leadership", 1);
            shopTab.SetSiblingIndex(0);
            leaderboardTab.SetSiblingIndex(1);
            homeTab.SetSiblingIndex(2); // Home (default selection) drawn on top

            var so = new SerializedObject(navigation);
            so.FindProperty("shopButton").objectReferenceValue = Icon(shopTab, "Shop");
            so.FindProperty("homeButton").objectReferenceValue = Icon(homeTab, "Playground");
            so.FindProperty("leaderboardButton").objectReferenceValue = Icon(leaderboardTab, "Leadership");
            so.FindProperty("shopTab").objectReferenceValue = shopTab;
            so.FindProperty("homeTab").objectReferenceValue = homeTab;
            so.FindProperty("leaderboardTab").objectReferenceValue = leaderboardTab;
            so.FindProperty("shopBackground").objectReferenceValue = shop;
            so.FindProperty("homeBackground").objectReferenceValue = home;
            so.FindProperty("leaderboardBackground").objectReferenceValue = leaderboard;
            so.FindProperty("activeScale").floatValue = 1.25f;
            so.FindProperty("inactiveScale").floatValue = 0.9f;
            so.FindProperty("selectDuration").floatValue = 0.25f;
            so.FindProperty("current").enumValueIndex = (int)MenuNavigation.Section.Home;
            so.ApplyModifiedPropertiesWithoutUndo();
            return so.FindProperty("shopButton").objectReferenceValue != null
                   && so.FindProperty("homeButton").objectReferenceValue != null
                   && so.FindProperty("leaderboardButton").objectReferenceValue != null;
        }

        private static RectTransform Section(RectTransform nav, string name, Sprite sprite, string iconName, int slot)
        {
            Transform existing = nav.Find(name);
            GameObject go = existing != null ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = nav.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(nav, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            float aspect = sprite.rect.width / sprite.rect.height;
            rect.sizeDelta = new Vector2(SectionHeight * aspect, SectionHeight);
            rect.anchoredPosition = new Vector2(slot * SectionHeight * 1.7f, 0f); // editor preview; runtime lays them out
            rect.localScale = Vector3.one;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = true;
            var button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;

            // The tab's existing icon button moves inside its section, centred, and scales with it.
            Transform icon = nav.Find(iconName) ?? rect.Find(iconName);
            if (icon != null)
            {
                var iconRect = (RectTransform)icon;
                iconRect.SetParent(rect, false);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.sizeDelta = IconBox * SectionHeight;
                iconRect.anchoredPosition = new Vector2(0f, IconRaise * SectionHeight);
                iconRect.localScale = Vector3.one;
                if (icon.TryGetComponent(out Image iconImage)) iconImage.preserveAspect = true;
            }
            else Debug.LogError($"[Menu Polish] Icon '{iconName}' not found under {nav.name}.");
            return rect;
        }

        private static Button Icon(RectTransform tab, string name)
        {
            Transform icon = tab.Find(name);
            return icon != null ? icon.GetComponent<Button>() : null;
        }

        // ------------------------------------------------------------ play button

        private static bool SetUpPlayButton(Scene scene)
        {
            MainMenuController controller = Find<MainMenuController>(scene);
            if (controller == null)
            {
                Debug.LogError("[Menu Polish] Main Menu has no MainMenuController.");
                return false;
            }
            var so = new SerializedObject(controller);
            var button = so.FindProperty("playButton").objectReferenceValue as Button;
            Sprite normal = MainSprite(NormalPlayPath), hard = MainSprite(HardPlayPath), superHard = MainSprite(SuperHardPlayPath);
            if (button == null || normal == null || hard == null || superHard == null)
            {
                Debug.LogError("[Menu Polish] Play button or its sprites (" + PlayFolder + ") are missing.");
                return false;
            }
            so.FindProperty("playBackground").objectReferenceValue = button.image;
            so.FindProperty("normalSprite").objectReferenceValue = normal;
            so.FindProperty("hardSprite").objectReferenceValue = hard;
            so.FindProperty("superHardSprite").objectReferenceValue = superHard;
            so.ApplyModifiedPropertiesWithoutUndo();
            button.image.sprite = normal; // edit-time look; the runtime picks the sprite for the next level
            return true;
        }

        // ------------------------------------------------------------ exit button

        private static bool SetUpExitButton(Scene scene)
        {
            LevelFlow flow = Find<LevelFlow>(scene);
            Button exit = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true))
                               .FirstOrDefault(b => b.name == "ExitButton");
            if (flow == null || exit == null)
            {
                Debug.LogError("[Menu Polish] Game scene has no LevelFlow or no ExitButton.");
                return false;
            }
            // Wired in code by LevelFlow: drop stale persistent OnClick entries, so a tap never runs twice.
            for (int i = exit.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEditor.Events.UnityEventTools.RemovePersistentListener(exit.onClick, i);
            var so = new SerializedObject(flow);
            so.FindProperty("exitButton").objectReferenceValue = exit;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // ------------------------------------------------------------ helpers

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

        /// <summary>The largest sprite of a sliced texture (its artwork; the importer's other slices are stray specks).</summary>
        public static Sprite MainSprite(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
    }
}
