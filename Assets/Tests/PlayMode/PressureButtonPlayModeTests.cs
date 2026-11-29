using System.Collections;
using System.Linq;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Pressure Buttons in the real gameplay scene (level_pressure_button_test): one fixed assembly at the JSON position
    /// with both bottles inside it at every board scale, press and release in step with the moves, the platform / spring
    /// / ball moving as one, the light and the existing SlidingLid following, selection and rejected moves changing
    /// nothing, the lid held open for passing balls, Undo, Restart and completion.
    /// reds = [r, r] (4), mix = [b, b, r] (3), spare = [] (2); button_1 (empty) controls blocked_1 = [b, b, r] (4).
    /// </summary>
    public class PressureButtonPlayModeTests : PlayModeTestBase
    {
        private const string ButtonLevel = "level_pressure_button_test.json";

        private PressureButtonsView.Pair Pair => level.PressureButtons.Pairs.Single();
        private PressureButtonView Button => Pair.Button;
        private SlidingLidAnimator Lid => Pair.Controlled.Lid;
        private PressureConnectionView Connection => Pair.Connection;
        private PressureButtonsView PressureButtons => level.PressureButtons;

        private IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (float t = 0f; !condition() && t < Timeout; t += Time.deltaTime) yield return null;
            Assert.IsTrue(condition(), "Timed out.");
        }

        private void AssertReleased()
        {
            Assert.IsFalse(Pair.Model.IsPressed);
            Assert.IsFalse(Button.ShowsPressed);
            Assert.AreEqual(0f, Button.Press, 1e-6f);
            Assert.Less(Vector3.Distance(Button.PlatformRestLocalPosition, Button.Platform.localPosition), 1e-6f, "Platform exactly raised.");
            Assert.Less(Vector3.Distance(Button.SpringRestLocalScale, Button.Spring.localScale), 1e-6f, "Spring exactly extended.");
            Assert.IsFalse(Connection.IsLit);
        }

        private void AssertPressed()
        {
            Assert.IsTrue(Pair.Model.IsPressed);
            Assert.IsTrue(Button.ShowsPressed);
            Assert.AreEqual(1f, Button.Press, 1e-6f);
            Assert.Less(Button.Platform.localPosition.y, Button.PlatformRestLocalPosition.y - 1e-4f, "Platform down.");
            Assert.Less(Button.Spring.localScale.y, Button.SpringRestLocalScale.y, "Spring compressed.");
            Assert.IsTrue(Connection.IsLit);
            BallView ball = Board.GetBallView(Pair.Model.Button.Top);
            Assert.Less(Vector3.Distance(Pair.ButtonView.GetSlotPosition(0), ball.transform.position), Epsilon, "Ball on the platform.");
        }

        // The assembly's internal layout divided by the board scale: identical at every scale.
        private Vector4 NormalizedLayout()
        {
            float scale = Board.Metrics.Scale;
            Vector3 pivot = Button.PivotPosition;
            Vector3 b = Pair.ButtonView.transform.position - pivot, c = Pair.ControlledView.transform.position - pivot;
            return new Vector4(b.x, b.y, c.x, c.y) / scale;
        }

        private void AssertBottlesInsideTheAssembly()
        {
            float scale = Board.Metrics.Scale;
            Assert.AreEqual(Button.VisualRoot.lossyScale.x, Button.VisualRoot.lossyScale.y, 1e-6f, "Uniform scale only.");
            Assert.Less(Vector3.Distance(Pair.ControlledView.MouthPosition, Button.ControlledMouthPosition), Epsilon,
                        "The controlled bottle's mouth is the long tube's.");
            Assert.Less(Vector3.Distance(Lid.transform.parent.position, Button.ControlledMouthPosition), Epsilon, "The lid on the long tube's mouth.");
            Assert.AreEqual(Button.ControlledTube.bounds.center.x, Pair.ControlledView.transform.position.x, 0.02f * scale, "Centred in the long tube.");
            Assert.AreEqual(Button.ButtonTube.bounds.center.x, Pair.ButtonView.transform.position.x, 0.02f * scale, "Centred in the short tube.");
            Assert.AreEqual(Button.FrontAssembly.bounds.center.x, Button.PivotPosition.x, 0.02f * scale, "The pivot is the base's center.");
            Assert.AreEqual(Button.FrontAssembly.bounds.min.y, Button.PivotPosition.y, 0.02f * scale, "...on its bottom.");

            float radius = Board.Metrics.BallDiameter * 0.5f;
            Bottle controlled = Pair.Model.Controlled;
            for (int i = 0; i < controlled.Capacity; i++)
            {
                Vector3 slot = Pair.ControlledView.GetSlotPosition(i);
                Assert.Less(slot.y + radius, Button.ControlledMouthPosition.y, $"Slot {i} inside the long tube.");
                Assert.Greater(slot.y - radius, Button.PivotPosition.y, $"Slot {i} above the base's bottom.");
            }
        }

        [UnityTest]
        public IEnumerator Assembly_StandsAtItsJsonPosition_WithBothBottlesInside_AtEveryBoardScale()
        {
            yield return Load(ButtonLevel);
            AssertBottlesInsideTheAssembly();
            Vector4 layout = NormalizedLayout();
            float scale = Board.Metrics.Scale;
            Bounds bounds = Button.AssemblyBounds;
            Assert.AreEqual(Camera.main.transform.position.x, Button.PivotPosition.x, 0.01f, "Pair x 0.5: the base centred on the board.");
            foreach (BottleView other in Board.BottleViews)
            {
                if (other == Pair.ButtonView || other == Pair.ControlledView) continue;
                Assert.Greater(other.transform.position.y, bounds.max.y, $"'{other.Bottle.Id}' clear of the assembly.");
            }

            // A roomy level fits at a much larger board scale: the same assembly, only uniformly larger.
            yield return LoadJson("pressure_roomy.json", @"{ ""schemaVersion"": 1, ""id"": ""pressure_roomy"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 2, ""position"": [0.15, 0.85], ""balls"": [ { ""color"": ""red"" } ] } ],
                ""pressureButtons"": [ { ""id"": ""p"", ""position"": [0.5, 0.0], ""button"": { ""id"": ""button_1"", ""balls"": [] },
                    ""controlledBottle"": { ""id"": ""blocked_1"", ""capacity"": 4, ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""red"" } ] } } ] }");
            Assert.Greater(Board.Metrics.Scale, scale * 1.25f, "This level fits at a clearly different scale.");
            AssertBottlesInsideTheAssembly();
            Vector4 larger = NormalizedLayout();
            for (int i = 0; i < 4; i++) Assert.AreEqual(layout[i], larger[i], 1e-3f, "Fixed relative positions, scaled uniformly.");
            Assert.AreEqual(bounds.size.x / scale, Button.AssemblyBounds.size.x / Board.Metrics.Scale, 1e-3f, "Same proportions.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Light_StaysOnTheBridge_FixedSize_PressedOrNot()
        {
            yield return Load(ButtonLevel);
            Vector3 position = Connection.transform.localPosition, glowScale = Connection.Glow.transform.localScale;
            Vector3 world = Connection.Glow.transform.position;
            yield return Move("mix", "button_1");
            Assert.IsTrue(Connection.IsLit);
            Assert.AreEqual(position, Connection.transform.localPosition);
            Assert.AreEqual(glowScale, Connection.Glow.transform.localScale, "Never stretched.");
            Assert.Less(Vector3.Distance(world, Connection.Glow.transform.position), Epsilon);
            Bounds bridge = Button.FrontAssembly.bounds;
            Assert.IsTrue(bridge.Contains(new Vector3(world.x, world.y, bridge.center.z)), "On the base artwork.");
            Assert.Greater(world.x, Pair.ButtonView.transform.position.x);
            Assert.Less(world.x, Pair.ControlledView.transform.position.x, "Between the two tubes.");
        }

        [UnityTest]
        public IEnumerator Initially_ButtonRaised_LightOff_LidClosed()
        {
            yield return Load(ButtonLevel);

            AssertReleased();
            Assert.IsTrue(Lid.IsClosed);
            Assert.IsTrue(Session.Board.IsBlockedByButton(Pair.Model.Controlled));
            Tap("blocked_1");
            Assert.IsNull(Controller.SelectedBottle, "The blocked bottle can't be selected.");
            Assert.IsFalse(View("blocked_1").ShowsCompletionCap, "The lid is its cap.");
            AssertAtRest();
        }

        private bool LightIsWhite => Connection.IsLit && IsWhite(Connection.Glow.color) && IsWhite(Connection.Indicator.color);

        private static bool IsWhite(Color c) => c.r > 0.99f && c.g > 0.99f && c.b > 0.99f;

        // Timeline of a ball landing on the empty button, sampled every frame from the commit to the end of the press.
        private struct Landing
        {
            public float Contact, PressStart, PressEnd, BounceEnd, LightOn, LidStart, HighestAfterContact, Deepest;
            public bool PressingAtContact, MovingAtContact;
        }

        // Follows a landing onto the button until everything rests: the press must start on the frame of first contact,
        // while the ball still bounces, with the ball never inside the platform; returns the recorded timestamps.
        private IEnumerator RecordLanding(BallView ball, Landing[] result)
        {
            var l = new Landing { Contact = -1f, PressStart = -1f, PressEnd = -1f, BounceEnd = -1f, LightOn = -1f, LidStart = -1f };
            bool contactSeen = false;
            Button.BallContact += _ => contactSeen = true;
            float restY = Button.PlatformRestLocalPosition.y, k = float.NaN;
            for (float t = 0f; (Controller.IsBusy || ball.IsMoving || Button.IsPressing) && t < Timeout; t += Time.deltaTime)
            {
                if (l.Contact < 0f && contactSeen)
                {
                    l.Contact = Time.time;
                    l.PressingAtContact = Button.IsPressing && Button.ShowsPressed;
                    l.MovingAtContact = ball.IsMoving;
                }
                if (l.PressStart < 0f && Button.Press > 1e-4f) l.PressStart = Time.time;
                if (l.PressStart >= 0f)
                {
                    float above = ball.transform.position.y - Button.OnPlatformPosition.y;
                    Assert.GreaterOrEqual(above, -1e-4f, "The ball never passes into the sinking platform.");
                    l.HighestAfterContact = Mathf.Max(l.HighestAfterContact, above);
                    Assert.AreEqual(Button.OnPlatformPosition.x, ball.transform.position.x, 1e-4f, "Centred on the platform.");
                    if (l.PressEnd < 0f && !Button.IsPressing) l.PressEnd = Time.time;
                    float travel = restY - Button.Platform.localPosition.y;
                    float squeeze = 1f - Button.Spring.localScale.y / Button.SpringRestLocalScale.y;
                    if (travel > 0.01f)
                    {
                        if (float.IsNaN(k)) k = squeeze / travel;
                        Assert.AreEqual(k, squeeze / travel, k * 0.01f, "The spring's top stays on the platform.");
                    }
                    l.Deepest = Mathf.Max(l.Deepest, Button.Press);
                }
                if (l.BounceEnd < 0f && l.Contact >= 0f && !ball.IsMoving) l.BounceEnd = Time.time;
                if (l.LightOn < 0f && Connection.IsLit) l.LightOn = Time.time;
                if (l.LidStart < 0f && Lid.Openness > 0.001f) l.LidStart = Time.time;
                yield return null;
            }
            result[0] = l;
        }

        [UnityTest]
        public IEnumerator Press_StartsAtFirstContact_WhileTheBallStillBounces_BothEndExactly()
        {
            yield return Load(ButtonLevel);
            BallView ball = Board.GetBallView(View("mix").Bottle.Top);
            Tap("mix");
            yield return WaitWhileBusy();
            Tap("button_1");
            Assert.IsTrue(Pair.Model.IsPressed, "Pressed in the model as soon as the move is committed.");

            var landing = new Landing[1];
            yield return RecordLanding(ball, landing);
            Landing l = landing[0];

            Assert.Greater(l.Contact, 0f, "The ball touched the platform.");
            Assert.IsTrue(l.PressingAtContact, "The press starts on the frame of first contact...");
            Assert.LessOrEqual(l.PressStart - l.Contact, 1f / 30f, "...and the platform is visibly moving by the next frame.");
            Assert.IsTrue(l.MovingAtContact, "The ball's own landing is still running at contact.");
            Assert.Greater(l.BounceEnd, l.PressStart, "The ball's landing was still running when the press began...");
            Assert.Greater(l.HighestAfterContact, 0.02f * Board.Metrics.Scale, "...and it bounced on the sinking platform.");
            Assert.Greater(l.Deepest, 1.05f, "The press overshoots and settles, as before.");
            Assert.Greater(l.PressEnd, l.PressStart);
            Assert.GreaterOrEqual(l.LightOn, l.PressStart, "Light after the press begins.");
            Assert.GreaterOrEqual(l.LidStart, l.LightOn, "Lid after the light.");

            Assert.IsTrue(Lid.IsOpen, "Input resumes once the lid is open.");
            AssertPressed();
            Assert.IsTrue(LightIsWhite, "White light.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator ActiveLights_AreWhite_TheLidsOwnLightToo_InactiveIndicatorGrey()
        {
            yield return Load(ButtonLevel);
            Assert.IsTrue(LightIsGrey, "Grey while inactive.");
            Assert.IsFalse(Connection.Glow.enabled, "No glow while inactive.");
            yield return Move("mix", "button_1");
            Assert.IsTrue(LightIsWhite);
            Assert.AreEqual(Color.white, Pair.Controlled.Light.Color, "The SlidingLid's light beam is white for this mechanic.");
            Assert.AreEqual(Color.white, Pair.Button.Settings.LightColor);
        }

        [UnityTest]
        public IEnumerator Undo_FlyingBackOntoTheButton_PressesAtContact()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            yield return Move("button_1", "spare");
            yield return WaitFor(() => Lid.IsClosed && !Button.IsReleasing);
            BallView ball = Board.GetBallView(View("spare").Bottle.Top);

            Assert.IsTrue(Controller.TryUndo());
            var landing = new Landing[1];
            yield return RecordLanding(ball, landing);
            Assert.IsTrue(landing[0].PressingAtContact, "Pressed at the undo flight's first contact.");
            Assert.Greater(landing[0].BounceEnd, landing[0].PressStart);
            Assert.IsTrue(Lid.IsOpen);
            AssertPressed();
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Restart_WhileThePlatformSinksUnderTheBouncingBall_RestoresTheJsonState()
        {
            yield return Load(ButtonLevel);
            BallView ball = Board.GetBallView(View("mix").Bottle.Top);
            Tap("mix");
            yield return WaitWhileBusy();
            Tap("button_1");
            yield return WaitFor(() => Button.IsPressing && ball.IsMoving);

            level.SessionController.Restart();
            yield return null;
            AssertReleased();
            Assert.IsFalse(Button.IsPressing);
            Assert.IsTrue(Lid.IsClosed);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null; // every cancelled step's time passes
            AssertReleased();
            Assert.IsTrue(Lid.IsClosed, "No stale light or lid step.");
            Assert.AreEqual(3, View("mix").Bottle.Count);
            Assert.IsFalse(Controller.IsBusy);
            AssertAtRest();
        }

        private int lidEvents;

        private void CountLidEvents()
        {
            lidEvents = 0;
            Lid.Closed += () => lidEvents++;
            Lid.Opened += () => lidEvents++;
        }

        // Grey while inactive, green while lit (the indicator on the bridge).
        private bool LightIsGrey => !Connection.IsLit && Connection.Indicator.enabled && Connection.Indicator.color.g < 0.8f &&
                                    Mathf.Abs(Connection.Indicator.color.r - Connection.Indicator.color.g) < 0.1f;

        // The ball never sinks into the platform, whichever of them moves.
        private void AssertNotInThePlatform(BallView ball) =>
            Assert.GreaterOrEqual(ball.transform.position.y, Button.OnPlatformPosition.y - 1e-4f, "The ball never clips into the platform.");

        // Selects the button's ball, checking every frame of the lift: the platform rises after the ball, the light greys,
        // the lid stays open and the model is untouched.
        private IEnumerator SelectButtonBall()
        {
            BallView ball = Board.GetBallView(Pair.Model.Button.Top);
            Tap("button_1");
            Assert.AreEqual(Pair.ButtonView, Controller.SelectedBottle);
            float lowest = Button.Press;
            for (float t = 0f; (Controller.IsBusy || Button.IsReleasing) && t < Timeout; t += Time.deltaTime)
            {
                AssertNotInThePlatform(ball);
                Assert.AreEqual(1f, Lid.Openness, 1e-4f, "The lid stays open while the ball is lifted.");
                lowest = Mathf.Min(lowest, Button.Press);
                yield return null;
            }
            Assert.Less(lowest, -0.05f, "The platform springs up past its raised height.");
            Assert.IsFalse(Button.ShowsPressed);
            Assert.AreEqual(0f, Button.Press, 1e-6f, "Raised exactly.");
            Assert.Less(Vector3.Distance(Button.SpringRestLocalScale, Button.Spring.localScale), 1e-6f, "Spring extended.");
            Assert.IsTrue(LightIsGrey, "The light is grey.");
            Assert.IsTrue(Lid.IsOpen);
            Assert.IsTrue(Pair.Model.IsPressed, "Selection changes nothing in the model...");
            Assert.IsFalse(Session.Board.IsBlockedByButton(Pair.Model.Controlled), "...so the controlled bottle stays playable.");
        }

        [UnityTest]
        public IEnumerator Selecting_RaisesThePlatform_GreysTheLight_LidStaysOpen_CancelPressesAgain()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            AssertPressed();
            CountLidEvents();
            yield return SelectButtonBall();

            BallView ball = Board.GetBallView(Pair.Model.Button.Top);
            Tap("button_1"); // cancel: the ball drops back and presses the platform as it lands
            Assert.IsNull(Controller.SelectedBottle);
            float pressStart = -1f;
            for (float t = 0f; Controller.IsBusy && t < Timeout; t += Time.deltaTime)
            {
                AssertNotInThePlatform(ball);
                Assert.AreEqual(1f, Lid.Openness, 1e-4f, "The lid stays open throughout.");
                if (pressStart < 0f && Button.Press > 1e-4f)
                {
                    pressStart = Time.time;
                    Assert.Less(Vector3.Distance(Button.OnPlatformPosition, ball.transform.position), 1e-3f, "The press starts with the ball on the platform.");
                }
                yield return null;
            }
            Assert.Greater(pressStart, 0f, "Pressed again.");
            AssertPressed();
            Assert.AreEqual(0, lidEvents, "No close / reopen cycle.");
            Assert.AreEqual(1, Session.History.Count, "Nothing recorded by the selection.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator InvalidDestination_DropsBack_PressesAgain_NoLidChange()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            CountLidEvents();
            yield return SelectButtonBall();

            Tap("mix"); // red onto blue: rejected, the ball drops back
            for (float t = 0f; Controller.IsBusy && t < Timeout; t += Time.deltaTime)
            {
                Assert.AreEqual(1f, Lid.Openness, 1e-4f);
                yield return null;
            }
            Assert.AreEqual(1, Session.History.Count, "Rejected: not recorded.");
            AssertPressed();
            Assert.AreEqual(0, lidEvents, "The lid never moved.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator ValidMoveOff_LidStaysOpenUntilTheBallHasLanded_ThenCloses()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            yield return SelectButtonBall();
            BallView ball = Board.GetBallView(Pair.Model.Button.Top);

            Tap("spare");
            Assert.IsFalse(Pair.Model.IsPressed);
            Assert.IsTrue(Session.Board.IsBlockedByButton(Pair.Model.Controlled), "Blocked in the model at once.");
            Assert.IsTrue(PressureButtons.IsLidClosePending(Pair));
            float landed = -1f, closingStart = -1f;
            for (float t = 0f; t < Timeout && !(Lid.IsClosed && !Controller.IsBusy); t += Time.deltaTime)
            {
                if (landed < 0f && !ball.IsMoving) landed = Time.time;
                if (closingStart < 0f && Lid.Openness < 1f - 1e-4f) closingStart = Time.time;
                if (landed < 0f) Assert.AreEqual(1f, Lid.Openness, 1e-4f, "Open while the ball is in flight.");
                Assert.AreEqual(0f, Button.Press, 1e-6f, "The platform is already raised.");
                Assert.IsTrue(LightIsGrey);
                yield return null;
            }
            Assert.Greater(landed, 0f);
            Assert.GreaterOrEqual(closingStart, landed, "The lid closes only after the transfer has finished.");
            Assert.IsTrue(Lid.IsClosed);
            AssertReleased();
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator SelectedButtonBall_CanStillMoveIntoItsControlledBottle()
        {
            yield return LoadJson("pressure_own.json", @"{ ""schemaVersion"": 1, ""id"": ""pressure_own"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.5, 0.7], ""balls"": [ { ""color"": ""red"" } ] } ],
                ""pressureButtons"": [ { ""id"": ""p"", ""position"": [0.5, 0.0], ""button"": { ""id"": ""button_1"", ""balls"": [ { ""color"": ""blue"" } ] },
                    ""controlledBottle"": { ""id"": ""blocked_1"", ""capacity"": 4, ""balls"": [ { ""color"": ""blue"" } ] } } ] }");
            yield return SelectButtonBall();
            Tap("blocked_1"); // blue onto blue: legal by the committed state, although the platform is already up
            Assert.AreEqual(2, Pair.Model.Controlled.Count, "Allowed.");
            yield return WaitFor(() => Lid.IsClosed && !Controller.IsBusy);
            AssertReleased();
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator RapidSelectAndCancel_LeavesNoTweensOrLidChanges()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            yield return null;
            int idle = DOTween.TotalActiveTweens();
            CountLidEvents();

            for (int i = 0; i < 4; i++)
            {
                Tap("button_1");
                yield return WaitWhileBusy(); // the lift must finish before input is taken again
                Tap("button_1");              // cancel at once
                yield return null;
                Tap("button_1");              // mid-drop: ignored, never re-lifted halfway
                Assert.IsNull(Controller.SelectedBottle);
                yield return WaitWhileBusy();
            }
            yield return WaitFor(() => !Button.IsReleasing);
            Assert.IsNull(Controller.SelectedBottle);

            AssertPressed();
            Assert.IsTrue(Lid.IsOpen);
            Assert.AreEqual(0, lidEvents);
            Assert.LessOrEqual(DOTween.TotalActiveTweens(), idle, "Nothing left running.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator UndoWhileTheButtonBallIsSelected_PutsItBackFirst()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            yield return SelectButtonBall();

            Assert.IsTrue(Controller.TryUndo()); // drops the ball back (pressing again), then undoes mix -> button
            yield return WaitFor(() => !Controller.IsBusy && Lid.IsClosed && !Button.IsReleasing);
            AssertReleased();
            Assert.AreEqual(3, View("mix").Bottle.Count);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator LidStaysOpen_WhileTheButtonsBallFliesIntoItsBottle()
        {
            yield return LoadJson("pressure_into.json", @"{ ""schemaVersion"": 1, ""id"": ""pressure_into"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.5, 0.7], ""balls"": [ { ""color"": ""red"" } ] } ],
                ""pressureButtons"": [ { ""id"": ""p"", ""position"": [0.5, 0.0], ""button"": { ""id"": ""button_1"", ""balls"": [ { ""color"": ""blue"" } ] },
                    ""controlledBottle"": { ""id"": ""blocked_1"", ""capacity"": 4, ""balls"": [ { ""color"": ""blue"" } ] } } ] }");
            Assume.That(Lid.IsOpen);
            BallView ball = Board.GetBallView(Pair.Model.Button.Top);

            Tap("button_1");
            yield return WaitWhileBusy();
            Tap("blocked_1");
            Assert.IsTrue(Session.Board.IsBlockedByButton(Pair.Model.Controlled), "Blocked in the model at once...");
            while (ball.IsMoving)
            {
                Assert.AreEqual(1f, Lid.Openness, 1e-4f, "...but the lid stays open until the ball is in.");
                yield return null;
            }
            yield return WaitFor(() => Lid.IsClosed);
            Assert.AreEqual(2, Pair.Model.Controlled.Count);
            AssertReleased();
        }

        [UnityTest]
        public IEnumerator Undo_RestoresTheButton_BothWays()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            yield return Move("button_1", "spare");
            yield return WaitFor(() => Lid.IsClosed);

            yield return UndoAndWait();
            Assert.IsTrue(Lid.IsOpen, "Undo of the release: pressed again, lid open.");
            AssertPressed();

            yield return UndoAndWait();
            yield return WaitFor(() => Lid.IsClosed && !Button.IsReleasing);
            AssertReleased();
            Assert.AreEqual(3, View("mix").Bottle.Count, "The ball is back where it came from.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Restart_DuringThePress_RestoresTheJsonState_WithNoStaleCallbacks()
        {
            yield return Load(ButtonLevel);
            Tap("mix");
            yield return WaitWhileBusy();
            Tap("button_1");
            yield return WaitFor(() => Button.Press > 0.2f);

            Object.FindFirstObjectByType<GameSessionController>().Restart();
            yield return null;
            AssertReleased();
            Assert.IsTrue(Lid.IsClosed);

            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null; // every cancelled step's time passes
            AssertReleased();
            Assert.IsTrue(Lid.IsClosed, "No stale light or lid step.");
            Assert.IsFalse(Controller.IsBusy);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator CompletedBottle_StaysClosedAndCompleted_PressedOrNot()
        {
            yield return Load(ButtonLevel);
            yield return Move("mix", "button_1");
            yield return Move("blocked_1", "reds");
            yield return Move("mix", "blocked_1");
            yield return WaitFor(() => Lid.IsClosed);
            Assert.IsTrue(Pair.Model.Controlled.IsCompleted);
            Assert.IsTrue(Pair.Model.IsPressed, "Closed although the button is pressed: the lid is its cap.");
            Assert.IsFalse(View("blocked_1").ShowsCompletionCap, "No second cap on the lid.");

            yield return Move("button_1", "reds");
            yield return WaitFor(() => !Button.IsReleasing);
            Assert.IsTrue(Pair.Model.Controlled.IsCompleted);
            Assert.IsTrue(Lid.IsClosed);
            Assert.AreEqual(GameSessionState.Won, Session.State);
        }

        [UnityTest]
        public IEnumerator PressAndRelease_LeaveNoTweensBehind()
        {
            yield return Load(ButtonLevel);
            yield return null;
            int idle = DOTween.TotalActiveTweens();

            yield return Move("mix", "button_1");
            yield return Move("button_1", "spare");
            yield return WaitFor(() => Lid.IsClosed && !Button.IsReleasing);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) yield return null;

            Assert.LessOrEqual(DOTween.TotalActiveTweens(), idle, "Press, light, lid and release all finished.");
            AssertReleased();
        }
    }
}
