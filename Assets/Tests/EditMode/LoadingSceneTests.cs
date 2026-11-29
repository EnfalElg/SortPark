using System.IO;
using System.Linq;
using BallSort.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>LoadingScene: the launch-only entry scene, its routing decision, its artwork and the build scene list.</summary>
    public class LoadingSceneTests
    {
        private static ProgressionSettings Shipped => AssetDatabase.LoadAssetAtPath<ProgressionSettings>(OnboardingSetup.ProgressionPath);

        [Test]
        public void Routing_OnboardingGoesToTheCurrentLevel_OtherwiseTheMenu()
        {
            ProgressionSettings progression = Shipped;
            Assert.AreEqual("SampleScene", StartupRouter.ChooseScene(progression, 1, false), "Fresh install: Level 1.");
            Assert.AreEqual("SampleScene", StartupRouter.ChooseScene(progression, 5, false), "Player at Level 5: Level 5.");
            Assert.AreEqual("SampleScene", StartupRouter.ChooseScene(progression, 9, false));
            Assert.AreEqual("MainMenu", StartupRouter.ChooseScene(progression, 10, false), "Completed Level 9: the menu.");
            Assert.AreEqual("MainMenu", StartupRouter.ChooseScene(progression, 57, false));
            Assert.AreEqual("SampleScene", StartupRouter.ChooseScene(progression, 57, true), "A pending developer level plays.");
            Assert.AreEqual("MainMenu", StartupRouter.ChooseScene(null, 1, false), "Misconfigured: the menu rather than nothing.");

            var withoutLevel3 = ProgressionSettings.Create(LevelCatalog.Create(progression.Catalog.Entries.Where(e => e.number != 3)));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Onboarding level 3 can't be loaded"));
            Assert.AreEqual("MainMenu", StartupRouter.ChooseScene(withoutLevel3, 3, false), "A missing onboarding level is never substituted.");
        }

        [Test]
        public void BuildScenes_StartWithLoadingScene_ThenMenuAndGameplay()
        {
            string[] enabled = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            CollectionAssert.AreEqual(new[] { OnboardingSetup.LoadingScenePath, GameSessionSetup.MainMenuScenePath, GameSessionSetup.GameScenePath },
                                      enabled.Take(3).ToArray());
            foreach (string path in enabled) Assert.IsTrue(File.Exists(path), $"{path} exists.");
            Assert.AreEqual(Shipped.MainMenuScene, Path.GetFileNameWithoutExtension(enabled[1]));
            Assert.AreEqual(Shipped.GameScene, Path.GetFileNameWithoutExtension(enabled[2]));
        }

        [Test]
        public void LoadingScene_ShowsTheSuppliedArtwork_FillingTheScreen_AndHoldsOnlyTheRouter()
        {
            Scene scene = EditorSceneManager.OpenScene(OnboardingSetup.LoadingScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Image art = roots.SelectMany(r => r.GetComponentsInChildren<Image>(true)).Single(i => i.sprite != null);
                Assert.AreEqual("Assets/Loading arayuz .png", AssetDatabase.GetAssetPath(art.sprite), "The existing loading artwork.");
                Assert.AreSame(Resources.Load<SceneTransitionSettings>(SceneTransitionSettings.ResourceName).LoadingSprite, art.sprite,
                               "The same art the launch overlay shows, so the hand-over is seamless.");
                var fitter = art.GetComponent<AspectRatioFitter>();
                Assert.AreEqual(AspectRatioFitter.AspectMode.EnvelopeParent, fitter.aspectMode, "Covers every aspect ratio: no borders.");
                Assert.AreEqual(art.sprite.rect.width / art.sprite.rect.height, fitter.aspectRatio, 1e-3f, "No distortion.");
                var parent = (RectTransform)art.transform.parent;
                Assert.AreEqual(Vector2.zero, parent.anchorMin);
                Assert.AreEqual(Vector2.one, parent.anchorMax);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, art.canvas.renderMode);
                Assert.IsNotNull(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).SingleOrDefault(), "A camera, so nothing is left uncleared.");

                StartupRouter router = roots.SelectMany(r => r.GetComponentsInChildren<StartupRouter>(true)).Single();
                Assert.AreSame(Shipped, new SerializedObject(router).FindProperty("progression").objectReferenceValue);
                Assert.IsFalse(roots.Any(r => r.GetComponentInChildren<MainMenuController>(true) != null || r.GetComponentInChildren<LevelFlow>(true) != null),
                               "No menu or gameplay systems are duplicated here.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void NothingLoadsLoadingScene_ExceptTheAppLaunch()
        {
            // The launch is Build Index 0; no runtime code loads it by name or index, so it can't reappear later.
            foreach (string file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Editor/")))
            {
                string code = File.ReadAllText(file);
                StringAssert.DoesNotContain("\"LoadingScene\"", code, file);
                StringAssert.DoesNotContain("LoadScene(0", code, file);
                StringAssert.DoesNotContain("LoadSceneAsync(0", code, file);
            }
        }

        [Test]
        public void Levels_ShipAsReferencedAssets_NotEditorOnlyLoading()
        {
            // The catalog's TextAsset references are what puts the level JSON into a build (no AssetDatabase or file paths).
            LevelCatalog catalog = Shipped.Catalog;
            for (int n = 1; n <= 9; n++) Assert.IsTrue(catalog.Contains(n), $"Onboarding level {n} is in the catalog.");
            foreach (LevelCatalog.Entry entry in catalog.Entries)
                StringAssert.StartsWith("Assets/Levels/", AssetDatabase.GetAssetPath(entry.json), $"Level {entry.number}");
            foreach (string file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Editor/")))
            {
                string code = File.ReadAllText(file);
                if (!code.Contains("AssetDatabase")) continue;
                foreach (int index in AllIndexes(code, "AssetDatabase"))
                    Assert.IsTrue(InsideEditorBlock(code, index), $"{file}: AssetDatabase is only used inside #if UNITY_EDITOR.");
            }
        }

        private static System.Collections.Generic.IEnumerable<int> AllIndexes(string text, string value)
        {
            for (int i = text.IndexOf(value, System.StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + 1, System.StringComparison.Ordinal))
                yield return i;
        }

        private static bool InsideEditorBlock(string code, int index)
        {
            int open = code.LastIndexOf("#if UNITY_EDITOR", index, System.StringComparison.Ordinal);
            if (open < 0) return false;
            int close = code.IndexOf("#endif", open, System.StringComparison.Ordinal);
            return close > index;
        }
    }
}
