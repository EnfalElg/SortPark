using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class LidLayoutTests
    {
        private const float Tolerance = 1e-4f;

        // 'Orj kapak _0' at 100 PPU, center pivot: 6.42 x 4.68 units; visible x 2..639 px, seam at 150 px.
        private const float SpriteWidth = 6.42f, SpriteHeight = 4.68f;
        private const float MinX = -SpriteWidth / 2f, MinY = -SpriteHeight / 2f;
        private const float VisibleX = 0.0031f, VisibleWidth = 0.9938f, Seam = 0.3205f;

        private static readonly BoardMetrics Metrics = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);

        private static LidPlacement Place(BoardMetrics metrics, int capacity, float seatOffset = 0f)
        {
            return LidLayout.Compute(MinX, MinY, SpriteWidth, SpriteHeight, VisibleX, VisibleWidth, Seam,
                                     metrics.BottleWidth, metrics.BottleBodyHeight(capacity), seatOffset * metrics.Scale);
        }

        [Test]
        public void CapWidth_MatchesTheBottleWidth()
        {
            LidPlacement placement = Place(Metrics, 4);
            Assert.AreEqual(Metrics.BottleWidth, SpriteWidth * VisibleWidth * placement.SpriteScale, Tolerance);
        }

        [Test]
        public void Seam_RestsOnTheMouth()
        {
            LidPlacement placement = Place(Metrics, 4);

            // Seam in sprite units, transformed by the sprite offset, lands on the lid pivot (0, 0) ...
            float seamY = MinY + SpriteHeight * Seam;
            Assert.AreEqual(0f, seamY * placement.SpriteScale + placement.SpriteOffsetY, Tolerance);
            float centerX = MinX + SpriteWidth * (VisibleX + VisibleWidth / 2f);
            Assert.AreEqual(0f, centerX * placement.SpriteScale + placement.SpriteOffsetX, Tolerance);

            // ... and the pivot closes at the bottle mouth.
            Assert.AreEqual(Metrics.BottleBodyHeight(4), placement.ClosedY, Tolerance);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        [TestCase(6)]
        public void DifferentCapacities_OnlyMoveTheLidNotResizeIt(int capacity)
        {
            LidPlacement reference = Place(Metrics, 4);
            LidPlacement placement = Place(Metrics, capacity);

            Assert.AreEqual(reference.SpriteScale, placement.SpriteScale, Tolerance);
            Assert.AreEqual(Metrics.BottleBodyHeight(capacity), placement.ClosedY, Tolerance);
        }

        [TestCase(0.35f)]
        [TestCase(0.7f)]
        [TestCase(1.25f)]
        public void BoardScale_ScalesTheWholeLidUniformly(float boardScale)
        {
            BoardMetrics scaled = Metrics.Scaled(boardScale);
            LidPlacement reference = Place(Metrics, 4, seatOffset: 0.05f);
            LidPlacement placement = Place(scaled, 4, seatOffset: 0.05f);

            Assert.AreEqual(reference.SpriteScale * boardScale, placement.SpriteScale, Tolerance);
            Assert.AreEqual(reference.ClosedY * boardScale, placement.ClosedY, Tolerance);
            Assert.AreEqual(reference.SpriteOffsetY * boardScale, placement.SpriteOffsetY, Tolerance);
        }

        [Test]
        public void SeatOffset_RaisesTheClosedLid()
        {
            Assert.AreEqual(Place(Metrics, 4).ClosedY + 0.1f, Place(Metrics, 4, seatOffset: 0.1f).ClosedY, Tolerance);
        }

        [Test]
        public void InvalidInput_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LidLayout.Compute(0, 0, 0f, 1f, 0, 1, 0.3f, 1f, 3f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => LidLayout.Compute(0, 0, 1f, 1f, 0, 0f, 0.3f, 1f, 3f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => LidLayout.Compute(0, 0, 1f, 1f, 0, 1, 0.3f, 0f, 3f, 0f));
        }
    }
}
