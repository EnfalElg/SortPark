using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// Extra Bottle booster in the real gameplay scene: row insertion animation, balls and lids following their
    /// bottles, input locking, No Available Moves, restart and repeated use.
    ///
    /// The board scale is kept, so how many bottles fit depends on the level and the screen aspect. The fixtures
    /// below leave room for several bottles on any aspect; tightly packed levels may have none.
    /// </summary>
    public class ExtraBottlePlayModeTests : PlayModeTestBase
    {
        // Same ids as level_mixed_capacity: top row top_left, top_middle, top_right; bottom row bottom_left (capacity 2,
        // [r]) and bottom_right (empty). Moving top_right -> bottom_left completes bottom_left. The rows sit at opposite
        // edges, packed, so each can grow towards the middle at the level scale.
        private const string Fixture = "level_extra_bottle_test.json";
        // One row: left, middle, right; moving left -> middle leaves no available moves.
        private const string NoMovesFixture = "level_extra_bottle_no_moves_test.json";

        private ExtraBottleBooster Booster => level.Booster;

        private Dictionary<string, Vector3> BottlePositions() =>
            Board.BottleViews.ToDictionary(v => v.Bottle.Id, v => v.transform.position);

        private IEnumerator ActivateAndWait()
        {
            Assert.IsTrue(Booster.TryActivate(), "Booster refused.");
            yield return WaitWhileBusy();
        }

        private IEnumerator WaitForOverlay(NoMovesView overlay)
        {
            float t = 0f;
            while (!overlay.IsShown && t < Timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(overlay.IsShown, "No Available Moves never appeared.");
        }

        private static SpriteRenderer BottleSprite(BottleView view) =>
            view.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Sprite");

        /// <summary>Visible bottle sprites never intersect (the sprite rect is slightly larger than the glass).</summary>
        private void AssertBottlesApart(string when = "")
        {
            // Bottles not shown yet (the new bottle before its entrance) are skipped.
            List<BottleView> shown = Board.BottleViews.Where(v => v.transform.localScale.x > 0.01f).ToList();
            List<Bounds> bounds = shown.Select(v => BottleSprite(v).bounds).ToList();
            for (int i = 0; i < bounds.Count; i++)
            {
                for (int j = i + 1; j < bounds.Count; j++)
                {
                    Bounds a = bounds[i], b = bounds[j];
                    bool apart = a.max.x <= b.min.x + 0.01f || b.max.x <= a.min.x + 0.01f ||
                                 a.max.y <= b.min.y + 0.01f || b.max.y <= a.min.y + 0.01f;
                    Assert.IsTrue(apart, $"{shown[i].name} overlaps {shown[j].name}{when}.");
                }
            }
        }

        /// <summary>Every ball sits in its bottle's slot and shares its bottle's root scale (they move as one).</summary>
        private void AssertBallsCarried()
        {
            foreach (BottleView bottle in Board.BottleViews)
            {
                for (int i = 0; i < bottle.Bottle.Count; i++)
                {
                    BallView ball = Board.GetBallView(bottle.Bottle.GetBall(i));
                    Assert.Less(Vector3.Distance(ball.transform.position, bottle.GetSlotPosition(i)), 1e-3f, $"{ball.name} lags behind {bottle.name}.");
                    Assert.Less(Mathf.Abs(ball.transform.localScale.x - bottle.transform.localScale.x), 1e-4f, $"{ball.name} scale differs from its bottle.");
                }
            }
        }

        // ---------------------------------------------------------------- during play

        [UnityTest]
        public IEnumerator DuringPlay_JoinsTheSmallestRow_WithASmoothCarriedSlide()
        {
            yield return Load(Fixture);                       // top row: 3 bottles at y 1, bottom row: 2 at y 0
            Dictionary<string, Vector3> before = BottlePositions();
            float scaleBefore = Board.Metrics.Scale;
            Button hudButton = FindHudButton("ExtraBottleButton");
            yield return null;
            Assert.IsTrue(hudButton.interactable);

            hudButton.onClick.Invoke();
            Assert.IsTrue(Controller.IsBusy, "Input is locked during the insertion.");
            Assert.AreEqual(6, Session.Board.Bottles.Count, "The model changes at once.");
            Assert.IsFalse(Booster.CanActivate);
            hudButton.onClick.Invoke();                       // repeated press during the animation
            Assert.IsFalse(Booster.TryActivate());
            Assert.AreEqual(6, Session.Board.Bottles.Count, "No second bottle while animating.");

            BottleView left = View("bottom_left");
            Vector3 leftEnd = Vector3.zero;
            bool sawInBetween = false;
            float t = 0f;
            while (Controller.IsBusy && t < Timeout)
            {
                AssertBallsCarried();
                Tap("top_left");
                Assert.IsNull(Controller.SelectedBottle, "Taps are ignored during the insertion.");
                float dx = left.transform.position.x - before["bottom_left"].x;
                if (Mathf.Abs(dx) > 0.01f) sawInBetween = true;
                t += Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(Controller.IsBusy);
            Assert.IsTrue(sawInBetween, "The row slid instead of jumping.");
            Assert.AreEqual(0, Session.History.Count, "The booster is not a move.");

            // Final layout: bottom row ordered left to right on its original baseline, the new bottle on the right.
            BottleView extra = View("extra_1");
            Assert.Less(View("bottom_left").transform.position.x, View("bottom_right").transform.position.x);
            Assert.Less(View("bottom_right").transform.position.x, extra.transform.position.x);
            Assert.AreEqual(View("bottom_left").transform.position.y, extra.transform.position.y, 1e-4f);
            Assert.AreEqual(scaleBefore, Board.Metrics.Scale, 1e-6f, "The board scale is kept.");
            foreach (string id in new[] { "top_left", "top_middle", "top_right" })
                Assert.Less(Vector3.Distance(before[id], View(id).transform.position), Epsilon, $"{id} moved although its row didn't change.");
            foreach (BottleView view in Board.BottleViews)
                Assert.AreEqual(Vector3.one, view.transform.localScale, $"{view.name} kept a transition scale.");
            AssertAtRest();
            AssertBottlesApart();

            yield return Move("top_middle", "extra_1");       // the new bottle plays like any other
            Assert.AreEqual(1, View("extra_1").Bottle.Count);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator NoBottlePassesThroughAnother([Values(Fixture, NoMovesFixture)] string file)
        {
            yield return Load(file);
            for (int use = 0; use < 2; use++)
            {
                Assert.IsTrue(Booster.TryActivate());
                float t = 0f;
                while (Controller.IsBusy && t < Timeout)
                {
                    AssertBottlesApart($" at {t:0.00}s of insertion {use + 1}");
                    t += Time.deltaTime;
                    yield return null;
                }
                AssertBottlesApart(" after the insertion");
            }
        }

        [UnityTest]
        public IEnumerator CompletedBottle_KeepsItsLidAttachedWhileItSlides()
        {
            yield return Load(Fixture);
            yield return Move("top_right", "bottom_left");    // completes bottom_left: its lid starts closing
            BottleView completed = View("bottom_left");
            Assume.That(completed.Bottle.IsCompleted, Is.True);
            Assert.IsFalse(Booster.CanActivate, "Not while a lid is still closing.");
            float t = 0f;
            while (!Booster.CanActivate && t < Timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }

            SpriteRenderer lid = completed.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "LidSprite");
            Vector3 offset = lid.bounds.center - completed.MouthPosition;
            float scaleBefore = Board.Metrics.Scale;

            Vector3 startPosition = completed.transform.position;
            Assert.IsTrue(Booster.TryActivate());
            while (Controller.IsBusy)
            {
                float ratio = completed.transform.localScale.x;
                Assert.Less(Vector3.Distance(lid.bounds.center - completed.MouthPosition, offset * ratio), 1e-3f, "The lid drifted off its bottle.");
                yield return null;
            }

            float finalRatio = Board.Metrics.Scale / scaleBefore;
            Assert.Greater(Vector3.Distance(startPosition, completed.transform.position), 0.01f, "The completed bottle slid.");
            Assert.IsTrue(completed.IsLidClosed);
            Assert.Less(Vector3.Distance(lid.bounds.center - completed.MouthPosition, offset * finalRatio), 1e-3f);
            Assert.IsFalse(completed.Bottle.IsEmpty);
            AssertAtRest();
        }

        // ---------------------------------------------------------------- capacity at the level scale

        [UnityTest]
        public IEnumerator KeepsTheLevelScale_UntilNoRowHasRoom_ThenIsUnavailable()
        {
            yield return Load(Fixture);
            float scale = Board.Metrics.Scale;
            Dictionary<BallView, float> radius = AllBallViews().ToDictionary(v => v, v => v.Radius);
            Vector3 capacity4Size = BottleSprite(View("top_left")).bounds.size; // the booster's bottles hold 4 too
            Button hudButton = FindHudButton("ExtraBottleButton");

            int uses = 0;
            while (Booster.HasRoom && uses < 20)
            {
                yield return ActivateAndWait();
                uses++;
                Assert.AreEqual(scale, Board.Metrics.Scale, 1e-6f, $"Board scale changed by use {uses}.");
                foreach (KeyValuePair<BallView, float> pair in radius)
                    Assert.AreEqual(pair.Value, pair.Key.Radius, 1e-6f, $"{pair.Key.name} resized by use {uses}.");
                Vector3 addedSize = BottleSprite(View("extra_" + uses)).bounds.size;
                Assert.Less(Vector3.Distance(capacity4Size, addedSize), 1e-4f, "The new bottle has the existing bottles' scale.");
                AssertAtRest();
                AssertBottlesApart($" after use {uses}");
            }
            Assert.Greater(uses, 0, "The level starts with room for at least one bottle.");
            Assert.Less(uses, 20, "Capacity is bounded by the board.");
            yield return new WaitForSeconds(1f);              // the last spawn effect fades out

            Assert.IsFalse(Booster.CanActivate);
            Assert.IsFalse(hudButton.interactable, "The HUD button is disabled once the board is full.");

            // Refused attempts change nothing: no bottle, no layout change, no animation, no spawn effect.
            BoardSnapshot snapshot = Session.Board.CreateSnapshot();
            Dictionary<string, Vector3> positions = BottlePositions();
            List<LayoutSlot> slots = Booster.Slots.ToList();
            Assert.IsFalse(Booster.TryActivate());
            level.SessionController.AddExtraBottle();
            yield return null;

            Assert.IsFalse(Controller.IsBusy);
            Assert.IsFalse(Booster.IsAnimating);
            Assert.IsFalse(Booster.SpawnVfx.IsPlaying);
            Assert.AreEqual(uses, Session.AddedBottles.Count);
            Assert.AreEqual(positions.Count, Board.BottleViews.Count);
            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(snapshot));
            CollectionAssert.AreEqual(slots, Booster.Slots);
            foreach (KeyValuePair<string, Vector3> pair in positions)
                Assert.Less(Vector3.Distance(pair.Value, View(pair.Key).transform.position), Epsilon, $"{pair.Key} moved.");
            Assert.AreEqual(scale, Board.Metrics.Scale, 1e-6f);

            level.SessionController.Restart();
            yield return null;
            Assert.IsTrue(Booster.HasRoom, "Restart frees the room again.");
            Assert.IsTrue(Booster.CanActivate);
        }

        // ---------------------------------------------------------------- spawn effect

        private IEnumerator WaitForSpawnVfx()
        {
            float t = 0f;
            while ((Booster.SpawnVfx == null || !Booster.SpawnVfx.IsPlaying) && t < Timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Assert.IsNotNull(Booster.SpawnVfx, "No spawn effect was created.");
            Assert.IsTrue(Booster.SpawnVfx.IsPlaying, "The spawn effect never played.");
        }

        private static ParticleSystem Sparkles(ExtraBottleSpawnVFX vfx) => vfx.GetComponentInChildren<ParticleSystem>(true);

        private static SpriteRenderer Glow(ExtraBottleSpawnVFX vfx) => vfx.GetComponentInChildren<SpriteRenderer>(true);

        [UnityTest]
        public IEnumerator SpawnEffect_PlaysWithTheEntrance_FollowsTheBottle_AndFadesAway()
        {
            yield return Load(Fixture);
            Assert.IsTrue(Booster.TryActivate());
            yield return WaitForSpawnVfx();

            ExtraBottleSpawnVFX vfx = Booster.SpawnVfx;
            BottleView extra = View("extra_1");
            ExtraBottleSpawnVfxSettings settings = vfx.Settings;

            bool sawSparkles = false, sawGlow = false;
            float t = 0f;
            while (Controller.IsBusy && t < Timeout)
            {
                if (vfx.IsPlaying)
                    Assert.Less(Vector3.Distance(vfx.transform.position, extra.transform.position), 1e-4f, "The effect follows the rising bottle.");
                sawSparkles |= Sparkles(vfx).particleCount > 0;
                sawGlow |= Glow(vfx).enabled && Glow(vfx).color.a > 0.01f;
                t += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(sawSparkles, "No glitter around the new bottle.");
            Assert.IsTrue(sawGlow, "No glow on the new bottle.");
            Assert.AreEqual(settings.SparkleSize.y * Board.Metrics.Scale, Sparkles(vfx).main.startSize.constantMax, 1e-4f,
                            "Particle sizes follow the (new) board scale.");

            yield return new WaitForSeconds(1f);
            Assert.IsFalse(vfx.IsPlaying, "The effect is short.");
            Assert.AreEqual(0, Sparkles(vfx).particleCount);
            Assert.IsFalse(Glow(vfx).enabled);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator SpawnEffect_IsClearedByARestartMidEntrance()
        {
            yield return Load(Fixture);
            Assert.IsTrue(Booster.TryActivate());
            yield return WaitForSpawnVfx();
            ExtraBottleSpawnVFX vfx = Booster.SpawnVfx;

            level.SessionController.Restart();
            yield return null;

            Assert.IsTrue(vfx != null, "The effect outlives the destroyed booster bottle.");
            Assert.IsFalse(vfx.IsPlaying);
            Assert.AreEqual(0, Sparkles(vfx).particleCount);
            Assert.IsFalse(Glow(vfx).enabled);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, Sparkles(vfx).particleCount, "Nothing re-emits after the restart.");
        }

        [UnityTest]
        public IEnumerator SpawnEffect_OneReusedInstance_ForRepeatedBoosters()
        {
            yield return Load(Fixture);
            for (int i = 0; i < 3; i++)
            {
                yield return ActivateAndWait();
                Assert.LessOrEqual(Sparkles(Booster.SpawnVfx).particleCount, Booster.SpawnVfx.Settings.SparkleCount,
                                   "Earlier runs are cleared, never stacked.");
            }

            Assert.AreEqual(1, Object.FindObjectsByType<ExtraBottleSpawnVFX>(FindObjectsSortMode.None).Length);
        }

        // ---------------------------------------------------------------- No Available Moves

        [UnityTest]
        public IEnumerator FromNoAvailableMoves_DismissesTheOverlay_AndPlayResumes()
        {
            yield return Load(NoMovesFixture);
            yield return Move("left", "middle");
            NoMovesView overlay = NoMovesOverlay;
            yield return WaitForOverlay(overlay);
            yield return null;

            Assert.IsFalse(FindHudButton("UndoButton").interactable, "Undo stays unavailable on this screen.");
            Button option = overlay.ContinueButton; // Out of Moves Continue (free here: this scene runs without the level flow's economy)
            Assert.IsTrue(option.interactable);

            option.onClick.Invoke();
            Assert.IsFalse(overlay.IsShown, "Overlay dismissed.");
            Assert.AreEqual(GameSessionState.Playing, Session.State);
            yield return WaitWhileBusy();
            yield return null;

            Assert.IsTrue(Session.AcceptsInput);
            Assert.IsTrue(FindHudButton("UndoButton").interactable, "Back to playing: the earlier move can be undone.");
            yield return Move("right", "extra_1");
            Assert.AreEqual(2, Session.History.Count);
            AssertAtRest();
            AssertBottlesApart();
        }

        // ---------------------------------------------------------------- restart

        [UnityTest]
        public IEnumerator RepeatedUse_ThenRestart_RestoresTheOriginalLevelExactly()
        {
            yield return Load(Fixture);
            Dictionary<string, Vector3> initialPositions = BottlePositions();
            float initialScale = Board.Metrics.Scale;
            Dictionary<BallView, float> initialRadius = AllBallViews().ToDictionary(v => v, v => v.Radius);
            BoardSnapshot initial = Session.Board.CreateSnapshot();
            Bottle[] levelBottles = Session.Board.Bottles.ToArray();

            for (int i = 0; i < 3; i++)
            {
                yield return ActivateAndWait();
                AssertAtRest();
                AssertBottlesApart();
            }
            yield return Move("top_left", "extra_1");
            Assert.AreEqual(8, Board.BottleViews.Count);

            level.SessionController.Restart();
            yield return null;

            Assert.AreEqual(5, Board.BottleViews.Count);
            Assert.IsFalse(Object.FindObjectsByType<BottleView>(FindObjectsSortMode.None).Any(v => v.name.Contains("(extra)")), "Booster bottles destroyed.");
            CollectionAssert.AreEqual(levelBottles, Session.Board.Bottles);
            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.AreEqual(0, Session.History.Count);
            Assert.AreEqual(initialScale, Board.Metrics.Scale, 1e-6f, "Original board scale.");
            Assert.AreEqual(5, Booster.Slots.Count, "Runtime layout back to the level's slots.");
            foreach (KeyValuePair<string, Vector3> pair in initialPositions)
                Assert.Less(Vector3.Distance(pair.Value, View(pair.Key).transform.position), Epsilon, $"{pair.Key} not back at its JSON position.");
            foreach (KeyValuePair<BallView, float> pair in initialRadius)
                Assert.AreEqual(pair.Value, pair.Key.Radius, 1e-6f, $"{pair.Key.name} size not restored.");
            foreach (Bottle bottle in Session.Board.Bottles)
                Assert.AreSame(bottle, View(bottle.Id).Bottle);
            AssertAtRest();

            yield return ActivateAndWait();                   // usable again after restart, ids start over
            Assert.IsTrue(Session.Board.TryGetBottle("extra_1", out _));
        }

        [UnityTest]
        public IEnumerator RestartDuringTheInsertion_IsClean()
        {
            yield return Load(Fixture);
            Dictionary<string, Vector3> initialPositions = BottlePositions();
            float initialScale = Board.Metrics.Scale;

            Assert.IsTrue(Booster.TryActivate());
            yield return new WaitForSeconds(0.15f);
            Assume.That(Controller.IsBusy, Is.True);
            level.SessionController.Restart();
            yield return null;

            Assert.IsFalse(Controller.IsBusy);
            Assert.IsFalse(Booster.IsAnimating);
            Assert.AreEqual(5, Board.BottleViews.Count);
            Assert.AreEqual(initialScale, Board.Metrics.Scale, 1e-6f);
            foreach (KeyValuePair<string, Vector3> pair in initialPositions)
            {
                Assert.Less(Vector3.Distance(pair.Value, View(pair.Key).transform.position), Epsilon, pair.Key);
                Assert.AreEqual(Vector3.one, View(pair.Key).transform.localScale);
            }
            AssertAtRest();

            yield return new WaitForSeconds(0.8f);            // no stale tween wakes up
            AssertAtRest();
            yield return ActivateAndWait();
            Assert.AreEqual(6, Board.BottleViews.Count);
        }
    }
}
