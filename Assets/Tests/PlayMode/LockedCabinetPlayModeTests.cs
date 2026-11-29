using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// Locked Cabinets and Key Balls in the real gameplay scene, with real animation timing.
    /// level_locked_cabinet_test: keys = [blue, KEY red, red, red], blues = [blue], empty;
    /// cabinet_red (red lock) = red_1 [red, KEY blue, blue], red_2 [red]; cabinet_blue (blue lock) = blue_1 [blue].
    /// </summary>
    public class LockedCabinetPlayModeTests : PlayModeTestBase
    {
        private const string CabinetLevel = "level_locked_cabinet_test.json";
        private const string SizesLevel = "level_cabinet_sizes_preview.json";
        private const float OpenTimeout = 8f;

        private LockedCabinetsView Cabinets => level.Cabinets;

        private LockedCabinetView CabinetView(string id)
        {
            Assert.IsTrue(Cabinets.TryGetView(id, out LockedCabinetView view), id);
            return view;
        }

        private Cabinet CabinetModel(string id)
        {
            Assert.IsTrue(Session.Board.TryGetCabinet(id, out Cabinet cabinet), id);
            return cabinet;
        }

        private Ball KeyBall() => View("keys").Bottle.GetBall(1);

        private KeyBallView KeyView(Ball key) => Board.GetBallView(key).GetComponent<KeyBallView>();

        private IEnumerator WaitUntilIdle(float timeout = OpenTimeout)
        {
            float end = Time.time + timeout;
            yield return null;
            while (Controller.IsBusy && Time.time < end) yield return null;
            Assert.IsFalse(Controller.IsBusy, "The opening never finished.");
        }

        // The bottles are playable once the doors have gone; each cabinet then finishes its own break.
        private IEnumerator WaitForCabinetsToFinish()
        {
            float end = Time.time + 5f;
            while (Cabinets.Views.Values.Any(v => v.IsPlaying) && Time.time < end) yield return null;
            Assert.IsFalse(Cabinets.Views.Values.Any(v => v.IsPlaying), "A cabinet never finished breaking.");
        }

        private IEnumerator ExposeRedKey()
        {
            Tap("keys");
            yield return WaitWhileBusy();
            Tap("empty");
        }

        private void AssertLockedAndIntact(Ball key)
        {
            foreach (string id in new[] { "cabinet_red", "cabinet_blue" })
            {
                Assert.IsFalse(CabinetModel(id).IsUnlocked, $"{id} locked in the model.");
                LockedCabinetView view = CabinetView(id);
                Assert.IsTrue(view.gameObject.activeInHierarchy && view.ShowsLocked, $"{id} shown closed.");
                Assert.IsTrue(view.Door.enabled && view.Housing.enabled && view.LockRenderer.enabled, $"{id} intact.");
                Assert.AreEqual(view.DoorRestY, view.Door.transform.localPosition.y, 1e-4f, $"{id} door down.");
            }
            KeyBallView keyView = KeyView(key);
            Assert.IsTrue(keyView.gameObject.activeInHierarchy && keyView.Bubble.enabled && keyView.Key.enabled, "Key Ball intact.");
            Assert.AreEqual(1f, keyView.Bubble.color.a, 1e-4f);
            Assert.IsFalse(Cabinets.Flights.Any(f => f.IsFlying), "No key in flight.");
            Assert.AreEqual(0, Cabinets.Effects.ActivePieces, "No fragments.");
        }

        // ------------------------------------------------------------------ setup and rules

        [UnityTest]
        public IEnumerator Cabinets_HideTheirBottles_AndTheKeyBallShowsItsKey()
        {
            yield return Load(CabinetLevel);

            Assert.AreEqual(2, Cabinets.Views.Count);
            AssertLockedAndIntact(KeyBall());
            StringAssert.StartsWith("Untitled_Artwork 1", KeyView(KeyBall()).Key.sprite.name, "The red key artwork.");
            Assert.AreEqual("IMG_5731", CabinetView("cabinet_red").LockRenderer.sprite.name, "The red lock.");
            Assert.AreEqual("IMG_5729", CabinetView("cabinet_blue").LockRenderer.sprite.name, "The blue lock.");

            foreach (string id in new[] { "red_1", "red_2", "blue_1" })
            {
                BottleView bottle = View(id);
                LockedCabinetView cabinet = CabinetView(id.StartsWith("red") ? "cabinet_red" : "cabinet_blue");
                Bounds housing = cabinet.Housing.bounds;
                Assert.Greater(bottle.transform.position.x - bottle.Width * 0.5f, housing.min.x, $"{id} inside its cabinet.");
                Assert.Less(bottle.transform.position.x + bottle.Width * 0.5f, housing.max.x, $"{id} inside its cabinet.");
                Assert.Less(bottle.MouthPosition.y, cabinet.OpeningTopY, $"{id} below the top bar.");
                Assert.Greater(bottle.transform.position.y, cabinet.transform.position.y, $"{id} above the cabinet's base.");
            }
            float gap = View("red_2").transform.position.x - View("red_1").transform.position.x;
            Assert.AreEqual((View("red_1").Width + Cabinets.Layout.Rules.GapFor(2) * Board.Metrics.Scale), gap, 1e-3f, "The 2-bottle gap, scaled.");
        }

        [UnityTest]
        public IEnumerator LockedBottles_CantBeSelected_NorPouredInto()
        {
            yield return Load(CabinetLevel);

            Tap("red_1");
            Assert.IsNull(Controller.SelectedBottle, "A locked bottle is never picked up.");
            Assert.IsFalse(Controller.IsBusy);

            Tap("keys");
            yield return WaitWhileBusy();
            Tap("red_2");
            yield return WaitWhileBusy();

            Assert.AreEqual(1, View("red_2").Bottle.Count, "Nothing entered.");
            Assert.AreEqual(4, View("keys").Bottle.Count);
            Assert.AreEqual(0, Session.History.Count);
            AssertAtRest();
        }

        // ------------------------------------------------------------------ the opening

        [UnityTest]
        public IEnumerator ExposingTheKey_Bursts_FliesToItsLock_AndOpensTheCabinet()
        {
            yield return Load(CabinetLevel);
            Ball key = KeyBall();
            KeyBallView keyView = KeyView(key);
            LockedCabinetView cabinet = CabinetView("cabinet_red");
            Vector3 lockPosition = cabinet.LockPosition;

            int frame = 0, landedFrame = -1, burstFrame = -1;
            Controller.TransferCompleted += (s, d) => { if (landedFrame < 0) landedFrame = frame; };
            yield return ExposeRedKey();

            Assert.IsTrue(Session.Board.IsConsumed(key.Id), "Consumed by the move itself.");
            Assert.IsTrue(CabinetModel("cabinet_red").IsUnlocked);
            Assert.IsFalse(CabinetModel("cabinet_blue").IsUnlocked, "Only its own cabinet.");

            var path = new List<Vector3>();
            float flightStart = -1f, flightEnd = -1f, doorHighest = float.MinValue;
            bool busyWhileFlying = true;
            float end = Time.time + OpenTimeout;
            while ((Controller.IsBusy || Cabinets.IsPlaying) && Time.time < end)
            {
                frame++;
                if (burstFrame < 0 && keyView.IsBursting) burstFrame = frame;
                KeyFlight flight = Cabinets.Flights.FirstOrDefault(f => f.IsFlying);
                if (flight != null)
                {
                    if (flightStart < 0f) flightStart = Time.time;
                    flightEnd = Time.time;
                    path.Add(flight.transform.position);
                    Assert.AreEqual(lockPosition.x, flight.Target.x, 1e-4f, "Flies to its own cabinet's lock.");
                    Assert.AreEqual(lockPosition.y, flight.Target.y, 1e-4f);
                    busyWhileFlying &= Controller.IsBusy;
                }
                if (cabinet.Door.enabled) doorHighest = Mathf.Max(doorHighest, cabinet.Door.transform.localPosition.y);
                yield return null;
            }

            Assert.Greater(landedFrame, 0);
            Assert.GreaterOrEqual(burstFrame, landedFrame, "The bubble waits for the transfer to land.");
            Assert.Greater(path.Count, 20, "A visible flight, not a teleport.");
            Assert.Greater(flightEnd - flightStart, 0.6f, "The flight takes its time.");
            Assert.IsTrue(busyWhileFlying, "Input stays locked while the key flies.");
            Assert.Less(Vector3.Distance(path[path.Count - 1], lockPosition), cabinet.LockHeight * 0.5f, "Ends in the lock.");
            Assert.IsTrue(Session.CanSelect(View("red_1").Bottle), "Its bottles are playable as soon as the door has gone.");
            yield return WaitForCabinetsToFinish();

            // Curved: some point of the path is well off the straight line from start to lock.
            Vector3 from = path[0], chord = lockPosition - from;
            float deviation = path.Max(p => Vector3.Cross(chord.normalized, p - from).magnitude);
            Assert.Greater(deviation, Board.Metrics.BallDiameter * 0.5f, "A curved path.");

            Assert.AreEqual(cabinet.DoorOpenY, doorHighest, 0.02f * Board.Metrics.Scale, "The door rose all the way into the housing.");
            Assert.IsFalse(cabinet.gameObject.activeSelf, "The cabinet is gone.");
            Assert.IsFalse(keyView.gameObject.activeSelf, "The Key Ball is gone.");
            Assert.IsFalse(Controller.IsBusy);
            Assert.IsTrue(Session.CanSelect(View("red_1").Bottle), "Its bottles are playable.");
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Fragments_AllDisappear_AfterTheOpening()
        {
            yield return Load(CabinetLevel);
            yield return ExposeRedKey();
            yield return WaitUntilIdle();
            yield return new WaitForSeconds(0.15f); // the housing breaks just after the door has gone

            Assert.IsTrue(Cabinets.Effects.IsPlaying, "Fragments still falling while the bottles are already playable.");
            Assert.Greater(Cabinets.Effects.ActivePieces, 6);
            float end = Time.time + 4f;
            while (Cabinets.Effects.IsPlaying && Time.time < end) yield return null;

            Assert.AreEqual(0, Cabinets.Effects.ActivePieces);
            Assert.IsFalse(Cabinets.Effects.GetComponentsInChildren<SpriteRenderer>(false).Any(), "No fragment left visible.");
            Assert.IsFalse(Cabinets.Flights.Any(f => f.gameObject.activeSelf), "No key left behind.");
        }

        [UnityTest]
        public IEnumerator Undo_KeepsTheCabinetOpen_AndTheKeyConsumed()
        {
            yield return Load(CabinetLevel);
            Ball key = KeyBall();
            yield return ExposeRedKey();
            yield return WaitUntilIdle();

            Assert.IsTrue(Controller.TryUndo());
            yield return WaitWhileBusy();
            yield return WaitForCabinetsToFinish();

            Assert.IsTrue(CabinetModel("cabinet_red").IsUnlocked, "Not relocked.");
            Assert.IsTrue(Session.Board.IsConsumed(key.Id), "Not restored.");
            Assert.IsFalse(CabinetView("cabinet_red").gameObject.activeSelf, "No door, no lock.");
            Assert.IsFalse(KeyView(key).gameObject.activeSelf);
            Assert.AreEqual(3, View("keys").Bottle.Count, "The reds are back, where the key was.");
            Assert.AreEqual(0, View("empty").Bottle.Count);
            Assert.IsTrue(Session.CanSelect(View("red_1").Bottle), "Still playable.");
            AssertAtRest();
        }

        public enum Phase { Burst, Flight, Door, Fragments }

        [UnityTest]
        public IEnumerator Restart_DuringTheOpening_RestoresTheLockedLevel([Values] Phase phase)
        {
            yield return Load(CabinetLevel);
            Ball key = KeyBall();
            LockedCabinetView cabinet = CabinetView("cabinet_red");
            yield return ExposeRedKey();

            bool Reached()
            {
                switch (phase)
                {
                    case Phase.Burst: return KeyView(key).IsBursting;
                    case Phase.Flight: return Cabinets.Flights.Any(f => f.IsFlying);
                    case Phase.Door: return cabinet.Door.enabled && cabinet.Door.transform.localPosition.y > cabinet.DoorRestY + 0.05f;
                    default: return !cabinet.Housing.enabled || (Cabinets.Effects.ActivePieces > 4 && !cabinet.Door.enabled);
                }
            }
            float end = Time.time + OpenTimeout;
            while (!Reached() && Time.time < end) yield return null;
            Assert.IsTrue(Reached(), $"Reached the {phase}.");

            Object.FindFirstObjectByType<GameSessionController>().Restart();

            AssertLockedAndIntact(key);
            Assert.AreSame(key, View("keys").Bottle.GetBall(1), "The key is back in its slot.");
            for (end = Time.time + 3f; Time.time < end;)
            {
                yield return null;
                Assert.IsTrue(cabinet.ShowsLocked && cabinet.Door.enabled, "No stale callback reopens it.");
                Assert.IsFalse(Controller.IsBusy);
            }
            AssertLockedAndIntact(key);
            AssertAtRest();

            yield return ExposeRedKey();
            yield return WaitUntilIdle();
            yield return WaitForCabinetsToFinish();
            Assert.IsFalse(cabinet.gameObject.activeSelf, "Opens again after the restart.");
        }

        [UnityTest]
        public IEnumerator FullPlaythrough_OpensBothCabinets_AndWins()
        {
            yield return Load(CabinetLevel);

            yield return ExposeRedKey();
            yield return WaitUntilIdle();
            yield return Move("blues", "keys");
            Tap("red_1");
            yield return WaitWhileBusy();
            Tap("keys");                      // exposes the blue key inside the red cabinet
            yield return WaitUntilIdle();
            yield return WaitForCabinetsToFinish();
            Assert.IsTrue(CabinetModel("cabinet_blue").IsUnlocked);
            Assert.IsFalse(CabinetView("cabinet_blue").gameObject.activeSelf);
            yield return Move("red_1", "empty");
            yield return Move("red_2", "empty");
            yield return Move("blue_1", "keys");

            Assert.AreEqual(GameSessionState.Won, Session.State);
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator SizesPreview_ShowsAllFiveSizes_AndOneMoveOpensThemAll()
        {
            yield return Load(SizesLevel);

            var views = Enumerable.Range(1, 5).Select(n => CabinetView($"cabinet_{n}")).ToArray();
            for (int n = 1; n < 5; n++)
            {
                Assert.Greater(views[n].Size.x, views[n - 1].Size.x, "Wider for more bottles.");
                Assert.AreEqual(views[0].Size.y, views[n].Size.y, 1e-4f, "Same height (the artwork never stretches vertically).");
            }

            Tap("keys");
            yield return WaitWhileBusy();
            Tap("receiver");
            yield return WaitUntilIdle(20f);
            yield return WaitForCabinetsToFinish();

            Assert.IsTrue(Session.Board.Cabinets.All(c => c.IsUnlocked));
            Assert.IsTrue(views.All(v => !v.gameObject.activeSelf), "Every cabinet opened, one after another.");
            Assert.IsTrue(View("keys").Bottle.IsEmpty);
        }

        [UnityTest]
        public IEnumerator ExtraBottle_KeepsEachCabinetsBottlesInsideIt()
        {
            yield return Load(CabinetLevel);
            Assume.That(level.Booster != null && level.Booster.CanActivate, "Needs room for an extra bottle.");

            LockedCabinetView cabinet = CabinetView("cabinet_red");
            float before = View("red_1").transform.position.x - cabinet.transform.position.x;
            Assert.IsTrue(level.Booster.TryActivate());
            yield return WaitUntilIdle();

            Assert.AreEqual(before, View("red_1").transform.position.x - cabinet.transform.position.x, 1e-3f, "The group moved as one.");
            Bounds housing = cabinet.Housing.bounds;
            foreach (string id in new[] { "red_1", "red_2" })
                Assert.IsTrue(housing.min.x < View(id).transform.position.x && View(id).transform.position.x < housing.max.x, id);
            AssertAtRest();
        }
    }
}
