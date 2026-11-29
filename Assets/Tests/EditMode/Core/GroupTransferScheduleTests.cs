using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BallSort.Tests
{
    public class GroupTransferScheduleTests
    {
        private const float Tolerance = 1e-3f;
        private const float Stagger = 0.06f;
        private const float MinSeparation = 2f * FlightPathTests.Radius * 1.05f;

        /// <summary>Lifted group of <paramref name="count"/> (top-first) flying into an empty bottle, or onto <paramref name="firstSlot"/> balls.</summary>
        private static List<FlightPath> Group(int count, int firstSlot = 0)
        {
            var paths = new List<FlightPath>(count);
            for (int k = 0; k < count; k++)
                paths.Add(FlightPathTests.Path(k, firstSlot + k));
            return paths;
        }

        /// <summary>Checks every pair over the whole animation against its required separation.</summary>
        private static void AssertPairsSeparated(List<FlightPath> paths, float[] departures)
        {
            float end = 0f;
            for (int i = 0; i < paths.Count; i++) end = Math.Max(end, departures[i] + paths[i].Duration);

            for (int i = 1; i < paths.Count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    float required = GroupTransferSchedule.RequiredSeparation(paths[i], paths[j], MinSeparation);
                    for (float t = 0f; t <= end; t += 0.002f)
                    {
                        paths[i].Evaluate(t - departures[i], out float ix, out float iy);
                        paths[j].Evaluate(t - departures[j], out float jx, out float jy);
                        float distance = (float)Math.Sqrt((ix - jx) * (ix - jx) + (iy - jy) * (iy - jy));
                        Assert.GreaterOrEqual(distance, required - Tolerance,
                            $"Balls {j} and {i} come within {distance:0.000} (required {required:0.000}) at t={t:0.000}.");
                    }
                }
            }
        }

        [Test]
        public void RequiredSeparation_IsRelaxedToTheRestingSpacing()
        {
            List<FlightPath> paths = Group(2);
            Assert.AreEqual(FlightPathTests.SlotStep, GroupTransferSchedule.RequiredSeparation(paths[1], paths[0], MinSeparation), Tolerance,
                "Adjacent group balls start and end one slot apart, so that is all that can be required of them.");
            Assert.AreEqual(0.5f, GroupTransferSchedule.RequiredSeparation(paths[1], paths[0], 0.5f), Tolerance);
        }

        [Test]
        public void SingleBall_DepartsImmediately()
        {
            CollectionAssert.AreEqual(new[] { 0f }, GroupTransferSchedule.ComputeDepartures(Group(1), Stagger, MinSeparation));
        }

        [Test]
        public void NoBalls_GivesEmptySchedule()
        {
            CollectionAssert.IsEmpty(GroupTransferSchedule.ComputeDepartures(new List<FlightPath>(), Stagger, MinSeparation));
        }

        [TestCase(2, 0)]
        [TestCase(3, 0)]
        [TestCase(4, 0)]
        [TestCase(2, 2)]
        [TestCase(3, 1)]
        public void Balls_NeverComeCloserThanTheMinimumSeparation(int count, int firstSlot)
        {
            List<FlightPath> paths = Group(count, firstSlot);
            float[] departures = GroupTransferSchedule.ComputeDepartures(paths, Stagger, MinSeparation);

            for (int i = 1; i < count; i++)
                Assert.GreaterOrEqual(departures[i] - departures[i - 1], Stagger - Tolerance);
            AssertPairsSeparated(paths, departures);
        }

        [Test]
        public void MidFlight_BallsKeepTheFullMinimumSeparation()
        {
            List<FlightPath> paths = Group(3);
            float[] departures = GroupTransferSchedule.ComputeDepartures(paths, Stagger, MinSeparation);

            // While both balls are airborne (not at their start or end), the full separation applies.
            for (int i = 1; i < paths.Count; i++)
            {
                float from = departures[i] + 0.05f;
                float to = departures[i - 1] + paths[i - 1].Duration - 0.05f;
                for (float t = from; t < to; t += 0.002f)
                {
                    paths[i].Evaluate(t - departures[i], out float ix, out float iy);
                    paths[i - 1].Evaluate(t - departures[i - 1], out float jx, out float jy);
                    float distance = (float)Math.Sqrt((ix - jx) * (ix - jx) + (iy - jy) * (iy - jy));
                    Assert.GreaterOrEqual(distance, FlightPathTests.SlotStep - Tolerance);
                }
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Balls_FlowWithoutWaitingForLandings(int count)
        {
            List<FlightPath> paths = Group(count);
            float[] departures = GroupTransferSchedule.ComputeDepartures(paths, Stagger, MinSeparation);

            for (int i = 1; i < count; i++)
            {
                float previousArrival = departures[i - 1] + paths[i - 1].Duration;
                Assert.Less(departures[i], previousArrival, $"Ball {i} should already be flying while ball {i - 1} is in the air.");
            }
        }

        [TestCase(2)]
        [TestCase(4)]
        public void Balls_LandBottomUpInOrder(int count)
        {
            List<FlightPath> paths = Group(count);
            float[] departures = GroupTransferSchedule.ComputeDepartures(paths, Stagger, MinSeparation);

            for (int i = 1; i < count; i++)
                Assert.Greater(departures[i] + paths[i].Duration, departures[i - 1] + paths[i - 1].Duration);
        }

        [Test]
        public void ZeroStagger_IsStillSeparatedByTheTrajectoryCheck()
        {
            List<FlightPath> paths = Group(3);
            float[] departures = GroupTransferSchedule.ComputeDepartures(paths, 0f, MinSeparation);

            AssertPairsSeparated(paths, departures);
        }

        [Test]
        public void FirstClearTime_IsWhenTheBallIsFarEnoughAway()
        {
            FlightPath path = FlightPathTests.Path(0, 0);
            float x = FlightPathTests.SourceX, y = FlightPathTests.HoverY - FlightPathTests.SlotStep;
            const float departure = 0.2f, clearance = 1.1f;

            float clear = GroupTransferSchedule.FirstClearTime(path, departure, x, y, clearance);

            Assert.Greater(clear, departure);
            path.Evaluate(clear - departure, out float px, out float py);
            Assert.GreaterOrEqual(Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y)), clearance - Tolerance);
            path.Evaluate(clear - departure - 0.02f, out px, out py);
            Assert.Less(Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y)), clearance, "It should be the first such moment.");
        }

        [Test]
        public void ReactionStrength_DecreasesWithDepth()
        {
            Assert.AreEqual(1f, GroupTransferSchedule.ReactionStrength(0, 0.55f), 1e-5f);
            Assert.AreEqual(0.55f, GroupTransferSchedule.ReactionStrength(1, 0.55f), 1e-5f);
            Assert.AreEqual(0.3025f, GroupTransferSchedule.ReactionStrength(2, 0.55f), 1e-5f);

            for (int depth = 1; depth < 6; depth++)
                Assert.Less(GroupTransferSchedule.ReactionStrength(depth, 0.55f), GroupTransferSchedule.ReactionStrength(depth - 1, 0.55f));
        }

        [Test]
        public void InvalidInput_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => GroupTransferSchedule.ComputeDepartures(null, Stagger, MinSeparation));
            Assert.Throws<ArgumentOutOfRangeException>(() => GroupTransferSchedule.ComputeDepartures(Group(2), -1f, MinSeparation));
            Assert.Throws<ArgumentOutOfRangeException>(() => GroupTransferSchedule.ReactionStrength(-1, 0.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => GroupTransferSchedule.ReactionStrength(1, 1.5f));
        }
    }
}
