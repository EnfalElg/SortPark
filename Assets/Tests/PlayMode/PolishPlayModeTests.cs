using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>Selection idle wiggle and the Shuffle button's disabled look, on a test level (free play).</summary>
    public class SelectionIdlePlayModeTests : PlayModeTestBase
    {
        private BallTransferAnimator Animator => level.Animator;

        [UnityTest]
        public IEnumerator IdleWiggle_StartsAfterTheDelay_StopsOnTap_AndTheTransferStaysExact()
        {
            yield return Load(Mixed); // top_middle = [b, r] -> bottom_left = [r]
            Tap("top_middle");
            yield return WaitWhileBusy();
            BallView lifted = Board.GetBallView(View("top_middle").Bottle.Top);
            Vector3 hover = lifted.transform.position;
            Quaternion rest = lifted.transform.localRotation;

            Assert.IsTrue(Animator.IsIdleAttentionArmed, "The idle timer starts with the selection.");
            yield return new WaitForSeconds(4.3f);
            Assert.IsFalse(Animator.IsIdleAttentionPlaying, "Nothing happens before about 5 seconds.");
            yield return WaitUntil(() => Animator.IsIdleAttentionPlaying, 2f, "the idle wiggle");
            yield return WaitUntil(() => Quaternion.Angle(lifted.transform.localRotation, rest) > 0.5f, 2f, "the ball to wobble");

            Tap("bottom_left");
            Assert.IsFalse(Animator.IsIdleAttentionArmed, "Any interaction stops the wiggle at once.");
            yield return WaitWhileBusy();
            Assert.AreEqual(2, View("bottom_left").Bottle.Count, "The transfer went through.");
            AssertAtRest();
            Assert.Less(Quaternion.Angle(lifted.transform.localRotation, Quaternion.identity), 0.01f);
            Assert.IsFalse(Animator.IsIdleAttentionArmed, "No selection, no timer.");
            Assert.AreNotEqual(hover, lifted.transform.position);
        }

        [UnityTest]
        public IEnumerator IdleWiggle_CancelRestoresThePoseExactly_AndRestartCleansUp()
        {
            yield return Load(Mixed);
            Tap("top_middle");
            yield return WaitWhileBusy();
            BallView lifted = Board.GetBallView(View("top_middle").Bottle.Top);
            Vector3 hover = lifted.transform.position;
            yield return WaitUntil(() => Animator.IsIdleAttentionPlaying, 7f, "the idle wiggle");
            yield return new WaitForSeconds(0.15f);

            Controller.SimulateTap(null); // cancel
            Assert.IsFalse(Animator.IsIdleAttentionArmed);
            Assert.Less(Vector3.Distance(lifted.transform.position, hover), 1e-4f, "Stopping restores the exact hover pose first.");
            yield return WaitWhileBusy();
            AssertAtRest();

            Tap("top_middle");
            yield return WaitWhileBusy();
            Assert.IsTrue(Animator.IsIdleAttentionArmed);
            level.SessionController.Restart();
            Assert.IsFalse(Animator.IsIdleAttentionArmed, "Restart leaves no idle tween behind.");
            yield return null;
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator DisabledShuffle_KeepsItsColours_AndStillIgnoresTaps()
        {
            yield return Load(Mixed);
            Button shuffle = FindHudButton("ShuffleButton");
            var hud = Object.FindFirstObjectByType<GameHudView>();
            int requests = 0;
            void Count() => requests++;
            hud.ShuffleRequested += Count;

            Assert.AreEqual(Selectable.Transition.None, shuffle.transition, "No tint / sprite swap on the Shuffle art.");
            Color imageColor = shuffle.targetGraphic.color;
            shuffle.interactable = false;
            // Same frame (the HUD re-evaluates interactability every Update).
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            shuffle.OnPointerClick(click);
            Assert.AreEqual(0, requests, "A disabled Shuffle still does nothing.");
            hud.ShuffleRequested -= Count;

            for (int i = 0; i < 3; i++)
            {
                shuffle.interactable = false;
                yield return null;
                Assert.AreEqual(Color.white, shuffle.targetGraphic.canvasRenderer.GetColor(), "Not greyed out.");
                Assert.AreEqual(imageColor, shuffle.targetGraphic.color);
            }
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout, string what)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }
    }

    /// <summary>Main menu label and navigation, the iris transition and the loading screen.</summary>
    public class MenuAndTransitionPlayModeTests
    {
        private MemoryKeyValueStore store;

        [UnitySetUp]
        public IEnumerator WaitForIdleTransition()
        {
            float t = 0f;
            while (SceneTransition.IsBusy && t < 8f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests(); // menu loads here are normal visits, never launch routing
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            float t = 0f;
            while (SceneTransition.IsBusy && t < 8f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            GameSaveStore.OverrideForTests(null);
        }

        private static IEnumerator LoadMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string what, float timeout = 8f)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        [UnityTest]
        public IEnumerator PlayButton_ShowsTheNextSavedLevel_AndFollowsChanges()
        {
            yield return LoadMenu();
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            Assert.AreEqual("Level 1", menu.PlayLabelText, "New player.");

            var progress = new LevelProgress(store);
            progress.SetCurrentLevel(10);
            Assert.AreEqual("Level 10", menu.PlayLabelText, "Completed Level 9.");
            progress.SetCurrentLevel(25);
            Assert.AreEqual("Level 25", menu.PlayLabelText, "Completed Level 24.");

            yield return LoadMenu();
            Assert.AreEqual("Level 25", Object.FindFirstObjectByType<MainMenuController>().PlayLabelText, "Read from the save on every visit.");
        }

        [UnityTest]
        public IEnumerator Iris_CoversBeforeLoading_ThenRevealsTheScene_WithoutLoadingArt()
        {
            new LevelProgress(store).SetCurrentLevel(5); // a tutorial-free level
            yield return LoadMenu();

            bool coveredAtEvent = false, coveredWhenLoaded = false, loadingWhenLoaded = false;
            string sceneAtCover = null;
            Sprite shownArt = null;
            AspectRatioFitter fitter = null;
            void OnCovered()
            {
                coveredAtEvent = SceneTransition.IsFullyCovered;
                sceneAtCover = SceneManager.GetActiveScene().name;
            }
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                coveredWhenLoaded = SceneTransition.IsFullyCovered;
                loadingWhenLoaded = SceneTransition.LoadingVisible;
                shownArt = SceneTransition.LoadingImage != null ? SceneTransition.LoadingImage.sprite : null;
                fitter = SceneTransition.LoadingImage != null ? SceneTransition.LoadingImage.GetComponent<AspectRatioFitter>() : null;
            }
            SceneTransition.Covered += OnCovered;
            SceneManager.sceneLoaded += OnLoaded;
            try
            {
                Object.FindFirstObjectByType<MainMenuController>().Play();
                yield return null;
                Assert.IsTrue(SceneTransition.IsBusy);
                Assert.IsTrue(SceneTransition.BlocksInput, "Input is blocked during the transition.");
                Assert.IsFalse(SceneTransition.TryLoad("SampleScene"), "Repeated requests never start a second transition.");
                Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "Nothing loads before the screen is covered.");

                yield return WaitUntil(() => !SceneTransition.IsBusy, "the transition to finish");
            }
            finally
            {
                SceneTransition.Covered -= OnCovered;
                SceneManager.sceneLoaded -= OnLoaded;
            }

            Assert.IsTrue(coveredAtEvent, "Fully closed before loading.");
            Assert.AreEqual("MainMenu", sceneAtCover);
            Assert.IsTrue(coveredWhenLoaded, "The new scene appears only under full cover.");
            Assert.IsFalse(loadingWhenLoaded, "Menu -> gameplay shows no loading artwork (launch only).");
            if (shownArt != null)
            {
                StringAssert.StartsWith("Loading arayuz", shownArt.name, "The launch artwork is the supplied one.");
                Assert.AreEqual(AspectRatioFitter.AspectMode.EnvelopeParent, fitter.aspectMode, "It fills the screen without distortion.");
                Assert.AreEqual(shownArt.rect.width / shownArt.rect.height, fitter.aspectRatio, 1e-3f);
            }

            Assert.AreEqual("SampleScene", SceneManager.GetActiveScene().name, "The destination is revealed.");
            Assert.IsFalse(SceneTransition.BlocksInput, "Nothing keeps blocking input afterwards.");
            Assert.IsFalse(SceneTransition.LoadingVisible);
            Assert.AreEqual(1, Object.FindObjectsByType<SceneTransition>(FindObjectsSortMode.None).Length, "One persistent transition.");
        }
    }
}
