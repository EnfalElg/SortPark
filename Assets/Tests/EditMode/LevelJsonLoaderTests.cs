using NUnit.Framework;

namespace BallSort.Tests
{
    // Uses Unity's JsonUtility, so these run only inside the Unity Test Runner.
    public class LevelJsonLoaderTests
    {
        private const string ValidJson = @"{
            ""schemaVersion"": 1,
            ""id"": ""json_test"",
            ""bottles"": [
                { ""id"": ""b1"", ""capacity"": 4, ""position"": [0.25, 0.3], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""blue"" } ] },
                { ""id"": ""b2"", ""type"": ""standard"", ""capacity"": 2, ""position"": [0.75, 0.3] }
            ]
        }";

        [Test]
        public void ValidJson_ParsesAllFields()
        {
            Assert.IsTrue(LevelJsonLoader.TryParse(ValidJson, out LevelData level, out string error), error);

            Assert.AreEqual(1, level.schemaVersion);
            Assert.AreEqual("json_test", level.id);
            Assert.AreEqual(2, level.bottles.Length);
            Assert.AreEqual(4, level.bottles[0].capacity);
            CollectionAssert.AreEqual(new[] { 0.25f, 0.3f }, level.bottles[0].position);
            Assert.AreEqual("blue", level.bottles[0].balls[1].color);
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.Context));
        }

        [Test]
        public void LevelsWithoutMysteryBalls_LoadUnchanged()
        {
            LevelJsonLoader.TryParse(ValidJson, out LevelData level, out _);
            Board board = BoardFactory.Create(level);

            Assert.IsFalse(level.bottles[0].balls[0].mystery, "A missing 'mystery' field means a normal ball.");
            foreach (Bottle bottle in board.Bottles)
                for (int i = 0; i < bottle.Count; i++)
                    Assert.IsFalse(bottle.GetBall(i).IsMystery);
        }

        [Test]
        public void MysteryBalls_ParseWithTheirPredeterminedColor()
        {
            const string json = @"{
                ""schemaVersion"": 1, ""id"": ""mystery_json"",
                ""bottles"": [
                    { ""id"": ""b1"", ""capacity"": 4, ""position"": [0.5, 0.3],
                      ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""red"", ""mystery"": true }, { ""color"": ""blue"" } ] }
                ]
            }";

            Assert.IsTrue(LevelJsonLoader.TryParse(json, out LevelData level, out string error), error);
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.Context));
            Ball mystery = BoardFactory.Create(level).GetBottle("b1").GetBall(1);

            Assert.IsTrue(mystery.IsMystery);
            Assert.IsTrue(mystery.IsHidden);
            Assert.AreEqual("red", mystery.ColorId);
            Assert.AreEqual(2, mystery.Id, "Ball ids stay 1..N in file order.");
        }

        [Test]
        public void ParsedLevel_BuildsBoard()
        {
            LevelJsonLoader.TryParse(ValidJson, out LevelData level, out _);
            Board board = BoardFactory.Create(level);

            Assert.AreEqual(2, board.BallCount);
            Assert.AreEqual(2, board.GetBottle("b2").Capacity);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{ \"schemaVersion\": 1, ")]
        [TestCase("not json")]
        public void InvalidJson_FailsWithMessage(string json)
        {
            Assert.IsFalse(LevelJsonLoader.TryParse(json, out _, out string error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void MissingRequiredFields_AreCaughtByValidator()
        {
            Assert.IsTrue(LevelJsonLoader.TryParse("{ \"bottles\": [ { \"position\": [0.5, 0.5] } ] }", out LevelData level, out _));
            CollectionAssert.IsNotEmpty(LevelValidator.Validate(level, TestLevels.Context));
        }
    }
}
