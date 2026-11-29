using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The Shuffle Booster in the real gameplay scene, in two steps: activating it only dims the board and keeps every
    /// eligible bottle bright (nothing changes, nothing is used); tapping one eligible bottle shuffles that bottle alone,
    /// with its wobble, while input stays locked; ineligible taps and cancelling use nothing; afterwards every view is
    /// exactly at rest and play resumes. mixA = [r, b, r, b] and mixB = [b, r] are eligible; single = [r, r],
    /// done = [b, b, b, b], empty = [] and the covered curtain bottle (mixed) are not.
    /// </summary>
    public class ShuffleBoosterPlayModeTests : PlayModeTestBase
    {
        private const string Level = @"{ ""schemaVersion"": 1, ""id"": ""shuffle"", ""bottles"": [
            { ""id"": ""mixA"", ""capacity"": 4, ""position"": [0.1, 0.75], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""blue"" }, { ""color"": ""red"" }, { ""color"": ""blue"" } ] },
            { ""id"": ""mixB"", ""capacity"": 4, ""position"": [0.5, 0.75], ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""red"" } ] },
            { ""id"": ""single"", ""capacity"": 4, ""position"": [0.9, 0.75], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""red"" } ] },
            { ""id"": ""done"", ""capacity"": 4, ""position"": [0.1, 0.1], ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" } ] },
            { ""id"": ""empty"", ""capacity"": 4, ""position"": [0.5, 0.1], ""balls"": [] },
            { ""id"": ""covered"", ""type"": ""curtainBottle"", ""curtainColor"": ""red"", ""capacity"": 4, ""position"": [0.9, 0.1],
              ""balls"": [ { ""color"": ""red"" }, { ""color"": ""blue"" } ] } ] }";

        private static readonly string[] Eligible = { "mixA", "mixB" };

        private ShuffleBooster Shuffle => level.Shuffle;
        private ShuffleBoosterView Effect => Shuffle.View;

        private IEnumerator LoadShuffleLevel()
        {
            yield return LoadJson("shuffle.json", Level);
            Assume.That(Shuffle, Is.Not.Null, "Run Tools ▸ Ball Sort ▸ Set Up Shuffle Booster.");
        }

        private static Ball[] Balls(Bottle bottle) => Enumerable.Range(0, bottle.Count).Select(bottle.GetBall).ToArray();

        private Dictionary<string, Ball[]> Contents() => Board.BottleViews.ToDictionary(v => v.Bottle.Id, v => Balls(v.Bottle));

        private Dictionary<string, Vector3> Positions() => Board.BottleViews.ToDictionary(v => v.Bottle.Id, v => v.transform.position);

        private Dictionary<Renderer, int> SortingOrders() =>
            Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).ToDictionary(r => r, r => r.sortingOrder);

        // Until the overlay has faded in (its opacity stops rising).
        private IEnumerator WaitUntilDimmed()
        {
            float previous = -1f;
            for (float t = 0f; t < Timeout; t += Time.deltaTime)
            {
                float alpha = Effect.Overlay.color.a;
                if (alpha > 0.05f && Mathf.Approximately(alpha, previous)) break;
                previous = alpha;
                yield return null;
            }
        }

        private IEnumerator WaitUntilFinished()
        {
            for (float t = 0f; (Controller.IsBusy || Effect.IsPlaying || Shuffle.State != ShuffleState.Idle) && t < Timeout; t += Time.deltaTime) yield return null;
            Assert.AreEqual(ShuffleState.Idle, Shuffle.State, "Timed out.");
            Assert.IsFalse(Effect.IsPlaying);
        }

        // Every eligible bottle (and its balls) above the overlay, every other one below it.
        private void AssertHighlightedExactly(IEnumerable<string> bright)
        {
            int overlayOrder = Effect.Overlay.sortingOrder;
            var expected = new HashSet<string>(bright);
            CollectionAssert.AreEquivalent(expected.ToArray(), Effect.Highlighted.Select(v => v.Bottle.Id).ToArray());
            foreach (BottleView view in Board.BottleViews)
            {
                bool highlighted = expected.Contains(view.Bottle.Id);
                IEnumerable<Renderer> renderers = view.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.GetComponentInParent<CurtainBottleView>() == null)
                    .Concat(Balls(view.Bottle).SelectMany(b => Board.GetBallView(b).GetComponentsInChildren<Renderer>()).Where(r => r.enabled));
                foreach (Renderer r in renderers)
                {
                    if (highlighted) Assert.Greater(r.sortingOrder, overlayOrder, $"{view.Bottle.Id}/{r.name} stays bright.");
                    else Assert.Less(r.sortingOrder, overlayOrder, $"{view.Bottle.Id}/{r.name} is dimmed.");
                }
            }
        }

        private void AssertExactlyAtRest(Dictionary<string, Vector3> positions, Dictionary<Renderer, int> sorting)
        {
            foreach (BottleView view in Board.BottleViews)
            {
                Assert.AreEqual(positions[view.Bottle.Id], view.transform.position, $"{view.Bottle.Id}: position unchanged.");
                Assert.AreEqual(Quaternion.identity, view.transform.rotation, view.Bottle.Id);
                Assert.AreEqual(Vector3.one, view.transform.localScale, view.Bottle.Id);
            }
            foreach (BallView ball in AllBallViews())
            {
                Assert.AreEqual(Quaternion.identity, ball.transform.rotation, ball.name);
                Assert.AreEqual(Vector3.one, ball.transform.localScale, ball.name);
            }
            foreach (KeyValuePair<Renderer, int> entry in sorting)
                if (entry.Key != null) Assert.AreEqual(entry.Value, entry.Key.sortingOrder, $"{entry.Key.name}: sorting restored.");
            Assert.IsFalse(Effect.Overlay.gameObject.activeSelf, "Overlay gone.");
            Assert.IsEmpty(Effect.Highlighted);
            AssertAtRest(); // every ball exactly in its slot of the model's order, round
        }

        [UnityTest]
        public IEnumerator Activating_OnlyEntersSelection_EveryEligibleBottleBright_NothingChanges()
        {
            yield return LoadShuffleLevel();
            Dictionary<string, Ball[]> before = Contents();
            int uses = Shuffle.Remaining;

            Assert.IsTrue(Shuffle.TryActivate());
            Assert.AreEqual(ShuffleState.SelectingTarget, Shuffle.State);
            yield return WaitUntilDimmed();

            Assert.AreEqual(ShuffleState.SelectingTarget, Shuffle.State, "Still waiting for a pick.");
            Assert.Greater(Effect.Overlay.color.a, 0.5f, "Dimmed.");
            AssertHighlightedExactly(Eligible);
            Assert.IsEmpty(Effect.Shaking, "Nothing shakes yet.");
            foreach (BottleView view in Board.BottleViews) Assert.AreEqual(Quaternion.identity, view.transform.rotation);
            foreach (KeyValuePair<string, Ball[]> entry in before) CollectionAssert.AreEqual(entry.Value, Balls(View(entry.Key).Bottle), entry.Key);
            Assert.AreEqual(uses, Shuffle.Remaining, "Nothing used yet.");

            Tap("mixB");
            Assert.IsNull(Controller.SelectedBottle, "Normal selecting and pouring are off while picking.");
            Assert.IsFalse(Controller.CanUndo, "Undo is off.");
            Assert.IsFalse(level.Booster != null && level.Booster.CanActivate, "Other boosters are off.");
        }

        [UnityTest]
        public IEnumerator PickingOneBottle_ShufflesOnlyIt_UsesOne_ThenPlayResumes()
        {
            yield return LoadShuffleLevel();
            Dictionary<string, Ball[]> before = Contents();
            Dictionary<string, Vector3> positions = Positions();
            Dictionary<Renderer, int> sorting = SortingOrders();
            int uses = Shuffle.Remaining;

            Assert.IsTrue(Shuffle.TryActivate());
            yield return WaitUntilDimmed();
            Assert.IsTrue(Shuffle.SimulateTap(View("mixB")));
            Assert.AreEqual(ShuffleState.Shuffling, Shuffle.State);
            Assert.AreEqual(uses - 1, Shuffle.Remaining, "Exactly one use.");
            Assert.IsFalse(Shuffle.SimulateTap(View("mixA")), "A second tap can't start another shuffle.");
            Assert.IsFalse(Shuffle.SimulateTap(View("mixB")));
            Assert.AreEqual(uses - 1, Shuffle.Remaining);

            bool wobbled = false;
            for (float t = 0f; Effect.IsShaking && t < Timeout; t += Time.deltaTime)
            {
                CollectionAssert.AreEqual(new[] { "mixB" }, Effect.Shaking.Select(v => v.Bottle.Id).ToArray(), "Only the picked bottle shakes.");
                wobbled |= Quaternion.Angle(Quaternion.identity, View("mixB").transform.rotation) > 1f;
                Assert.AreEqual(Quaternion.identity, View("mixA").transform.rotation, "The other eligible bottle stays still...");
                if (Effect.Overlay.color.a > 0.5f) AssertHighlightedExactly(Eligible); // ...but bright while dimmed
                Assert.IsTrue(Controller.IsBusy, "Input locked.");
                level.SessionController.Restart();
                Assert.AreEqual(ShuffleState.Shuffling, Shuffle.State, "Restart waits for the shuffle.");
                yield return null;
            }
            Assert.IsTrue(wobbled);

            yield return WaitUntilFinished();
            AssertExactlyAtRest(positions, sorting);
            foreach (KeyValuePair<string, Ball[]> entry in before)
            {
                Ball[] now = Balls(View(entry.Key).Bottle);
                CollectionAssert.AreEquivalent(entry.Value, now, $"{entry.Key}: the same balls.");
                if (entry.Key == "mixB") CollectionAssert.AreNotEqual(entry.Value.Select(b => b.ColorId).ToArray(), now.Select(b => b.ColorId).ToArray(), "Visibly changed.");
                else CollectionAssert.AreEqual(entry.Value, now, $"{entry.Key} untouched.");
            }
            Assert.IsTrue(Session.Board.IsCovered(View("covered").Bottle), "The curtain is untouched.");
            Assert.IsTrue(level.Curtains.Curtains.Single().HidesBottle);

            Assert.IsFalse(Controller.IsBusy, "Play resumes.");
            Tap("mixA");
            yield return WaitWhileBusy();
            Assert.AreEqual(View("mixA"), Controller.SelectedBottle, "Normal selection works again.");
        }

        [UnityTest]
        public IEnumerator IneligibleTaps_AndCancelling_UseNothing_AndChangeNothing()
        {
            yield return LoadShuffleLevel();
            Dictionary<string, Ball[]> before = Contents();
            Dictionary<string, Vector3> positions = Positions();
            Dictionary<Renderer, int> sorting = SortingOrders();
            int uses = Shuffle.Remaining;

            Assert.IsTrue(Shuffle.TryActivate());
            yield return WaitUntilDimmed();
            foreach (string id in new[] { "single", "done", "empty", "covered" })
                Assert.IsFalse(Shuffle.SimulateTap(View(id)), id);
            Assert.IsFalse(Shuffle.SimulateTap(null), "Tapping nothing.");
            Assert.AreEqual(ShuffleState.SelectingTarget, Shuffle.State, "Still selecting.");
            AssertHighlightedExactly(Eligible);
            Assert.AreEqual(uses, Shuffle.Remaining);

            level.SessionController.Shuffle(); // the booster pressed again: cancel
            Assert.AreEqual(ShuffleState.Idle, Shuffle.State);
            yield return WaitUntilFinished();
            Assert.AreEqual(uses, Shuffle.Remaining, "Nothing used.");
            AssertExactlyAtRest(positions, sorting);
            foreach (KeyValuePair<string, Ball[]> entry in before) CollectionAssert.AreEqual(entry.Value, Balls(View(entry.Key).Bottle), entry.Key);
            Assert.IsFalse(Controller.IsBusy);
            Assert.IsTrue(Shuffle.CanActivate, "Can be activated again.");
        }

        [UnityTest]
        public IEnumerator Restart_DuringSelection_LeavesIt_UsingNothing()
        {
            yield return LoadShuffleLevel();
            Dictionary<string, Vector3> positions = Positions();
            Dictionary<Renderer, int> sorting = SortingOrders();
            int uses = Shuffle.Remaining;
            Assert.IsTrue(Shuffle.TryActivate());
            for (int i = 0; i < 5; i++) yield return null;

            level.SessionController.Restart();
            yield return null;
            Assert.AreEqual(ShuffleState.Idle, Shuffle.State);
            Assert.AreEqual(uses, Shuffle.Remaining);
            AssertExactlyAtRest(positions, sorting);
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null; // no stale fade
            AssertExactlyAtRest(positions, sorting);
            Assert.IsFalse(Controller.IsBusy);
        }

        [UnityTest]
        public IEnumerator NothingToChange_CantBeActivated()
        {
            yield return LoadJson("shuffle_none.json", @"{ ""schemaVersion"": 1, ""id"": ""shuffle_none"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.2, 0.7], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""red"" } ] },
                { ""id"": ""b"", ""capacity"": 4, ""position"": [0.5, 0.7], ""balls"": [ { ""color"": ""blue"" } ] },
                { ""id"": ""c"", ""capacity"": 4, ""position"": [0.8, 0.7], ""balls"": [] } ] }");
            int uses = Shuffle.Remaining;
            Assert.IsFalse(Shuffle.CanActivate);
            Assert.IsFalse(Shuffle.TryActivate());
            Assert.AreEqual(ShuffleState.Idle, Shuffle.State);
            Assert.AreEqual(uses, Shuffle.Remaining);
            Assert.IsFalse(Effect.Overlay.gameObject.activeSelf, "No misleading effect.");
            Assert.IsFalse(Controller.IsBusy);
        }

        [UnityTest]
        public IEnumerator Undo_NeverCrossesAShuffle_AndUsesRunOut()
        {
            yield return LoadShuffleLevel();
            yield return Move("single", "empty");
            Assert.IsTrue(Controller.CanUndo);
            while (Shuffle.Remaining > 0)
            {
                Assert.IsTrue(Shuffle.TryActivate());
                yield return null;
                Assert.IsTrue(Shuffle.SimulateTap(View("mixA")));
                yield return WaitUntilFinished();
                Assert.IsFalse(Controller.CanUndo, "The shuffle cleared the history.");
            }
            Assert.IsFalse(Shuffle.CanActivate);
            Assert.IsFalse(Shuffle.TryActivate());
        }

        [UnityTest]
        public IEnumerator ASelectedBall_IsPutBackFirst()
        {
            yield return LoadShuffleLevel();
            Tap("mixB");
            yield return WaitWhileBusy();
            Assume.That(Controller.SelectedBottle, Is.EqualTo(View("mixB")));
            Assert.IsTrue(Shuffle.TryActivate());
            // The ball drops back first (part of the exclusive action), then selection begins.
            for (float t = 0f; Shuffle.State != ShuffleState.SelectingTarget && t < Timeout; t += Time.deltaTime) yield return null;
            Assert.AreEqual(ShuffleState.SelectingTarget, Shuffle.State);
            Assert.IsNull(Controller.SelectedBottle);
            Assert.IsTrue(Shuffle.SimulateTap(View("mixB")));
            yield return WaitUntilFinished();
            AssertAtRest();
        }
    }
}
