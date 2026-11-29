using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The board filling the screen (one uniform zoom, room kept for one Extra Bottle), the normal booster at a fixed
    /// scale, and Continue after a loss (uses the room, or shrinks the board just enough), with the game state kept.
    /// </summary>
    public class BoardFillAndContinuePlayModeTests
    {
        private const float Timeout = 8f;
        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;

        private LevelBootstrapper Level => Object.FindFirstObjectByType<LevelBootstrapper>();
        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();
        private ExtraBottleBooster Booster => Level.Booster;
        private PlayerEconomy Economy => BallSort.Economy.Current;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests();
            DeveloperLevelOverride.Clear();
#if UNITY_EDITOR
            shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
#endif
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            float t = 0f;
            while (SceneTransition.IsBusy && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
            LevelFlow.LoadScenes = true;
        }

        // ------------------------------------------------------------ levels

        private static string Bottle(string id, int capacity, float x, float y, params string[] colors) =>
            "{\"id\":\"" + id + "\",\"capacity\":" + capacity + ",\"position\":[" + F(x) + "," + F(y) + "],\"balls\":[" +
            string.Join(",", colors.Select(c => c.StartsWith("{") ? c : "{\"color\":\"" + c + "\"}")) + "]}";

        private static string F(float v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static string LevelJson(int id, IEnumerable<string> bottles, string extra = "") =>
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"bottles\":[" + string.Join(",", bottles) + "]" + extra + "}";

        // A small cluster in the middle (like a level that looks too small): a -> c then leaves no move.
        private static string SmallStuck(int id) => LevelJson(id, new[]
        {
            Bottle("a", 2, 0.4f, 0.5f, "red", "blue"),
            Bottle("b", 2, 0.5f, 0.5f, "green"),
            Bottle("c", 1, 0.6f, 0.5f)
        });

        // One full-width row of 11 bottles at the spacing limit: no room for another bottle at this scale.
        // a -> c leaves no move (the fillers are full with blue on top; a shows red, b green, c is full).
        private static IEnumerable<string> DenseStuckRow(string fillerBottom = "red", int fillers = 8)
        {
            yield return Bottle("a", 2, 0f, 0.6f, "red", "blue");
            yield return Bottle("b", 2, 0.1f, 0.6f, "green");
            yield return Bottle("c", 1, 0.2f, 0.6f);
            for (int i = 0; i < fillers; i++)
                yield return Bottle("f" + i, 2, 0.3f + 0.1f * i, 0.6f, i == 0 ? fillerBottom : "red", "blue");
        }

        // A sparse level to fill: three bottles in the middle, two stacked right under them (so the rows are separated
        // vertically and the booster's re-spaced bottom row still fits).
        private static string Sparse(int id) => LevelJson(id, new[]
        {
            Bottle("a", 4, 0.35f, 0.75f, "red", "blue"),
            Bottle("b", 4, 0.5f, 0.75f, "blue", "red"),
            Bottle("c", 4, 0.65f, 0.75f),
            Bottle("d", 4, 0.35f, 0.25f, "green"),
            Bottle("e", 4, 0.5f, 0.25f, "green")
        });

        private IEnumerator LoadGame(int number, string json)
        {
            var entries = shipped.Catalog.Entries.Where(e => e.number != number)
                .Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = number, json = new TextAsset(json) { name = "test_" + number } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));
            new LevelProgress(store).SetCurrentLevel(number);
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && (Flow.IsReady || Flow.LevelMissing), "the level entrance");
            Assert.IsFalse(Flow.LevelMissing, "The test level is valid.");
            Assert.IsNotNull(Booster);
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string what, float timeout = Timeout)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        private IEnumerator Idle()
        {
            yield return null;
            yield return WaitUntil(() => !Level.Controller.IsBusy && !Booster.IsAnimating && Level.Session.IsPresentationIdle, "the board to rest");
        }

        private void Tap(string id) => Level.Controller.SimulateTap(Level.BoardView.GetBottleView(id));

        private IEnumerator Lose()
        {
            Tap("a");
            yield return Idle();
            Tap("c");
            yield return WaitUntil(() => Level.Session.State == GameSessionState.NoAvailableMoves && Level.Session.IsPresentationIdle, "the loss");
            yield return null;
        }

        // ------------------------------------------------------------ checks

        private LayoutBounds Area => Level.Layout.GetGameplayBounds(Level.FitCamera);

        // Every bottle's footprint (body + headroom) at the current scale: inside the area and clear of the others.
        private void AssertBoardFitsWithoutOverlap(string when)
        {
            float scale = Level.BoardView.Metrics.Scale;
            float headroom = Level.Layout.BottleHeadroom * scale;
            var boxes = new List<(string id, Rect rect)>();
            foreach (BottleView view in Level.BoardView.BottleViews)
            {
                Vector3 p = view.transform.position;
                var rect = new Rect(p.x - view.Width / 2f, p.y, view.Width, view.MouthHeight);
                boxes.Add((view.Bottle.Id, rect));
                var withHeadroom = new LayoutBounds(rect.xMin, rect.yMin, rect.xMax, rect.yMax + headroom);
                Assert.IsTrue(withHeadroom.IsInside(Area) || IsInCabinet(view), $"{when}: '{view.Bottle.Id}' stays on screen.");
            }
            for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++)
            {
                Rect a = boxes[i].rect, b = boxes[j].rect;
                bool overlap = a.xMin < b.xMax - 1e-3f && b.xMin < a.xMax - 1e-3f && a.yMin < b.yMax - 1e-3f && b.yMin < a.yMax - 1e-3f;
                Assert.IsFalse(overlap, $"{when}: '{boxes[i].id}' overlaps '{boxes[j].id}'.");
            }
        }

        private bool IsInCabinet(BottleView view) => Level.Session.Board.Cabinets.Any(c => c.BottleIds.Contains(view.Bottle.Id));

        private Dictionary<string, string> BallState() =>
            Level.Session.Board.Bottles.ToDictionary(b => b.Id,
                b => string.Join(",", Enumerable.Range(0, b.Count).Select(i => b.GetBall(i).ColorId + "#" + b.GetBall(i).GetHashCode())));

        private void AssertBallsSitInTheirSlots(string when)
        {
            foreach (BottleView view in Level.BoardView.BottleViews)
                for (int i = 0; i < view.Bottle.Count; i++)
                {
                    BallView ball = Level.BoardView.GetBallView(view.Bottle.GetBall(i));
                    Assert.Less(Vector3.Distance(view.GetSlotPosition(i), ball.transform.position), 1e-3f, $"{when}: ball {i} of '{view.Bottle.Id}' is in its slot.");
                    Assert.AreEqual(Level.BoardView.Metrics.BallDiameter * 0.5f, ball.Radius, 1e-4f, $"{when}: ball size follows the scale.");
                }
        }

        // ------------------------------------------------------------ filling

        [UnityTest]
        public IEnumerator Level_FillsTheScreen_AsOnePiece_KeepingRoomForOneExtraBottle()
        {
            yield return LoadGame(31, Sparse(31));
            BoardFrame frame = Booster.Frame;
            Assert.Greater(frame.Zoom, 1f, "A sparse level is magnified.");
            Assert.AreEqual(Booster.CurrentScale, Level.BoardView.Metrics.Scale, 1e-5f);

            // Rigid: every bottle sits exactly where the solved layout magnified by the frame puts it.
            IReadOnlyList<LayoutSlot> slots = Booster.Slots;
            float baseScale = Booster.CurrentScale / frame.Zoom;
            Dictionary<string, (float x, float y)> expected = Level.Layout.AnchorsInFrame(Level.FitCamera, slots, baseScale, frame);
            foreach (BottleView view in Level.BoardView.BottleViews)
            {
                (float x, float y) = expected[view.Bottle.Id];
                Assert.Less(Vector2.Distance(new Vector2(x, y), view.transform.position), 1e-3f, $"'{view.Bottle.Id}' keeps its relative place.");
            }
            AssertBoardFitsWithoutOverlap("filled");

            // The reserved insertion fits exactly at this scale, and the board can't be any larger.
            IReadOnlyList<LayoutSlot> reserved = ExtraBottleBooster.PlanReservation(slots, Level.Layout,
                AssetLoad<ExtraBottleSettings>(), Level.FitCamera, baseScale);
            Assert.IsNotNull(reserved);
            Assert.IsTrue(Level.Layout.FitsInFrame(Level.FitCamera, reserved, baseScale, frame), "One Extra Bottle is reserved.");
            LayoutBounds content = frame.Apply(Level.Layout.BaseBounds(Level.FitCamera, slots, baseScale)
                .Union(Level.Layout.BaseBounds(Level.FitCamera, reserved, baseScale)));
            bool maxed = Mathf.Abs(content.Width - Area.Width) < 1e-2f || Mathf.Abs(content.Height - Area.Height) < 1e-2f ||
                         Booster.CurrentScale >= 1.25f - 1e-3f;
            Assert.IsTrue(maxed, "As large as the area (or the max scale) allows.");
            Assert.AreEqual(Area.CenterX, content.CenterX, 1e-2f, "Centred horizontally.");
        }

        private static T AssetLoad<T>() where T : Object
        {
#if UNITY_EDITOR
            string guid = UnityEditor.AssetDatabase.FindAssets("t:" + typeof(T).Name).First();
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
#else
            return null;
#endif
        }

        // ------------------------------------------------------------ normal booster

        [UnityTest]
        public IEnumerator NormalBooster_UsesTheReservedRoom_AndNeverChangesTheScale()
        {
            yield return LoadGame(32, Sparse(32));
            float scale = Booster.CurrentScale;
            int bottles = Level.BoardView.BottleViews.Count;
            Assert.IsTrue(Booster.CanActivate, "(A) the reserved room is available.");
            Assert.IsTrue(Booster.TryActivate());
            yield return Idle();
            Assert.AreEqual(scale, Booster.CurrentScale, 1e-6f, "Scale kept.");
            Assert.AreEqual(scale, Level.BoardView.Metrics.Scale, 1e-6f);
            Assert.AreEqual(bottles + 1, Level.BoardView.BottleViews.Count);
            AssertBoardFitsWithoutOverlap("after the booster");

            // (B) More only while another bottle fits at this same scale.
            for (int i = 0; i < 6 && Booster.CanActivate; i++)
            {
                Assert.IsTrue(Booster.TryActivate());
                yield return Idle();
                Assert.AreEqual(scale, Booster.CurrentScale, 1e-6f, "Still the same scale.");
                AssertBoardFitsWithoutOverlap($"after booster {i + 2}");
            }
            Assert.IsFalse(Booster.CanContinueAfterLoss, "Continue is for a lost board only.");
        }

        // ------------------------------------------------------------ continue

        [UnityTest]
        public IEnumerator Continue_WithRoom_KeepsTheScale_AndResumesTheSameAttempt()
        {
            yield return LoadGame(33, SmallStuck(33));
            float scale = Booster.CurrentScale;
            yield return Lose();
            Dictionary<string, string> before = BallState();
            int history = Level.Session.History.Count;
            Assert.AreEqual(5, Economy.Lives, "Losing alone costs nothing yet.");

            Assert.IsTrue(Level.SessionController.ContinueAfterLossWithExtraBottle(), "(D) uses the reserved room.");
            Assert.IsFalse(Level.SessionController.ContinueAfterLossWithExtraBottle(), "(F) a repeated tap does nothing.");
            yield return Idle();
            Assert.AreEqual(scale, Booster.CurrentScale, 1e-6f, "No resize needed.");
            Assert.AreEqual(4, Level.BoardView.BottleViews.Count, "Exactly one bottle.");
            Assert.AreEqual(GameSessionState.Playing, Level.Session.State, "Playing again.");
            foreach (KeyValuePair<string, string> bottle in before)
                Assert.AreEqual(bottle.Value, BallState()[bottle.Key], $"'{bottle.Key}' kept its balls.");
            Assert.AreEqual(history, Level.Session.History.Count, "Undo history kept.");
            Assert.AreEqual(5, Economy.Lives, "Continuing costs no life.");
            Assert.AreEqual(33, new LevelProgress(store).CurrentLevel, "No progression.");

            Level.SessionController.Restart(); // right after continuing: an ordinary restart
            yield return null;
            Assert.AreEqual(5, Economy.Lives, "A restart after Continue is not charged as a loss.");
        }

        [UnityTest]
        public IEnumerator Continue_WithoutRoom_ShrinksTheBoardJustEnough_KeepingTheWholeState()
        {
            yield return LoadGame(34, LevelJson(34, DenseStuckRow()));
            float scale = Booster.CurrentScale;
            int bottles = Level.BoardView.BottleViews.Count;
            Assert.IsFalse(Booster.CanActivate, "The full row leaves no room at this scale.");
            yield return Lose();
            Assert.IsFalse(Booster.CanActivate, "(C) no room for the normal booster.");
            Dictionary<string, string> before = BallState();
            int history = Level.Session.History.Count;
            Vector3 aToB = Level.BoardView.GetBottleView("b").transform.position - Level.BoardView.GetBottleView("a").transform.position;

            Assert.IsTrue(Level.SessionController.CanContinueAfterLoss);
            Assert.IsTrue(Level.SessionController.ContinueAfterLossWithExtraBottle());
            Assert.IsFalse(Level.SessionController.ContinueAfterLossWithExtraBottle(), "(F) no second bottle, no second animation.");
            Assert.IsFalse(Level.Controller.IsReadyForExclusive, "Input is locked while the board resizes.");
            yield return Idle();

            float shrunk = Booster.CurrentScale;
            Assert.Less(shrunk, scale, "The board shrank...");
            Assert.AreEqual(shrunk, Level.BoardView.Metrics.Scale, 1e-6f, "...and every view follows the new scale.");
            Assert.AreEqual(bottles + 1, Level.BoardView.BottleViews.Count, "Exactly one bottle added.");
            AssertBoardFitsWithoutOverlap("after Continue");
            AssertBallsSitInTheirSlots("after Continue");
            Vector3 aToBNow = Level.BoardView.GetBottleView("b").transform.position - Level.BoardView.GetBottleView("a").transform.position;
            Assert.AreEqual(aToB.x / scale, aToBNow.x / shrunk, 1e-3f, "Neighbours keep their spacing relative to their size.");

            // Just enough: the grown row now spans the whole width.
            float left = Level.BoardView.BottleViews.Min(v => v.transform.position.x - v.Width / 2f);
            float right = Level.BoardView.BottleViews.Max(v => v.transform.position.x + v.Width / 2f);
            Assert.AreEqual(Area.Width, right - left, Area.Width * 0.01f, "The smallest shrink that makes room.");

            foreach (KeyValuePair<string, string> bottle in before)
                Assert.AreEqual(bottle.Value, BallState()[bottle.Key], $"'{bottle.Key}' kept its balls, colours and order.");
            Assert.AreEqual(history, Level.Session.History.Count, "Undo history kept.");
            Assert.AreEqual(GameSessionState.Playing, Level.Session.State);
            Assert.AreEqual(5, Economy.Lives);

            // Gameplay resumes: a move into the new bottle works, and undo still works across the resize.
            Tap("a");
            yield return Idle();
            Tap(Level.Session.AddedBottles[0].Id);
            yield return Idle();
            Assert.AreEqual(history + 1, Level.Session.History.Count, "Moves work after Continue.");
            Assert.IsTrue(Level.Controller.TryUndo());
            yield return Idle();
            Assert.AreEqual(before["a"], BallState()["a"], "Undo works after the resize.");
            AssertBallsSitInTheirSlots("after undo");

            // Restart returns to the level's own scale and layout.
            Level.SessionController.Restart();
            yield return null;
            Assert.AreEqual(scale, Booster.CurrentScale, 1e-6f);
            Assert.AreEqual(scale, Level.BoardView.Metrics.Scale, 1e-6f);
            Assert.AreEqual(bottles, Level.BoardView.BottleViews.Count);
        }

        [UnityTest]
        public IEnumerator Continue_KeepsBlockersAligned_WhenTheBoardShrinks()
        {
            string key = "{\"type\":\"keyBall\",\"keyVariant\":\"red\",\"targetCabinetId\":\"cab\"}";
            // The cabinet is the last element of the full row, so it moves and shrinks with it.
            string cabinet = ",\"cabinets\":[{\"id\":\"cab\",\"lockVariant\":\"red\",\"position\":[1.0,0.6]," +
                             "\"bottles\":[{\"id\":\"k1\",\"capacity\":4,\"balls\":[{\"color\":\"green\"},{\"color\":\"green\"}]}]}]";
            yield return LoadGame(35, LevelJson(35, DenseStuckRow(key, fillers: 7), cabinet));
            Assert.IsTrue(Level.Cabinets.TryGetView("cab", out LockedCabinetView cab));
            BottleView anchor = Level.BoardView.GetBottleView("k1");
            float scale = Booster.CurrentScale;
            Vector3 offset = cab.transform.position - anchor.transform.position;
            Vector3 cabScale = cab.transform.lossyScale;

            yield return Lose();
            Assert.IsTrue(Level.SessionController.ContinueAfterLossWithExtraBottle());
            yield return Idle();
            float ratio = Booster.CurrentScale / scale;
            Assert.Less(ratio, 1f);
            Assert.AreSame(anchor.transform, cab.transform.parent, "The cabinet stays on its bottle.");
            Assert.Less(Vector3.Distance(offset * ratio, cab.transform.position - anchor.transform.position), 1e-3f, "...at the scaled offset.");
            Assert.AreEqual(Vector3.one, cab.transform.localScale, "No leftover animation scale.");
            Assert.AreEqual(Vector3.one, anchor.transform.localScale);
            Assert.IsFalse(Level.Session.Board.Cabinets[0].IsUnlocked, "Still locked: blocker state untouched.");
            AssertBoardFitsWithoutOverlap("with a cabinet");
            AssertBallsSitInTheirSlots("with a cabinet");
        }

        [UnityTest]
        public IEnumerator Continue_IsRefused_WhenTheLevelIsNotLost()
        {
            yield return LoadGame(36, SmallStuck(36));
            int bottles = Level.BoardView.BottleViews.Count;
            float scale = Booster.CurrentScale;
            Assert.IsFalse(Level.SessionController.CanContinueAfterLoss);
            Assert.IsFalse(Level.SessionController.ContinueAfterLossWithExtraBottle(), "Not lost: nothing happens.");
            yield return null;
            Assert.AreEqual(bottles, Level.BoardView.BottleViews.Count);
            Assert.AreEqual(scale, Booster.CurrentScale);
            Assert.AreEqual(GameSessionState.Playing, Level.Session.State);
        }
    }
}
