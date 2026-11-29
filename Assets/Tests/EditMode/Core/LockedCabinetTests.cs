using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Key Balls and Locked Cabinets in the Core: exposure, one-time consumption, chained keys, the cabinet a key
    /// opens, the lock rule, available moves, permanence across Undo, restart and the win condition.
    /// </summary>
    public class LockedCabinetTests
    {
        private static GameSession Session(LevelData level)
        {
            Assert.IsEmpty(LevelValidator.Validate(level, TestLevels.Context), "Test level must be valid.");
            Board board = BoardFactory.Create(level);
            return new GameSession(board, BoardFactory.CreateTransferRule(level, board));
        }

        private static MoveResult Move(GameSession session, string from, string to) =>
            session.Execute(session.Board.GetBottle(from), session.Board.GetBottle(to));

        private static Cabinet CabinetOf(GameSession session, string id)
        {
            Assert.IsTrue(session.Board.TryGetCabinet(id, out Cabinet cabinet));
            return cabinet;
        }

        /// <summary>src = [blue, key(red -> cab), red, red], empty, sink [blue, blue]; cab (red) = h1 [red, blue], h2 [red]. Solvable.</summary>
        private static LevelData Basic() => TestLevels.WithCabinets(
            TestLevels.Level(
                TestLevels.Bottle("src", 4, 0f, 1f, "blue", "key:red@cab", "red", "red"),
                TestLevels.Bottle("empty", 4, 0.5f, 1f),
                TestLevels.Bottle("sink", 4, 1f, 1f, "blue", "blue")),
            TestLevels.Cabinet("cab", LockVariants.Red, 0.5f, 0f,
                TestLevels.Hidden("h1", "red", "blue"),
                TestLevels.Hidden("h2", "red")));

        // ------------------------------------------------------------------ key activation

        [Test]
        public void Key_StaysWhileCovered_AndActivatesWhenExposed()
        {
            GameSession session = Session(Basic());
            Bottle src = session.Board.GetBottle("src");
            Ball key = src.GetBall(1);
            Assert.IsTrue(key.IsKey);
            Assert.IsFalse(CabinetOf(session, "cab").IsUnlocked);

            MoveResult partial = session.Execute(src, session.Board.GetBottle("empty"));

            Assert.AreEqual(2, partial.MovedBalls.Count, "The red group moved.");
            Assert.AreEqual(1, partial.KeyActivations.Count, "Exposed: activated by the same move.");
            KeyActivation activation = partial.KeyActivations[0];
            Assert.AreSame(key, activation.Key);
            Assert.AreEqual("src", activation.BottleId);
            Assert.AreEqual(1, activation.Slot);
            Assert.AreEqual("cab", activation.CabinetId);
            Assert.IsTrue(CabinetOf(session, "cab").IsUnlocked);
        }

        [Test]
        public void CoveredKey_DoesNotActivate()
        {
            // Two reds above the key; moving only one of them (into a 1-slot bottle) leaves it covered.
            LevelData level = TestLevels.WithCabinets(
                TestLevels.Level(
                    TestLevels.Bottle("src", 4, 0f, 1f, "blue", "key:red@cab", "red", "red"),
                    TestLevels.Bottle("one", 1, 1f, 1f)),
                TestLevels.Cabinet("cab", LockVariants.Red, 0.5f, 0f, TestLevels.Hidden("h1")));
            GameSession session = Session(level);

            MoveResult result = Move(session, "src", "one");

            Assert.AreEqual(1, result.MovedBalls.Count);
            Assert.IsEmpty(result.KeyActivations);
            Assert.IsFalse(CabinetOf(session, "cab").IsUnlocked);
            Assert.IsEmpty(session.Board.ConsumedKeyIds);
        }

        [Test]
        public void Key_IsConsumed_AndItsSlotIsFreed()
        {
            GameSession session = Session(Basic());
            Bottle src = session.Board.GetBottle("src");
            Ball key = src.GetBall(1);

            Move(session, "src", "empty");

            Assert.AreEqual(1, src.Count, "Only the blue ball below the key is left.");
            Assert.IsFalse(src.Top.IsKey);
            Assert.AreEqual("blue", src.Top.ColorId);
            Assert.IsTrue(session.Board.IsConsumed(key.Id));
            Assert.IsFalse(session.Board.Bottles.Any(b => Enumerable.Range(0, b.Count).Any(i => b.GetBall(i) == key)), "Not in any bottle.");
            Assert.AreEqual(session.Board.BallCount - 1, session.Board.BallsInPlay);
        }

        [Test]
        public void Key_ActivatesOnlyOnce()
        {
            GameSession session = Session(Basic());
            Move(session, "src", "empty");

            MoveResult next = Move(session, "sink", "src"); // blues onto blue: the key's old bottle again

            Assert.IsTrue(next.Succeeded);
            Assert.IsEmpty(next.KeyActivations);
            Assert.AreEqual(1, session.Board.ConsumedKeyIds.Count);
        }

        [Test]
        public void ChainedKeys_ActivateInOrder_AndOpenTheirOwnCabinets()
        {
            LevelData level = TestLevels.WithCabinets(
                TestLevels.Level(
                    TestLevels.Bottle("src", 4, 0f, 1f, "key:blue@b", "key:red@a", "red"),
                    TestLevels.Bottle("empty", 4, 1f, 1f)),
                TestLevels.Cabinet("a", LockVariants.Red, 0f, 0f, TestLevels.Hidden("a1", "red")),
                TestLevels.Cabinet("b", LockVariants.Blue, 1f, 0f, TestLevels.Hidden("b1", "red")));
            GameSession session = Session(level);

            MoveResult result = Move(session, "src", "empty");

            CollectionAssert.AreEqual(new[] { "a", "b" }, result.KeyActivations.Select(k => k.CabinetId).ToArray(), "Top key first.");
            CollectionAssert.AreEqual(new[] { 1, 0 }, result.KeyActivations.Select(k => k.Slot).ToArray());
            Assert.IsTrue(CabinetOf(session, "a").IsUnlocked && CabinetOf(session, "b").IsUnlocked);
            Assert.IsTrue(session.Board.GetBottle("src").IsEmpty);
        }

        [Test]
        public void KeyFromAnOpenedCabinet_ActivatesLaterSafely()
        {
            // The blue key sits inside the red cabinet: playable only once that cabinet is open.
            LevelData level = TestLevels.WithCabinets(
                TestLevels.Level(
                    TestLevels.Bottle("src", 4, 0f, 1f, "blue", "key:red@red", "red"),
                    TestLevels.Bottle("empty", 4, 1f, 1f)),
                TestLevels.Cabinet("red", LockVariants.Red, 0f, 0f, TestLevels.Hidden("r1", "red", "key:blue@blue", "red")),
                TestLevels.Cabinet("blue", LockVariants.Blue, 1f, 0f, TestLevels.Hidden("b1", "blue")));
            GameSession session = Session(level);

            Assert.AreEqual(1, Move(session, "src", "empty").KeyActivations.Count);
            MoveResult second = Move(session, "r1", "empty");

            Assert.AreEqual(1, second.KeyActivations.Count);
            Assert.AreEqual("blue", second.KeyActivations[0].CabinetId);
            Assert.IsTrue(CabinetOf(session, "blue").IsUnlocked);
            Assert.AreEqual(2, session.Board.ConsumedKeyIds.Count);
        }

        [Test]
        public void Key_OpensOnlyTheCabinetItNames()
        {
            // Two red cabinets: the key names the second one.
            LevelData level = TestLevels.WithCabinets(
                TestLevels.Level(
                    TestLevels.Bottle("src", 4, 0f, 1f, "blue", "key:red@second", "red"),
                    TestLevels.Bottle("empty", 4, 1f, 1f),
                    TestLevels.Bottle("other", 4, 0.5f, 1f, "blue", "key:red@first", "red")),
                TestLevels.Cabinet("first", LockVariants.Red, 0f, 0f, TestLevels.Hidden("f1", "red")),
                TestLevels.Cabinet("second", LockVariants.Red, 1f, 0f, TestLevels.Hidden("s1", "red")));
            GameSession session = Session(level);

            Move(session, "src", "empty");

            Assert.IsTrue(CabinetOf(session, "second").IsUnlocked);
            Assert.IsFalse(CabinetOf(session, "first").IsUnlocked, "Same color is not enough.");
        }

        // ------------------------------------------------------------------ locked bottles

        [Test]
        public void LockedBottles_RejectSelectionAndTransfersBothWays()
        {
            GameSession session = Session(Basic());
            Board board = session.Board;
            Bottle h1 = board.GetBottle("h1"), sink = board.GetBottle("sink");

            Assert.IsTrue(board.IsLocked(h1));
            Assert.IsFalse(session.CanSelect(h1), "Can't be picked up.");
            Assert.AreEqual(TransferResult.BottleLocked, Move(session, "h1", "empty").Plan.Result, "Nothing leaves.");
            Assert.AreEqual(TransferResult.BottleLocked, Move(session, "sink", "h2").Plan.Result, "Nothing enters.");
            Assert.AreEqual(2, h1.Count, "Contents kept.");
            Assert.AreEqual(2, sink.Count);
            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void LockedBottles_AreNotAvailableMoves()
        {
            // The only free space is inside the locked cabinet.
            LevelData level = TestLevels.WithCabinets(
                TestLevels.Level(
                    TestLevels.Bottle("a", 2, 0f, 1f, "red", "blue"),
                    TestLevels.Bottle("b", 2, 1f, 1f, "blue", "key:red@cab", "red")),
                TestLevels.Cabinet("cab", LockVariants.Red, 0.5f, 0f, TestLevels.Hidden("h1")));
            level.bottles[1].capacity = 3;
            Board board = BoardFactory.Create(level);

            var withLock = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
            var classic = new GameSession(BoardFactory.Create(level), new ClassicTransferRule());

            Assert.AreEqual(GameSessionState.NoAvailableMoves, withLock.State);
            Assert.AreEqual(GameSessionState.Playing, classic.State, "Without the lock the empty hidden bottle would count.");
        }

        [Test]
        public void UnlockedBottles_ArePlayable_WithTheirContentsIntact()
        {
            GameSession session = Session(Basic());
            Bottle h1 = session.Board.GetBottle("h1");
            int[] before = Enumerable.Range(0, h1.Count).Select(i => h1.GetBall(i).Id).ToArray();

            Move(session, "src", "empty");

            CollectionAssert.AreEqual(before, Enumerable.Range(0, h1.Count).Select(i => h1.GetBall(i).Id).ToArray(), "Same balls, same order.");
            Assert.IsTrue(session.CanSelect(h1));
            Assert.IsTrue(Move(session, "h1", "src").Succeeded, "Blue from the cabinet onto the blue in src.");
        }

        // ------------------------------------------------------------------ undo / restart

        [Test]
        public void Undo_NeverRelocks_NorBringsTheKeyBack()
        {
            GameSession session = Session(Basic());
            Bottle src = session.Board.GetBottle("src");
            Ball blue = src.GetBall(0), key = src.GetBall(1), red1 = src.GetBall(2), red2 = src.GetBall(3);

            Move(session, "src", "empty");
            Assert.IsTrue(session.TryUndo(out List<BallRelocation> relocations));

            Assert.IsTrue(CabinetOf(session, "cab").IsUnlocked, "Still unlocked.");
            Assert.IsTrue(session.Board.IsConsumed(key.Id), "Still consumed.");
            CollectionAssert.AreEqual(new[] { blue, red1, red2 }, Enumerable.Range(0, src.Count).Select(src.GetBall).ToArray(),
                                      "The transfer is reversed; the reds settle where the key was.");
            Assert.IsTrue(session.Board.GetBottle("empty").IsEmpty);
            Assert.IsTrue(session.CanSelect(session.Board.GetBottle("h1")), "The revealed bottles stay playable.");
            Assert.AreEqual(2, relocations.Count);
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, relocations.Select(r => r.ToSlot), "Animated into the slots they really take.");
            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void Undo_KeepsEveryBottleWithinCapacity_AndEveryBallOnce()
        {
            GameSession session = Session(Basic());
            Move(session, "src", "empty");
            Move(session, "sink", "src");
            Move(session, "h1", "src");
            while (session.CanUndo) Assert.IsTrue(session.TryUndo(out _));

            var seen = new HashSet<int>();
            foreach (Bottle bottle in session.Board.Bottles)
            {
                Assert.LessOrEqual(bottle.Count, bottle.Capacity);
                for (int i = 0; i < bottle.Count; i++) Assert.IsTrue(seen.Add(bottle.GetBall(i).Id), "Placed once.");
            }
            Assert.AreEqual(session.Board.BallsInPlay, seen.Count);
            Assert.IsTrue(CabinetOf(session, "cab").IsUnlocked);
        }

        [Test]
        public void Restart_RelocksCabinets_AndPutsKeysBack()
        {
            GameSession session = Session(Basic());
            BoardSnapshot initial = session.Board.CreateSnapshot();
            Ball key = session.Board.GetBottle("src").GetBall(1);
            Move(session, "src", "empty");
            Move(session, "h1", "src");

            session.Restart();

            Assert.IsFalse(CabinetOf(session, "cab").IsUnlocked);
            Assert.IsFalse(session.Board.IsConsumed(key.Id));
            Assert.AreSame(key, session.Board.GetBottle("src").GetBall(1), "Back in its original slot.");
            Assert.IsTrue(session.Board.CreateSnapshot().ContentEquals(initial));
            Assert.IsTrue(session.Board.IsLocked(session.Board.GetBottle("h1")));
            Assert.AreEqual(0, session.History.Count);

            Assert.AreEqual(1, Move(session, "src", "empty").KeyActivations.Count, "Activates again after a restart.");
        }

        [Test]
        public void TheLevelIsWon_OnlyWhenHiddenBottlesAreSolvedToo()
        {
            GameSession session = Session(Basic());
            Move(session, "src", "empty");  // empty = [r, r]; the key opens cab; src = [b]
            Move(session, "sink", "src");   // src = [b, b, b]
            Move(session, "h1", "src");     // src = [b, b, b, b]; h1 = [r]
            Move(session, "h1", "empty");   // empty = [r, r, r]
            Assert.AreEqual(GameSessionState.Playing, session.State, "h2 still holds a red.");
            MoveResult last = Move(session, "h2", "empty");

            Assert.IsTrue(last.LevelSolved);
            Assert.AreEqual(GameSessionState.Won, session.State);
        }

        [Test]
        public void KeyBalls_NeverFormGroupsOrCompleteBottles()
        {
            Ball a = Ball.CreateKey(1, LockVariants.Red, "x"), b = Ball.CreateKey(2, LockVariants.Red, "x");

            Assert.IsFalse(a.HasSameColor(b));
            Assert.IsFalse(a.HasSameColor(new Ball(3, a.ColorId)));
        }

        // ------------------------------------------------------------------ layout

        private static CabinetLayoutRules Rules() =>
            new CabinetLayoutRules(new[] { 0f, 0.2f, 0.18f, 0.16f, 0.14f }, 0.14f, 0.12f, 0.16f,
                                   new CabinetArtGeometry(1482f, 4461f, 178f, 179f, 281f));

        private static readonly BoardMetrics Unit = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void CabinetLayout_PlacesEveryBottleInsideTheOpening_WithItsSizesGap(int count)
        {
            CabinetLayoutRules rules = Rules();
            CabinetPlacement placement = CabinetLayout.Compute(count, rules, Unit);

            Assert.AreEqual(count, placement.BottleOffsetsX.Length);
            float gap = count > 1 ? rules.GapFor(count) : 0f;
            for (int i = 1; i < count; i++)
                Assert.AreEqual(Unit.BottleWidth + gap, placement.BottleOffsetsX[i] - placement.BottleOffsetsX[i - 1], 1e-5f, "Fixed spacing.");
            Assert.AreEqual(0f, placement.BottleOffsetsX.Sum(), 1e-4f, "Centered.");

            float outer = placement.BottleOffsetsX[count - 1] + Unit.BottleWidth * 0.5f;
            Assert.AreEqual(placement.OpeningWidth * 0.5f - rules.SidePadding, outer, 1e-4f, "Side padding to the posts.");
            float top = placement.BottleOffsetY + Unit.BottleBodyHeight(Cabinet.BottleCapacity);
            Assert.AreEqual(placement.Height - rules.Art.TopBar * placement.ArtScale - rules.TopClearance, top, 1e-4f, "Mouth below the top bar.");
            Assert.AreEqual(rules.Art.Height * placement.ArtScale, placement.Height, 1e-4f, "Height never stretches.");
        }

        [Test]
        public void CabinetLayout_KeepsItsHeightAndArtScale_AcrossSizes()
        {
            CabinetPlacement one = CabinetLayout.Compute(1, Rules(), Unit);
            for (int count = 2; count <= Cabinet.MaxBottles; count++)
            {
                CabinetPlacement placement = CabinetLayout.Compute(count, Rules(), Unit);
                Assert.AreEqual(one.Height, placement.Height, 1e-5f);
                Assert.AreEqual(one.ArtScale, placement.ArtScale, 1e-7f, "Same uniform artwork scale: only the middle widens.");
                Assert.Greater(placement.Width, CabinetLayout.Compute(count - 1, Rules(), Unit).Width);
            }
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CabinetLayout.Compute(6, Rules(), Unit));
        }

        [Test]
        public void CabinetBottles_FollowTheCabinetAnchor_AtEveryScale()
        {
            LevelData level = Basic();
            List<LayoutSlot> slots = LayoutSlot.FromLevel(level, Unit, 1.1f, Rules());
            LayoutSlot cabinet = slots.Single(s => s.BottleId == "cab");
            Assert.AreEqual(2, cabinet.Members.Count);

            foreach (float height in new[] { 9f, 30f })
            {
                BoardFit fit = BoardFit.Compute(0f, 0f, 6f, height, slots, 0.1f, 0.1f, 1.25f);
                Assert.IsTrue(fit.TryGetAnchor("cab", out float cx, out float cy));
                Assert.IsTrue(fit.TryGetAnchor("h1", out float x1, out float y1));
                Assert.IsTrue(fit.TryGetAnchor("h2", out float x2, out _));
                Assert.AreEqual(cabinet.Members[0].OffsetX * fit.Scale, x1 - cx, 1e-4f);
                Assert.AreEqual(cabinet.Members[0].OffsetY * fit.Scale, y1 - cy, 1e-4f);
                Assert.AreEqual((cabinet.Members[1].OffsetX - cabinet.Members[0].OffsetX) * fit.Scale, x2 - x1, 1e-4f, "Spacing scales uniformly.");
            }

            var anchors = BoardFit.AnchorsAtScale(0f, 0f, 6f, 9f, slots, 0.5f);
            Assert.IsTrue(anchors.ContainsKey("h1") && anchors.ContainsKey("h2"), "Layout changes (Extra Bottle) move the cabinet's bottles too.");
            Assert.AreEqual(2, cabinet.WithX(0.2f).Members.Count, "Moving the slot keeps its bottles.");
        }
    }
}
