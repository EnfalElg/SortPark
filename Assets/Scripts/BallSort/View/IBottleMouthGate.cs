using System;

namespace BallSort
{
    /// <summary>
    /// A lid of its own fitted on a bottle's mouth (e.g. a Color Reader's sliding lid), attached with
    /// <see cref="BottleView.AttachMouthGate"/>. Balls may only leave the bottle through it once it has opened, and the
    /// bottle never gets the completion cap (it closes itself).
    ///
    /// Lets the gameplay layer synchronize animations that take balls out (Undo) with the lid, without knowing what
    /// the lid is. Every <see cref="OpenForExit"/> is paired with one <see cref="EndExit"/>, unless a resync cancels
    /// everything first.
    /// </summary>
    public interface IBottleMouthGate
    {
        /// <summary>
        /// Opens for balls about to leave. <paramref name="ready"/> runs once they can pass (at once if already open);
        /// it is dropped if a resync resets the gate first.
        /// </summary>
        void OpenForExit(Action ready);

        /// <summary>The balls have left; the gate may close again once nothing else needs it open.</summary>
        void EndExit();
    }
}
