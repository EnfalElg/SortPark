using System.Collections;
using System.Linq;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Magazine Bottles in the real gameplay scene (level_magazine_bottle_test): the hidden reserve, one-ball transfers,
    /// the next ball's emergence (timing, motion, masking, exact rest), the counter, exhaustion, Undo and Restart.
    /// magazine = red over [red, blue, red, blue]; red_jar = [red] (4), spare = [] (2), blue_jar = [blue, blue] (4).
    /// </summary>
    public class MagazineBottlePlayModeTests : PlayModeTestBase
    {
        private const string MagazineLevel = "level_magazine_bottle_test.json";

        private MagazineBottleView Magazine => Board.Magazines.Single();
        private Bottle MagazineBottle => View("magazine").Bottle;
        private BallView Visible => Board.GetBallView(MagazineBottle.Top);
        private float Diameter => Visible.Radius * 2f;

        private static float Squash(BallView ball) => ball.RealRenderer.transform.parent.localScale.y;

        private void AssertMagazineAtRest(int reserve)
        {
            Assert.AreEqual(reserve, MagazineBottle.Magazine.ReserveCount);
            Assert.AreEqual(reserve.ToString(), Magazine.CounterText);
            Assert.IsFalse(Magazine.IsEmerging);
            for (int i = 0; i < MagazineBottle.Count; i++)
            {
                BallView ball = Board.GetBallView(MagazineBottle.GetBall(i));
                bool visible = i == MagazineBottle.Count - 1;
                Assert.IsTrue(ball.ClipsOutsideMasks, $"{ball.name}: clipped by the magazine's mask, set once at build.");
                Assert.AreEqual(!visible, ball.IsConcealed, $"{ball.name}: reserve balls are not drawn at all.");
                Assert.AreEqual(visible, ball.RealRenderer.enabled, $"{ball.name} renderer.");
                Vector3 expected = visible ? Magazine.RestPosition : Magazine.StashPosition;
                Assert.Less(Vector3.Distance(expected, ball.transform.position), Epsilon, $"{ball.name} position.");
            }
            AssertAtRest();
        }

        /// <summary>A reserve ball is not rendered, and it waits entirely inside the mask besides.</summary>
        private void AssertHidden(BallView ball)
        {
            Assert.IsTrue(ball.IsConcealed);
            Assert.IsFalse(ball.RealRenderer.enabled, $"{ball.name} is not drawn.");
            Bounds mask = Magazine.EmergenceMask.bounds, b = ball.RealRenderer.bounds;
            Assert.IsTrue(b.min.x >= mask.min.x && b.max.x <= mask.max.x && b.min.y >= mask.min.y && b.max.y <= mask.max.y,
                          $"{ball.name} waits inside the mask.");
        }

        [UnityTest]
        public IEnumerator Initially_OneBallShows_TheReserveIsHidden_AndTheCounterShowsTheReserve()
        {
            yield return Load(MagazineLevel);

            AssertMagazineAtRest(4);
            Assert.AreEqual("red", Visible.Ball.ColorId);
            for (int i = 0; i < MagazineBottle.Count - 1; i++) AssertHidden(Board.GetBallView(MagazineBottle.GetBall(i)));

            // The visible ball is inside the tube: below the mouth, centred on the tube, standing on the cup.
            Bounds ball = Visible.RealRenderer.bounds;
            Assert.Less(ball.max.y, View("magazine").MouthPosition.y);
            Assert.Greater(ball.center.y, Magazine.EmergenceMask.bounds.max.y, "Above the mask (it covers only the inside below the cup).");
            Assert.AreEqual(Magazine.Tube.bounds.center.x, ball.center.x, Diameter * 0.03f, "Centred in the tube.");
            Assert.IsFalse(Magazine.ShowsExhausted);
        }

        [UnityTest]
        public IEnumerator Transfer_MovesExactlyOneBall_ThenTheNextOneEmerges_OnTimeAndExactly()
        {
            yield return Load(MagazineLevel);
            MagazineBottleSettings settings = Magazine.Settings;
            BallView taken = Visible;
            BallView next = Board.GetBallView(MagazineBottle.Magazine.GetReserveBall(0));
            Vector3 stash = Magazine.StashPosition, rest = Magazine.RestPosition;
            float mouthY = View("magazine").MouthPosition.y;

            Tap("magazine");
            yield return WaitWhileBusy();
            Assert.AreEqual(View("magazine"), Controller.SelectedBottle);
            Assert.Less(Vector3.Distance(stash, next.transform.position), Epsilon, "Lifting the visible ball never pulls the next one up.");

            Tap("red_jar");
            float tapTime = Time.time;
            Assert.AreEqual(2, View("red_jar").Bottle.Count, "Exactly one ball moved.");
            Assert.AreEqual(3, MagazineBottle.Magazine.ReserveCount);

            float started = -1f, maxY = float.MinValue, maxStretch = 1f, minSquash = 1f;
            bool selectableWhileEmerging = false;
            while (Controller.IsBusy && Time.time - tapTime < Timeout)
            {
                if (started < 0f && next.transform.position.y > stash.y + 1e-4f)
                {
                    started = Time.time - tapTime;
                    Assert.Greater(taken.RealRenderer.bounds.min.y, mouthY - Diameter * 0.05f, "The taken ball has cleared the tube.");
                }
                if (started >= 0f)
                {
                    Assert.IsTrue(next.RealRenderer.enabled, "The emerging ball is drawn with its own sprite.");
                    maxY = Mathf.Max(maxY, next.transform.position.y);
                    maxStretch = Mathf.Max(maxStretch, Squash(next));
                    minSquash = Mathf.Min(minSquash, Squash(next));
                    Tap("magazine");
                    selectableWhileEmerging |= Controller.SelectedBottle != null;
                }
                yield return null;
            }

            Assert.GreaterOrEqual(started, settings.EmergenceDelay - 0.02f, "Waits for the taken ball to clear the tube.");
            Assert.Less(started, settings.EmergenceDelay + 0.2f, "Starts promptly.");
            Assert.Greater(maxY, rest.y + settings.OvershootHeight * Diameter * 0.5f, "Overshoots its resting height.");
            Assert.Less(maxY, View("magazine").MouthPosition.y, "...but stays inside the tube.");
            Assert.Greater(maxStretch, 1.04f, "Stretches while rising.");
            Assert.Less(minSquash, 0.95f, "Squashes on landing.");
            Assert.IsFalse(selectableWhileEmerging, "The emerging ball can't be selected.");

            Assert.Less(Vector3.Distance(rest, next.transform.position), 1e-5f, "Ends exactly at the resting position.");
            Assert.AreEqual(1f, Squash(next), 1e-6f, "Ends exactly round.");
            AssertMagazineAtRest(3);
            Assert.AreEqual(1, Session.History.Count);
        }

        [UnityTest]
        public IEnumerator SameColorNextBall_NeedsItsOwnSelection()
        {
            yield return Load(MagazineLevel);
            yield return Move("magazine", "red_jar");

            Assert.AreEqual("red", Visible.Ball.ColorId, "A red emerged...");
            Assert.AreEqual(2, View("red_jar").Bottle.Count, "...but stayed behind.");
            Assert.IsNull(Controller.SelectedBottle);

            yield return Move("magazine", "red_jar");
            Assert.AreEqual(3, View("red_jar").Bottle.Count);
            Assert.AreEqual(2, Session.History.Count);
            AssertMagazineAtRest(2);
        }

        [UnityTest]
        public IEnumerator NothingEntersTheMagazine()
        {
            yield return Load(MagazineLevel);
            BoardSnapshot before = Session.Board.CreateSnapshot();

            yield return Move("red_jar", "magazine");

            Assert.IsTrue(before.ContentEquals(Session.Board.CreateSnapshot()), "Rejected: the ball went back.");
            Assert.AreEqual(0, Session.History.Count);
            AssertMagazineAtRest(4);
        }

        [UnityTest]
        public IEnumerator CounterReachesZero_WithAPlayableLastBall_ThenTheMagazineIsExhausted()
        {
            yield return Load(MagazineLevel);
            foreach (string to in new[] { "red_jar", "red_jar", "blue_jar", "red_jar" })
                yield return Move("magazine", to);

            AssertMagazineAtRest(0);
            Assert.AreEqual("blue", Visible.Ball.ColorId);
            Assert.IsFalse(Magazine.ShowsExhausted, "Counter 0 is not exhausted.");
            Assert.IsTrue(Session.CanSelect(MagazineBottle));

            yield return Move("magazine", "blue_jar");
            float t = 0f;
            while (Magazine.IsChangingState && t < Timeout) { t += Time.deltaTime; yield return null; }

            Assert.IsTrue(MagazineBottle.IsEmpty);
            Assert.IsTrue(Magazine.ShowsExhausted);
            Assert.AreEqual("0", Magazine.CounterText);
            Assert.Less(Magazine.Tube.color.r, 0.9f, "Dimmed.");
            Assert.AreEqual(GameSessionState.Won, Session.State);
            Assert.IsTrue(View("magazine").IsLidClosed, "Capped like a completed bottle once exhausted (visual only).");
            Assert.IsFalse(MagazineBottle.IsCompleted);
        }

        // magazine = red (no reserve), a = [blue], b = [], c = [] (4 each): exhausting the magazine neither wins nor
        // ends the moves, so Undo stays available.
        private IEnumerator LoadSingle() => LoadJson("magazine_single.json", @"{ ""schemaVersion"": 1, ""id"": ""magazine_single"", ""bottles"": [
                { ""id"": ""magazine"", ""type"": ""magazineBottle"", ""position"": [0.5, 0.0], ""visibleBall"": ""red"" },
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.1, 0.7], ""balls"": [ { ""color"": ""blue"" } ] },
                { ""id"": ""b"", ""capacity"": 4, ""position"": [0.5, 0.7], ""balls"": [] },
                { ""id"": ""c"", ""capacity"": 4, ""position"": [0.9, 0.7], ""balls"": [] } ] }");

        [UnityTest]
        public IEnumerator ExhaustedMagazine_CantBeSelected()
        {
            yield return LoadSingle();
            AssertMagazineAtRest(0);

            yield return Move("magazine", "b");
            Assert.IsTrue(Magazine.ShowsExhausted);

            Tap("magazine");
            Assert.IsNull(Controller.SelectedBottle, "Nothing to pick up.");
            yield return Move("a", "magazine");
            Assert.AreEqual(1, View("a").Bottle.Count, "Not a destination.");
            Assert.IsTrue(MagazineBottle.IsEmpty);
        }

        [UnityTest]
        public IEnumerator Undo_SinksTheEmergedBallBack_AndReturnsThePreviousOne()
        {
            yield return Load(MagazineLevel);
            Ball first = MagazineBottle.Top;
            yield return Move("magazine", "red_jar");
            yield return Move("magazine", "red_jar");
            Ball third = MagazineBottle.Top;
            AssertMagazineAtRest(2);

            yield return UndoAndWait();
            AssertMagazineAtRest(3);
            Assert.IsTrue(Board.GetBallView(third).IsConcealed, "The blue went back into hiding.");
            AssertHidden(Board.GetBallView(third));

            yield return UndoAndWait();
            AssertMagazineAtRest(4);
            Assert.AreSame(first, MagazineBottle.Top);
            Assert.AreEqual(1, View("red_jar").Bottle.Count);
        }

        [UnityTest]
        public IEnumerator Undo_ReopensAnExhaustedMagazine()
        {
            yield return LoadSingle();
            yield return Move("magazine", "b");
            float t = 0f;
            while (Magazine.IsChangingState && t < Timeout) { t += Time.deltaTime; yield return null; }
            Assume.That(Magazine.ShowsExhausted);

            yield return UndoAndWait();
            for (t = 0f; Magazine.IsChangingState && t < Timeout; t += Time.deltaTime) yield return null;

            AssertMagazineAtRest(0);
            Assert.IsFalse(Magazine.ShowsExhausted);
            Assert.AreEqual(Color.white, Magazine.Tube.color);
            Assert.IsTrue(Session.CanSelect(MagazineBottle));
        }

        [UnityTest]
        public IEnumerator Restart_DuringEmergence_RestoresTheJsonState_WithNoStaleCallbacks()
        {
            yield return Load(MagazineLevel);
            Tap("magazine");
            yield return WaitWhileBusy();
            Tap("red_jar");
            float wait = Magazine.Settings.EmergenceDelay + Magazine.Settings.RiseDuration * 0.5f;
            for (float t = 0f; t < wait; t += Time.deltaTime) yield return null;
            Assume.That(Magazine.IsEmerging);

            level.SessionController.Restart();
            yield return null;

            AssertMagazineAtRest(4);
            Assert.IsFalse(Controller.IsBusy);
            Assert.AreEqual(0, Session.History.Count);

            // Let every cancelled animation's time pass: nothing may move or change any more.
            for (float t = 0f; t < Magazine.Settings.EmergenceDuration + 1f; t += Time.deltaTime) yield return null;
            AssertMagazineAtRest(4);
            Assert.IsFalse(Controller.IsBusy);
        }

        [UnityTest]
        public IEnumerator FullPlaythrough_LeavesNoTweensBehind()
        {
            yield return Load(MagazineLevel);
            yield return null;
            int idleTweens = DOTween.TotalActiveTweens();

            yield return Move("magazine", "red_jar");
            yield return Move("magazine", "spare");
            yield return UndoAndWait();
            yield return Move("magazine", "red_jar");
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;

            Assert.LessOrEqual(DOTween.TotalActiveTweens(), idleTweens, "Every emergence, counter and undo tween finished and was released.");
            AssertMagazineAtRest(2);
        }
    }
}
