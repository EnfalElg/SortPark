using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.Tests
{
    // Checks the generated session UI inside the Unity Editor (Test Runner ▸ EditMode).
    // Run Tools ▸ Ball Sort ▸ Set Up Game Session first.
    public class GameSessionSetupTests
    {
        private const string Hint = "Run Tools ▸ Ball Sort ▸ Set Up Game Session.";

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} was not generated. {Hint}");
            return asset;
        }

        private static void AssertAssigned(Object component, params string[] fields)
        {
            var serialized = new SerializedObject(component);
            foreach (string field in fields)
                Assert.IsNotNull(serialized.FindProperty(field).objectReferenceValue, $"{component.GetType().Name}.{field} is not assigned.");
        }

        private static Button FindButton(Component root, string name)
        {
            Button button = root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
            Assert.IsNotNull(button, $"No button '{name}' in {root.name}.");
            return button;
        }

        [Test]
        public void WinResultPanel_IsTheYouWonPopup_WithItsArt()
        {
            var view = Load<GameObject>("Assets/Prefabs/UI/WinResultPanel.prefab").GetComponent<WinResultView>();
            Assert.IsNotNull(view, "Run Tools ▸ Ball Sort ▸ Set Up Win Panel, Refill Lives and Level Badge.");
            var serialized = new SerializedObject(view);
            foreach (string art in new[] { "panelArt", "headerArt", "trophyArt", "coinArt", "buttonArt" })
                Assert.IsNotNull(serialized.FindProperty(art).FindPropertyRelative("sprite").objectReferenceValue, $"WinResultView.{art} has no sprite.");
            AssertAssigned(view, "glowSprite", "sparkleSprite");
            Assert.AreEqual("You Won!", serialized.FindProperty("title").stringValue);
            Assert.AreEqual(0, view.transform.childCount, "The content is built in code (no leftover old layout).");
        }

        [Test]
        public void NoMovesPanel_IsTheOutOfMovesPopup_WithItsArt()
        {
            var view = Load<GameObject>("Assets/Prefabs/UI/NoMovesPanel.prefab").GetComponent<NoMovesView>();
            Assert.IsNotNull(view, "Run Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves and Font.");
            var serialized = new SerializedObject(view);
            foreach (string art in new[] { "panelArt", "headerArt", "closeArt", "boosterIconArt", "continueButtonArt", "tryAgainButtonArt",
                                           "coinArt", "brokenHeartArt" })
                Assert.IsNotNull(serialized.FindProperty(art).FindPropertyRelative("sprite").objectReferenceValue, $"NoMovesView.{art} has no sprite.");
            Assert.AreEqual("Out of Moves", serialized.FindProperty("title").stringValue);
            Assert.AreEqual(0, view.transform.childCount, "The content is built in code from the art (no leftover old layout).");
            if (view.TryGetComponent(out CanvasGroup group)) Assert.AreEqual(1f, group.alpha, "The root never hides the popup.");
        }

        [Test]
        public void Hud_HasUndoAndRestartButtons_WithoutAUseCounter()
        {
            var view = Load<GameObject>("Assets/Prefabs/UI/GameHUD.prefab").GetComponent<GameHudView>();
            Assert.IsNotNull(view);
            AssertAssigned(view, "undoButton", "restartButton", "extraBottleButton");

            Text[] undoTexts = FindButton(view, "UndoButton").GetComponentsInChildren<Text>(true);
            CollectionAssert.AreEqual(new[] { "Undo" }, undoTexts.Select(t => t.text).ToArray(), "Undo is free: no counter or price.");
        }

        [Test]
        public void Confetti_IsShortAndIdleUntilPlayed()
        {
            var confetti = Load<GameObject>("Assets/Prefabs/VFX/ConfettiCelebration.prefab").GetComponent<ConfettiCelebration>();
            Assert.IsNotNull(confetti);
            AssertAssigned(confetti, "leftCannon", "rightCannon");

            foreach (ParticleSystem system in confetti.GetComponentsInChildren<ParticleSystem>(true))
            {
                Assert.IsFalse(system.main.playOnAwake, $"{system.name} must not play on awake.");
                Assert.IsFalse(system.main.loop, $"{system.name} must not loop.");
                Assert.LessOrEqual(system.main.duration + system.main.startLifetime.constantMax, 4f, "Keep the celebration short.");
                Assert.IsNotNull(system.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            }
        }

        [Test]
        public void GameScene_IsWired()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                GameSessionController controller = roots.SelectMany(go => go.GetComponentsInChildren<GameSessionController>(true)).FirstOrDefault();
                Assert.IsNotNull(controller, Hint);
                AssertAssigned(controller, "settings", "worldCamera", "hud", "winResult", "noMoves", "confetti");
                Assert.AreEqual("MainMenu", new SerializedObject(controller).FindProperty("mainMenuScene").stringValue);

                LevelBootstrapper bootstrapper = roots.SelectMany(go => go.GetComponentsInChildren<LevelBootstrapper>(true)).Single();
                AssertAssigned(bootstrapper, "sessionController", "extraBottle");
                Assert.IsTrue(roots.Any(go => go.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true) != null), "UI needs an EventSystem.");

                var serialized = new SerializedObject(controller);
                var hud = (GameHudView)serialized.FindProperty("hud").objectReferenceValue;
                var noMoves = (NoMovesView)serialized.FindProperty("noMoves").objectReferenceValue;
                var win = (WinResultView)serialized.FindProperty("winResult").objectReferenceValue;
                Assert.Greater(noMoves.transform.GetSiblingIndex(), hud.transform.GetSiblingIndex(), "Out of Moves is modal: drawn above the HUD.");
                Assert.Greater(win.transform.GetSiblingIndex(), hud.transform.GetSiblingIndex(), "The win result covers the HUD.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void BuildSettings_ContainTheMainMenuAndTheGameScene()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            CollectionAssert.Contains(scenes, "Assets/Scenes/MainMenu.unity", Hint);
            CollectionAssert.Contains(scenes, "Assets/Scenes/SampleScene.unity");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity"), Hint);
        }
    }
}
