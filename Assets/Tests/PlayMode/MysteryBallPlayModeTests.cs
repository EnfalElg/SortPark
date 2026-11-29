using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Mystery Balls in the real gameplay scene (level_mystery_test): hidden visuals, the reveal after the transfer
    /// lands, input locking, stacked reveals, undo / restart / resync and a full playthrough.
    /// left = [blue, ?red, red, red], right = [red, ?blue, ?blue, blue], helper_a and helper_b empty.
    /// </summary>
    public class MysteryBallPlayModeTests : PlayModeTestBase
    {
        private const string MysteryLevel = "level_mystery_test.json";

        private BallView BallViewAt(string bottle, int slot) => Board.GetBallView(View(bottle).Bottle.GetBall(slot));

        private static void AssertShowsHidden(BallView view, bool hidden)
        {
            Assert.AreEqual(hidden, view.ShowsHidden, $"{view.name} hidden state.");
            Assert.AreEqual(hidden, view.MysteryRenderer.enabled, $"{view.name} mystery sprite.");
            Assert.AreEqual(!hidden, view.RealRenderer.enabled, $"{view.name} real sprite.");
            Assert.AreEqual(1f, view.MysteryRenderer.color.a, 1e-4f, "No stale opacity.");
        }

        /// <summary>The visible ball (real or mystery) has exactly the slot's diameter and is centred on the ball.</summary>
        private static void AssertSpritesAtRest(BallView view)
        {
            foreach (SpriteRenderer renderer in new[] { view.RealRenderer, view.MysteryRenderer })
            {
                Bounds bounds = renderer.bounds;
                Assert.AreEqual(view.Radius * 2f, bounds.size.y * 0.9949f, view.Radius * 0.02f, $"{renderer.name} size.");
                Assert.Less(Vector2.Distance(bounds.center, view.transform.position), view.Radius * 0.02f, $"{renderer.name} centred.");
            }
        }

        [UnityTest]
        public IEnumerator HiddenBalls_ShowTheMysterySprite()
        {
            yield return Load(MysteryLevel);

            foreach (BallView view in AllBallViews())
            {
                AssertShowsHidden(view, view.Ball.IsMystery);
                AssertSpritesAtRest(view);
            }
            Assert.AreEqual("Mystery ball f_0", BallViewAt("left", 1).MysteryRenderer.sprite.name);
        }

        [UnityTest]
        public IEnumerator Reveal_StartsAfterTheTransferLands_GrowsFromTheCentre_AndLocksInput()
        {
            yield return Load(MysteryLevel);
            BallView mystery = BallViewAt("left", 1);
            Vector3 slot = mystery.transform.position;

            Tap("left");
            yield return WaitWhileBusy();
            Tap("helper_a");
            Assert.IsTrue(mystery.Ball.IsHidden == false, "Revealed in the model at once.");

            BallView[] moving = { BallViewAt("helper_a", 0), BallViewAt("helper_a", 1) };
            float minScale = 1f;
            bool revealStarted = false;
            float t = 0f;
            while (Controller.IsBusy && t < Timeout)
            {
                if (!revealStarted && mystery.IsRevealing)
                {
                    revealStarted = true;
                    Assert.IsFalse(moving.Any(b => b.IsMoving), "The reveal waits for the transfer to land.");
                }
                if (!revealStarted) Assert.IsTrue(mystery.ShowsHidden || mystery.MysteryRenderer.enabled, "Still a mystery while the transfer flies.");
                if (revealStarted && mystery.RealRenderer.enabled)
                {
                    Transform sprite = mystery.RealRenderer.transform;
                    Assert.AreEqual(sprite.localScale.x, sprite.localScale.y, 1e-5f, "Uniform growth, no distortion.");
                    Assert.Less(Vector2.Distance(mystery.RealRenderer.bounds.center, slot), mystery.Radius * 0.03f, "Grows out of the slot's centre.");
                    minScale = Mathf.Min(minScale, mystery.RealRenderer.bounds.size.y * 0.9949f / (mystery.Radius * 2f));

                    Tap("helper_a");
                    Assert.IsNull(Controller.SelectedBottle, "Input is locked during the reveal.");
                }
                t += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(revealStarted, "No reveal animation played.");
            Assert.Less(minScale, 0.35f, "The real ball starts tiny.");
            AssertShowsHidden(mystery, false);
            AssertSpritesAtRest(mystery);
            Assert.Less(Vector3.Distance(slot, mystery.transform.position), Epsilon, "The revealed ball stayed in its slot.");
            Assert.AreEqual(1, Session.History.Count);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator StackedMysteryBalls_RevealOneAtATime()
        {
            yield return Load(MysteryLevel);

            yield return Move("right", "helper_b");
            AssertShowsHidden(BallViewAt("right", 2), false);
            AssertShowsHidden(BallViewAt("right", 1), true);

            yield return Move("right", "helper_b");
            Assert.AreEqual(2, View("helper_b").Bottle.Count, "The hidden ball below didn't join.");
            AssertShowsHidden(BallViewAt("right", 1), false);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Undo_HidesTheBallAgainWithoutAnimation()
        {
            yield return Load(MysteryLevel);
            BallView mystery = BallViewAt("left", 1);
            yield return Move("left", "helper_a");
            Assume.That(mystery.ShowsHidden, Is.False);

            Assert.IsTrue(Controller.TryUndo());
            AssertShowsHidden(mystery, true);
            Assert.IsFalse(mystery.IsRevealing);
            yield return WaitWhileBusy();

            AssertShowsHidden(mystery, true);
            AssertSpritesAtRest(mystery);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator RestartMidReveal_LeavesNoStaleState()
        {
            yield return Load(MysteryLevel);
            BallView mystery = BallViewAt("left", 1);
            Tap("left");
            yield return WaitWhileBusy();
            Tap("helper_a");
            float t = 0f;
            while (!mystery.IsRevealing && t < Timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
            yield return null;
            Assume.That(mystery.IsRevealing, Is.True);

            level.SessionController.Restart();

            Assert.IsFalse(mystery.IsRevealing);
            Assert.IsFalse(Controller.IsBusy);
            AssertShowsHidden(mystery, true);
            AssertSpritesAtRest(mystery);
            Assert.IsFalse(Object.FindObjectsByType<MysteryRevealVFX>(FindObjectsSortMode.None).Any(v => v.IsPlaying), "Reveal VFX cleared.");
            yield return new WaitForSeconds(0.6f);
            AssertShowsHidden(mystery, true);                       // no stale tween wakes up
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator ResyncMidTransfer_ShowsTheRevealedBallAtOnce()
        {
            yield return Load(MysteryLevel);
            BallView mystery = BallViewAt("left", 1);
            Tap("left");
            yield return WaitWhileBusy();
            Tap("helper_a");
            yield return null;

            Controller.Resync();

            Assert.IsFalse(mystery.IsRevealing, "No replay on resync.");
            AssertShowsHidden(mystery, false);
            AssertSpritesAtRest(mystery);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator FullPlaythrough_RevealsEverything_AndWins()
        {
            yield return Load(MysteryLevel);

            yield return Move("left", "helper_a");                 // two reds; reveals the red below
            yield return Move("left", "helper_a");                 // the revealed red joins them
            yield return Move("right", "helper_b");                // blue; reveals the upper hidden blue
            yield return Move("right", "helper_b");                // reveals the lower hidden blue
            yield return Move("right", "helper_b");
            yield return Move("right", "helper_a");                // fourth red: completes helper_a
            yield return Move("left", "helper_b");                 // fourth blue: completes helper_b

            Assert.AreEqual(GameSessionState.Won, Session.State);
            Assert.IsTrue(AllBallViews().All(v => !v.ShowsHidden));
        }
    }
}
