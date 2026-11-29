using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Set Up Gameplay Area Bounds: puts a <see cref="GameplayAreaBounds"/> on the gameplay canvas and
    /// points it at the visible HUD: top = the level badge and the Settings button (not its hidden dropdown); bottom = the
    /// Undo, Shuffle and Extra Bottle buttons (their count / price badges are created as their children). Safe to run again.
    /// </summary>
    public static class GameplayAreaSetup
    {
        [MenuItem("Tools/Ball Sort/Set Up Gameplay Area Bounds")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();

            GameHudView hud = roots.SelectMany(r => r.GetComponentsInChildren<GameHudView>(true)).FirstOrDefault();
            if (hud == null)
            {
                Debug.LogError($"[GameplayArea] {GameSessionSetup.GameScenePath} has no GameHudView.");
                return;
            }
            Canvas canvas = hud.GetComponentInParent<Canvas>(true).rootCanvas;

            var serializedHud = new SerializedObject(hud);
            var bottom = new List<RectTransform>();
            foreach (string field in new[] { "undoButton", "shuffleButton", "extraBottleButton" })
            {
                var button = serializedHud.FindProperty(field).objectReferenceValue as Button;
                if (button != null) bottom.Add((RectTransform)button.transform);
                else Debug.LogWarning($"[GameplayArea] GameHudView.{field} is not assigned.");
            }

            var top = new List<RectTransform>();
            LevelBadgeView badge = roots.SelectMany(r => r.GetComponentsInChildren<LevelBadgeView>(true)).FirstOrDefault();
            if (badge != null) top.Add((RectTransform)badge.transform);
            else Debug.LogWarning("[GameplayArea] No level badge in the gameplay scene.");
            SettingsMenuAnimator settings = roots.SelectMany(r => r.GetComponentsInChildren<SettingsMenuAnimator>(true)).FirstOrDefault();
            var settingsButton = settings != null ? new SerializedObject(settings).FindProperty("settingsButton").objectReferenceValue as Button : null;
            if (settingsButton != null) top.Add((RectTransform)settingsButton.transform);
            else Debug.LogWarning("[GameplayArea] No Settings button found.");

            GameplayAreaBounds bounds = canvas.GetComponent<GameplayAreaBounds>();
            if (bounds == null) bounds = canvas.gameObject.AddComponent<GameplayAreaBounds>();
            bounds.SetElements(top.ToArray(), bottom.ToArray());
            EditorUtility.SetDirty(bounds);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[GameplayArea] Top HUD: {string.Join(", ", top.Select(t => t.name))}; bottom HUD: {string.Join(", ", bottom.Select(t => t.name))}.");
            if (!Application.isBatchMode && !string.IsNullOrEmpty(previous) && System.IO.File.Exists(previous))
                EditorSceneManager.OpenScene(previous);
        }

        /// <summary>Entry point for <c>-executeMethod BallSort.EditorTools.GameplayAreaSetup.SetUpBatch</c>.</summary>
        public static void SetUpBatch() => SetUp();
    }
}
