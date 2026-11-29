using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Adds the Shuffle Booster to the game (Tools ▸ Ball Sort ▸ Set Up Shuffle Booster) without rebuilding anything else:
    /// creates <see cref="ShuffleBoosterSettings"/> (existing values are kept), adds a Shuffle button next to the Extra
    /// Bottle button in the existing HUD prefab (the rest of the HUD is left as it is; the Extra Bottle button only moves
    /// aside from the center to make room), and assigns the settings to the game scene's LevelBootstrapper.
    /// Tools ▸ Ball Sort ▸ Set Up Game Session builds the same button when it regenerates the HUD.
    /// </summary>
    public static class ShuffleBoosterSetup
    {
        public const string SettingsPath = "Assets/Data/ShuffleBoosterSettings.asset";
        public const string ButtonName = "ShuffleButton";
        /// <summary>Horizontal offset of each booster button from the screen's center (reference pixels).</summary>
        public const float BarOffset = 200f;

        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Tools/Ball Sort/Set Up Shuffle Booster")]
        public static void SetUp()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ShuffleBoosterSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<ShuffleBoosterSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            AddHudButton();
            AssignToGameScene(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Shuffle Booster] Settings {SettingsPath}, HUD button and scene wiring are set up.");
        }

        // A copy of the Extra Bottle button (same look and size), recolored and relabeled, side by side with it.
        private static void AddHudButton()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(GameSessionSetup.HudPrefabPath);
            try
            {
                var view = root.GetComponent<GameHudView>();
                Transform extra = root.transform.Find("ExtraBottleButton");
                if (view == null || extra == null)
                {
                    Debug.LogError($"[Shuffle Booster] {GameSessionSetup.HudPrefabPath} has no GameHudView / ExtraBottleButton; run Tools ▸ Ball Sort ▸ Set Up Game Session.");
                    return;
                }

                Transform shuffle = root.transform.Find(ButtonName);
                if (shuffle == null)
                {
                    shuffle = Object.Instantiate(extra.gameObject, root.transform).transform;
                    shuffle.name = ButtonName;
                    shuffle.GetComponent<Image>().color = GameSessionSetup.ShuffleColor;
                    var extraRect = (RectTransform)extra;
                    if (Mathf.Approximately(extraRect.anchoredPosition.x, 0f))
                        extraRect.anchoredPosition = new Vector2(-BarOffset, extraRect.anchoredPosition.y);
                    var rect = (RectTransform)shuffle;
                    rect.anchoredPosition = new Vector2(BarOffset, extraRect.anchoredPosition.y);
                }
                Text label = shuffle.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "Shuffle";

                var so = new SerializedObject(view);
                so.FindProperty("shuffleButton").objectReferenceValue = shuffle.GetComponent<Button>();
                so.FindProperty("shuffleLabel").objectReferenceValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, GameSessionSetup.HudPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Works on the open scene if it is the game scene (left dirty for the user to save), otherwise opens it
        // additively, saves and closes it, so the user's current scene is never replaced.
        private static void AssignToGameScene(ShuffleBoosterSettings settings)
        {
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            LevelBootstrapper bootstrapper = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (bootstrapper == null)
            {
                Debug.LogError($"[Shuffle Booster] {GameScenePath} has no LevelBootstrapper; assign {SettingsPath} manually.");
            }
            else
            {
                var serialized = new SerializedObject(bootstrapper);
                SerializedProperty property = serialized.FindProperty("shuffleBooster");
                if (property.objectReferenceValue != settings)
                {
                    property.objectReferenceValue = settings;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!wasOpen) EditorSceneManager.SaveScene(scene);
                }
            }
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
