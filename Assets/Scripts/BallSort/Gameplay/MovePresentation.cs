using System;

namespace BallSort
{
    /// <summary>
    /// The animation of one committed move, from its commit until everything it set off has finished: the pour, the
    /// Mystery reveals and magazine advance that run alongside it, and the key activations and follow-ups (Pressure
    /// Buttons, curtains) that play once its balls have landed. Each of those is a part; the move is over when the last
    /// part ends, and <see cref="Finished"/> is then raised exactly once. A cancelled move (resync, level left) ignores every
    /// later callback, so a stale tween can never release bottles or end a presentation twice.
    /// </summary>
    internal sealed class MovePresentation
    {
        private readonly Action<MovePresentation> finished;
        private int pendingParts;

        public MovePresentation(Bottle source, Bottle destination, MoveFootprint footprint, Action<MovePresentation> finished)
        {
            Source = source ?? throw new ArgumentNullException(nameof(source));
            Destination = destination ?? throw new ArgumentNullException(nameof(destination));
            Footprint = footprint ?? throw new ArgumentNullException(nameof(footprint));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));
        }

        public Bottle Source { get; }
        public Bottle Destination { get; }

        /// <summary>The bottles this move holds until it is over.</summary>
        public MoveFootprint Footprint { get; }

        public bool IsCancelled { get; private set; }
        public bool IsFinished { get; private set; }

        /// <summary>A part starts (call before starting its animation, so a part finishing at once can't end the move early).</summary>
        public void BeginPart()
        {
            if (IsCancelled || IsFinished) return;
            pendingParts++;
        }

        /// <summary>A part ended; the last one ends the move.</summary>
        public void EndPart()
        {
            if (IsCancelled || IsFinished || pendingParts <= 0) return;
            if (--pendingParts > 0) return;
            IsFinished = true;
            finished(this);
        }

        /// <summary>Stops listening: later callbacks of this move do nothing.</summary>
        public void Cancel() => IsCancelled = true;
    }
}
