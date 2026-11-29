using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Timing of one sliding direction (opening or closing). Distances are in openness units: 0 = closed,
    /// 1 = open (each lid slid its full travel).
    /// </summary>
    public readonly struct SlideProfile
    {
        /// <summary>Short move against the direction of travel before the main move. 0 disables it.</summary>
        public float AnticipationDuration { get; }
        public float AnticipationDistance { get; }

        /// <summary>Duration of a full 0 ↔ 1 move.</summary>
        public float MainDuration { get; }

        /// <summary>How far the main move continues past the target before settling back. Needs a settle duration.</summary>
        public float Overshoot { get; }
        public float SettleDuration { get; }

        public SlideProfile(float anticipationDuration, float anticipationDistance, float mainDuration, float overshoot, float settleDuration)
        {
            if (anticipationDuration < 0f || mainDuration < 0f || settleDuration < 0f)
                throw new ArgumentOutOfRangeException(nameof(mainDuration), "Durations must not be negative.");
            if (anticipationDistance < 0f || overshoot < 0f)
                throw new ArgumentOutOfRangeException(nameof(overshoot), "Distances must not be negative.");

            AnticipationDuration = anticipationDuration;
            AnticipationDistance = anticipationDistance;
            MainDuration = mainDuration;
            Overshoot = overshoot;
            SettleDuration = settleDuration;
        }
    }

    public enum SlideStepKind
    {
        Anticipation,
        /// <summary>The full move, started from rest at the opposite end.</summary>
        Main,
        /// <summary>The move started mid-way (it interrupted the opposite one), so it starts from the current position.</summary>
        Reversal,
        Settle
    }

    public readonly struct SlideStep
    {
        public SlideStepKind Kind { get; }
        public float From { get; }
        public float To { get; }
        public float Duration { get; }

        public SlideStep(SlideStepKind kind, float from, float to, float duration)
        {
            Kind = kind;
            From = from;
            To = to;
            Duration = duration;
        }
    }

    /// <summary>
    /// Plans a sliding-lid move as consecutive steps of openness: anticipation (only from rest), the main move
    /// (possibly past the target) and the settle back onto the target. Every step ends on an absolute value, so
    /// repeated or interrupted moves never accumulate drift, and the last step always ends exactly on the target.
    /// </summary>
    public static class SlidePlan
    {
        public const float Epsilon = 1e-4f;

        /// <param name="current">Current openness.</param>
        /// <param name="target">0 (close) or 1 (open).</param>
        /// <param name="fromRest">
        /// True when the lid is resting at the other end. False when this move interrupts a running one: no
        /// anticipation, and the move takes a share of the main duration that matches the remaining distance.
        /// </param>
        public static List<SlideStep> Build(float current, float target, bool fromRest, SlideProfile profile)
        {
            var steps = new List<SlideStep>(3);
            float distance = Math.Abs(target - current);
            if (distance < Epsilon) return steps;

            float direction = Math.Sign(target - current);
            float position = current;

            if (fromRest && profile.AnticipationDuration > 0f && profile.AnticipationDistance > 0f)
            {
                float wound = position - direction * profile.AnticipationDistance;
                steps.Add(new SlideStep(SlideStepKind.Anticipation, position, wound, profile.AnticipationDuration));
                position = wound;
            }

            bool settles = profile.Overshoot > 0f && profile.SettleDuration > 0f;
            float mainEnd = settles ? target + direction * profile.Overshoot : target;

            // Eased moves cover distance roughly with the square of time, so a short reversal keeps a natural pace
            // instead of snapping (half the distance takes ~70% of the time).
            float mainDuration = fromRest ? profile.MainDuration : profile.MainDuration * (float)Math.Sqrt(Math.Min(1f, distance));
            if (mainDuration > 0f)
                steps.Add(new SlideStep(fromRest ? SlideStepKind.Main : SlideStepKind.Reversal, position, mainEnd, mainDuration));
            else
                mainEnd = target;

            if (settles && mainDuration > 0f)
                steps.Add(new SlideStep(SlideStepKind.Settle, mainEnd, target, profile.SettleDuration));

            return steps;
        }
    }
}
