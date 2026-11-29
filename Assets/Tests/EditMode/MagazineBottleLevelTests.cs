using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// Magazine Bottles in level JSON: parsing, validation with clear errors, backward compatibility, the layout
    /// footprint, and the dedicated level_magazine_bottle_test level played to a win.
    /// </summary>
    public class MagazineBottleLevelTests
    {
        private const string TestLevelPath = "Assets/TestLevels/level_magazine_bottle_test.json";
        private const string ColorCatalogPath = "Assets/Data/ColorCatalog.asset";

        private static List<string> Validate(LevelData level) => LevelValidator.Validate(level, TestLevels.MagazineContext);

        private static LevelData Parse(string json)
        {
            Assert.IsTrue(LevelJsonLoader.TryParse(json, out LevelData level, out string error), error);
            return level;
        }

        private static void AssertSingleErrorContaining(LevelData level, params string[] fragments)
        {
            List<string> errors = Validate(level);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            foreach (string fragment in fragments) StringAssert.Contains(fragment, errors[0]);
        }

        [Test]
        public void Json_ParsesVisibleBallAndReserveInOrder_WithoutCapacity()
        {
            LevelData level = Parse(@"{ ""schemaVersion"": 1, ""id"": ""m"", ""bottles"": [
                { ""id"": ""magazine_1"", ""type"": ""magazineBottle"", ""position"": [0.3, 0.6],
                  ""visibleBall"": ""red"", ""reserveBalls"": [""blue"", ""red"", ""blue""] },
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.8, 0.3] } ] }");

            CollectionAssert.IsEmpty(Validate(level));
            Board board = BoardFactory.Create(level);
            Magazine magazine = board.GetBottle("magazine_1").Magazine;
            Assert.IsNotNull(magazine);
            Assert.AreEqual("red", magazine.VisibleBall.ColorId);
            Assert.AreEqual(3, magazine.ReserveCount);
            CollectionAssert.AreEqual(new[] { "blue", "red", "blue" }, Enumerable.Range(0, 3).Select(i => magazine.GetReserveBall(i).ColorId).ToArray());
        }

        [Test]
        public void Json_WithoutMagazines_LoadsUnchanged()
        {
            LevelData level = Parse(@"{ ""schemaVersion"": 1, ""id"": ""plain"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.2, 0.3], ""balls"": [ { ""color"": ""red"" } ] } ] }");

            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.Context), "Valid without magazine support.");
            Assert.IsTrue(string.IsNullOrEmpty(level.bottles[0].visibleBall));
            Assert.IsFalse(BoardFactory.Create(level).GetBottle("a").IsMagazine);
        }

        [Test]
        public void EmptyReserve_IsValid_TheLastBallIsShownFromTheStart()
        {
            CollectionAssert.IsEmpty(Validate(TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, "red"))));
        }

        [Test]
        public void MissingVisibleBall_IsReported()
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, null, "red")), "needs a visibleBall");
        }

        [Test]
        public void UnknownColors_AreReportedWithTheirPlace()
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, "purple")), "visibleBall", "purple");
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, "red", "blue", "pink")), "reserveBalls[1]", "pink");
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, "red", "")), "reserveBalls[0]", "color is required");
        }

        [Test]
        public void HandWrittenCapacity_OrBalls_AreRejected()
        {
            BottleData withCapacity = TestLevels.Magazine("m", 0.5f, 0f, "red", "blue");
            withCapacity.capacity = 2;
            AssertSingleErrorContaining(TestLevels.Level(withCapacity), "capacity follows from its balls");

            BottleData visibleCapacity = TestLevels.Magazine("m", 0.5f, 0f, "red", "blue");
            visibleCapacity.capacity = 1;
            CollectionAssert.IsEmpty(Validate(TestLevels.Level(visibleCapacity)), "1 (the visible tube) is accepted.");

            BottleData withBalls = TestLevels.Magazine("m", 0.5f, 0f, "red");
            withBalls.balls = new[] { new BallData { color = "red" } };
            AssertSingleErrorContaining(TestLevels.Level(withBalls), "has no \"balls\"");
        }

        [Test]
        public void MagazineFields_OnOtherBottles_AreRejected()
        {
            BottleData bottle = TestLevels.Bottle("a", 4, 0.5f, 0.3f);
            bottle.visibleBall = "red";
            AssertSingleErrorContaining(TestLevels.Level(bottle), "only valid on \"type\": \"magazineBottle\"");
        }

        [Test]
        public void TooLongReserve_IsRejected()
        {
            string[] reserve = Enumerable.Repeat("red", LevelValidator.MaxCapacity).ToArray();
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, "red", reserve)), "at most");
        }

        [Test]
        public void Layout_UsesTheWholeMagazineFootprint()
        {
            LevelData level = TestLevels.Level(TestLevels.Magazine("m", 0.5f, 0f, "red"), TestLevels.Bottle("a", 4, 0.1f, 0f));
            var metrics = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);

            Assert.Throws<System.ArgumentNullException>(() => LayoutSlot.FromLevel(level, metrics, 1f), "A footprint is required.");
            List<LayoutSlot> slots = LayoutSlot.FromLevel(level, metrics, 1f, null, new MagazineFootprint(2.3f, 3.3f));

            Assert.AreEqual(2.3f, slots[0].Width, 1e-5f);
            Assert.AreEqual(4.3f, slots[0].Height, 1e-5f, "Footprint plus headroom.");
            Assert.AreEqual(1.166f, slots[1].Width, 1e-5f, "Ordinary bottles are unchanged.");
        }

        [Test]
        public void TestLevel_IsValidAgainstTheRealCatalog_AndPlaysToAWin()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(TestLevelPath);
            Assert.IsNotNull(json, $"{TestLevelPath} is missing.");
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>(ColorCatalogPath);
            LevelData level = Parse(json.text);
            var context = new LevelValidationContext(catalog.CreateIdSet(), TestLevels.MagazineContext.BottleTypes);
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, context));

            Board board = BoardFactory.Create(level);
            var session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
            Magazine magazine = board.GetBottle("magazine").Magazine;
            Assert.AreEqual(4, magazine.ReserveCount);
            Assert.AreEqual("red", magazine.GetReserveBall(0).ColorId, "The next ball repeats the visible color.");

            string[] plan = { "red_jar", "red_jar", "blue_jar", "red_jar", "blue_jar" };
            for (int i = 0; i < plan.Length; i++)
            {
                Assert.AreEqual(GameSessionState.Playing, session.State);
                if (i == plan.Length - 1) Assert.AreEqual(0, magazine.ReserveCount, "Counter 0 with the final ball still to play.");
                Assert.IsTrue(session.Execute(board.GetBottle("magazine"), board.GetBottle(plan[i])).Succeeded, $"Move {i}");
            }
            Assert.IsTrue(magazine.IsExhausted);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void ExistingLevels_StillValidate()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>(ColorCatalogPath);
            var context = new LevelValidationContext(catalog.CreateIdSet(), TestLevels.MagazineContext.BottleTypes);
            foreach (string path in Directory.GetFiles("Assets/Levels", "*.json"))
            {
                Assert.IsTrue(LevelJsonLoader.TryParse(File.ReadAllText(path), out LevelData level, out string error), $"{path}: {error}");
                CollectionAssert.IsEmpty(LevelValidator.Validate(level, context), path);
            }
        }
    }
}
