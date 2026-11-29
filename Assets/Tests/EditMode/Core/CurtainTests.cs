using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Curtain Bottle rules in Core (<see cref="Curtain"/>, <see cref="CurtainRule"/>): a covered bottle is out of play both
    /// ways and for legal-move detection; completing a bottle of four balls of the target color opens every curtain of
    /// that color, permanently through Undo; restart closes them and reopens those the start satisfies.
    /// </summary>
    public class CurtainTests
    {
        private Board board;
        private GameSession session;

        private void Make(params BottleData[] bottles)
        {
            LevelData level = TestLevels.Level(bottles);
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.CurtainContext));
            board = BoardFactory.Create(level);
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
        }

        private Bottle B(string id) => board.GetBottle(id);
        private Curtain C(string id) => board.Curtains.Single(c => c.Bottle.Id == id);
        private MoveResult Move(string from, string to) => session.Execute(B(from), B(to));

        // reds = [r, r, r], one = [r], blues = [b, b, b]; red curtains 'cr1' = [b], 'cr2' = []; blue curtain 'cb' = [g].
        private void MakeStandard() => Make(
            TestLevels.Bottle("reds", 4, 0.1f, 0.7f, "red", "red", "red"),
            TestLevels.Bottle("one", 4, 0.3f, 0.7f, "red"),
            TestLevels.Bottle("blues", 4, 0.5f, 0.7f, "blue", "blue", "blue"),
            TestLevels.Bottle("spare", 4, 0.7f, 0.7f),
            TestLevels.Curtain("cr1", "red", 0.2f, 0.1f, "blue"),
            TestLevels.Curtain("cr2", "red", 0.5f, 0.1f),
            TestLevels.Curtain("cb", "blue", 0.8f, 0.1f, "green", "green", "green", "green"));

        [Test]
        public void Factory_BuildsOrdinaryBottlesBehindClosedCurtains()
        {
            MakeStandard();
            Assert.AreEqual(3, board.Curtains.Count);
            Assert.AreEqual("red", C("cr1").TargetColorId);
            Assert.AreEqual(4, B("cr1").Capacity);
            Assert.AreEqual("blue", B("cr1").Top.ColorId, "The hidden balls are the level's.");
            Assert.IsTrue(board.Curtains.All(c => !c.IsOpen));
            Assert.IsTrue(board.IsCovered(B("cb")));
            Assert.IsFalse(board.IsCovered(B("reds")));
        }

        [Test]
        public void CoveredBottles_CantBeSelected_SentFromOrPouredInto()
        {
            MakeStandard();
            Assert.IsFalse(session.CanSelect(B("cr1")));
            Assert.IsFalse(Move("cr1", "spare").Succeeded, "Not a source.");
            Assert.IsFalse(Move("one", "cr2").Succeeded, "Not a destination, although empty.");
            Assert.AreEqual(1, B("one").Count);
            Assert.AreEqual(0, session.History.Count);
        }

        [Test]
        public void LegalMoveDetection_IgnoresCoveredBottles()
        {
            // 'a' = [r] could only go into the covered empty bottle: no legal move, although the covered one is empty.
            Make(TestLevels.Bottle("a", 4, 0.2f, 0.7f, "red"),
                 TestLevels.Bottle("b", 4, 0.5f, 0.7f, "blue", "blue", "blue", "blue"),
                 TestLevels.Curtain("c", "green", 0.8f, 0.7f));
            Assert.AreEqual(GameSessionState.NoAvailableMoves, session.State);
        }

        [Test]
        public void CompletingTheTargetColor_OpensEveryCurtainOfThatColor_AsPartOfTheMove()
        {
            MakeStandard();
            MoveResult result = Move("one", "reds");

            Assert.IsTrue(result.Succeeded && result.CompletedDestination);
            CollectionAssert.AreEquivalent(new[] { C("cr1"), C("cr2") }, result.OpenedCurtains.ToArray(), "Both red curtains.");
            Assert.IsTrue(C("cr1").IsOpen && C("cr2").IsOpen);
            Assert.IsFalse(C("cb").IsOpen, "Another color stays closed.");
            Assert.IsTrue(session.CanSelect(B("cr1")), "Playable at once, like any bottle.");
            Assert.IsTrue(Move("cr1", "spare").Succeeded, "Its hidden ball can leave...");
            Assert.IsTrue(Move("spare", "cr2").Succeeded, "...and balls can enter an opened one.");
        }

        [Test]
        public void OtherCompletions_OrPartialBottles_DontOpen()
        {
            // blue completed with four balls: only the blue curtain opens.
            Make(TestLevels.Bottle("blues", 4, 0.1f, 0.7f, "blue", "blue", "blue"),
                 TestLevels.Bottle("b", 4, 0.3f, 0.7f, "blue"),
                 TestLevels.Bottle("reds", 3, 0.5f, 0.7f, "red", "red"),
                 TestLevels.Bottle("r", 4, 0.7f, 0.7f, "red"),
                 TestLevels.Curtain("cr", "red", 0.3f, 0.1f),
                 TestLevels.Curtain("cb", "blue", 0.7f, 0.1f));
            Assert.IsTrue(Move("r", "reds").Succeeded);
            Assert.IsTrue(B("reds").IsCompleted, "A completed capacity-3 bottle...");
            Assert.IsFalse(C("cr").IsOpen, "...is not four balls: no opening.");
            MoveResult blue = Move("b", "blues");
            CollectionAssert.AreEqual(new[] { C("cb") }, blue.OpenedCurtains.ToArray());
            Assert.IsFalse(C("cr").IsOpen);
        }

        [Test]
        public void AnAlreadyOpenCurtain_IsNeverOpenedAgain()
        {
            MakeStandard();
            Assert.AreEqual(2, Move("one", "reds").OpenedCurtains.Count);
            Assert.IsTrue(session.TryUndo(out _));
            MoveResult again = Move("one", "reds"); // completes red once more
            Assert.IsTrue(again.CompletedDestination);
            Assert.IsEmpty(again.OpenedCurtains, "Already open: no second opening.");
        }

        [Test]
        public void Undo_NeverClosesAnOpenedCurtain()
        {
            MakeStandard();
            Move("one", "reds");
            Assert.IsTrue(session.TryUndo(out _));
            Assert.IsFalse(B("reds").IsCompleted, "The move is taken back...");
            Assert.IsTrue(C("cr1").IsOpen && C("cr2").IsOpen, "...the curtains stay open.");
            Assert.IsTrue(session.CanSelect(B("cr1")));
        }

        [Test]
        public void Restart_ClosesTheCurtains_ExceptThoseTheStartSatisfies()
        {
            Make(TestLevels.Bottle("done", 4, 0.1f, 0.7f, "blue", "blue", "blue", "blue"),
                 TestLevels.Bottle("reds", 4, 0.3f, 0.7f, "red", "red", "red"),
                 TestLevels.Bottle("r", 4, 0.5f, 0.7f, "red"),
                 TestLevels.Curtain("cb", "blue", 0.3f, 0.1f, "green"),
                 TestLevels.Curtain("cr", "red", 0.7f, 0.1f, "green"));
            Assert.IsTrue(C("cb").IsOpen, "A completed blue bottle at the start opens the blue curtain at once.");
            Assert.IsFalse(C("cr").IsOpen);
            Move("r", "reds");
            Assert.IsTrue(C("cr").IsOpen);

            session.Restart();
            Assert.IsFalse(C("cr").IsOpen, "Closed again.");
            Assert.IsTrue(C("cb").IsOpen, "Still satisfied by the start.");
            Assert.IsTrue(board.IsCovered(B("cr")));
        }

        [Test]
        public void ACoveredCompletedBottle_DoesntCount_ButCascadesOnceRevealed()
        {
            // cr hides a completed blue bottle; blue curtain cb opens only once cr is revealed by red.
            Make(TestLevels.Bottle("reds", 4, 0.1f, 0.7f, "red", "red", "red"),
                 TestLevels.Bottle("r", 4, 0.3f, 0.7f, "red"),
                 TestLevels.Curtain("cr", "red", 0.3f, 0.1f, "blue", "blue", "blue", "blue"),
                 TestLevels.Curtain("cb", "blue", 0.7f, 0.1f, "green"));
            Assert.IsFalse(C("cb").IsOpen, "Covered bottles don't count.");
            MoveResult result = Move("r", "reds");
            CollectionAssert.AreEqual(new[] { C("cr"), C("cb") }, result.OpenedCurtains.ToArray(), "Red opens, revealing blue, which opens.");
        }

        [Test]
        public void ACoveredUnsolvedBottle_KeepsTheLevelFromBeingWon()
        {
            Make(TestLevels.Bottle("reds", 4, 0.1f, 0.7f, "red", "red", "red"),
                 TestLevels.Bottle("r", 4, 0.3f, 0.7f, "red"),
                 TestLevels.Curtain("cg", "green", 0.6f, 0.1f, "blue", "red"));
            Move("r", "reds");
            Assert.AreNotEqual(GameSessionState.Won, session.State, "A covered mixed bottle is not solved.");
        }

        [Test]
        public void Validation_ReportsClearErrors()
        {
            List<string> Errors(System.Action<BottleData> edit)
            {
                BottleData curtain = TestLevels.Curtain("c", "red", 0.5f, 0.1f);
                edit(curtain);
                return LevelValidator.Validate(TestLevels.Level(TestLevels.Bottle("a", 4, 0.2f, 0.7f, "red"), curtain), TestLevels.CurtainContext);
            }
            CollectionAssert.IsEmpty(Errors(_ => { }));
            StringAssert.Contains("capacity 4", Errors(c => c.capacity = 3).Single());
            StringAssert.Contains("needs a curtainColor", Errors(c => c.curtainColor = null).Single());
            StringAssert.Contains("unknown curtainColor 'pink'", Errors(c => c.curtainColor = "pink").Single());
            StringAssert.Contains("only valid on", Errors(c => c.type = BottleTypes.Standard).Single());
            Assert.IsTrue(LevelValidator.Validate(TestLevels.Level(TestLevels.Curtain("c", "red", 0.5f, 0.1f)), TestLevels.Context)
                .Any(e => e.Contains("unknown bottle type")), "Only where the game supports curtains.");
        }

        [Test]
        public void Json_ParsesACurtainBottle_AndLayoutSizesItByTheCurtain()
        {
            Assert.IsTrue(LevelJsonLoader.TryParse(@"{ ""schemaVersion"": 1, ""id"": ""c"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.2, 0.7], ""balls"": [ { ""color"": ""red"" } ] },
                { ""id"": ""hidden"", ""type"": ""curtainBottle"", ""curtainColor"": ""green"", ""capacity"": 4, ""position"": [0.7, 0.2],
                  ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""red"" } ] } ] }", out LevelData level, out string error), error);
            CollectionAssert.IsEmpty(LevelValidator.Validate(level, TestLevels.CurtainContext));
            Curtain curtain = BoardFactory.Create(level).Curtains.Single();
            Assert.AreEqual("green", curtain.TargetColorId);
            Assert.AreEqual(2, curtain.Bottle.Count);

            var metrics = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);
            Assert.Throws<System.ArgumentNullException>(() => LayoutSlot.FromLevel(level, metrics, 1f));
            List<LayoutSlot> slots = LayoutSlot.FromLevel(level, metrics, 1f, curtain: new CurtainFootprint(1.75f, 3.7f));
            LayoutSlot slot = slots.Single(s => s.BottleId == "hidden");
            Assert.AreEqual(1.75f, slot.Width, 1e-5f, "As wide as the curtain.");
            Assert.AreEqual(4.7f, slot.Height, 1e-5f, "The curtain (taller than the bottle) plus headroom.");
            Assert.AreEqual(1.166f, slots.Single(s => s.BottleId == "a").Width, 1e-5f, "Other bottles unchanged.");
        }
    }
}
