using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    /// <summary>Sampled overlap check of an animated layout change.</summary>
    public class LayoutTransitionTests
    {
        private static readonly System.Func<float, float> Linear = t => t;
        private static readonly System.Func<float, float> SmoothStep = t => t * t * (3f - 2f * t);

        private static BottleMotion Move(float startX, float endX, float delay = 0f) => new BottleMotion(startX, 0f, endX, 0f, 1f, 3f, delay);

        [Test]
        public void SimultaneousShift_IsOverlapFree()
        {
            var motions = new List<BottleMotion> { Move(0f, -0.6f), Move(1.5f, 0.9f), Move(3f, 2.4f) };

            Assert.IsTrue(LayoutTransition.IsOverlapFree(motions, null, 1f, 1f, 0.45f, 0.45f, SmoothStep));
        }

        [Test]
        public void UnevenRespacing_WithoutStagger_IsOverlapFree()
        {
            // Different distances, same timing: every gap changes monotonically between two valid layouts.
            var motions = new List<BottleMotion> { Move(0f, -1f), Move(1.2f, 0.4f), Move(4f, 1.8f) };

            Assert.IsTrue(LayoutTransition.IsOverlapFree(motions, null, 1f, 1f, 0.45f, 0.45f, SmoothStep));
        }

        [Test]
        public void StaggerThatLetsAFollowerCatchUp_IsDetected()
        {
            // The leading bottle starts late, the follower runs into it.
            var motions = new List<BottleMotion> { Move(0f, 2f), Move(1.2f, 3.2f, delay: 0.3f) };

            Assert.IsFalse(LayoutTransition.IsOverlapFree(motions, null, 1f, 1f, 0.45f, 0.45f, Linear));
            motions[1] = Move(1.2f, 3.2f);
            Assert.IsTrue(LayoutTransition.IsOverlapFree(motions, null, 1f, 1f, 0.45f, 0.45f, Linear));
        }

        [Test]
        public void ShrinkingScale_ReleasesSpace()
        {
            // Too close at scale 1, apart at scale 0.5 because bottles scale around their own anchors.
            var motions = new List<BottleMotion> { Move(0f, 0f), Move(0.8f, 0.8f) };

            Assert.IsFalse(LayoutTransition.IsOverlapFree(motions, null, 1f, 0.5f, 0.45f, 0.45f, Linear));
            Assert.IsTrue(LayoutTransition.IsOverlapFree(motions, null, 0.7f, 0.5f, 0.45f, 0.45f, Linear));
        }

        [Test]
        public void ANewBottleMayOnlyAppearOnceItsPlaceIsFree()
        {
            // The neighbour slides left out of the new bottle's place.
            var motions = new List<BottleMotion> { Move(2f, 0.5f) };
            var arrivalEarly = new[] { new BottleMotion(2f, 0f, 2f, 0f, 1f, 3f, 0.05f) };
            var arrivalLate = new[] { new BottleMotion(2f, 0f, 2f, 0f, 1f, 3f, 0.45f) };

            Assert.IsFalse(LayoutTransition.IsOverlapFree(motions, arrivalEarly, 1f, 1f, 0.45f, 0.45f, SmoothStep));
            Assert.IsTrue(LayoutTransition.IsOverlapFree(motions, arrivalLate, 1f, 1f, 0.45f, 0.45f, SmoothStep));
        }

        [Test]
        public void DifferentRows_DoNotCollide()
        {
            // Upper bottle above a lower bottle's top: horizontally overlapping is fine.
            var motions = new List<BottleMotion>
            {
                new BottleMotion(0f, 0f, 0.5f, 0f, 1f, 3f, 0f),
                new BottleMotion(0f, 3.5f, -0.5f, 3.5f, 1f, 3f, 0f)
            };

            Assert.IsTrue(LayoutTransition.IsOverlapFree(motions, null, 1f, 1f, 0.45f, 0.45f, SmoothStep));
        }
    }
}
