using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Curtain Bottles in the real gameplay scene (level_curtain_test): covered bottles and balls are not drawn and can't
    /// be used; completing red opens the red curtain only, after the move has landed, frames in order, then only the last
    /// frame rises and fades; the revealed bottle plays normally; Undo never closes it; Restart closes it; scales with
    /// the board. reds = [r, r, r], mix = [b, r], spare = [b]; curtain_red (red) hides [b, b]; curtain_blue (blue) hides
    /// [r, r, r, r].
    /// </summary>
    public class CurtainBottlePlayModeTests : PlayModeTestBase
    {
        private const string CurtainLevel = "level_curtain_test.json";

        private CurtainBottleView Curtain(string bottleId) => level.Curtains.Curtains.Single(c => c.Model.Bottle.Id == bottleId);

        private IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (float t = 0f; !condition() && t < Timeout; t += Time.deltaTime) yield return null;
            Assert.IsTrue(condition(), "Timed out.");
        }

        private IEnumerable<Renderer> BottleAndBallRenderers(CurtainBottleView curtain)
        {
            foreach (Renderer r in curtain.Host.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(curtain.transform)) yield return r;
            Bottle bottle = curtain.Model.Bottle;
            for (int i = 0; i < bottle.Count; i++)
                foreach (Renderer r in Board.GetBallView(bottle.GetBall(i)).GetComponentsInChildren<Renderer>(true))
                    yield return r;
        }

        private void AssertCovered(CurtainBottleView curtain)
        {
            Assert.IsTrue(curtain.ShowsClosed);
            Assert.IsTrue(curtain.Curtain.gameObject.activeInHierarchy);
            Assert.AreEqual(0, curtain.FrameIndex, "The closed curtain is the first frame.");
            Assert.AreEqual(1f, curtain.Curtain.color.a, 1e-5f);
            Assert.AreEqual(Vector3.zero, curtain.Curtain.transform.localPosition);
            Assert.IsTrue(curtain.HidesBottle);
            Assert.IsTrue(BottleAndBallRenderers(curtain).All(r => r.forceRenderingOff), "Neither the bottle nor its balls are drawn.");
            // And the curtain itself is in front of the whole bottle anyway.
            BottleView host = curtain.Host;
            Bounds sprite = curtain.Curtain.bounds;
            Vector3 bottom = host.transform.position, mouth = host.MouthPosition;
            Assert.IsTrue(sprite.min.x <= bottom.x - host.Width * 0.5f && sprite.max.x >= bottom.x + host.Width * 0.5f &&
                          sprite.min.y <= bottom.y && sprite.max.y >= mouth.y, "The curtain spans the bottle.");
        }

        private void AssertRevealed(CurtainBottleView curtain)
        {
            Assert.IsFalse(curtain.ShowsClosed);
            Assert.IsFalse(curtain.Curtain.gameObject.activeInHierarchy, "The curtain is gone.");
            Assert.IsFalse(curtain.HidesBottle);
            Assert.IsTrue(BottleAndBallRenderers(curtain).All(r => !r.forceRenderingOff), "Drawn like any bottle.");
        }

        [UnityTest]
        public IEnumerator Initially_CoveredBottlesAndBallsAreHidden_AndCantBeUsed()
        {
            yield return Load(CurtainLevel);
            AssertCovered(Curtain("curtain_red"));
            AssertCovered(Curtain("curtain_blue"));
            Assert.IsFalse(Curtain("curtain_blue").Model.IsOpen, "Its own completed reds don't count while covered.");

            Tap("curtain_red");
            Assert.IsNull(Controller.SelectedBottle, "Not a source.");
            yield return Move("reds", "curtain_red");
            Assert.AreEqual(3, View("reds").Bottle.Count, "Not a destination.");
            Assert.AreEqual(2, View("curtain_red").Bottle.Count);
            AssertCovered(Curtain("curtain_red"));
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator CompletingRed_OpensOnlyTheRedCurtain_FramesInOrder_ThenOnlyTheLastFrameRisesAndFades()
        {
            yield return Load(CurtainLevel);
            CurtainBottleView red = Curtain("curtain_red"), blue = Curtain("curtain_blue");
            BallView moving = Board.GetBallView(View("mix").Bottle.Top);
            var shown = new List<int>();
            bool landedBeforeOpening = false;
            red.FrameShown += i =>
            {
                shown.Add(i);
                if (shown.Count == 1) landedBeforeOpening = !moving.IsMoving;
            };

            Tap("mix");
            yield return WaitWhileBusy();
            Tap("reds");
            Assert.IsTrue(red.Model.IsOpen, "Open in the model with the move...");
            Assert.IsTrue(red.HidesBottle, "...but shown closed until the ball has landed.");

            int last = red.Frames.Count - 1;
            float lastShownAt = -1f, previousY = 0f, previousAlpha = 1f;
            bool rose = false;
            for (float t = 0f; (Controller.IsBusy || red.IsOpening) && t < Timeout; t += Time.deltaTime)
            {
                if (red.IsOpening)
                {
                    Assert.IsFalse(red.HidesBottle, "Revealed behind the curtain once it starts opening.");
                    Assert.IsNull(Controller.SelectedBottle);
                    float y = red.Curtain.transform.localPosition.y, alpha = red.Curtain.color.a;
                    if (red.FrameIndex < last)
                    {
                        Assert.AreEqual(0f, y, 1e-6f, "Frames before the last don't move...");
                        Assert.AreEqual(1f, alpha, 1e-6f, "...nor fade.");
                    }
                    else
                    {
                        if (lastShownAt < 0f) lastShownAt = Time.time;
                        Assert.GreaterOrEqual(y, previousY - 1e-6f, "The last frame only rises.");
                        Assert.LessOrEqual(alpha, previousAlpha + 1e-6f, "It only fades.");
                        rose |= y > 0.01f;
                        previousY = y;
                        previousAlpha = alpha;
                    }
                }
                yield return null;
            }

            Assert.IsTrue(landedBeforeOpening, "The opening starts after the pour has landed.");
            CollectionAssert.AreEqual(Enumerable.Range(0, last + 1).ToArray(), shown.ToArray(), "Closed first, then every frame in order, once.");
            Assert.IsTrue(rose, "The last frame rose.");
            Assert.Less(previousAlpha, 0.05f, "Faded out.");
            AssertRevealed(red);
            AssertCovered(blue);
            Assert.IsFalse(blue.Model.IsOpen, "Another color stays closed.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator RevealedBottle_PlaysNormally_AndItsCompletionOpensTheNextCurtain()
        {
            yield return Load(CurtainLevel);
            yield return Move("mix", "reds");
            yield return WaitFor(() => !Curtain("curtain_red").IsOpening);

            Tap("curtain_red");
            yield return WaitWhileBusy();
            Assert.AreEqual(View("curtain_red"), Controller.SelectedBottle, "Selectable.");
            Tap("curtain_red");
            yield return WaitWhileBusy();
            yield return Move("mix", "curtain_red");
            yield return Move("spare", "curtain_red");
            Assert.IsTrue(View("curtain_red").Bottle.IsCompleted, "Completed blue...");
            yield return WaitFor(() => !Controller.IsBusy && !Curtain("curtain_blue").IsOpening);
            AssertRevealed(Curtain("curtain_blue"));
            Assert.AreEqual(GameSessionState.Won, Session.State, "...which opens the blue curtain over completed reds: won.");
        }

        [UnityTest]
        public IEnumerator Undo_NeverClosesAnOpenedCurtain()
        {
            yield return Load(CurtainLevel);
            yield return Move("mix", "reds");
            yield return WaitFor(() => !Curtain("curtain_red").IsOpening && !Controller.IsBusy);

            yield return UndoAndWait();
            Assert.AreEqual(2, View("mix").Bottle.Count, "The move was taken back...");
            Assert.IsTrue(Curtain("curtain_red").Model.IsOpen);
            AssertRevealed(Curtain("curtain_red"));
            Assert.IsTrue(Session.CanSelect(View("curtain_red").Bottle), "...the bottle stays playable.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Restart_RestoresTheClosedCurtains_EvenDuringAnOpening()
        {
            yield return Load(CurtainLevel);
            yield return Move("mix", "reds");
            yield return WaitFor(() => Curtain("curtain_red").FrameIndex >= 3);

            level.SessionController.Restart();
            yield return null;
            AssertCovered(Curtain("curtain_red"));
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null; // the cancelled opening's time passes
            AssertCovered(Curtain("curtain_red"));
            AssertCovered(Curtain("curtain_blue"));
            Assert.IsFalse(Controller.IsBusy);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator ACurtainTheStartSatisfies_IsOpenFromTheBeginning_AndAfterRestart()
        {
            yield return LoadJson("curtain_start.json", @"{ ""schemaVersion"": 1, ""id"": ""curtain_start"", ""bottles"": [
                { ""id"": ""done"", ""capacity"": 4, ""position"": [0.2, 0.7], ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" } ] },
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.8, 0.7], ""balls"": [ { ""color"": ""red"" } ] },
                { ""id"": ""c"", ""type"": ""curtainBottle"", ""curtainColor"": ""blue"", ""capacity"": 4, ""position"": [0.5, 0.1], ""balls"": [ { ""color"": ""red"" } ] } ] }");
            AssertRevealed(Curtain("c"));
            level.SessionController.Restart();
            yield return null;
            AssertRevealed(Curtain("c"));
            Assert.IsTrue(Session.CanSelect(View("c").Bottle));
        }

        [UnityTest]
        public IEnumerator TheCurtain_ScalesAndMovesWithItsBottle_AtEveryBoardScale()
        {
            yield return Load(CurtainLevel);
            CurtainBottleView curtain = Curtain("curtain_red");
            float scale = Board.Metrics.Scale;
            float ratio = curtain.Curtain.bounds.size.x / curtain.Host.Width;
            Assert.AreEqual(curtain.Host.transform.position.x, curtain.transform.position.x, 1e-4f);

            // Eight in a row: the board fits at a much smaller scale.
            yield return LoadJson("curtain_crowded.json", @"{ ""schemaVersion"": 1, ""id"": ""curtain_crowded"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.0, 0.5], ""balls"": [ { ""color"": ""red"" } ] },
                { ""id"": ""b"", ""capacity"": 4, ""position"": [0.143, 0.5], ""balls"": [] },
                { ""id"": ""c"", ""capacity"": 4, ""position"": [0.286, 0.5], ""balls"": [] },
                { ""id"": ""curtain_red"", ""type"": ""curtainBottle"", ""curtainColor"": ""red"", ""capacity"": 4, ""position"": [0.429, 0.5], ""balls"": [ { ""color"": ""blue"" } ] },
                { ""id"": ""d"", ""capacity"": 4, ""position"": [0.571, 0.5], ""balls"": [] },
                { ""id"": ""e"", ""capacity"": 4, ""position"": [0.714, 0.5], ""balls"": [] },
                { ""id"": ""f"", ""capacity"": 4, ""position"": [0.857, 0.5], ""balls"": [] },
                { ""id"": ""g"", ""capacity"": 4, ""position"": [1.0, 0.5], ""balls"": [ { ""color"": ""blue"" } ] } ] }");
            curtain = Curtain("curtain_red");
            Assert.Greater(Mathf.Abs(Board.Metrics.Scale - scale), scale * 0.15f, "A clearly different board scale.");
            Assert.AreEqual(ratio, curtain.Curtain.bounds.size.x / curtain.Host.Width, 1e-3f, "Same size relative to its bottle.");
            Assert.AreEqual(curtain.Host.transform.position, curtain.transform.position, "On its bottle.");
            AssertCovered(curtain);
        }
    }
}
