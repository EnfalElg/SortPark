using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// Pressure Buttons in level JSON: one position for the whole assembly, validation with clear errors, the assembly as
    /// one layout slot with its bottles at fixed offsets, backward compatibility, and the dedicated
    /// level_pressure_button_test level played to a win.
    /// </summary>
    public class PressureButtonLevelTests
    {
        private const string TestLevelPath = "Assets/TestLevels/level_pressure_button_test.json";

        private static List<string> Validate(LevelData level) => LevelValidator.Validate(level, TestLevels.Context);

        private static LevelData Pair(System.Action<PressureButtonData> edit = null)
        {
            PressureButtonData pair = TestLevels.Pressure("pair", "btn", "ctl", 0.5f, 0f, null, "blue");
            edit?.Invoke(pair);
            return TestLevels.WithPressureButtons(TestLevels.Level(TestLevels.Bottle("a", 4, 0.5f, 0.7f, "red")), pair);
        }

        private static void AssertSingleErrorContaining(LevelData level, params string[] fragments)
        {
            List<string> errors = Validate(level);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            foreach (string fragment in fragments) StringAssert.Contains(fragment, errors[0]);
        }

        [Test]
        public void Json_ParsesTheAssembly()
        {
            Assert.IsTrue(LevelJsonLoader.TryParse(@"{ ""schemaVersion"": 1, ""id"": ""p"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.5, 0.7], ""balls"": [ { ""color"": ""red"" } ] } ],
                ""pressureButtons"": [ { ""id"": ""pressure_pair_1"", ""position"": [0.5, 0.3],
                    ""button"": { ""id"": ""button_1"", ""balls"": [ { ""color"": ""blue"" } ] },
                    ""controlledBottle"": { ""id"": ""blocked_1"", ""capacity"": 4,
                                            ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""blue"" } ] } } ] }",
                out LevelData level, out string error), error);

            CollectionAssert.IsEmpty(Validate(level));
            CollectionAssert.AreEqual(new[] { 0.5f, 0.3f }, level.pressureButtons[0].position, "One position for the whole assembly.");
            Board board = BoardFactory.Create(level);
            PressureButton pair = board.PressureButtons.Single();
            Assert.AreEqual("pressure_pair_1", pair.Id);
            Assert.AreEqual("blue", pair.Button.Top.ColorId);
            Assert.AreEqual(2, pair.Controlled.Count);
            Assert.IsTrue(pair.IsPressed);
        }

        [Test]
        public void LevelsWithoutButtons_LoadUnchanged()
        {
            LevelData level = TestLevels.Sample();
            Assert.IsNull(level.pressureButtons);
            CollectionAssert.IsEmpty(Validate(level));
            CollectionAssert.IsEmpty(BoardFactory.Create(level).PressureButtons);
        }

        [Test] public void DuplicateIds_AreReported() =>
            AssertSingleErrorContaining(Pair(p => p.button.id = "a"), "duplicate bottle id");

        [Test] public void PairIdClashingWithABottle_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.id = "a"), "already used");

        [Test] public void MissingControlledBottle_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.controlledBottle = null), "controlledBottle");

        [Test] public void MissingButton_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.button = null), "\"button\"");

        [Test] public void InvalidAssemblyPosition_IsReported()
        {
            AssertSingleErrorContaining(Pair(p => p.position = new[] { 2f, 0f }), "normalized range");
            AssertSingleErrorContaining(Pair(p => p.position = null), "position must be [x, y]");
        }

        [Test] public void PositionsOnTheBottles_AreReported()
        {
            AssertSingleErrorContaining(Pair(p => p.button.position = new[] { 0.3f, 0f }), "positioned by its assembly");
            AssertSingleErrorContaining(Pair(p => p.controlledBottle.position = new[] { 0.6f, 0f }), "positioned by their assembly");
        }

        [Test] public void ControlledCapacityOtherThanTheTubes_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.controlledBottle.capacity = 3), "exactly 4 balls");

        [Test] public void ButtonCapacityOtherThanOne_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.button.capacity = 2), "exactly 1 ball");

        [Test] public void MoreThanOneBallOnAButton_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.button.balls = new[] { new BallData { color = "red" }, new BallData { color = "red" } }), "at most 1 ball");

        [Test] public void InvalidColors_AreReported()
        {
            AssertSingleErrorContaining(Pair(p => p.button.balls = new[] { new BallData { color = "pink" } }), "button.balls[0]", "pink");
            AssertSingleErrorContaining(Pair(p => p.controlledBottle.balls = new[] { new BallData { color = "pink" } }), "controlledBottle", "pink");
        }

        [Test] public void MysteryBallOnAButton_IsReported() =>
            AssertSingleErrorContaining(Pair(p => p.button.balls = new[] { new BallData { color = "red", mystery = true } }), "plain colored ball");

        [Test] public void SpecialControlledBottle_IsReported() =>
            Assert.IsTrue(Validate(Pair(p => p.controlledBottle.type = BottleTypes.ColorReader)).Any(e => e.Contains("standard bottle")));

        [Test]
        public void Layout_TheAssemblyIsOneSlot_ItsBottlesAtFixedOffsets()
        {
            var metrics = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);
            LevelData level = TestLevels.WithPressureButtons(TestLevels.Level(TestLevels.Bottle("a", 4, 0.5f, 0.8f, "red")),
                                                             TestLevels.Pressure("pair", "btn", "ctl", 0.5f, 0.1f, null, "blue"));
            Assert.Throws<System.ArgumentNullException>(() => LayoutSlot.FromLevel(level, metrics, 1f), "A footprint is required.");

            var footprint = new PressureButtonFootprint(2.9f, 4f, -0.85f, 0f, 0.87f, 0.4f);
            List<LayoutSlot> slots = LayoutSlot.FromLevel(level, metrics, 1f, null, null, footprint);
            Assert.AreEqual(2, slots.Count, "One bottle and one assembly: the two bottles are not separate slots.");
            LayoutSlot group = slots.Single(s => s.BottleId == "pair");
            Assert.AreEqual(0.5f, group.X, 1e-6f);
            Assert.AreEqual(0.1f, group.Y, 1e-6f);
            Assert.AreEqual(2.9f, group.Width, 1e-5f, "The whole assembly's width.");
            Assert.AreEqual(5f, group.Height, 1e-5f, "The whole assembly plus headroom.");
            CollectionAssert.AreEqual(new[] { "btn", "ctl" }, group.Members.Select(m => m.Id).ToArray());

            // The offsets scale with the board and nothing else: same proportions at every fitted scale.
            foreach (float height in new[] { 14f, 9f, 7f })
            {
                BoardFit fit = BoardFit.Compute(0f, 0f, 8f, height, slots, 0.1f, 0.3f, 1.25f);
                Assert.IsTrue(fit.TryGetAnchor("pair", out float px, out float py));
                Assert.IsTrue(fit.TryGetAnchor("btn", out float bx, out float by));
                Assert.IsTrue(fit.TryGetAnchor("ctl", out float cx, out float cy));
                Assert.AreEqual(px - 0.85f * fit.Scale, bx, 1e-4f, $"height {height}");
                Assert.AreEqual(py, by, 1e-4f);
                Assert.AreEqual(px + 0.87f * fit.Scale, cx, 1e-4f);
                Assert.AreEqual(py + 0.4f * fit.Scale, cy, 1e-4f);
                Assert.AreEqual(1.72f / 0.4f, (cx - bx) / (cy - by), 1e-3f, "Fixed spacing, never redistributed.");
            }
        }

        [Test]
        public void TestLevel_IsValidAgainstTheRealCatalog_AndPlaysToAWin()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(TestLevelPath);
            Assert.IsNotNull(json, $"{TestLevelPath} is missing.");
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>("Assets/Data/ColorCatalog.asset");
            Assert.IsTrue(LevelJsonLoader.TryParse(json.text, out LevelData level, out string error), error);
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, new LevelValidationContext(catalog.CreateIdSet(), TestLevels.MagazineContext.BottleTypes)));

            Board board = BoardFactory.Create(level);
            var session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
            Bottle B(string id) => board.GetBottle(id);
            Assert.IsTrue(board.IsBlockedByButton(B("blocked_1")), "Starts closed.");

            Assert.IsTrue(session.Execute(B("mix"), B("button_1")).Succeeded, "Press it.");
            Assert.IsTrue(session.Execute(B("blocked_1"), B("reds")).Succeeded, "Out of the controlled bottle.");
            Assert.IsTrue(session.Execute(B("mix"), B("blocked_1")).Succeeded, "Into it: completes it.");
            Assert.IsTrue(B("blocked_1").IsCompleted);
            Assert.AreEqual(GameSessionState.Playing, session.State, "The button still holds a ball.");
            Assert.IsTrue(session.Execute(B("button_1"), B("reds")).Succeeded, "Release it.");
            Assert.IsTrue(B("blocked_1").IsCompleted, "Still completed after the release.");
            Assert.AreEqual(GameSessionState.Won, session.State);
        }
    }
}
