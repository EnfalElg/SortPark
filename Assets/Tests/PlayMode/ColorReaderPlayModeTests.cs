using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Color Reader bottles in the real gameplay scene, driven through the same tap path as the pointer:
    /// attachment, indicator and light colors, placement, lid reactions to selection / cancel / transfers,
    /// rejected moves, rapid input, restart and a full playthrough.
    /// level_color_reader_test: reader_red (red) and reader_blue (blue), both empty; helper (3) empty;
    /// mixed_a (4) [blue, red, red], mixed_b (4) [red, blue, blue], mixed_c (3) [red, blue].
    /// </summary>
    public class ColorReaderPlayModeTests : PlayModeTestBase
    {
        private const string ReaderLevel = "level_color_reader_test.json";
        private const float LidTimeout = 3f;

        private ColorReaderController Reader(string bottleId) =>
            level.ColorReaders.First(r => r.Reader.BottleId == bottleId);

        private static ColorCatalog Catalog()
        {
            ColorCatalog catalog = null;
#if UNITY_EDITOR
            catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ColorCatalog>("Assets/Data/ColorCatalog.asset");
#endif
            Assert.IsNotNull(catalog);
            return catalog;
        }

        private static IEnumerator WaitForLid(ColorReaderController reader, SlidingLidAnimator.LidState state)
        {
            float end = Time.time + LidTimeout;
            while ((reader.Lid.State != state || reader.Lid.IsAnimating) && Time.time < end) yield return null;
            Assert.AreEqual(state, reader.Lid.State, $"{reader.Reader.BottleId} lid.");
            Assert.IsFalse(reader.Lid.IsAnimating);
        }

        private static void AssertClosedAndDark(ColorReaderController reader)
        {
            Assert.IsTrue(reader.Lid.IsClosed, $"{reader.Reader.BottleId} closed.");
            Assert.AreEqual(0f, reader.Lid.Openness, 1e-5f);
            Assert.IsFalse(reader.Light.IsVisible, $"{reader.Reader.BottleId} light off.");
            Assert.IsFalse(reader.WantsOpen);
            Assert.IsFalse(reader.Indicator.IsActive);
        }

        private static void AssertOpenAndLit(ColorReaderController reader)
        {
            Assert.IsTrue(reader.Lid.IsOpen, $"{reader.Reader.BottleId} open.");
            Assert.IsTrue(reader.Light.IsVisible, $"{reader.Reader.BottleId} light on.");
            Assert.AreEqual(reader.LightColor, reader.Light.Color);
            Assert.IsTrue(reader.Indicator.IsActive, "Indicator highlighted.");
        }

        // ------------------------------------------------------------------ setup and visuals

        [UnityTest]
        public IEnumerator Readers_AreAttachedOnlyToDeclaredBottles_ClosedAndDark()
        {
            yield return Load(ReaderLevel);

            Assert.AreEqual(2, level.ColorReaders.Count);
            foreach (BottleView bottle in Board.BottleViews)
            {
                ColorReaderController reader = bottle.GetComponentInChildren<ColorReaderController>();
                bool declared = bottle.Bottle.Id.StartsWith("reader_");
                Assert.AreEqual(declared, reader != null, $"{bottle.Bottle.Id} reader attached.");
                if (!declared) continue;
                Assert.AreSame(bottle, reader.Host);
                Assert.AreEqual(bottle.Bottle.Capacity, ColorReader.SupportedCapacity);
                AssertClosedAndDark(reader);
            }
        }

        [UnityTest]
        public IEnumerator Indicator_ShowsTheRequiredBall_AndTheLightUsesTheRequiredColor()
        {
            yield return Load(ReaderLevel);
            ColorCatalog catalog = Catalog();

            foreach (ColorReaderController reader in level.ColorReaders)
            {
                Assert.IsTrue(catalog.TryGet(reader.Reader.RequiredColorId, out BallColorDefinition color));
                Assert.AreSame(color.Sprite, reader.Indicator.BallRenderer.sprite, "The real ball sprite.");
                Assert.AreEqual(Color.white, reader.Indicator.BallRenderer.color, "Never tinted.");
                Assert.AreEqual(color.Tint, reader.LightColor, "Light color from the palette.");
                Assert.AreEqual(color.Tint, reader.Light.Color);
            }

            // Both lit at once, each in its own color on every light layer.
            ColorReaderController red = Reader("reader_red"), blue = Reader("reader_blue");
            Assert.AreNotEqual(red.LightColor, blue.LightColor);
            Assert.Greater(red.LightColor.r, red.LightColor.b, "Red light.");
            Assert.Greater(blue.LightColor.b, blue.LightColor.r, "Blue light.");
            red.Lid.SetOpenInstant();
            blue.Lid.SetOpenInstant();
            foreach (ColorReaderController reader in new[] { red, blue })
            {
                foreach (SpriteRenderer layer in reader.Light.GetComponentsInChildren<SpriteRenderer>())
                {
                    Assert.IsTrue(layer.enabled, $"{layer.name} lit.");
                    Assert.AreEqual(reader.LightColor.r, layer.color.r, 1e-4f, $"{reader.Reader.BottleId} {layer.name}");
                    Assert.AreEqual(reader.LightColor.g, layer.color.g, 1e-4f, $"{reader.Reader.BottleId} {layer.name}");
                    Assert.AreEqual(reader.LightColor.b, layer.color.b, 1e-4f, $"{reader.Reader.BottleId} {layer.name}");
                }
            }
        }

        private static void AssertPlacement(ColorReaderController reader, float expectedRimRatio)
        {
            BottleView host = reader.Host;
            Vector3 bottom = host.transform.position;
            Vector3 mouth = host.MouthPosition;
            float width = host.Width;
            float tolerance = width * 0.01f;

            // Lid: centered on the mouth, sized from the bottle width.
            Transform lid = reader.Lid.transform;
            Assert.AreEqual(mouth.x, lid.position.x, tolerance, "Lid centered on the bottle.");
            Assert.Less(Mathf.Abs(lid.position.y - mouth.y), width * 0.3f, "Lid on the mouth.");
            float rimRatio = reader.Lid.GetComponent<SlidingLidMount>().RimWidth * lid.lossyScale.x / width;
            Assert.AreEqual(expectedRimRatio, rimRatio, 1e-3f, "Lid size follows the bottle width.");

            // Indicator, matched to the reference image (sizes in bottle widths): the strap hugs the glass just below
            // the mouth, the small frame hangs on its right with the ball centered in its window.
            Bounds all = reader.Indicator.Bounds;
            Bounds ring = reader.Indicator.RingRenderer.bounds;
            Bounds frame = reader.Indicator.FrameBounds;
            Bounds ball = reader.Indicator.BallRenderer.bounds;
            Assert.AreEqual(bottom.x, ring.center.x, tolerance, "The strap is centered on the bottle.");
            Assert.AreEqual(0.9f, ring.size.x / width, 0.01f, "The strap hugs the glass.");
            Assert.Less(all.min.x, bottom.x - width * 0.4f, "The strap wraps around the bottle.");
            Assert.AreEqual(0.5f, frame.size.y / width, 0.01f, "Small frame: half a bottle width tall.");
            Assert.Less(frame.size.x / width, 1.1f, "Small frame: about a bottle width wide, buckle included.");
            Assert.AreEqual(ring.max.x, frame.min.x, width * 0.02f, "The buckle meets the end of the strap.");
            Assert.Greater(ball.min.x, bottom.x + width * 0.5f, "The ball window is right of the bottle.");
            Assert.AreEqual(0.317f, ball.size.y / width, 0.01f, "Ball size from the reference.");
            Assert.Greater(ball.min.y, frame.min.y);
            Assert.Less(ball.max.y, frame.max.y);
            Assert.Less(ball.max.x, frame.max.x, "The ball fits inside the frame.");
            Assert.AreEqual(ball.size.x, ball.size.y, ball.size.y * 0.02f, "Aspect ratio kept.");
            Assert.Less(mouth.y - ring.center.y, width * 0.5f, "The strap sits just below the mouth.");
            Assert.Greater(all.min.y, bottom.y, "Indicator within the bottle's height.");
            Assert.Less(all.max.y, mouth.y + width * 0.1f, "Nothing reaches up into the lid.");
        }

        [UnityTest]
        public IEnumerator LidAndIndicator_FollowTheBottle_AcrossBoardRescales()
        {
            yield return Load(ReaderLevel);
            ColorReaderController reader = Reader("reader_red");
            float rimRatio = reader.Lid.GetComponent<SlidingLidMount>().RimWidth * reader.Lid.transform.lossyScale.x / reader.Host.Width;
            Assert.AreEqual(1.05f, rimRatio, 1e-3f, "The SlidingLid prefab's tuned widthRatio.");
            float frameToBottle = reader.Indicator.Bounds.size.x / reader.Host.Width;
            foreach (ColorReaderController r in level.ColorReaders) AssertPlacement(r, rimRatio);

            BoardMetrics original = Board.Metrics;
            Board.ApplyMetrics(original.Scaled(0.7f)); // as the Extra Bottle booster does
            foreach (ColorReaderController r in level.ColorReaders) AssertPlacement(r, rimRatio);
            Assert.AreEqual(frameToBottle, reader.Indicator.Bounds.size.x / reader.Host.Width, 1e-3f, "Indicator scales with the bottle.");

            Board.ApplyMetrics(original);
            foreach (ColorReaderController r in level.ColorReaders) AssertPlacement(r, rimRatio);
        }

        // ------------------------------------------------------------------ selection and lid

        [UnityTest]
        public IEnumerator MatchingSelection_OpensThatReaderInItsColor_OthersStayClosed()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red"), blue = Reader("reader_blue");

            Tap("mixed_a"); // red group
            Assert.IsTrue(red.WantsOpen, "Reacts as soon as the group is picked up.");
            yield return WaitWhileBusy();
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Open);

            AssertOpenAndLit(red);
            AssertClosedAndDark(blue);
            Assert.IsNotNull(Controller.SelectedBottle, "Still selected: the lid stays open.");
        }

        [UnityTest]
        public IEnumerator NonMatchingSelection_KeepsTheReaderClosed()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");

            Tap("mixed_b"); // blue group
            for (int i = 0; i < 40; i++)
            {
                Assert.AreEqual(0f, red.Lid.Openness, "The red reader never opens for blue.");
                yield return null;
            }
            AssertClosedAndDark(red);
            yield return WaitForLid(Reader("reader_blue"), SlidingLidAnimator.LidState.Open);
        }

        [UnityTest]
        public IEnumerator Cancel_ClosesTheReader()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            Tap("mixed_a");
            yield return WaitWhileBusy();
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Open);

            Tap(null);
            Assert.IsFalse(red.WantsOpen);
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);
            yield return WaitWhileBusy();
            AssertClosedAndDark(red);
        }

        [UnityTest]
        public IEnumerator TransferToAnotherBottle_ClosesTheReader()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            Tap("mixed_a");
            yield return WaitWhileBusy();

            Tap("helper");
            Assert.IsFalse(red.WantsOpen, "Not the destination: closes with the selection.");
            yield return WaitWhileBusy();
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);

            AssertClosedAndDark(red);
            Assert.AreEqual(2, View("helper").Bottle.Count);
        }

        [UnityTest]
        public IEnumerator TransferIntoTheReader_KeepsItOpenUntilTheBallsLand_ThenCloses()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            Tap("mixed_a");
            yield return WaitWhileBusy();
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Open);

            bool landed = false;
            Controller.TransferCompleted += (source, destination) => landed |= destination.Id == "reader_red";
            Tap("reader_red");
            Assert.IsNull(Controller.SelectedBottle, "The selection ends when the move is committed.");
            int frames = 0;
            float end = Time.time + Timeout;
            while (!landed && Time.time < end)
            {
                Assert.IsTrue(red.Lid.IsOpen, $"Open while the balls are entering (frame {frames}).");
                Assert.IsTrue(red.WantsOpen);
                Assert.IsTrue(red.Light.IsVisible);
                frames++;
                yield return null;
            }
            Assert.IsTrue(landed, "The pour finished.");
            Assert.Greater(frames, 10, "The pour took a while.");

            Assert.IsFalse(red.WantsOpen, "Closes once the pour has landed.");
            Assert.AreEqual(SlidingLidAnimator.LidState.Closing, red.Lid.State);
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);
            yield return WaitWhileBusy();
            AssertClosedAndDark(red);
            Assert.AreEqual(2, View("reader_red").Bottle.Count);
        }

        // ------------------------------------------------------------------ rules

        [UnityTest]
        public IEnumerator WrongColor_IsRejected_EvenWithTheLidForcedOpen()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            red.Lid.SetOpenInstant(); // the visual state is never the authority

            Tap("mixed_b"); // blue
            yield return WaitWhileBusy();
            Tap("reader_red");
            yield return WaitWhileBusy();

            Assert.AreEqual(0, View("reader_red").Bottle.Count);
            Assert.AreEqual(3, View("mixed_b").Bottle.Count);
            Assert.AreEqual(0, Session.History.Count);
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);
            AssertClosedAndDark(red);
            AssertAtRest();
        }

        private const string RulesLevel = @"{ ""schemaVersion"": 1, ""id"": ""reader_rules"", ""bottles"": [
            { ""id"": ""stacked"", ""type"": ""colorReader"", ""requiredColor"": ""red"", ""capacity"": 4, ""position"": [0.0, 1.0],
              ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" } ] },
            { ""id"": ""full"", ""type"": ""colorReader"", ""requiredColor"": ""red"", ""capacity"": 4, ""position"": [0.0, 0.5],
              ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""red"" }, { ""color"": ""red"" }, { ""color"": ""red"" } ] },
            { ""id"": ""src"", ""capacity"": 4, ""position"": [0.0, 0.0], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""red"" } ] },
            { ""id"": ""sink"", ""capacity"": 4, ""position"": [1.0, 0.0], ""balls"": [] } ] }";

        [UnityTest]
        public IEnumerator MatchingColor_StillObeysTheNormalRules()
        {
            yield return LoadJson("reader_rules", RulesLevel);
            ColorReaderController stacked = Reader("stacked"), full = Reader("full");

            Tap("src"); // red: both readers recognize it
            yield return WaitWhileBusy();
            Assert.IsTrue(stacked.WantsOpen && full.WantsOpen, "Every reader requiring red opens.");

            Tap("full");
            yield return WaitWhileBusy();
            Assert.AreEqual(4, View("full").Bottle.Count, "Full: rejected.");

            Tap("src");
            yield return WaitWhileBusy();
            Tap("stacked");
            yield return WaitWhileBusy();
            Assert.AreEqual(3, View("stacked").Bottle.Count, "Red can't land on blue: rejected.");

            Assert.AreEqual(2, View("src").Bottle.Count);
            Assert.AreEqual(0, Session.History.Count);
            yield return WaitForLid(stacked, SlidingLidAnimator.LidState.Closed);
            yield return WaitForLid(full, SlidingLidAnimator.LidState.Closed);
            AssertAtRest();
        }

        // ------------------------------------------------------------------ robustness

        [UnityTest]
        public IEnumerator RapidSelectionChanges_LeaveNoStaleOpenState()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red"), blue = Reader("reader_blue");

            // Cancel right after each lift, while the lids are still sliding, alternating colors.
            string[] sources = { "mixed_a", "mixed_b", "mixed_a", "mixed_c", "mixed_a", "mixed_b" };
            foreach (string source in sources)
            {
                Tap(source);
                yield return WaitWhileBusy();
                Assert.IsTrue(red.Lid.IsAnimating || blue.Lid.IsAnimating, "Interrupted mid-slide.");
                Tap(null);
                yield return WaitWhileBusy();
            }
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);
            yield return WaitForLid(blue, SlidingLidAnimator.LidState.Closed);
            AssertClosedAndDark(red);
            AssertClosedAndDark(blue);

            // Still fully working afterwards.
            Tap("mixed_a");
            yield return WaitWhileBusy();
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Open);
            AssertOpenAndLit(red);
            AssertClosedAndDark(blue);
        }

        [UnityTest]
        public IEnumerator Restart_ClosesTheReadersAtOnce()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            Tap("mixed_a");
            yield return WaitWhileBusy();
            Assert.IsTrue(red.Lid.Openness > 0f);

            Object.FindFirstObjectByType<GameSessionController>().Restart();

            AssertClosedAndDark(red);
            Assert.AreEqual(0f, red.Indicator.Activation);
            yield return null;
            AssertClosedAndDark(red);
        }

        [UnityTest]
        public IEnumerator FullPlaythrough_WinsWithBothReadersCompleted()
        {
            yield return Load(ReaderLevel);

            yield return Move("mixed_a", "reader_red");
            yield return Move("mixed_b", "reader_blue");
            yield return Move("mixed_c", "reader_blue");
            yield return Move("mixed_a", "reader_blue");
            yield return Move("mixed_b", "reader_red");
            yield return Move("mixed_c", "reader_red");

            Assert.AreEqual(GameSessionState.Won, Session.State);
            foreach (ColorReaderController reader in level.ColorReaders)
            {
                Assert.IsTrue(reader.Host.Bottle.IsCompleted);
                yield return WaitForLid(reader, SlidingLidAnimator.LidState.Closed);
                AssertClosedAndDark(reader);
            }
            AssertAtRest();
        }

        // ------------------------------------------------------------------ input only

        [UnityTest]
        public IEnumerator Reader_CantBeSelected_EvenHoldingItsRequiredColor()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            yield return Move("mixed_a", "reader_red");
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);

            Tap("reader_red");
            Assert.IsNull(Controller.SelectedBottle, "A reader is never picked up.");
            Assert.IsFalse(Controller.IsBusy);
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(0f, red.Lid.Openness, "Tapping it doesn't open it.");
                yield return null;
            }

            Tap("helper");
            yield return WaitWhileBusy();
            Assert.AreEqual(2, View("reader_red").Bottle.Count);
            Assert.AreEqual(0, View("helper").Bottle.Count);
            Assert.AreEqual(1, Session.History.Count);
            AssertAtRest();
        }

        // ------------------------------------------------------------------ indicator

        [UnityTest]
        public IEnumerator IndicatorBall_StaysExactlyStill_ThroughSelectionAndPour()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            Transform ball = red.Indicator.BallRenderer.transform;
            Vector3 position = ball.position, scale = ball.lossyScale;
            Bounds frame = red.Indicator.FrameBounds;

            void AssertStill(string when)
            {
                Assert.Less(Vector3.Distance(position, ball.position), 1e-5f, $"Ball moved ({when}).");
                Assert.Less(Vector3.Distance(scale, ball.lossyScale), 1e-6f, $"Ball scaled ({when}).");
                Assert.Less(Vector3.Distance(frame.center, red.Indicator.FrameBounds.center), 1e-5f, $"Frame moved ({when}).");
            }

            Tap("mixed_a");
            bool glowed = false;
            while (Controller.IsBusy || red.Lid.IsAnimating)
            {
                AssertStill("opening");
                glowed |= red.Indicator.GlowRenderer.enabled;
                yield return null;
            }
            Assert.IsTrue(glowed, "Only the soft glow signals the activation.");
            AssertOpenAndLit(red);

            Tap("reader_red");
            Assert.AreEqual(2, View("reader_red").Bottle.Count, "Poured.");
            while (Controller.IsBusy || red.Lid.IsAnimating)
            {
                AssertStill("pour and closing");
                yield return null;
            }
            AssertStill("after");
        }

        // ------------------------------------------------------------------ undo

        private Vector3[] Positions(BottleView bottle) =>
            Enumerable.Range(0, bottle.Bottle.Count).Select(i => Board.GetBallView(bottle.Bottle.GetBall(i)).transform.position).ToArray();

        [UnityTest]
        public IEnumerator Undo_OpensTheReaderBeforeTheBallsLeave_ThenClosesIt()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            yield return Move("mixed_a", "reader_red");
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);
            BottleView reader = View("reader_red");
            Ball[] inside = { reader.Bottle.GetBall(0), reader.Bottle.GetBall(1) };
            Vector3[] rest = Positions(reader);

            Assert.IsTrue(Controller.TryUndo(), "Undo stays available after balls entered a reader.");
            Assert.IsTrue(red.IsHoldingForExit);
            float opennessAtFirstMove = -1f;
            bool openWhileLeaving = true;
            while (Controller.IsBusy)
            {
                bool moving = inside.Select(b => Board.GetBallView(b).transform.position).Where((p, i) => Vector3.Distance(p, rest[i]) > 1e-4f).Any();
                if (moving && opennessAtFirstMove < 0f) opennessAtFirstMove = red.Lid.Openness;
                if (moving) openWhileLeaving &= red.Lid.Openness >= 0.85f;
                yield return null;
            }

            Assert.GreaterOrEqual(opennessAtFirstMove, 0.85f, "The balls wait until the lid is open enough.");
            Assert.IsTrue(openWhileLeaving, "The lid stays open while the balls leave.");
            Assert.IsFalse(red.WantsOpen, "Released once the undo has landed.");
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);
            AssertClosedAndDark(red);
            Assert.AreEqual(0, reader.Bottle.Count);
            Assert.AreEqual(3, View("mixed_a").Bottle.Count);
            Assert.AreEqual(0, Session.History.Count);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator RapidUndos_RestoreTheStart_AndCloseEveryLid()
        {
            yield return Load(ReaderLevel);
            BoardSnapshot start = Session.Board.CreateSnapshot();
            yield return Move("mixed_a", "reader_red");
            yield return Move("mixed_b", "reader_blue");
            yield return Move("mixed_c", "reader_blue");

            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(Controller.TryUndo(), $"Undo {i + 1}.");
                while (Controller.IsBusy) yield return null; // the next undo right away, lids still closing
            }

            Assert.IsTrue(Session.Board.CreateSnapshot().ContentEquals(start));
            foreach (ColorReaderController reader in level.ColorReaders)
            {
                yield return WaitForLid(reader, SlidingLidAnimator.LidState.Closed);
                AssertClosedAndDark(reader);
            }
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator UndoInterruptedByRestart_LeavesNoStaleCallbacks()
        {
            yield return Load(ReaderLevel);
            ColorReaderController red = Reader("reader_red");
            yield return Move("mixed_a", "reader_red");
            yield return WaitForLid(red, SlidingLidAnimator.LidState.Closed);

            Assert.IsTrue(Controller.TryUndo());
            yield return null; // the lid is opening, the balls are waiting for it
            Assume.That(red.Lid.Openness, Is.LessThan(0.85f));
            Object.FindFirstObjectByType<GameSessionController>().Restart();
            AssertClosedAndDark(red);

            for (float end = Time.time + 1f; Time.time < end;)
            {
                Assert.AreEqual(0f, red.Lid.Openness, "Nothing reopens the lid.");
                Assert.IsFalse(Controller.IsBusy, "No stale undo starts.");
                yield return null;
            }
            Assert.AreEqual(0, View("reader_red").Bottle.Count);
            AssertAtRest();
        }

        // ------------------------------------------------------------------ completion

        private static bool CapShown(BottleView bottle)
        {
            Transform cap = bottle.transform.Find("Lid");
            return cap != null && cap.gameObject.activeInHierarchy;
        }

        [UnityTest]
        public IEnumerator CompletedReader_KeepsOnlyItsSlidingLid_AndUndoRestoresIt()
        {
            yield return Load(ReaderLevel);
            ColorReaderController blue = Reader("reader_blue");
            BottleView reader = View("reader_blue");
            Assert.IsFalse(reader.ShowsCompletionCap);

            yield return Move("mixed_a", "reader_red");  // uncovers mixed_a's blue
            yield return Move("mixed_b", "reader_blue");
            yield return Move("mixed_c", "reader_blue");
            yield return Move("mixed_a", "reader_blue"); // 4 blue: completed, level still playing
            Assert.IsTrue(reader.Bottle.IsCompleted);
            Assert.AreEqual(GameSessionState.Playing, Session.State);
            yield return WaitForLid(blue, SlidingLidAnimator.LidState.Closed);
            yield return new WaitForSeconds(0.5f);

            Assert.IsTrue(reader.IsLidClosed, "Completed in the view.");
            Assert.IsFalse(CapShown(reader), "No completion cap on a reader.");
            AssertClosedAndDark(blue);

            Tap("mixed_b"); // a red group: the completed blue reader stays shut
            yield return WaitWhileBusy();
            Assert.AreEqual(0f, blue.Lid.Openness);
            Tap(null);
            yield return WaitWhileBusy();

            Assert.IsTrue(Controller.TryUndo());
            yield return WaitWhileBusy();
            Assert.IsFalse(reader.Bottle.IsCompleted);
            Assert.IsFalse(reader.IsLidClosed, "Incomplete again in the view.");
            Assert.IsFalse(CapShown(reader));
            yield return WaitForLid(blue, SlidingLidAnimator.LidState.Closed);
            Assert.AreEqual(3, reader.Bottle.Count);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator NormalBottles_StillGetTheCompletionCap()
        {
            yield return Load(PourLevel);
            yield return Move("down_src", "down_dst");
            yield return Move("up_src", "up_dst");
            yield return Move("up_src", "down_dst"); // 4 blue: completed
            yield return new WaitForSeconds(1.5f);

            Assert.IsTrue(View("down_dst").Bottle.IsCompleted);
            Assert.IsTrue(View("down_dst").ShowsCompletionCap);
            Assert.IsTrue(CapShown(View("down_dst")), "Regular completion unchanged.");
        }

        // ------------------------------------------------------------------ multi-ball pours

        // up_dst above up_src and down_src above down_dst (same columns); helper top right.
        private const string PourLevel = "level_pour_animation_test.json";

        private sealed class Flight
        {
            public BallView View;
            public Vector3 Start, Slot;
            public float Departure = -1f, Landing = -1f;
        }

        /// <summary>
        /// Lifts <paramref name="from"/>'s top group, pours it into <paramref name="to"/> and records when each ball
        /// actually starts moving and reaches its slot, and how close any two of them come.
        /// </summary>
        private IEnumerator RecordPour(string from, string to, List<Flight> flights, float[] closest)
        {
            Camera camera = Camera.main;
            float halfWidth = camera.orthographicSize * camera.aspect;
            float left = camera.transform.position.x - halfWidth, right = camera.transform.position.x + halfWidth;
            Tap(from);
            yield return WaitWhileBusy();
            Bottle source = View(from).Bottle;
            int group = MovePlanner.CountTopGroup(source);
            BottleView destination = View(to);
            int firstSlot = destination.Bottle.Count;
            for (int k = 0; k < group; k++)
            {
                BallView view = Board.GetBallView(source.GetBall(source.Count - 1 - k));
                flights.Add(new Flight { View = view, Start = view.transform.position, Slot = destination.GetSlotPosition(firstSlot + k) });
            }

            Tap(to);
            Assert.AreEqual(firstSlot + group, destination.Bottle.Count, "The pour was committed.");
            float t0 = Time.time;
            closest[0] = float.MaxValue;
            float near = flights[0].View.Radius * 0.05f;
            while (Controller.IsBusy && Time.time - t0 < Timeout)
            {
                float t = Time.time - t0;
                foreach (Flight f in flights)
                {
                    Vector3 p = f.View.transform.position;
                    if (f.Departure < 0f && Vector3.Distance(p, f.Start) > 1e-3f) f.Departure = t;
                    if (f.Landing < 0f && Vector3.Distance(p, f.Slot) < near) f.Landing = t;
                }
                foreach (Flight f in flights)
                {
                    float x = f.View.transform.position.x;
                    Assert.IsTrue(x - f.View.Radius >= left - 1e-3f && x + f.View.Radius <= right + 1e-3f, $"{f.View.name} left the screen.");
                }
                for (int i = 0; i < flights.Count; i++)
                    for (int j = i + 1; j < flights.Count; j++)
                        closest[0] = Mathf.Min(closest[0], Vector3.Distance(flights[i].View.transform.position, flights[j].View.transform.position));
                yield return null;
            }
        }

        private void AssertOverlappingStream(List<Flight> flights, float closest, string label)
        {
            Assert.GreaterOrEqual(flights.Count, 2, label);
            for (int i = 0; i < flights.Count; i++)
            {
                Assert.GreaterOrEqual(flights[i].Departure, 0f, $"{label}: ball {i} flew.");
                Assert.GreaterOrEqual(flights[i].Landing, 0f, $"{label}: ball {i} landed.");
                Assert.Less(Vector3.Distance(flights[i].View.transform.position, flights[i].Slot), 1e-4f, $"{label}: ball {i} in its slot.");
            }
            for (int i = 1; i < flights.Count; i++)
            {
                Assert.Less(flights[i].Departure, flights[i - 1].Landing, $"{label}: ball {i} leaves while ball {i - 1} is still in flight.");
                Assert.Greater(flights[i].Departure, flights[i - 1].Departure, $"{label}: staggered, in order.");
                Assert.Less(flights[i].Departure - flights[i - 1].Departure, 0.2f, $"{label}: a short stagger.");
                Assert.Greater(flights[i].Landing, flights[i - 1].Landing, $"{label}: lands in order.");
            }
            float diameter = flights[0].View.Radius * 2f;
            Assert.Greater(closest, diameter * 0.8f, $"{label}: no ball passes through another (closest {closest / diameter:0.00} diameters).");
            AssertAtRest();
            int total = AllBallViews().Count();
            Assert.AreEqual(Session.Board.BallCount, total, $"{label}: no ball lost or duplicated.");
        }

        [UnityTest]
        public IEnumerator SameColumnUpwardPour_FliesAsAnOverlappingGroup()
        {
            yield return Load(PourLevel);
            var flights = new List<Flight>();
            var closest = new float[1];
            yield return RecordPour("up_src", "up_dst", flights, closest);
            AssertOverlappingStream(flights, closest[0], "same column, up");
            Assert.AreEqual(3, flights.Count);
        }

        [UnityTest]
        public IEnumerator SameColumnDownwardPour_FliesAsAnOverlappingGroup()
        {
            yield return Load(PourLevel);
            var flights = new List<Flight>();
            var closest = new float[1];
            yield return RecordPour("down_src", "down_dst", flights, closest);
            AssertOverlappingStream(flights, closest[0], "same column, down");
        }

        [UnityTest]
        public IEnumerator DiagonalAndHorizontalPours_FlyAsOverlappingGroups()
        {
            yield return Load(PourLevel);
            var flights = new List<Flight>();
            var closest = new float[1];
            yield return RecordPour("up_src", "helper", flights, closest);   // diagonal, up
            AssertOverlappingStream(flights, closest[0], "diagonal");

            flights.Clear();
            yield return RecordPour("helper", "down_dst", flights, closest); // diagonal, down
            AssertOverlappingStream(flights, closest[0], "diagonal down");

            flights.Clear();
            yield return RecordPour("down_dst", "up_dst", flights, closest); // diagonal back up
            AssertOverlappingStream(flights, closest[0], "diagonal back");
        }

        [UnityTest]
        public IEnumerator PourIntoAReader_SameColumn_FliesAsAnOverlappingGroup()
        {
            yield return Load(ReaderLevel); // mixed_a is directly below reader_red
            var flights = new List<Flight>();
            var closest = new float[1];
            yield return RecordPour("mixed_a", "reader_red", flights, closest);
            AssertOverlappingStream(flights, closest[0], "into the reader");
            Assert.AreEqual(View("mixed_a").transform.position.x, View("reader_red").transform.position.x, 1e-4f, "Same column.");
        }
    }
}
