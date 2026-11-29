using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class LevelValidatorTests
    {
        private static List<string> Validate(LevelData level) => LevelValidator.Validate(level, TestLevels.Context);

        private static void AssertSingleErrorContaining(LevelData level, string fragment)
        {
            List<string> errors = Validate(level);
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains(fragment, errors[0]);
        }

        [Test]
        public void ValidLevel_HasNoErrors()
        {
            CollectionAssert.IsEmpty(Validate(TestLevels.Sample()));
        }

        [Test]
        public void NullLevel_IsReported()
        {
            Assert.AreEqual(1, LevelValidator.Validate(null, TestLevels.Context).Count);
        }

        [Test]
        public void UnsupportedSchemaVersion_IsReported()
        {
            LevelData level = TestLevels.Sample();
            level.schemaVersion = 2;
            AssertSingleErrorContaining(level, "schemaVersion");
        }

        [Test]
        public void MissingLevelId_IsReported()
        {
            LevelData level = TestLevels.Sample();
            level.id = " ";
            AssertSingleErrorContaining(level, "id");
        }

        [Test]
        public void NoBottles_IsReported()
        {
            AssertSingleErrorContaining(TestLevels.Level(), "at least one bottle");
        }

        [Test]
        public void DuplicateBottleId_IsReported()
        {
            LevelData level = TestLevels.Level(
                TestLevels.Bottle("b1", 4, 0.2f, 0.2f),
                TestLevels.Bottle("b1", 4, 0.8f, 0.2f));
            AssertSingleErrorContaining(level, "duplicate bottle id");
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(LevelValidator.MaxCapacity + 1)]
        public void InvalidCapacity_IsReported(int capacity)
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Bottle("b1", capacity, 0.5f, 0.5f)), "capacity");
        }

        [Test]
        public void BallsExceedingCapacity_AreReported()
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Bottle("b1", 2, 0.5f, 0.5f, "red", "red", "red")), "exceed capacity");
        }

        [Test]
        public void UnknownColor_IsReported()
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Bottle("b1", 4, 0.5f, 0.5f, "purple")), "unknown color 'purple'");
        }

        [Test]
        public void ColorIds_AreCaseSensitive()
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Bottle("b1", 4, 0.5f, 0.5f, "Red")), "unknown color 'Red'");
        }

        [Test]
        public void MissingBallColor_IsReported()
        {
            BottleData bottle = TestLevels.Bottle("b1", 4, 0.5f, 0.5f, "red");
            bottle.balls[0].color = null;
            AssertSingleErrorContaining(TestLevels.Level(bottle), "color is required");
        }

        [Test]
        public void UnknownBottleType_IsReported()
        {
            BottleData bottle = TestLevels.Bottle("b1", 4, 0.5f, 0.5f);
            bottle.type = "feeder";
            AssertSingleErrorContaining(TestLevels.Level(bottle), "unknown bottle type");
        }

        [Test]
        public void MissingBottleType_DefaultsToStandard()
        {
            BottleData bottle = TestLevels.Bottle("b1", 4, 0.5f, 0.5f);
            bottle.type = null;
            CollectionAssert.IsEmpty(Validate(TestLevels.Level(bottle)));
        }

        [Test]
        public void NullBalls_MeansEmptyBottle()
        {
            BottleData bottle = TestLevels.Bottle("b1", 4, 0.5f, 0.5f);
            bottle.balls = null;
            CollectionAssert.IsEmpty(Validate(TestLevels.Level(bottle)));
        }

        [TestCase(-0.01f, 0.5f)]
        [TestCase(0.5f, 1.01f)]
        [TestCase(float.NaN, 0.5f)]
        public void PositionOutsideNormalizedRange_IsReported(float x, float y)
        {
            AssertSingleErrorContaining(TestLevels.Level(TestLevels.Bottle("b1", 4, x, y)), "normalized range");
        }

        [Test]
        public void PositionWithWrongLength_IsReported()
        {
            BottleData bottle = TestLevels.Bottle("b1", 4, 0.5f, 0.5f);
            bottle.position = new[] { 0.5f };
            AssertSingleErrorContaining(TestLevels.Level(bottle), "position must be [x, y]");
        }

        [Test]
        public void AllErrorsAreCollected()
        {
            BottleData bad = TestLevels.Bottle("", 0, 2f, 0.5f, "purple");
            bad.position = null;
            List<string> errors = Validate(TestLevels.Level(bad));
            Assert.GreaterOrEqual(errors.Count, 4, string.Join("\n", errors));
        }

        [Test]
        public void Validator_DoesNotJudgeSolvability()
        {
            // Unsolvable (red can never reach a full bottle of 4) but structurally valid.
            LevelData level = TestLevels.Level(TestLevels.Bottle("b1", 4, 0.5f, 0.5f, "red", "blue"));
            CollectionAssert.IsEmpty(Validate(level));
        }
    }
}
