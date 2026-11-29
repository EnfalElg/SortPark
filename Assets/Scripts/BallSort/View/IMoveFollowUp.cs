using System;

namespace BallSort
{
    /// <summary>
    /// Something on the board that reacts to how a move or an Undo changed the model, in step with the balls (e.g. a
    /// Pressure Button: released as its ball departs, pressed once a ball has landed on it). Driven by
    /// <see cref="TransferController"/>; a resync (<see cref="TransferController.Resynced"/>) must snap it to the model.
    /// It may also follow the selection (<see cref="TransferController.SelectionChanged"/>) for visuals only.
    /// </summary>
    public interface IMoveFollowUp
    {
        /// <summary>A move was committed or an Undo restored the model; the balls start travelling now.</summary>
        void OnModelChanged();

        /// <summary>
        /// The move's or Undo's balls have landed, or a cancelled selection's balls are back in their bottle. Plays what
        /// follows from them and returns true, calling
        /// <paramref name="done"/> once input may resume; returns false (and never calls it) if there is nothing to play.
        /// </summary>
        bool TryPlayAfterLanding(Action done);
    }
}
