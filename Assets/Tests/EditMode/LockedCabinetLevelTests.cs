using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// Locked Cabinets and Key Balls in level JSON (parsing, validation, backward compatibility), the dedicated levels,
    /// and the generated prefabs, settings and scene wiring.
    /// </summary>
    public class LockedCabinetLevelTests
    {
        private const string TestLevelPath = "Assets/TestLevels/level_locked_cabinet_test.json";
        private const string PreviewLevelPath = "Assets/TestLevels/level_cabinet_sizes_preview.json";

        private static List<string> Validate(LevelData level) => LevelValidator.Validate(level, TestLevels.Context);

        private static void AssertErrorContaining(LevelData level, params string[] fragments)
        {
            List<string> errors = Validate(level);
            Assert.IsTrue(errors.Any(e => fragments.All(e.Contains)),
                          $"Expected an error containing [{string.Join(", ", fragments)}], got:\n{string.Join("\n", errors)}");
        }

        /// <summary>A valid level: key (variant) in a normal bottle under a red ball, opening one cabinet.</summary>
        private static LevelData Level(string keyVariant = "red", string target = "cab", string lockVariant = "red",
                                       params BottleData[] cabinetBottles)
        {
            if (cabinetBottles.Length == 0) cabinetBottles = new[] { TestLevels.Hidden("h1", "red") };
            return TestLevels.WithCabinets(
                TestLevels.Level(TestLevels.Bottle("src", 4, 0f, 1f, $"key:{keyVariant}@{target}", "red"),
                                 TestLevels.Bottle("empty", 4, 1f, 1f)),
                TestLevels.Cabinet("cab", lockVariant, 0.5f, 0f, cabinetBottles));
        }

        private static LevelData Parse(string json)
        {
            Assert.IsTrue(LevelJsonLoader.TryParse(json, out LevelData level, out string error), error);
            return level;
        }

        [Test]
        public void ValidLevel_IsAccepted() => CollectionAssert.IsEmpty(Validate(Level()));

        [Test]
        public void Json_ParsesCabinetsAndKeyBalls()
        {
            LevelData level = Parse(@"{ ""schemaVersion"": 1, ""id"": ""cab"", ""bottles"": [
                { ""id"": ""src"", ""capacity"": 4, ""position"": [0, 1], ""balls"": [
                    { ""type"": ""keyBall"", ""keyVariant"": ""green"", ""targetCabinetId"": ""c1"" }, { ""color"": ""red"" } ] } ],
                ""cabinets"": [ { ""id"": ""c1"", ""lockVariant"": ""green"", ""position"": [0.5, 0.2], ""bottles"": [
                    { ""id"": ""h1"", ""capacity"": 4, ""balls"": [ { ""color"": ""blue"" } ] },
                    { ""id"": ""h2"", ""capacity"": 4 } ] } ] }");

            CollectionAssert.IsEmpty(Validate(level));
            Assert.AreEqual("green", level.bottles[0].balls[0].keyVariant);
            Assert.AreEqual(2, level.cabinets[0].bottles.Length);
            Board board = BoardFactory.Create(level);
            Assert.AreEqual(1, board.Cabinets.Count);
            CollectionAssert.AreEqual(new[] { "h1", "h2" }, board.Cabinets[0].BottleIds);
            Assert.IsTrue(board.GetBottle("src").GetBall(0).IsKey);
            Assert.AreEqual("c1", board.GetBottle("src").GetBall(0).TargetCabinetId);
            Assert.IsTrue(board.IsLocked(board.GetBottle("h2")));
        }

        [Test]
        public void LevelsWithoutCabinets_LoadUnchanged()
        {
            LevelData level = Parse(@"{ ""schemaVersion"": 1, ""id"": ""plain"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.2, 0.3], ""balls"": [ { ""color"": ""red"" } ] } ] }");

            CollectionAssert.IsEmpty(Validate(level));
            Assert.IsNull(level.cabinets);
            Board board = BoardFactory.Create(level);
            Assert.AreEqual(0, board.Cabinets.Count);
            Assert.IsFalse(board.GetBottle("a").GetBall(0).IsKey);
        }

        [Test]
        public void MissingTargetCabinet_IsRejected() => AssertErrorContaining(Level(target: "nowhere"), "'nowhere' is not a cabinet");

        [Test]
        public void NoTargetCabinet_IsRejected()
        {
            LevelData level = Level();
            level.bottles[0].balls[0].targetCabinetId = null;
            AssertErrorContaining(level, "needs a targetCabinetId");
        }

        [Test]
        public void UnknownKeyVariant_IsRejected() => AssertErrorContaining(Level(keyVariant: "purple"), "unknown keyVariant 'purple'");

        [Test]
        public void UnknownLockVariant_IsRejected() => AssertErrorContaining(Level(lockVariant: "gold"), "unknown lockVariant 'gold'");

        [Test]
        public void MismatchedKeyAndLock_IsRejected() => AssertErrorContaining(Level(keyVariant: "blue"), "blue key can't open cabinet 'cab'", "lock is red");

        [Test]
        public void DuplicateCabinetIds_AreRejected()
        {
            LevelData level = Level();
            level.cabinets = new[] { level.cabinets[0], TestLevels.Cabinet("cab", "red", 0.2f, 0.2f, TestLevels.Hidden("h9")) };
            AssertErrorContaining(level, "duplicate cabinet id");
        }

        [Test]
        public void CabinetIdUsedByABottle_IsRejected()
        {
            LevelData level = Level();
            level.cabinets[0].id = "src";
            AssertErrorContaining(level, "already used by a bottle");
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void CabinetBottles_MustHaveCapacity4(int capacity)
        {
            BottleData hidden = TestLevels.Hidden("h1");
            hidden.capacity = capacity;
            AssertErrorContaining(Level(cabinetBottles: hidden), "capacity 4", $"found {capacity}");
        }

        [TestCase(0)]
        [TestCase(6)]
        public void Cabinets_Hold1To5Bottles(int count)
        {
            BottleData[] bottles = Enumerable.Range(0, count).Select(i => TestLevels.Hidden($"h{i}")).ToArray();
            LevelData level = Level();
            level.cabinets[0].bottles = bottles;
            AssertErrorContaining(level, "1 to 5 bottles", $"found {count}");
        }

        [Test]
        public void CabinetBottles_CantHaveTheirOwnPosition()
        {
            LevelData level = Level();
            level.cabinets[0].bottles[0].position = new[] { 0.3f, 0.3f };
            AssertErrorContaining(level, "positioned by their cabinet");
        }

        [Test]
        public void KeyOnTop_IsRejected()
        {
            LevelData level = Level();
            level.bottles[0].balls = new[] { level.bottles[0].balls[1], level.bottles[0].balls[0] };
            AssertErrorContaining(level, "can't start as the top ball");
        }

        [Test]
        public void CabinetWithoutKey_IsRejected()
        {
            LevelData level = Level();
            level.bottles[0].balls[0] = new BallData { color = "blue" };
            AssertErrorContaining(level, "no Key Ball targets it");
        }

        [Test]
        public void TwoKeysForOneCabinet_AreRejected()
        {
            LevelData level = Level();
            level.bottles[1].balls = new[] { new BallData { type = BallTypes.Key, keyVariant = "red", targetCabinetId = "cab" }, new BallData { color = "red" } };
            AssertErrorContaining(level, "2 Key Balls target it");
        }

        [Test]
        public void KeyLockedInsideItsOwnCabinet_IsRejected()
        {
            LevelData level = Level(cabinetBottles: TestLevels.Hidden("h1", "key:red@cab", "red"));
            level.bottles[0].balls[0] = new BallData { color = "blue" };
            AssertErrorContaining(level, "locked inside that same cabinet");
        }

        [Test]
        public void KeysLockedInsideEachOthersCabinets_AreRejected()
        {
            LevelData level = TestLevels.WithCabinets(
                TestLevels.Level(TestLevels.Bottle("src", 4, 0f, 1f, "red")),
                TestLevels.Cabinet("a", "red", 0f, 0f, TestLevels.Hidden("a1", "key:blue@b", "red")),
                TestLevels.Cabinet("b", "blue", 1f, 0f, TestLevels.Hidden("b1", "key:red@a", "red")));
            AssertErrorContaining(level, "lead back to it");
        }

        [Test]
        public void KeyFieldsOnANormalBall_AreRejected()
        {
            LevelData level = Level();
            level.bottles[1].balls = new[] { new BallData { color = "red", keyVariant = "red" }, new BallData { color = "red" } };
            AssertErrorContaining(level, "only valid on");
        }

        // ------------------------------------------------------------------ the dedicated levels

        private static LevelValidationContext GameContext()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>("Assets/Data/ColorCatalog.asset");
            return new LevelValidationContext(catalog.CreateIdSet(), new HashSet<string> { BottleTypes.Standard, BottleTypes.ColorReader, BottleTypes.Magazine, BottleTypes.Curtain });
        }

        [Test]
        public void TestLevel_IsValid_AndSolvable_ThroughBothCabinets()
        {
            LevelData level = Parse(File.ReadAllText(TestLevelPath));
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, GameContext()));
            Board board = BoardFactory.Create(level);
            var session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));

            var solution = new[]
            {
                ("keys", "empty"), ("blues", "keys"), ("red_1", "keys"), ("red_1", "empty"), ("red_2", "empty"), ("blue_1", "keys")
            };
            int keys = 0;
            foreach ((string from, string to) in solution)
            {
                MoveResult move = session.Execute(board.GetBottle(from), board.GetBottle(to));
                Assert.IsTrue(move.Succeeded, $"{from} -> {to}");
                keys += move.KeyActivations.Count;
            }
            Assert.AreEqual(2, keys, "Both keys: the red one covered by two balls, the blue one inside the red cabinet.");
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void SizesPreview_HasAllFiveCabinetSizes_OpenedByOneMove()
        {
            LevelData level = Parse(File.ReadAllText(PreviewLevelPath));
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, GameContext()));
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4, 5 }, level.cabinets.Select(c => c.bottles.Length));
            CollectionAssert.IsSupersetOf(level.cabinets.Select(c => c.lockVariant).Distinct(), LockVariants.All, "Every key / lock variant.");

            Board board = BoardFactory.Create(level);
            var session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
            MoveResult move = session.Execute(board.GetBottle("keys"), board.GetBottle("receiver"));
            Assert.AreEqual(5, move.KeyActivations.Count);
            Assert.IsTrue(board.Cabinets.All(c => c.IsUnlocked));
        }

        [Test]
        public void ExistingLevels_HaveNoCabinets_AndStayValid()
        {
            foreach (string path in Directory.GetFiles("Assets/Levels", "*.json"))
            {
                if (path == TestLevelPath || path == PreviewLevelPath) continue;
                LevelData level = Parse(File.ReadAllText(path));
                Assert.IsNull(level.cabinets, path);
                CollectionAssert.IsEmpty(LevelValidator.Validate(level, GameContext()), path);
            }
        }

        // ------------------------------------------------------------------ generated assets

        [Test]
        public void Prefabs_AndSceneWiring_AreBuilt()
        {
            var keyBall = AssetDatabase.LoadAssetAtPath<KeyBallView>("Assets/Prefabs/KeyBall.prefab");
            var cabinet = AssetDatabase.LoadAssetAtPath<LockedCabinetView>("Assets/Prefabs/LockedCabinet.prefab");
            Assert.IsNotNull(keyBall, "Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.");
            Assert.IsNotNull(cabinet);

            Assert.AreEqual("Seffaf", keyBall.Bubble.sprite.name, "The transparent bubble artwork.");
            Assert.Less(keyBall.Key.sortingOrder, keyBall.Bubble.sortingOrder, "The key sits inside the bubble.");
            Assert.IsNull(new SerializedObject(keyBall.GetComponent<BallView>()).FindProperty("mysteryRenderer").objectReferenceValue,
                          "A Key Ball is never a Mystery Ball.");

            Assert.AreEqual(SpriteDrawMode.Sliced, cabinet.Housing.drawMode);
            Assert.AreEqual(SpriteDrawMode.Sliced, cabinet.Door.drawMode);
            Assert.AreNotEqual(Vector4.zero, cabinet.Housing.sprite.border, "Posts, corners and feet don't stretch.");
            Assert.AreEqual(SpriteMaskInteraction.VisibleInsideMask, cabinet.Door.maskInteraction, "The door is clipped, never faded.");
            Assert.AreEqual(SpriteMaskInteraction.None, cabinet.Housing.maskInteraction);
            Assert.IsTrue(cabinet.DoorMask.isCustomRangeActive);
            Assert.Less(cabinet.DoorMask.backSortingOrder, cabinet.Door.sortingOrder);
            Assert.GreaterOrEqual(cabinet.DoorMask.frontSortingOrder, cabinet.Door.sortingOrder);
            Assert.Less(cabinet.DoorMask.frontSortingOrder, cabinet.Housing.sortingOrder, "Only the door is masked.");
            Assert.Greater(cabinet.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder, 1, "In front of the hidden bottles.");

            var art = AssetDatabase.LoadAssetAtPath<LockedCabinetArt>("Assets/Data/LockedCabinetArt.asset");
            foreach (string variant in LockVariants.All)
            {
                Assert.IsTrue(art.TryGetVariant(variant, out LockedCabinetArt.Variant v), variant);
                Assert.IsNotNull(v.key, $"{variant} key");
                Assert.IsNotNull(v.lockSprite, $"{variant} lock");
                Assert.AreEqual(4, v.pieces.Length, $"{variant} broken lock pieces");
            }
            Assert.Greater(art.HousingFragments.Length, 0);
            Assert.Greater(art.DoorChunks.Length, 0);

            string scene = File.ReadAllText("Assets/Scenes/SampleScene.unity");
            StringAssert.Contains(AssetDatabase.AssetPathToGUID("Assets/Prefabs/KeyBall.prefab"), scene, "BoardView uses the Key Ball prefab.");
            StringAssert.Contains("BallSort.LockedCabinetsView", scene, "The board has a LockedCabinetsView.");
        }
    }
}
