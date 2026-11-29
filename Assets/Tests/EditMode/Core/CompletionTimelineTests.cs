using System;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class CompletionTimelineTests
    {
        private const float Tolerance = 1e-5f;

        // Defaults: VFX spiral 0.6 s; lid start delay 0.6, move 0.32, drop 0.12, settle 0.24.
        private static CompletionTimeline Defaults() => CompletionTimeline.Compute(0.6f, 0.6f, 0.32f, 0.12f, 0.24f);

        [Test]
        public void LidOverlapsTheSpiral_AndFlashesWhenItSeats()
        {
            CompletionTimeline timeline = Defaults();

            Assert.AreEqual(0.36f, timeline.LidStart, Tolerance);
            Assert.Less(timeline.LidStart, timeline.LightDuration, "The lid starts while the light is still rising.");
            Assert.AreEqual(timeline.LidStart + 0.32f, timeline.DropStart, Tolerance);
            Assert.AreEqual(timeline.DropStart + 0.12f, timeline.Seat, Tolerance);
            Assert.GreaterOrEqual(timeline.Seat, timeline.LightDuration, "The final flash follows the mouth burst.");
            Assert.AreEqual(timeline.Seat + 0.24f, timeline.End, Tolerance);
        }

        [Test]
        public void WithoutALightEffect_TheLidStartsImmediately()
        {
            CompletionTimeline timeline = CompletionTimeline.Compute(0f, 0.6f, 0.32f, 0.12f, 0.24f);
            Assert.AreEqual(0f, timeline.LidStart, Tolerance);
            Assert.AreEqual(0.44f, timeline.Seat, Tolerance);
        }

        [Test]
        public void End_CoversALongLight()
        {
            CompletionTimeline timeline = CompletionTimeline.Compute(3f, 0.1f, 0.2f, 0.1f, 0.1f);
            Assert.AreEqual(3f, timeline.End, Tolerance);
        }

        [Test]
        public void NegativeDurations_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CompletionTimeline.Compute(-1f, 0.6f, 0.32f, 0.12f, 0.24f));
            Assert.Throws<ArgumentOutOfRangeException>(() => CompletionTimeline.Compute(0.6f, 0.6f, 0.32f, -0.1f, 0.24f));
        }
    }
}
