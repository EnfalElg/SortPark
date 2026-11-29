using System;

namespace BallSort
{
    /// <summary>
    /// Timing of the bottle-completion sequence, measured from the moment the final ball has settled.
    /// The light effect starts at 0; the lid starts part-way through it, rises, drops onto the mouth (seat),
    /// and settles. The final flash is synchronized with the seat.
    /// </summary>
    public readonly struct CompletionTimeline
    {
        public float LightDuration { get; }
        public float LidStart { get; }
        public float DropStart { get; }

        /// <summary>The lid touches the mouth; the final flash plays here.</summary>
        public float Seat { get; }

        public float End { get; }

        private CompletionTimeline(float lightDuration, float lidStart, float dropStart, float seat, float end)
        {
            LightDuration = lightDuration;
            LidStart = lidStart;
            DropStart = dropStart;
            Seat = seat;
            End = end;
        }

        /// <param name="lidStartDelay">Lid start as a fraction of the light duration.</param>
        public static CompletionTimeline Compute(float lightDuration, float lidStartDelay,
                                                 float lidMoveDuration, float lidDropDuration, float lidSettleDuration)
        {
            if (lightDuration < 0f || lidStartDelay < 0f || lidMoveDuration < 0f || lidDropDuration < 0f || lidSettleDuration < 0f)
                throw new ArgumentOutOfRangeException(nameof(lightDuration), "Durations must not be negative.");

            float lidStart = lightDuration * lidStartDelay;
            float dropStart = lidStart + lidMoveDuration;
            float seat = dropStart + lidDropDuration;
            float end = Math.Max(seat + lidSettleDuration, lightDuration);
            return new CompletionTimeline(lightDuration, lidStart, dropStart, seat, end);
        }
    }
}
