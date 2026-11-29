using System;

namespace BallSort
{
    public enum TapAction
    {
        Ignore,
        Select,
        Move,
        Cancel
    }

    /// <summary>
    /// What a tap means for the selection, independent of input devices and animation code.
    /// Moves are validated afterwards by <see cref="MoveExecutor"/>; a rejected move also cancels the selection.
    /// </summary>
    public static class TapRules
    {
        /// <param name="acceptingInput">False while an animation holds the input lock or the level is solved.</param>
        /// <param name="overUI">The pointer is over a UI element; such taps never affect gameplay.</param>
        /// <param name="selected">Currently selected source bottle, or null.</param>
        /// <param name="tapped">Bottle under the pointer, or null for empty gameplay space.</param>
        /// <param name="canSelect">Whether a bottle may be picked up (e.g. not empty, not completed).</param>
        public static TapAction Decide(bool acceptingInput, bool overUI, Bottle selected, Bottle tapped, Predicate<Bottle> canSelect)
        {
            if (canSelect == null) throw new ArgumentNullException(nameof(canSelect));
            if (!acceptingInput || overUI) return TapAction.Ignore;

            if (selected == null)
                return tapped != null && canSelect(tapped) ? TapAction.Select : TapAction.Ignore;

            if (tapped == null || tapped == selected) return TapAction.Cancel;
            return TapAction.Move;
        }
    }
}
