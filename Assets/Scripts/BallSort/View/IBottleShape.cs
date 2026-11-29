using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Replaces a <see cref="BottleView"/>'s standard glass geometry (stretched bottle sprite, evenly stacked slots) for
    /// a bottle with its own artwork, e.g. the Magazine Bottle (<see cref="MagazineBottleView"/>). Lives on the bottle
    /// view's root; the view still owns the touch area, mouth and slot queries, so input and transfer animations treat
    /// the bottle like any other.
    /// </summary>
    public interface IBottleShape
    {
        /// <summary>
        /// Fits the artwork to <paramref name="metrics"/> (one shared board scale). Returns the visible width, centred on
        /// the root, and the mouth height above the root (the root is the visible bottom-center).
        /// </summary>
        void Fit(Bottle bottle, BoardMetrics metrics, out float width, out float mouthHeight);

        /// <summary>Center of the ball at stack index <paramref name="index"/>, local to the bottle root, for the current contents.</summary>
        Vector3 GetSlotLocalPosition(int index);

        /// <summary>
        /// Whether balls visibly rest on each other (landings squash the ball below). False when only one ball is shown.
        /// </summary>
        bool ShowsStack { get; }
    }
}
