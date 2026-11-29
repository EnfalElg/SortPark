using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// Undo in the real gameplay scene: reverse-transfer animation, lids, input locking, HUD and session flow.
    /// Loads SampleScene with a level from Assets/Levels and drives it through the same tap path as the pointer.
    /// </summary>
    public class UndoPlayModeTests : PlayModeTestBase
    {
        // ---------------------------------------------------------------- animation

        [UnityTest]
        public IEnumerator UndoSingleBall_FliesBackOverTheMouths_WithoutSnapping()
        {
            yield return Load(Mixed);                          // top_left = [r, b, r, b], top_right = [b]
            BoardSnapshot initial = Session.Board.CreateSnapshot();
            yield return Move("top_left", "top_right");        // single blue
            Ball moved = View("top_right").Bottle.Top;
            BallView view = Board.GetBallView(moved);
            Vector3 start = view.transform.position;

            Assert.IsTrue(Controller.TryUndo());
            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(initial), "Model restored immediately.");
            Vector3 target = View("top_left").GetSlotPosition(3);

            yield return null;
            Assert.Greater(Vector3.Distance(view.transform.position, target), 0.05f, "The ball must fly, not snap.");

            float highest = float.MinValue;
            float t = 0f;
            while (Controller.IsBusy && t < Timeout)
            {
                highest = Mathf.Max(highest, view.transform.position.y);
                t += Time.deltaTime;
                yield return null;
            }
            float mouths = Mathf.Max(View("top_left").MouthPosition.y, View("top_right").MouthPosition.y);
            Assert.Greater(highest, mouths, "Curved path out of one bottle and into the other.");
            Assert.Greater(Vector3.Distance(start, target), 0.1f);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator UndoFullGroup_KeepsOrder_AndBallsNeverOverlap()
        {
            yield return Load("level_prototype.json");        // b1 = [red, blue], b2 = [blue, blue]
            BoardSnapshot initial = Session.Board.CreateSnapshot();
            yield return Move("b2", "b1");                    // both blues of b2 move as one group
            Assume.That(Session.Board.GetBottle("b2").IsEmpty, Is.True);
            List<BallView> group = new[] { 2, 3 }.Select(i => Board.GetBallView(View("b1").Bottle.GetBall(i))).ToList();

            Assert.IsTrue(Controller.TryUndo());
            float minimum = group[0].Radius * 2f * 0.95f;
            float t = 0f;
            while (Controller.IsBusy && t < Timeout)
            {
                Assert.GreaterOrEqual(Vector3.Distance(group[0].transform.position, group[1].transform.position), minimum, "Group balls overlap.");
                t += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(initial), "Original order restored.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator UndoPartialTransferThatCompletedABottle_RemovesTheLid_AndBottleIsPlayableAgain()
        {
            yield return Load("level_completion_test.json"); // mix = [blue, red, red], pair = [red] (capacity 2)
            BoardSnapshot initial = Session.Board.CreateSnapshot();
            yield return Move("mix", "pair");                 // partial: one red fits and completes "pair"
            BottleView pair = View("pair");
            Assume.That(pair.Bottle.IsCompleted, Is.True);
            Assume.That(pair.IsLidClosed, Is.True);

            yield return UndoAndWait();

            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.IsFalse(pair.Bottle.IsCompleted);
            Assert.IsFalse(pair.IsLidClosed, "Lid removed.");
            Assert.IsFalse(pair.GetComponentsInChildren<ParticleSystem>().Any(p => p.isEmitting), "Completion VFX stopped.");
            Assert.IsTrue(View("done").IsLidClosed, "A bottle completed in the level data keeps its lid.");
            AssertAtRest();

            Tap("pair");
            yield return WaitWhileBusy();
            Assert.AreEqual(pair, Controller.SelectedBottle, "Selectable again.");
            Tap(null);
            yield return WaitWhileBusy();
        }

        [UnityTest]
        public IEnumerator RepeatedMoveUndoCycles_LeaveNoDrift()
        {
            yield return Load(Mixed);
            BoardSnapshot initial = Session.Board.CreateSnapshot();

            for (int cycle = 0; cycle < 5; cycle++)
            {
                yield return Move("top_left", "top_right");
                yield return Move("top_middle", "bottom_right");
                Assume.That(Session.History.Count, Is.EqualTo(2));
                yield return UndoAndWait();
                yield return UndoAndWait();
                AssertAtRest();
            }

            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.AreEqual(0, Session.History.Count);
        }

        // ---------------------------------------------------------------- input and history

        [UnityTest]
        public IEnumerator InputAndUndo_AreBlockedWhileAnUndoAnimates()
        {
            yield return Load(Mixed);
            yield return Move("top_left", "top_right");
            yield return Move("top_middle", "bottom_right");
            Assume.That(Session.History.Count, Is.EqualTo(2));
            Button undoButton = FindHudButton("UndoButton");

            Assert.IsTrue(Controller.TryUndo());
            yield return null;
            Assert.IsTrue(Controller.IsBusy);
            Assert.IsFalse(Controller.CanUndo);
            Assert.IsFalse(Controller.TryUndo(), "A second undo must wait.");
            Assert.IsFalse(undoButton.interactable, "HUD Undo disabled during the animation.");

            Tap("top_left");
            Tap("top_right");
            Assert.IsNull(Controller.SelectedBottle, "Taps are ignored during undo.");
            Assert.AreEqual(1, Session.History.Count);

            yield return WaitWhileBusy();
            yield return null;
            Assert.IsTrue(undoButton.interactable, "One move left to undo.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator CancelledSelectionsAndInvalidMoves_DoNotEnterHistory()
        {
            yield return Load("level_completion_test.json");

            Tap("mix");
            yield return WaitWhileBusy();
            Tap("mix");                                        // cancel on the same bottle
            yield return WaitWhileBusy();
            Tap("mix");
            yield return WaitWhileBusy();
            Tap(null);                                         // cancel on empty space
            yield return WaitWhileBusy();
            yield return Move("mix", "blues");                // red onto blue: rejected

            Assert.AreEqual(0, Session.History.Count);
            Assert.IsFalse(Controller.CanUndo);
            yield return null;
            Assert.IsFalse(FindHudButton("UndoButton").interactable, "Nothing to undo.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator UndoWithASelection_DropsItBackFirst()
        {
            yield return Load(Mixed);
            BoardSnapshot initial = Session.Board.CreateSnapshot();
            yield return Move("top_left", "top_right");
            Tap("top_right");                                  // lift the group that includes the moved ball
            yield return WaitWhileBusy();
            Assume.That(Controller.SelectedBottle, Is.EqualTo(View("top_right")));

            Assert.IsTrue(Controller.TryUndo());
            yield return WaitWhileBusy();
            yield return WaitWhileBusy();                      // drop back, then the undo flight

            Assert.IsNull(Controller.SelectedBottle);
            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.AreEqual(0, Session.History.Count);
            AssertAtRest();
        }

        // ---------------------------------------------------------------- session

        [UnityTest]
        public IEnumerator UndoIsUnavailableOnTheNoAvailableMovesScreen()
        {
            yield return Load("level_no_moves_test.json");
            BoardSnapshot initial = Session.Board.CreateSnapshot();
            yield return Move("left", "middle");
            NoMovesView overlay = NoMovesOverlay;
            float t = 0f;
            while (!overlay.IsShown && t < Timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Assume.That(overlay.IsShown, Is.True);

            Button undoButton = FindHudButton("UndoButton");
            Assert.IsFalse(undoButton.interactable, "Undo is not offered on the No Available Moves screen.");
            undoButton.onClick.Invoke();
            Assert.IsFalse(Controller.TryUndo());
            Assert.IsTrue(overlay.IsShown);
            Assert.AreEqual(GameSessionState.NoAvailableMoves, Session.State);
            Assert.AreEqual(1, Session.History.Count);
            Assert.IsFalse(Session.Board.CreateSnapshot().ContentEquals(initial));
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator NoUndoAfterTheWin()
        {
            yield return Load("level_completion_test.json");
            yield return Move("mix", "reds");
            yield return Move("mix", "pair");
            yield return Move("mix", "blues");                // wins
            Assume.That(Session.State, Is.EqualTo(GameSessionState.Won));
            yield return null;

            Assert.IsFalse(Controller.CanUndo);
            Assert.IsFalse(Controller.TryUndo());
            Assert.IsFalse(FindHudButton("UndoButton").interactable);
            Assert.AreEqual(3, Session.History.Count, "History untouched.");
        }

        [UnityTest]
        public IEnumerator NewLevelAndRestart_StartWithEmptyUndoHistory()
        {
            yield return Load(Mixed);
            Assert.AreEqual(0, Session.History.Count);
            Assert.IsFalse(Controller.CanUndo);

            yield return Move("top_left", "top_right");
            Assume.That(Controller.CanUndo, Is.True);
            level.SessionController.Restart();
            yield return null;

            Assert.AreEqual(0, Session.History.Count);
            Assert.IsFalse(Controller.CanUndo);
            Assert.IsFalse(FindHudButton("UndoButton").interactable);
            AssertAtRest();

            yield return Load("level_completion_test.json");   // a fresh level, fresh session
            Assert.AreEqual(0, Session.History.Count);
            Assert.IsFalse(Controller.CanUndo);
        }
    }
}
