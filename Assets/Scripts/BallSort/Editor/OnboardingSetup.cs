using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Set Up Onboarding &amp; Tutorials: creates / updates the level catalog (scans
    /// Assets/Levels/sp_level_NNN.json), the progression settings and the tutorial settings (created once with the
    /// default content, then left to the designer; only the reused art references are refreshed), adds the
    /// <see cref="LevelFlow"/> to the gameplay scene and the <see cref="StartupRouter"/> to the main menu, and reports
    /// missing level files. Safe to run again.
    /// </summary>
    public static class OnboardingSetup
    {
        public const string CatalogPath = "Assets/Data/LevelCatalog.asset";
        public const string ProgressionPath = "Assets/Data/ProgressionSettings.asset";
        public const string TutorialPath = "Assets/Data/TutorialSettings.asset";

        // Existing project art reused by the overlay (nothing new is generated).
        public const string InvalidMarkPath = "Assets/Sprites/AIDesigns/21D697D4-DCE7-40E3-99ED-77B18DAA284E.PNG";
        public const string PanelPath = "Assets/profil/Empty cream panel with satin purple rim.png";
        public const string SparklePath = "Assets/VFX/Textures/VFX_Sparkle.png";

        // Transitions, loading screen and menu navigation.
        public const string LevelTransitionsPath = "Assets/Data/LevelTransitionSettings.asset";
        public const string SceneTransitionPath = "Assets/Resources/" + SceneTransitionSettings.ResourceName + ".asset";
        public const string IrisMaterialPath = "Assets/VFX/Materials/IrisTransition.mat";
        public const string IrisShaderName = "BallSort/UI/IrisTransition";
        public const string LoadingArtPath = "Assets/Loading arayuz .png";

        [MenuItem("Tools/Ball Sort/Set Up Onboarding and Tutorials")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previousScene = SceneManager.GetActiveScene().path;

            EnsureFolder("Assets/Data");
            LevelCatalog catalog = RebuildCatalog();
            ProgressionSettings progression = GetOrCreate<ProgressionSettings>(ProgressionPath);
            progression.SetCatalog(catalog);
            EditorUtility.SetDirty(progression);

            TutorialSettings tutorials = GetOrCreate<TutorialSettings>(TutorialPath);
            tutorials.SetArt(FirstSprite(InvalidMarkPath),
                             AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                             AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                             FirstSprite(PanelPath),
                             FirstSprite(SparklePath));
            EditorUtility.SetDirty(tutorials);

            GetOrCreate<LevelTransitionSettings>(LevelTransitionsPath);
            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/VFX/Materials");
            SceneTransitionSettings sceneTransition = GetOrCreate<SceneTransitionSettings>(SceneTransitionPath);
            sceneTransition.SetAssets(GetOrCreateIrisMaterial(), LargestSprite(LoadingArtPath));
            EditorUtility.SetDirty(sceneTransition);
            AssetDatabase.SaveAssets();

            // Opening a scene can drop the C# handles of just-created assets: the wiring reloads them by path.
            WireGameScene();
            WireMainMenu();
            AssetDatabase.SaveAssets();

            ReportContent(AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath),
                          AssetDatabase.LoadAssetAtPath<ProgressionSettings>(ProgressionPath),
                          AssetDatabase.LoadAssetAtPath<TutorialSettings>(TutorialPath));
            if (!Application.isBatchMode && !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene))
                EditorSceneManager.OpenScene(previousScene);
        }

        /// <summary>Entry point for <c>-executeMethod BallSort.EditorTools.OnboardingSetup.SetUpBatch</c>.</summary>
        public static void SetUpBatch() => SetUp();

        [MenuItem("Tools/Ball Sort/Rebuild Level Catalog")]
        public static LevelCatalog RebuildCatalog()
        {
            var entries = new List<LevelCatalog.Entry>();
            if (Directory.Exists(LevelCatalog.LevelsFolder))
            {
                foreach (string path in Directory.GetFiles(LevelCatalog.LevelsFolder, "*.json").OrderBy(p => p))
                {
                    string file = Path.GetFileName(path);
                    if (!LevelCatalog.TryParseNumber(file, out int number))
                    {
                        Debug.LogWarning($"[Onboarding] {path} does not follow sp_level_NNN.json; not part of the progression.");
                        continue;
                    }
                    var json = AssetDatabase.LoadAssetAtPath<TextAsset>(path.Replace('\\', '/'));
                    if (json == null) continue;
                    if (LevelJsonLoader.TryParse(json.text, out LevelData level, out _) && level.id != number.ToString())
                        Debug.LogWarning($"[Onboarding] {file}: \"id\" is '{level.id}', expected {number} from the file name. The file name decides its level.");
                    entries.Add(new LevelCatalog.Entry { number = number, json = json });
                }
            }
            entries.Sort((a, b) => a.number.CompareTo(b.number));

            LevelCatalog catalog = GetOrCreate<LevelCatalog>(CatalogPath);
            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static void WireGameScene()
        {
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);
            var progression = AssetDatabase.LoadAssetAtPath<ProgressionSettings>(ProgressionPath);
            var tutorials = AssetDatabase.LoadAssetAtPath<TutorialSettings>(TutorialPath);
            GameObject[] roots = scene.GetRootGameObjects();
            LevelBootstrapper bootstrapper = roots.SelectMany(r => r.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (bootstrapper == null)
            {
                Debug.LogError($"[Onboarding] {GameSessionSetup.GameScenePath} has no LevelBootstrapper; the level flow was not added.");
                return;
            }
            GameSessionController controller = roots.SelectMany(r => r.GetComponentsInChildren<GameSessionController>(true)).FirstOrDefault();

            LevelFlow flow = roots.SelectMany(r => r.GetComponentsInChildren<LevelFlow>(true)).FirstOrDefault();
            if (flow == null) flow = new GameObject("LevelFlow").AddComponent<LevelFlow>();
            var serialized = new SerializedObject(flow);
            serialized.FindProperty("bootstrapper").objectReferenceValue = bootstrapper;
            serialized.FindProperty("sessionController").objectReferenceValue = controller;
            serialized.FindProperty("progression").objectReferenceValue = progression;
            serialized.FindProperty("tutorials").objectReferenceValue = tutorials;
            serialized.FindProperty("transitions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LevelTransitionSettings>(LevelTransitionsPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // The Shuffle booster keeps its own colours when unavailable (GameHudView enforces it at runtime too).
            foreach (UnityEngine.UI.Button button in roots.SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Button>(true)))
            {
                if (button.name != ShuffleBoosterSetup.ButtonName) continue;
                var serializedButton = new SerializedObject(button);
                serializedButton.FindProperty("m_Transition").intValue = (int)UnityEngine.UI.Selectable.Transition.None;
                serializedButton.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void WireMainMenu()
        {
            if (!File.Exists(GameSessionSetup.MainMenuScenePath))
            {
                Debug.LogError($"[Onboarding] {GameSessionSetup.MainMenuScenePath} is missing; run Tools ▸ Ball Sort ▸ Set Up Game Session first.");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
            var progression = AssetDatabase.LoadAssetAtPath<ProgressionSettings>(ProgressionPath);
            GameObject[] roots = scene.GetRootGameObjects();

            MainMenuController menu = roots.SelectMany(r => r.GetComponentsInChildren<MainMenuController>(true)).FirstOrDefault();
            GameObject menuRoot = null;
            if (menu != null)
            {
                var serializedMenu = new SerializedObject(menu);
                serializedMenu.FindProperty("progression").objectReferenceValue = progression;
                UnityEngine.UI.Text label = null;
                var playButton = serializedMenu.FindProperty("playButton").objectReferenceValue as UnityEngine.UI.Button;
                if (playButton != null) label = playButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
                if (label != null)
                {
                    // "Level 125" must fit where "Play" did: shrink to fit, never past the original size.
                    var serializedLabel = new SerializedObject(label);
                    SerializedProperty fontData = serializedLabel.FindProperty("m_FontData");
                    int size = fontData.FindPropertyRelative("m_FontSize").intValue;
                    fontData.FindPropertyRelative("m_BestFit").boolValue = true;
                    fontData.FindPropertyRelative("m_MaxSize").intValue = size;
                    fontData.FindPropertyRelative("m_MinSize").intValue = Mathf.Max(10, size / 2);
                    serializedLabel.ApplyModifiedPropertiesWithoutUndo();
                }
                serializedMenu.FindProperty("playLabel").objectReferenceValue = label;
                serializedMenu.ApplyModifiedPropertiesWithoutUndo();
                Canvas canvas = menu.GetComponentInParent<Canvas>(true);
                menuRoot = canvas != null ? canvas.rootCanvas.gameObject : menu.gameObject;
            }

            StartupRouter router = roots.SelectMany(r => r.GetComponentsInChildren<StartupRouter>(true)).FirstOrDefault();
            if (router == null) router = new GameObject("StartupRouter").AddComponent<StartupRouter>();
            var serialized = new SerializedObject(router);
            serialized.FindProperty("progression").objectReferenceValue = progression;
            serialized.FindProperty("menuRoot").objectReferenceValue = menuRoot;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Material GetOrCreateIrisMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(IrisMaterialPath);
            if (material != null) return material;
            Shader shader = Shader.Find(IrisShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Onboarding] Shader '{IrisShaderName}' not found; the iris transition is unavailable.");
                return null;
            }
            material = new Material(shader) { name = "IrisTransition" };
            AssetDatabase.CreateAsset(material, IrisMaterialPath);
            return material;
        }

        // Multiple-mode textures also contain tiny auto-sliced fragments: the real art is the largest sprite.
        private static Sprite LargestSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
            if (sprite == null) Debug.LogWarning($"[Onboarding] No sprite at {path}.");
            return sprite;
        }

        /// <summary>Logs which level files exist, which are missing, and whether each introduction's level really uses its mechanic.</summary>
        public static void ReportContent(LevelCatalog catalog, ProgressionSettings progression, TutorialSettings tutorials)
        {
            int highest = catalog.HighestNumber;
            List<int> missing = catalog.MissingUpTo(Mathf.Max(highest, progression.LastOnboardingLevel));
            string available = string.Join(", ", catalog.Entries.Where(e => e.json != null).Select(e => e.number));
            Debug.Log($"[Onboarding] Levels available: {available}. Missing (1..{highest}): " +
                      (missing.Count == 0 ? "none" : Ranges(missing)) + ".");

            foreach (TutorialSettings.BlockerIntro intro in tutorials.BlockerIntros)
            {
                if (!catalog.TryGet(intro.level, out TextAsset json))
                {
                    Debug.LogWarning($"[Onboarding] Introduction '{intro.id}' is set for level {intro.level}, whose file " +
                                     $"{LevelCatalog.FileNameFor(intro.level)} is missing. It will show once that level exists.");
                    continue;
                }
                if (LevelJsonLoader.TryParse(json.text, out LevelData level, out _) && !MechanicDetector.LevelUses(level, intro.mechanic))
                    Debug.LogWarning($"[Onboarding] Introduction '{intro.id}' is set for level {intro.level}, but " +
                                     $"{LevelCatalog.FileNameFor(intro.level)} contains no {intro.mechanic}; it will not show there.");
            }
        }

        internal static string Ranges(List<int> numbers)
        {
            var parts = new List<string>();
            for (int i = 0; i < numbers.Count; i++)
            {
                int start = numbers[i];
                while (i + 1 < numbers.Count && numbers[i + 1] == numbers[i] + 1) i++;
                parts.Add(start == numbers[i] ? start.ToString() : $"{start}-{numbers[i]}");
            }
            return string.Join(", ", parts);
        }

        private static Sprite FirstSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null) Debug.LogWarning($"[Onboarding] No sprite at {path}; the overlay uses its built-in fallback.");
            return sprite;
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
