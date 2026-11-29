using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>One required move of a guided tutorial: pick up from <see cref="SourceId"/>, drop into <see cref="DestinationId"/>.</summary>
    public readonly struct GuidedMoveStep
    {
        public string SourceId { get; }
        public string DestinationId { get; }

        public GuidedMoveStep(string sourceId, string destinationId)
        {
            if (string.IsNullOrEmpty(sourceId)) throw new ArgumentException("A source bottle id is required.", nameof(sourceId));
            if (string.IsNullOrEmpty(destinationId)) throw new ArgumentException("A destination bottle id is required.", nameof(destinationId));
            if (sourceId == destinationId) throw new ArgumentException("Source and destination must differ.", nameof(destinationId));
            SourceId = sourceId;
            DestinationId = destinationId;
        }

        public override string ToString() => $"{SourceId} -> {DestinationId}";
    }

    public enum GuidedPhase
    {
        /// <summary>Waiting for the player to pick up from the step's source.</summary>
        AwaitSelect,

        /// <summary>The source is selected; waiting for the tap on the step's destination.</summary>
        AwaitDestination,

        /// <summary>The move was committed; waiting for its balls to land.</summary>
        AwaitLanding,

        /// <summary>Every step done (or the tutorial was abandoned): no restriction any more.</summary>
        Finished
    }

    /// <summary>
    /// Engine-free state machine of a guided tutorial. It never performs a move: it only says which taps are allowed
    /// (<see cref="AllowsTap"/>) and advances on the real gameplay events (selection, committed move, landed move),
    /// so the existing selection and transfer systems stay the only way a move happens. A step completes only when its
    /// exact move has landed.
    /// </summary>
    public sealed class GuidedTutorial
    {
        private readonly List<GuidedMoveStep> steps;

        public GuidedTutorial(IEnumerable<GuidedMoveStep> steps)
        {
            this.steps = new List<GuidedMoveStep>(steps ?? throw new ArgumentNullException(nameof(steps)));
            Restart();
        }

        public IReadOnlyList<GuidedMoveStep> Steps => steps;
        public int StepIndex { get; private set; }
        public GuidedPhase Phase { get; private set; }
        public bool IsFinished => Phase == GuidedPhase.Finished;
        public GuidedMoveStep CurrentStep => IsFinished ? default : steps[StepIndex];

        /// <summary>Back to the first step (level restart).</summary>
        public void Restart()
        {
            StepIndex = 0;
            Phase = steps.Count > 0 ? GuidedPhase.AwaitSelect : GuidedPhase.Finished;
        }

        /// <summary>Stops guiding (e.g. a configured step turned out not to be legal); every tap is allowed again.</summary>
        public void Abandon() => Phase = GuidedPhase.Finished;

        /// <summary>
        /// Aligns the phase with a selection that already exists (e.g. it happened before the tutorial started observing):
        /// the step's own source being selected counts as its pick-up.
        /// </summary>
        public bool Synchronize(string selectedId) => OnSelectionChanged(selectedId);

        /// <summary>
        /// Whether a tap may reach gameplay. <paramref name="tappedId"/> is null for empty space. Never a dead end: if the
        /// selection doesn't match the phase (missed event), the step's move is still allowed, and an unrelated
        /// selection can always be put back.
        /// </summary>
        public bool AllowsTap(string selectedId, string tappedId)
        {
            switch (Phase)
            {
                case GuidedPhase.AwaitSelect:
                    if (selectedId == null) return tappedId == CurrentStep.SourceId;
                    if (selectedId == CurrentStep.SourceId) return tappedId == CurrentStep.DestinationId;
                    return tappedId == selectedId || tappedId == null; // drop the unrelated selection, then pick up again
                case GuidedPhase.AwaitDestination:
                    return selectedId == CurrentStep.SourceId && tappedId == CurrentStep.DestinationId;
                case GuidedPhase.AwaitLanding:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>The selected source changed (null = selection ended). Returns whether the phase changed.</summary>
        public bool OnSelectionChanged(string selectedId)
        {
            if (Phase == GuidedPhase.AwaitSelect && selectedId != null && selectedId == CurrentStep.SourceId)
            {
                Phase = GuidedPhase.AwaitDestination;
                return true;
            }
            // Selection dropped without the move (e.g. a rejected move put the balls back): pick up again.
            if (Phase == GuidedPhase.AwaitDestination && selectedId == null)
            {
                Phase = GuidedPhase.AwaitSelect;
                return true;
            }
            return false;
        }

        /// <summary>A move was committed. Returns whether the phase changed.</summary>
        public bool OnTransferStarted(string sourceId, string destinationId)
        {
            if ((Phase != GuidedPhase.AwaitDestination && Phase != GuidedPhase.AwaitSelect) || !Matches(sourceId, destinationId)) return false;
            Phase = GuidedPhase.AwaitLanding;
            return true;
        }

        /// <summary>A move's balls landed. Completes the step only for the step's own move. Returns whether it advanced.</summary>
        public bool OnTransferCompleted(string sourceId, string destinationId)
        {
            if (Phase != GuidedPhase.AwaitLanding || !Matches(sourceId, destinationId)) return false;
            StepIndex++;
            Phase = StepIndex < steps.Count ? GuidedPhase.AwaitSelect : GuidedPhase.Finished;
            return true;
        }

        private bool Matches(string sourceId, string destinationId) =>
            sourceId == CurrentStep.SourceId && destinationId == CurrentStep.DestinationId;
    }
}
