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
        public void WinResultPanel_IsWiredAndShowsTapToContinue()
        {
            var view = Load<GameObject>("Assets/Prefabs/UI/WinResultPanel.prefab").GetComponent<WinResultView>();
            Assert.IsNotNull(view);
            AssertAssigned(view, "settings", "backdrop", "panel", "tapPrompt", "tapArea");

            Assert.IsTrue(view.GetComponentsInChildren<Text>(true).Any(t => t.text == "Tap to continue"));
            var group = view.GetComponent<CanvasGroup>();
            Assert.AreEqual(0f, group.alpha, "Hidden until the session reports a win.");
            Assert.IsFalse(group.blocksRaycasts);
        }

        [Test]
        public void NoMovesPanel_OffersOnlyWorkingOptionsAsInteractable()
        {
            var view = Load<GameObject>("Assets/Prefabs/UI/NoMovesPanel.prefab").GetComponent<NoMovesView>();
            Assert.IsNotNull(view);
            AssertAssigned(view, "settings", "dim", "message", "options", "restartButton", "extraBottleButton", "watchAdButton");
            Assert.IsFalse(FindButton(view, "ExtraBottleButton").GetComponentsInChildren<Text>(true).Any(t => t.text.Contains("Coin")),
                           "No coin cost is shown while there is no economy.");

            Assert.IsTrue(view.GetComponentsInChildren<Text>(true).Any(t => t.text == "No Available Moves"));
            Assert.IsTrue(FindButton(view, "ExtraBottleButton").interactable, "Extra Bottle continues the level (free while testing).");
            Assert.IsFalse(FindButton(view, "WatchAdButton").interactable, "Rewarded ads are not implemented yet.");
            Assert.IsTrue(FindButton(view, "RestartButton").interactable);
            Assert.IsFalse(view.GetComponent<CanvasGroup>().blocksRaycasts, "Hidden until the session reports no moves.");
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
                Assert.Greater(hud.transform.GetSiblingIndex(), noMoves.transform.GetSiblingIndex(), "Undo must stay reachable above the No Available Moves dim.");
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
