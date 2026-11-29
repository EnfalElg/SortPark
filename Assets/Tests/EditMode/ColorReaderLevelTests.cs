using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// Color Readers in level JSON: parsing, validation (capacity 4 only, explicit required color from the catalog),
    /// backward compatibility, and the dedicated level_color_reader_test level.
    /// </summary>
    public class ColorReaderLevelTests
    {
        private const string TestLevelPath = "Assets/TestLevels/level_color_reader_test.json";
        private const string ColorCatalogPath = "Assets/Data/ColorCatalog.asset";

        private static List<string> Validate(LevelData level) => LevelValidator.Validate(level, TestLevels.ReaderContext);

        private static void AssertSingleErrorContaining(LevelData level, params string[] fragments)
        {
            List<string> errors = Validate(level);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            foreach (string fragment in fragments) StringAssert.Contains(fragment, errors[0]);
        }

        private static LevelData Parse(string json)
        {
            Assert.IsTrue(LevelJsonLoader.TryParse(json, out LevelData level, out string error), error);
            return level;
        }

        [Test]
        public void JsonWithoutReaders_LoadsUnchanged()
        {
            LevelData level = Parse(@"{ ""schemaVersion"": 1, ""id"": ""plain"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.2, 0.3], ""balls"": [ { ""color"": ""red"" } ] },
                { ""id"": ""b"", ""type"": ""standard"", ""capacity"": 4, ""position"": [0.8, 0.3] } ] }");

            CollectionAssert.IsEmpty(Validate(level));
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.Context), "Valid without Color Reader support too.");
            Assert.IsTrue(string.IsNullOrEmpty(level.bottles[0].requiredColor));
            CollectionAssert.IsEmpty(BoardFactory.CreateColorReaders(level));
            Assert.IsTrue(BoardFactory.CreateTransferRule(level).Evaluate(
                new Bottle("x", 4), new Bottle("y", 4)) == TransferResult.SourceEmpty, "Classic behaviour underneath.");
        }

        [Test]
        public void JsonReader_OnCapacity4_ParsesAndLoads()
        {
            LevelData level = Parse(@"{ ""schemaVersion"": 1, ""id"": ""reader"", ""bottles"": [
                { ""id"": ""r"", ""type"": ""colorReader"", ""requiredColor"": ""red"", ""capacity"": 4, ""position"": [0.0, 0.5] } ] }");

            CollectionAssert.IsEmpty(Validate(level));
            List<ColorReader> readers = BoardFactory.CreateColorReaders(level);
            Assert.AreEqual(1, readers.Count);
            Assert.AreEqual("r", readers[0].BottleId);
            Assert.AreEqual("red", readers[0].RequiredColorId);
            CollectionAssert.AreEqual(new[] { 0f, 0.5f }, level.bottles[0].position, "Positions are untouched.");
        }

        [Test]
        public void MultipleReaders_WithDifferentColors_Load()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Reader("r1", "red", 0f, 1f),
                TestLevels.Reader("r2", "blue", 0.5f, 0.5f),
                TestLevels.Reader("r3", "green", 0f, 0f),
                TestLevels.Bottle("n", 4, 1f, 0f, "red"));

            CollectionAssert.IsEmpty(Validate(level));
            CollectionAssert.AreEqual(new[] { "red", "blue", "green" },
                BoardFactory.CreateTransferRule(level).Readers.Select(r => r.RequiredColorId).ToArray());
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void Reader_OnOtherCapacities_IsRejected(int capacity)
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.ReaderWithCapacity("r", "red", capacity, 0.5f, 0.5f)),
                                        "'r'", "capacity 4", $"found {capacity}");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void Reader_WithoutRequiredColor_IsRejected(string requiredColor)
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Reader("r", requiredColor, 0.5f, 0.5f)), "needs a requiredColor");
        }

        [Test]
        public void Reader_WithUnknownRequiredColor_IsRejected()
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Reader("r", "purple", 0.5f, 0.5f)), "unknown requiredColor 'purple'");
        }

        [Test]
        public void RequiredColor_OnANormalBottle_IsRejected()
        {
            BottleData bottle = TestLevels.Bottle("n", 4, 0.5f, 0.5f);
            bottle.requiredColor = "red";

            AssertSingleErrorContaining(TestLevels.Level(bottle), "requiredColor is only valid", "colorReader");
        }

        [Test]
        public void Reader_IsNeverInferredFromCapacity()
        {
            LevelData level = TestLevels.Level(TestLevels.Bottle("n", 4, 0.5f, 0.5f));

            CollectionAssert.IsEmpty(BoardFactory.CreateColorReaders(level));
        }

        [Test]
        public void Reader_IsUnknownWhereTheGameDoesNotSupportIt()
        {
            List<string> errors = LevelValidator.Validate(TestLevels.Level(TestLevels.Reader("r", "red", 0.5f, 0.5f)), TestLevels.Context);

            Assert.IsTrue(errors.Any(e => e.Contains("unknown bottle type 'colorReader'")), string.Join("\n", errors));
        }

        // ------------------------------------------------------------ the dedicated level

        private static LevelData LoadTestLevel(out ColorCatalog catalog)
        {
            catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>(ColorCatalogPath);
            Assert.IsNotNull(catalog, ColorCatalogPath);
            return Parse(File.ReadAllText(TestLevelPath));
        }

        [Test]
        public void TestLevel_IsValid_WithTwoReadersOfDifferentColors()
        {
            LevelData level = LoadTestLevel(out ColorCatalog catalog);
            var context = new LevelValidationContext(catalog.CreateIdSet(),
                                                     new HashSet<string> { BottleTypes.Standard, BottleTypes.ColorReader });

            CollectionAssert.IsEmpty(LevelValidator.Validate(level, context));
            List<ColorReader> readers = BoardFactory.CreateColorReaders(level);
            CollectionAssert.AreEquivalent(new[] { "red", "blue" }, readers.Select(r => r.RequiredColorId));
            foreach (ColorReader reader in readers)
            {
                Assert.IsTrue(catalog.TryGet(reader.RequiredColorId, out BallColorDefinition color));
                Assert.IsNotNull(color.Sprite, $"{reader.RequiredColorId} has a ball sprite for the indicator.");
            }
        }

        [Test]
        public void TestLevel_IsSolvable_UnderTheReaderRule()
        {
            LevelData level = LoadTestLevel(out _);
            Board board = BoardFactory.Create(level);
            var session = new GameSession(board, BoardFactory.CreateTransferRule(level));

            Assert.IsFalse(session.Execute(board.GetBottle("mixed_b"), board.GetBottle("reader_red")).Succeeded, "Blue can't enter the red reader.");

            var solution = new[]
            {
                ("mixed_a", "reader_red"), ("mixed_b", "reader_blue"), ("mixed_c", "reader_blue"),
                ("mixed_a", "reader_blue"), ("mixed_b", "reader_red"), ("mixed_c", "reader_red")
            };
            foreach ((string from, string to) in solution)
                Assert.IsTrue(session.Execute(board.GetBottle(from), board.GetBottle(to)).Succeeded, $"{from} -> {to}");

            Assert.AreEqual(GameSessionState.Won, session.State);
            Assert.IsTrue(board.GetBottle("reader_red").IsCompleted);
            Assert.IsTrue(board.GetBottle("reader_blue").IsCompleted);
        }

        [Test]
        public void PourAnimationTestLevel_IsSolvable_WithSameColumnPoursBothWays()
        {
            LevelData level = Parse(File.ReadAllText("Assets/TestLevels/level_pour_animation_test.json"));
            Board board = BoardFactory.Create(level);
            var session = new GameSession(board, BoardFactory.CreateTransferRule(level));
            float X(string id) => level.bottles.First(b => b.id == id).position[0];

            Assert.AreEqual(X("up_src"), X("up_dst"), "up_src is directly below up_dst.");
            Assert.AreEqual(X("down_src"), X("down_dst"), "down_src is directly above down_dst.");

            var solution = new[] { ("up_src", "up_dst"), ("down_src", "down_dst"), ("up_src", "down_dst"), ("down_src", "up_dst") };
            int[] groupSizes = { 3, 3, 1, 1 };
            for (int i = 0; i < solution.Length; i++)
            {
                MoveResult move = session.Execute(board.GetBottle(solution[i].Item1), board.GetBottle(solution[i].Item2));
                Assert.IsTrue(move.Succeeded, $"{solution[i].Item1} -> {solution[i].Item2}");
                Assert.AreEqual(groupSizes[i], move.MovedBalls.Count);
            }
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void ExistingLevels_StayValid()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>(ColorCatalogPath);
            var context = new LevelValidationContext(catalog.CreateIdSet(), new HashSet<string> { BottleTypes.Standard, BottleTypes.ColorReader, BottleTypes.Magazine, BottleTypes.Curtain });
            foreach (string path in Directory.GetFiles("Assets/Levels", "*.json"))
            {
                LevelData level = Parse(File.ReadAllText(path));
                CollectionAssert.IsEmpty(LevelValidator.Validate(level, context), path);
                if (!path.EndsWith("level_color_reader_test.json"))
                    CollectionAssert.IsEmpty(BoardFactory.CreateColorReaders(level), $"{path} has no readers.");
            }
        }

        [Test]
        public void Palette_GivesEachReaderColorADistinctLightColor()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>(ColorCatalogPath);
            Assert.IsTrue(catalog.TryGet("red", out BallColorDefinition red));
            Assert.IsTrue(catalog.TryGet("blue", out BallColorDefinition blue));

            Assert.Greater(red.Tint.r, red.Tint.g + 0.3f, "Red reads red.");
            Assert.Greater(blue.Tint.b, blue.Tint.r + 0.3f, "Blue reads blue.");
            Assert.AreNotEqual(red.Tint, blue.Tint);
        }
    }
}
