using System.Linq;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>
    /// Which bottles a move holds (<see cref="MoveFootprint"/>) and how concurrent moves share the board
    /// (<see cref="BottleReservations"/>): independent moves may overlap, moves sharing a bottle (directly or through a
    /// linked blocker) may not.
    /// </summary>
    public class ConcurrentMoveTests
    {
        private static Board BoardOf(string bottles, string extra = "") => BoardOf(bottles, extra, out _);

        private static Board BoardOf(string bottles, string extra, out LevelData level)
        {
            string json = "{\"schemaVersion\":1,\"id\":\"c\",\"bottles\":[" + bottles + "]" + extra + "}";
            Assert.IsTrue(LevelJsonLoader.TryParse(json, out level, out string error), error);
            return BoardFactory.Create(level);
        }

        private static GameSession SessionOf(Board board, LevelData level) => new GameSession(board, BoardFactory.CreateTransferRule(level, board));

        private static string B(string id, params string[] colors) =>
            "{\"id\":\"" + id + "\",\"capacity\":4,\"position\":[0.5,0.5],\"balls\":[" +
            string.Join(",", colors.Select(c => c.StartsWith("{") ? c : "{\"color\":\"" + c + "\"}")) + "]}";

        private static Bottle Get(Board board, string id) => board.Bottles.Single(b => b.Id == id);

        private static Board Abcd() => BoardOf(B("a", "red") + "," + B("b", "red") + "," + B("c", "blue") + "," + B("d", "blue"));

        [Test]
        public void AMove_HoldsItsSourceAndDestination_Only()
        {
            Board board = Abcd();
            MoveFootprint move = MoveFootprint.Of(board, Get(board, "a"), Get(board, "b"));
            CollectionAssert.AreEquivalent(new[] { "a", "b" }, move.Bottles.Select(b => b.Id));
            Assert.IsTrue(move.Contains(Get(board, "a")));
            Assert.IsFalse(move.Contains(Get(board, "c")));
        }

        [TestCase("c", "d", true, TestName = "A->B then C->D: allowed")]
        [TestCase("a", "c", false, TestName = "A->B then A->C: refused")]
        [TestCase("c", "b", false, TestName = "A->B then C->B: refused")]
        [TestCase("b", "d", false, TestName = "A->B then B->D: refused")]
        [TestCase("c", "a", false, TestName = "A->B then C->A: refused")]
        public void ASecondMove_OverlapsOnlyWhenItSharesNoBottle(string from, string to, bool allowed)
        {
            Board board = Abcd();
            var reservations = new BottleReservations();
            MoveFootprint first = MoveFootprint.Of(board, Get(board, "a"), Get(board, "b"));
            Assert.IsTrue(reservations.TryReserve(first));

            MoveFootprint second = MoveFootprint.Of(board, Get(board, from), Get(board, to));
            Assert.AreEqual(allowed, reservations.CanReserve(second));
            Assert.AreEqual(allowed, reservations.TryReserve(second));
            if (!allowed)
                Assert.AreEqual(2, reservations.Count, "A refused move takes nothing (all or nothing).");

            if (allowed) return;
            reservations.Release(first);
            Assert.IsTrue(reservations.TryReserve(MoveFootprint.Of(board, Get(board, from), Get(board, to))),
                          "Once the first move is over, its bottles are free again.");
        }

        [Test]
        public void PressureButtonPairs_AreOneUnit_SoAMoveOnEitherHalfHoldsBoth()
        {
            Board board = BoardOf(B("x", "red") + "," + B("y", "blue"),
                ",\"pressureButtons\":[{\"id\":\"p\",\"position\":[0.5,0.3],\"button\":{\"id\":\"btn\",\"balls\":[]}," +
                "\"controlledBottle\":{\"id\":\"ctl\",\"capacity\":4,\"balls\":[{\"color\":\"blue\"}]}}]");
            MoveFootprint press = MoveFootprint.Of(board, Get(board, "x"), Get(board, "btn"));
            CollectionAssert.AreEquivalent(new[] { "x", "btn", "ctl" }, press.Bottles.Select(b => b.Id),
                                           "Pressing the button changes whether its bottle is usable.");

            var reservations = new BottleReservations();
            Assert.IsTrue(reservations.TryReserve(press));
            Assert.IsFalse(reservations.CanReserve(MoveFootprint.Of(board, Get(board, "ctl"), Get(board, "y"))),
                           "The controlled bottle waits for the press to play out, though the model already allows it.");
        }

        [Test]
        public void ACommittedMove_AlsoHoldsWhatItFreed_CabinetsItsKeyOpened()
        {
            string key = "{\"type\":\"keyBall\",\"keyVariant\":\"red\",\"targetCabinetId\":\"cab\"}";
            Board board = BoardOf(B("k", key, "red") + "," + B("x", "red"),
                ",\"cabinets\":[{\"id\":\"cab\",\"lockVariant\":\"red\",\"position\":[0.5,0.0],\"bottles\":[" +
                "{\"id\":\"in1\",\"capacity\":4,\"balls\":[{\"color\":\"blue\"}]},{\"id\":\"in2\",\"capacity\":4,\"balls\":[]}]}]",
                out LevelData level);
            GameSession session = SessionOf(board, level);
            MoveFootprint move = MoveFootprint.Of(board, Get(board, "k"), Get(board, "x"));
            MoveResult result = session.Execute(Get(board, "k"), Get(board, "x"));
            Assert.IsTrue(result.Succeeded && result.KeyActivations.Count == 1);
            move.AddFreedBy(board, result);
            CollectionAssert.AreEquivalent(new[] { "k", "x", "in1", "in2" }, move.Bottles.Select(b => b.Id),
                                           "The cabinet's bottles are usable only once its opening has been shown.");
        }

        [Test]
        public void ACommittedMove_AlsoHoldsTheCurtainsItOpened()
        {
            Board board = BoardOf(B("a", "green", "green", "green") + "," + B("b", "green") + "," +
                                  "{\"id\":\"c\",\"type\":\"curtainBottle\",\"curtainColor\":\"green\",\"capacity\":4,\"position\":[0.5,0.1],\"balls\":[]}",
                                  "", out LevelData level);
            GameSession session = SessionOf(board, level);
            MoveFootprint move = MoveFootprint.Of(board, Get(board, "b"), Get(board, "a"));
            MoveResult result = session.Execute(Get(board, "b"), Get(board, "a"));
            Assert.AreEqual(1, result.OpenedCurtains.Count);
            move.AddFreedBy(board, result);
            Assert.IsTrue(move.Contains(Get(board, "c")));
        }

        [Test]
        public void Reservations_ExtendOnlyTheirOwnMove_AndReleaseOnlyTheirOwnBottles()
        {
            Board board = Abcd();
            var reservations = new BottleReservations();
            MoveFootprint first = MoveFootprint.Of(board, Get(board, "a"), Get(board, "b"));
            MoveFootprint second = MoveFootprint.Of(board, Get(board, "c"), Get(board, "d"));
            Assert.IsTrue(reservations.TryReserve(first));
            Assert.IsTrue(reservations.TryReserve(first), "A move may re-reserve (extend) what it already holds.");
            Assert.IsTrue(reservations.TryReserve(second));
            reservations.Release(first);
            Assert.IsFalse(reservations.IsReserved(Get(board, "a")));
            Assert.IsTrue(reservations.IsReserved(Get(board, "c")), "Releasing one move never frees another's bottles.");
            reservations.Release(first); // a second release is harmless
            Assert.AreEqual(2, reservations.Count);
            reservations.Clear();
            Assert.IsTrue(reservations.IsEmpty, "A resync frees everything.");
        }
    }
}
