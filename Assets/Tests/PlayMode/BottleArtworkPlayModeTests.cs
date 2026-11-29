using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Capacity-specific bottle artwork in the real gameplay scene (level_bottle_capacities: capacities 1, 2, 4, 8 and 10
    /// in one row): each bottle shows its own sprite, uniformly scaled (never stretched for its capacity), its visible
    /// outline spans exactly root to mouth, balls are one size and sit inside it below the opening, baselines line up,
    /// pours land as before, and the proportions hold at another board scale.
    /// </summary>
    public class BottleArtworkPlayModeTests : PlayModeTestBase
    {
        private const string CapacitiesLevel = "level_bottle_capacities.json";
        private static readonly int[] Capacities = { 1, 2, 4, 8, 10 };

        private BottleSpriteSet Set => level.Layout.BottleSprites;

        // The visible outline of a bottle's sprite in world space.
        private static Rect VisibleWorld(BottleView view, BottleSpriteSet.Entry entry)
        {
            Bounds b = view.SpriteRenderer.bounds;
            Rect v = entry.visibleRect;
            return new Rect(b.min.x + b.size.x * v.x, b.min.y + b.size.y * v.y, b.size.x * v.width, b.size.y * v.height);
        }

        private void AssertArtwork()
        {
            float diameter = Board.Metrics.BallDiameter;
            foreach (int capacity in Capacities)
            {
                BottleView view = View($"cap{capacity}");
                Assume.That(Set, Is.Not.Null, "Run Tools ▸ Ball Sort ▸ Set Up Bottle Sprites.");
                Assert.IsTrue(Set.TryGet(capacity, out BottleSpriteSet.Entry entry));
                Assert.AreEqual(capacity, view.ArtworkCapacity, $"cap{capacity}: its own artwork.");
                Assert.AreSame(entry.sprite, view.SpriteRenderer.sprite);
                Vector3 scale = view.SpriteRenderer.transform.localScale;
                Assert.AreEqual(scale.x, scale.y, 1e-5f, $"cap{capacity}: uniform, never stretched.");

                Rect visible = VisibleWorld(view, entry);
                Assert.AreEqual(view.Width, visible.width, 1e-3f, "As wide as a bottle.");
                Assert.AreEqual(view.transform.position.y, visible.yMin, 1e-3f, "Visible bottom on the root.");
                Assert.AreEqual(view.MouthPosition.y, visible.yMax, 1e-3f, "Visible top is the mouth.");
                Assert.AreEqual(view.transform.position.x, visible.center.x, 1e-3f, "Centred.");

                Bottle bottle = view.Bottle;
                for (int i = 0; i < capacity; i++)
                {
                    Vector3 slot = view.GetSlotPosition(i);
                    Assert.Greater(slot.y - diameter * 0.5f, visible.yMin, $"cap{capacity} slot {i} above the floor.");
                    Assert.Less(slot.y + diameter * 0.5f, visible.yMax - 0.1f * view.Width, $"cap{capacity} slot {i} below the rim.");
                    Assert.Less(Mathf.Abs(slot.x - visible.center.x) + diameter * 0.5f, visible.width * 0.5f, "Inside the walls.");
                    if (i > 0) Assert.GreaterOrEqual(slot.y - view.GetSlotPosition(i - 1).y, diameter - 1e-4f, "Balls don't overlap.");
                }
                for (int i = 0; i < bottle.Count; i++)
                    Assert.AreEqual(diameter, Board.GetBallView(bottle.GetBall(i)).Radius * 2f, 1e-4f, "One ball size everywhere.");
            }
            float baseline = View("cap1").transform.position.y;
            foreach (int capacity in Capacities)
                Assert.AreEqual(baseline, View($"cap{capacity}").transform.position.y, 1e-4f, "Same JSON y, same baseline.");
        }

        [UnityTest]
        public IEnumerator EachCapacity_ShowsItsOwnArtwork_WithBallsInside()
        {
            yield return Load(CapacitiesLevel);
            AssertArtwork();
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Pours_BetweenDifferentCapacities_LandInTheirSlots()
        {
            yield return Load(CapacitiesLevel);
            yield return Move("cap4", "cap8");   // blue onto blue
            Assert.AreEqual(8, View("cap8").Bottle.Count);
            Assert.IsTrue(View("cap8").Bottle.IsFull);
            yield return Move("cap2", "cap4");   // red onto red
            Assert.AreEqual(4, View("cap4").Bottle.Count);
            AssertAtRest();
            yield return UndoAndWait();
            AssertAtRest();
            AssertArtwork();
        }

        [UnityTest]
        public IEnumerator Proportions_HoldAtAnotherBoardScale()
        {
            yield return Load(CapacitiesLevel);
            float scale = Board.Metrics.Scale;
            float ratio = View("cap10").MouthHeight / View("cap10").Width;

            // A second tall bottle stacked above the row: the board must fit two rows' height, a clearly smaller scale.
            yield return LoadJson("caps_stacked.json", @"{ ""schemaVersion"": 1, ""id"": ""caps_stacked"", ""bottles"": [
                { ""id"": ""cap1"", ""capacity"": 1, ""position"": [0.0, 0.0], ""balls"": [] },
                { ""id"": ""cap2"", ""capacity"": 2, ""position"": [0.25, 0.0], ""balls"": [] },
                { ""id"": ""cap4"", ""capacity"": 4, ""position"": [0.5, 0.0], ""balls"": [ { ""color"": ""red"" } ] },
                { ""id"": ""cap8"", ""capacity"": 8, ""position"": [0.75, 0.0], ""balls"": [] },
                { ""id"": ""cap10"", ""capacity"": 10, ""position"": [1.0, 0.0], ""balls"": [ { ""color"": ""blue"" } ] },
                { ""id"": ""top"", ""capacity"": 10, ""position"": [0.5, 1.0], ""balls"": [] } ] }");
            Assert.Greater(Mathf.Abs(Board.Metrics.Scale - scale), scale * 0.05f, "Another board scale.");
            Assert.AreEqual(ratio, View("cap10").MouthHeight / View("cap10").Width, 1e-4f, "Same proportions.");
            AssertArtwork();
        }
    }
}
