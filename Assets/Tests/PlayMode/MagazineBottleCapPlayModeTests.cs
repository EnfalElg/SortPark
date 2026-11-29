using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The exhausted Magazine Bottle is capped with the standard bottle completion (the same BottleCompletionView light
    /// and cap): never while a ball is still showing, only after the last ball has cleared the tube's opening, seated on
    /// the short tube; Undo lifts it off and Restart resets it. Normal bottle completions are unchanged.
    /// magazine = red over [blue]; a = [blue] (4), b = [] (4), c = [] (4).
    /// </summary>
    public class MagazineBottleCapPlayModeTests : PlayModeTestBase
    {
        private const float CapTime = 3f; // light ascent + lid rise, drop and settle, with margin

        private MagazineBottleView Magazine => Board.Magazines.Single();
        private BottleView MagazineView => View("magazine");
        private Transform Lid => Magazine.CompletionAnchor.Find("Lid");
        private SpriteRenderer LidSprite => Lid.GetComponentInChildren<SpriteRenderer>(true);

        private IEnumerator LoadMagazine() => LoadJson("magazine_cap.json", @"{ ""schemaVersion"": 1, ""id"": ""magazine_cap"", ""bottles"": [
                { ""id"": ""magazine"", ""type"": ""magazineBottle"", ""position"": [0.5, 0.0], ""visibleBall"": ""red"", ""reserveBalls"": [ ""blue"" ] },
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.1, 0.7], ""balls"": [ { ""color"": ""blue"" } ] },
                { ""id"": ""b"", ""capacity"": 4, ""position"": [0.5, 0.7], ""balls"": [] },
                { ""id"": ""c"", ""capacity"": 4, ""position"": [0.9, 0.7], ""balls"": [] } ] }");

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        private void AssertNoCap()
        {
            Assert.IsFalse(Magazine.ShowsCap);
            Assert.IsFalse(MagazineView.IsLidClosed);
            Assert.IsFalse(Lid.gameObject.activeSelf, "No cap drawn.");
        }

        private void AssertCapSeatedOnTheShortTube()
        {
            Assert.IsTrue(Lid.gameObject.activeSelf);
            Bounds cap = LidSprite.bounds;
            float scale = Board.Metrics.Scale;
            Assert.AreEqual(Magazine.RestPosition.x, cap.center.x, 0.02f * scale, "Centred on the short tube.");
            Assert.AreEqual(Board.Metrics.BottleWidth, cap.size.x, Board.Metrics.BottleWidth * 0.2f, "As wide as the tube, like any bottle's cap.");
            float mouth = MagazineView.transform.TransformPoint(0f, MagazineView.MouthHeight, 0f).y;
            Assert.Less(cap.min.y, mouth, "Its plug sits in the mouth...");
            Assert.Greater(cap.max.y, mouth, "...and the cap above it.");
            Assert.AreEqual(Vector3.one, Lid.localScale, "Settled.");
            Assert.AreEqual(1f, LidSprite.color.a, 1e-4f);
        }

        // Takes the last (visible) ball: the magazine's red to b, then its blue onto a.
        private IEnumerator Exhaust()
        {
            yield return Move("magazine", "b");
            yield return Move("magazine", "a");
        }

        [UnityTest]
        public IEnumerator CounterZero_WithAVisibleBall_HasNoCap()
        {
            yield return LoadMagazine();
            AssertNoCap();
            yield return Move("magazine", "b");
            yield return Wait(CapTime);

            Assert.AreEqual(0, View("magazine").Bottle.Magazine.ReserveCount, "Counter 0...");
            Assert.AreEqual(1, View("magazine").Bottle.Count, "...with the last ball still showing and playable.");
            AssertNoCap();
        }

        [UnityTest]
        public IEnumerator Cap_ClosesOnlyAfterTheLastBallHasClearedTheTube_AndSeatsOnTheShortTube()
        {
            yield return LoadMagazine();
            yield return Move("magazine", "b");
            BallView last = Board.GetBallView(View("magazine").Bottle.Top);

            Tap("magazine");
            yield return WaitWhileBusy();
            Tap("a");
            Assert.IsTrue(View("magazine").Bottle.IsEmpty, "Exhausted in the model at once.");
            bool seen = false;
            for (float t = 0f; t < CapTime; t += Time.deltaTime)
            {
                if (!seen && Lid.gameObject.activeSelf)
                {
                    seen = true;
                    Assert.IsTrue(Magazine.IsClearOfOpening(last), "The cap appears only once the last ball has cleared the opening.");
                }
                yield return null;
            }

            Assert.IsTrue(seen, "The cap closed the exhausted magazine.");
            Assert.IsTrue(Magazine.ShowsCap);
            Assert.IsTrue(Magazine.ShowsExhausted, "The exhausted dimming still plays.");
            Assert.IsFalse(View("magazine").Bottle.IsCompleted, "Purely visual: never a completed bottle.");
            AssertCapSeatedOnTheShortTube();

            Tap("a");
            yield return WaitWhileBusy();
            Tap("magazine");
            yield return WaitWhileBusy();
            Assert.AreEqual(2, View("a").Bottle.Count, "Never a destination.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Undo_LiftsTheCapOff_AndRestoresTheBall_WithoutReplayingIt()
        {
            yield return LoadMagazine();
            yield return Exhaust();
            yield return Wait(CapTime);
            Assume.That(Magazine.ShowsCap);

            yield return UndoAndWait();
            Assert.IsFalse(Magazine.ShowsCap, "Removed at once in the view's state.");
            yield return Wait(1f);
            AssertNoCap();
            Assert.IsFalse(Magazine.ShowsExhausted);
            Assert.AreEqual("blue", View("magazine").Bottle.Top.ColorId, "The last ball is back...");
            Assert.AreEqual("0", Magazine.CounterText, "...with the counter as it was.");
            Assert.IsTrue(Session.CanSelect(View("magazine").Bottle));
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Undo_WhileTheCapIsStillClosing_LeavesNoCap()
        {
            yield return LoadMagazine();
            yield return Exhaust();
            Assume.That(Magazine.ShowsCap, "The cap is on its way (it never holds input).");

            yield return UndoAndWait();
            yield return Wait(CapTime);
            AssertNoCap();
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Restart_ResetsTheCap_WithNoStaleTweens()
        {
            yield return LoadMagazine();
            yield return Exhaust();
            yield return Wait(CapTime);
            Assume.That(Magazine.ShowsCap);

            level.SessionController.Restart();
            yield return null;
            AssertNoCap();
            Assert.AreEqual(2, View("magazine").Bottle.Count, "The JSON state.");

            // Restart again while the cap is pending / closing: nothing may appear afterwards.
            yield return Move("magazine", "b");
            Tap("magazine");
            yield return WaitWhileBusy();
            Tap("a");
            yield return null;
            level.SessionController.Restart();
            yield return Wait(CapTime);
            AssertNoCap();
            Assert.IsFalse(Magazine.IsCapPending);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator NormalBottleCompletion_IsUnchanged_AlongsideTheMagazinesCap()
        {
            // The magazine's last ball completes x: both close, each with its own cap on its own mouth.
            yield return LoadJson("magazine_cap_complete.json", @"{ ""schemaVersion"": 1, ""id"": ""magazine_cap_complete"", ""bottles"": [
                { ""id"": ""magazine"", ""type"": ""magazineBottle"", ""position"": [0.5, 0.0], ""visibleBall"": ""blue"" },
                { ""id"": ""x"", ""capacity"": 4, ""position"": [0.2, 0.7], ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" } ] },
                { ""id"": ""y"", ""capacity"": 4, ""position"": [0.8, 0.7], ""balls"": [] } ] }");
            BottleView x = View("x");
            Assert.AreSame(x.transform, x.GetComponentInChildren<BottleCompletionView>(true).transform, "A normal bottle's completion stays on its root.");

            yield return Move("magazine", "x");
            yield return Wait(CapTime);
            Assert.IsTrue(x.Bottle.IsCompleted);
            Assert.IsTrue(x.IsLidClosed);
            Transform xLid = x.transform.Find("Lid");
            Assert.AreEqual(x.transform.position.x, xLid.position.x, Epsilon, "The bottle's cap on its own mouth, as before.");
            AssertCapSeatedOnTheShortTube();
        }
    }
}
