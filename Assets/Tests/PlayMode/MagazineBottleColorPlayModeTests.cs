using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Regression: every Magazine Bottle ball must look like its own logical color from its first visible frame until it
    /// is transferred away. Checks what is actually rendered (the camera into a texture, every frame), not only the model:
    /// a renderer whose mask interaction changed after it had been drawn once rendered with another ball's texture, so a
    /// red ball turned blue as it settled and stayed blue.
    /// level_magazine_bottle_test: magazine = red over [red, blue, red, blue] (consecutive and alternating colors).
    /// </summary>
    public class MagazineBottleColorPlayModeTests : PlayModeTestBase
    {
        private const string MagazineLevel = "level_magazine_bottle_test.json";
        private static readonly string[] FullPlan = { "red_jar", "red_jar", "blue_jar", "red_jar", "blue_jar" };

        private RenderTexture target;
        private Texture2D pixels;
        private Dictionary<BallView, Sprite> boundSprites;
        private Dictionary<BallView, SpriteMaskInteraction> boundMasks;
        private HashSet<string> phasesChecked;

        private MagazineBottleView Magazine => Board.Magazines.Single();
        private Bottle MagazineBottle => View("magazine").Bottle;

        [TearDown]
        public void ReleaseTarget()
        {
            if (target != null) target.Release();
            target = null;
        }

        private IEnumerator LoadAndRecord()
        {
            yield return Load(MagazineLevel);
            target = new RenderTexture(540, 960, 24);
            pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            phasesChecked = new HashSet<string>();
            boundSprites = AllBallViews().ToDictionary(v => v, v => v.RealRenderer.sprite);
            boundMasks = AllBallViews().ToDictionary(v => v, v => v.RealRenderer.maskInteraction);

            // Masked sprites sharing a material draw with the first one's texture: magazine balls never share one.
            Bottle bottle = MagazineBottle;
            Material[] materials = Enumerable.Range(0, bottle.Count).Select(i => Board.GetBallView(bottle.GetBall(i)).RealRenderer.sharedMaterial).ToArray();
            CollectionAssert.AllItemsAreUnique(materials, "Each magazine ball has its own material.");

            // One sprite per color, a different one for each color: the sprite identifies the color.
            foreach (IGrouping<string, BallView> color in AllBallViews().GroupBy(v => v.Ball.ColorId))
                Assert.AreEqual(1, color.Select(v => v.RealRenderer.sprite).Distinct().Count(), $"One sprite for {color.Key}.");
            Assert.AreEqual(AllBallViews().Select(v => v.Ball.ColorId).Distinct().Count(),
                            AllBallViews().Select(v => v.RealRenderer.sprite).Distinct().Count(), "Each color has its own sprite.");
        }

        // Renders the scene camera once into the test's texture (the game view is untouched).
        private void Capture()
        {
            Camera camera = Camera.main;
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = previous;
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            RenderTexture.active = null;
        }

        // Where the point lands in the captured image (its aspect may differ from the game view's).
        private Vector3 ImagePoint(Vector3 world)
        {
            Camera camera = Camera.main;
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = target;
            Vector3 p = camera.WorldToScreenPoint(world);
            camera.targetTexture = previous;
            return p;
        }

        private bool InImage(Vector3 world)
        {
            Vector3 p = ImagePoint(world);
            return p.x >= 3f && p.y >= 3f && p.x < target.width - 3f && p.y < target.height - 3f;
        }

        // Average of a patch around the ball's center (its highlight is off-center). The patch is a fixed share of the
        // ball's size on screen, so the check samples the same part of the ball at any board scale.
        private Color RenderedAt(Vector3 world, float radius)
        {
            Vector3 p = ImagePoint(world);
            float radiusPixels = Mathf.Abs(ImagePoint(world + Vector3.right * radius).x - p.x);
            int half = Mathf.Max(2, Mathf.RoundToInt(radiusPixels * 0.25f));
            Color sum = Color.clear;
            int count = 0;
            for (int dx = -half; dx <= half; dx++)
                for (int dy = -half; dy <= half; dy++)
                {
                    sum += pixels.GetPixel((int)p.x + dx, (int)p.y + dy);
                    count++;
                }
            return sum / count;
        }

        // Dominant channel, with margin: holds behind the tube's white glass (which lightens a ball) and fails decisively
        // for a swapped color (red ~ (0.99, 0.20, 0.09), blue ~ (0.09, 0.63, 0.78)).
        private static bool Looks(string colorId, Color c) =>
            colorId == "red" ? c.r > c.b + 0.15f && c.r > c.g + 0.15f :
            colorId == "blue" ? c.b > c.r + 0.15f : throw new System.ArgumentException($"No check for color '{colorId}'.");

        /// <summary>
        /// One frame: every ball keeps the sprite and mask interaction it was built with, no reserve ball is drawn, and
        /// the magazine's top ball, wherever its center is visible, renders in its own color.
        /// </summary>
        private void CheckFrame(string phase)
        {
            foreach (BallView view in AllBallViews())
            {
                Assert.AreSame(boundSprites[view], view.RealRenderer.sprite, $"{phase}: {view.name} kept its sprite.");
                Assert.AreEqual(boundMasks[view], view.RealRenderer.maskInteraction, $"{phase}: {view.name}'s mask interaction never changes.");
            }

            // Reserve balls are not drawn; the only exception is a ball sinking back into the magazine (Undo) while it moves.
            Bottle bottle = MagazineBottle;
            for (int i = 0; i < bottle.Count - 1; i++)
            {
                BallView reserve = Board.GetBallView(bottle.GetBall(i));
                Assert.IsTrue(!reserve.RealRenderer.enabled || reserve.IsMoving, $"{phase}: reserve ball #{bottle.GetBall(i).Id} is not drawn.");
                if (reserve.RealRenderer.enabled) CheckRendered(phase, reserve);
            }
            if (bottle.IsEmpty) return;

            BallView top = Board.GetBallView(bottle.Top);
            Assert.AreSame(bottle.Top, top.Ball, $"{phase}: the view shows ball #{bottle.Top.Id}.");
            if (top.RealRenderer.enabled) CheckRendered(phase, top);
        }

        // Where the ball's center is visible (above the mask), what is drawn there is its own color.
        private void CheckRendered(string phase, BallView view)
        {
            if (view.transform.position.y <= Magazine.EmergenceMask.bounds.max.y) return; // still inside the magazine
            if (!InImage(view.transform.position)) return;                            // flying outside the captured view
            Capture();
            Color rendered = RenderedAt(view.transform.position, view.Radius);
            Ball ball = view.Ball;
            Assert.IsTrue(Looks(ball.ColorId, rendered),
                $"{phase}: ball #{ball.Id} ({ball.ColorId}, view {view.GetInstanceID()}, sprite {view.RealRenderer.sprite.name}) rendered as {rendered}.");
            phasesChecked.Add(phase);
        }

        // Plays one magazine move, checking every frame: selection lift, transfer and the next ball's emergence, then
        // the settled ball for a while (the bug showed from the settling frame on).
        private IEnumerator CheckedMove(string to, int settledFrames = 20)
        {
            CheckFrame("idle");
            Tap("magazine");
            while (Controller.IsBusy) { yield return null; CheckFrame("selection"); }
            CheckFrame("selected");

            Ball next = MagazineBottle.Count > 1 ? MagazineBottle.GetBall(MagazineBottle.Count - 2) : null;
            Tap(to);
            bool seen = false;
            while (Controller.IsBusy)
            {
                yield return null;
                bool visible = next != null && Board.GetBallView(next).transform.position.y > Magazine.EmergenceMask.bounds.max.y;
                CheckFrame(!visible ? "hidden" : !seen ? "first visible" : Magazine.IsEmerging ? "emerging" : "landing");
                seen |= visible;
            }
            for (int i = 0; i < settledFrames; i++) { yield return null; CheckFrame("settled"); }
        }

        [UnityTest]
        public IEnumerator EveryBall_KeepsItsColor_FromFirstVisibleFrame_UntilTransferredAway()
        {
            yield return LoadAndRecord();

            foreach (string to in FullPlan)
            {
                Ball emerging = MagazineBottle.Count > 1 ? MagazineBottle.GetBall(MagazineBottle.Count - 2) : null;
                yield return CheckedMove(to);
                if (emerging != null) Assert.AreSame(emerging, MagazineBottle.Top, "The ball that emerged is the one shown.");
            }

            Assert.AreEqual(GameSessionState.Won, Session.State);
            CollectionAssert.IsSubsetOf(new[] { "idle", "selection", "selected", "first visible", "emerging", "settled" }, phasesChecked.ToArray(),
                                        "Colors were checked in every phase.");
        }

        [UnityTest]
        public IEnumerator ConsecutiveSameColor_ThenAlternating_RenderCorrectly()
        {
            yield return LoadAndRecord();
            string[] shown = new string[FullPlan.Length];
            for (int m = 0; m < FullPlan.Length - 1; m++)
            {
                yield return CheckedMove(FullPlan[m]);
                shown[m] = MagazineBottle.Top.ColorId;
            }
            CollectionAssert.AreEqual(new[] { "red", "blue", "red", "blue", null }, shown, "red -> red (same color), then alternating.");
        }

        [UnityTest]
        public IEnumerator Undo_KeepsEveryBallsColor()
        {
            yield return LoadAndRecord();
            yield return CheckedMove("red_jar");
            yield return CheckedMove("red_jar");
            yield return CheckedMove("blue_jar");

            for (int u = 0; u < 3; u++)
            {
                Assert.IsTrue(Controller.TryUndo());
                while (Controller.IsBusy) { yield return null; CheckFrame("undo"); }
                for (int i = 0; i < 10; i++) { yield return null; CheckFrame("after undo"); }
            }
            Assert.AreEqual(4, MagazineBottle.Magazine.ReserveCount);

            // Play the same balls out again: still their own colors.
            yield return CheckedMove("red_jar");
            yield return CheckedMove("red_jar");
            yield return CheckedMove("blue_jar");
            Assert.AreEqual("red", MagazineBottle.Top.ColorId);
        }

        [UnityTest]
        public IEnumerator Restart_KeepsEveryBallsColor()
        {
            yield return LoadAndRecord();
            yield return CheckedMove("red_jar");
            yield return CheckedMove("red_jar");
            yield return CheckedMove("blue_jar");

            Object.FindFirstObjectByType<GameSessionController>().Restart();
            for (int i = 0; i < 10; i++) { yield return null; CheckFrame("after restart"); }

            foreach (string to in FullPlan) yield return CheckedMove(to);
            Assert.AreEqual(GameSessionState.Won, Session.State);
        }
    }
}
