using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// Shared helpers for PlayMode tests: load SampleScene with a level from Assets/TestLevels and drive it through
    /// the same tap path as the pointer.
    /// </summary>
    public abstract class PlayModeTestBase
    {
        protected const float Epsilon = 1e-4f;
        protected const float Timeout = 6f;
        // top_left = [r, b, r, b] (4), top_middle = [b, r] (3), top_right = [b] (5), bottom_left = [r] (2), bottom_right = [] (2)
        protected const string Mixed = "level_mixed_capacity.json";

        protected LevelBootstrapper level;
        protected Dictionary<BallView, Vector3> restScales;

        protected GameSession Session => level.Session;
        protected TransferController Controller => level.Controller;
        protected BoardView Board => level.BoardView;

        // ---------------------------------------------------------------- helpers

        protected IEnumerator Load(string levelFile) =>
            LoadJson(levelFile, File.ReadAllText(Path.Combine(Application.dataPath, "TestLevels", levelFile)));

        /// <summary>Loads SampleScene with a level given as JSON text (e.g. a small layout written in the test).</summary>
        protected IEnumerator LoadJson(string levelFile, string json)
        {
            void Override(Scene scene, LoadSceneMode mode)
            {
                var bootstrapper = Object.FindFirstObjectByType<LevelBootstrapper>();
                if (bootstrapper != null) bootstrapper.OverrideLevel(new TextAsset(json) { name = levelFile });
            }

            SceneManager.sceneLoaded += Override;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            SceneManager.sceneLoaded -= Override;

            level = Object.FindFirstObjectByType<LevelBootstrapper>();
            Assert.IsNotNull(level.Session, $"Level {levelFile} did not load.");
            restScales = AllBallViews().ToDictionary(v => v, v => v.transform.localScale);
        }

        protected IEnumerable<BallView> AllBallViews()
        {
            foreach (BottleView bottle in Board.BottleViews)
                for (int i = 0; i < bottle.Bottle.Count; i++)
                    yield return Board.GetBallView(bottle.Bottle.GetBall(i));
        }

        protected BottleView View(string id) => Board.GetBottleView(id);

        protected void Tap(string id) => Controller.SimulateTap(id == null ? null : View(id));

        protected IEnumerator WaitWhileBusy()
        {
            yield return null;
            float t = 0f;
            while (Controller.IsBusy && t < Timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(Controller.IsBusy, "Animation never finished.");
        }

        protected IEnumerator Move(string from, string to)
        {
            Tap(from);
            yield return WaitWhileBusy();
            Tap(to);
            yield return WaitWhileBusy();
        }

        protected IEnumerator UndoAndWait()
        {
            Assert.IsTrue(Controller.TryUndo(), "Undo was refused.");
            yield return WaitWhileBusy();
        }

        /// <summary>Every ball exactly in its logical slot with its rest scale: no drift, no leftover deformation.</summary>
        protected void AssertAtRest()
        {
            foreach (BottleView bottle in Board.BottleViews)
            {
                for (int i = 0; i < bottle.Bottle.Count; i++)
                {
                    BallView ball = Board.GetBallView(bottle.Bottle.GetBall(i));
                    Assert.Less(Vector3.Distance(ball.transform.position, bottle.GetSlotPosition(i)), Epsilon, $"{ball.name} drifted.");
                    Assert.Less(Vector3.Distance(ball.transform.localScale, restScales[ball]), Epsilon, $"{ball.name} kept a deformation.");
                }
            }
        }

        protected static Button FindButton(string name)
        {
            Button button = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.name == name);
            Assert.IsNotNull(button, $"No '{name}' in the scene. Run Tools ▸ Ball Sort ▸ Set Up Game Session.");
            return button;
        }

        /// <summary>A HUD button (names like ExtraBottleButton also exist on the No Available Moves panel).</summary>
        protected static Button FindHudButton(string name)
        {
            var hud = Object.FindFirstObjectByType<GameHudView>();
            Assert.IsNotNull(hud, "No HUD in the scene. Run Tools ▸ Ball Sort ▸ Set Up Game Session.");
            Button button = hud.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
            Assert.IsNotNull(button, $"No '{name}' on the HUD.");
            return button;
        }

        protected NoMovesView NoMovesOverlay => Object.FindFirstObjectByType<NoMovesView>();

    }
}
