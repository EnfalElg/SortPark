using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class SlidePlanTests
    {
        private const float Tolerance = 1e-6f;

        // Default opening: anticipation 0.06 s / 0.012, main 0.32 s, overshoot 0.03, settle 0.05 s.
        private static readonly SlideProfile Opening = new SlideProfile(0.06f, 0.012f, 0.32f, 0.03f, 0.05f);
        // Default closing: one decelerating move.
        private static readonly SlideProfile Closing = new SlideProfile(0f, 0f, 0.3f, 0f, 0f);

        [Test]
        public void OpeningFromRest_Anticipates_SlidesPastTheEnd_AndSettlesExactlyOpen()
        {
            List<SlideStep> steps = SlidePlan.Build(0f, 1f, true, Opening);

            Assert.AreEqual(3, steps.Count);
            Assert.AreEqual(SlideStepKind.Anticipation, steps[0].Kind);
            Assert.AreEqual(-0.012f, steps[0].To, Tolerance, "A tiny press toward the center first.");
            Assert.AreEqual(0.06f, steps[0].Duration, Tolerance);
            Assert.AreEqual(SlideStepKind.Main, steps[1].Kind);
            Assert.AreEqual(1.03f, steps[1].To, Tolerance);
            Assert.AreEqual(0.32f, steps[1].Duration, Tolerance);
            Assert.AreEqual(SlideStepKind.Settle, steps[2].Kind);
            Assert.AreEqual(1f, steps[2].To);
            AssertContinuous(0f, steps);
        }

        [Test]
        public void ClosingFromRest_EndsExactlyClosed()
        {
            List<SlideStep> steps = SlidePlan.Build(1f, 0f, true, Closing);

            Assert.AreEqual(1, steps.Count);
            Assert.AreEqual(SlideStepKind.Main, steps[0].Kind);
            Assert.AreEqual(0f, steps[0].To);
            Assert.AreEqual(0.3f, steps[0].Duration, Tolerance);
        }

        [Test]
        public void Anticipation_PointsAgainstTheSlide()
        {
            List<SlideStep> closing = SlidePlan.Build(1f, 0f, true, Opening);
            Assert.AreEqual(1.012f, closing[0].To, Tolerance, "Closing winds up outward.");
            Assert.AreEqual(-0.03f, closing[1].To, Tolerance);
        }

        [Test]
        public void Reversal_SkipsAnticipation_AndStartsWhereTheLidIs()
        {
            List<SlideStep> steps = SlidePlan.Build(0.25f, 0f, false, Opening);

            Assert.AreEqual(SlideStepKind.Reversal, steps[0].Kind);
            Assert.AreEqual(0.25f, steps[0].From, Tolerance);
            Assert.AreEqual(0.32f * 0.5f, steps[0].Duration, Tolerance, "A quarter of the distance takes half the time (sqrt).");
            AssertContinuous(0.25f, steps);
            Assert.AreEqual(0f, steps[steps.Count - 1].To);
        }

        [Test]
        public void ReversalDuration_GrowsWithTheRemainingDistance()
        {
            float near = SlidePlan.Build(0.1f, 0f, false, Closing)[0].Duration;
            float far = SlidePlan.Build(0.9f, 0f, false, Closing)[0].Duration;
            Assert.Less(near, far);
            Assert.LessOrEqual(far, 0.3f);
        }

        [Test]
        public void AtTheTarget_NothingToDo()
        {
            Assert.IsEmpty(SlidePlan.Build(1f, 1f, true, Opening));
            Assert.IsEmpty(SlidePlan.Build(0f, 0f, false, Closing));
        }

        [Test]
        public void OvershootWithoutSettle_IsIgnored()
        {
            List<SlideStep> steps = SlidePlan.Build(0f, 1f, true, new SlideProfile(0f, 0f, 0.3f, 0.05f, 0f));
            Assert.AreEqual(1, steps.Count);
            Assert.AreEqual(1f, steps[0].To);
        }

        [TestCase(0f, 1f, true)]
        [TestCase(1f, 0f, true)]
        [TestCase(0.37f, 1f, false)]
        [TestCase(0.81f, 0f, false)]
        [TestCase(-0.012f, 0f, false)]
        [TestCase(1.02f, 0f, false)]
        public void EverySlide_IsContinuous_AndEndsExactlyOnTheTarget(float current, float target, bool fromRest)
        {
            List<SlideStep> steps = SlidePlan.Build(current, target, fromRest, Opening);
            AssertContinuous(current, steps);
            Assert.AreEqual(target, steps[steps.Count - 1].To, "Absolute end value: no drift.");
        }

        private static void AssertContinuous(float start, List<SlideStep> steps)
        {
            float position = start;
            foreach (SlideStep step in steps)
            {
                Assert.AreEqual(position, step.From, Tolerance, $"{step.Kind} must start where the previous step ended.");
                Assert.Greater(step.Duration, 0f);
                position = step.To;
            }
        }
    }
}
